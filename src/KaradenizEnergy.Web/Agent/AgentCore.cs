using System.Diagnostics;
using System.Text.Json;
using KaradenizEnergy.Web.Cases;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Agent;

public sealed record ToolCallInfo(string Tool, object Args, string Summary, bool IsError, long DurationMs);

public sealed record AgentAnswer(
    string SessionId,
    int Turn,
    string Mode,
    string Text,
    IReadOnlyList<Fact> Facts,
    IReadOnlyList<string> Explanations,
    IReadOnlyList<string> Unknowns,
    IReadOnlyList<ReviewCaseDraft> Drafts,
    Clarification? Clarification,
    IReadOnlyList<ToolCallInfo> ToolCalls,
    IReadOnlyList<string> Warnings);

/// <summary>Takip sorularında bağlamı korumak için oturum belleği.</summary>
public sealed class AgentSession(string id)
{
    public string Id { get; } = id;
    public int Turn { get; set; }
    public string? LastIntent { get; set; }
    public string? LastPlant { get; set; }
    public string? LastFrom { get; set; }
    public string? LastTo { get; set; }
    public bool AwaitingClarification { get; set; }
    /// <summary>Claude modu için konuşma geçmişi (SDK mesaj nesneleri).</summary>
    public List<object> LlmHistory { get; } = [];
    public SemaphoreSlim Lock { get; } = new(1, 1);
}

/// <summary>Bir tur boyunca araç çağrılarını trace'e yazar ve sonuçları toplar.</summary>
public sealed class TurnContext(AgentSession session, ToolRegistry tools, TraceRecorder trace)
{
    public AgentSession Session => session;
    public ToolRegistry Tools => tools;
    public TraceRecorder Trace => trace;
    public List<Fact> Facts { get; } = [];
    public List<string> Explanations { get; } = [];
    public List<string> Unknowns { get; } = [];
    public List<ReviewCaseDraft> Drafts { get; } = [];
    public List<ToolCallInfo> Calls { get; } = [];
    public List<string> Warnings { get; } = [];
    public Clarification? Clarification { get; set; }
    public List<(string Tool, ToolResult Result)> Results { get; } = [];
    /// <summary>Araç çıktılarında geçen tüm sayılar (sayı koruyucusu için).</summary>
    public List<string> ToolOutputs { get; } = [];

    public ToolResult Call(string tool, IReadOnlyDictionary<string, JsonElement> args, string? next = null)
    {
        var argObj = args.ToDictionary(k => k.Key, k => (object)k.Value.ToString());
        trace.Record(session.Id, session.Turn, "tool_call", tool, argObj, next: next);
        var sw = Stopwatch.StartNew();
        ToolResult result;
        try { result = tools.Invoke(tool, args); }
        catch (Exception ex)
        {
            result = ToolResult.Error($"Araç hatası ({ex.GetType().Name}): {ex.Message}");
        }
        sw.Stop();
        trace.Record(session.Id, session.Turn, result.IsError ? "tool_error" : "tool_result", tool, null,
            Short(result.Summary), sw.ElapsedMilliseconds, result.IsError ? result.Summary : null);

        Calls.Add(new ToolCallInfo(tool, argObj, Short(result.Summary), result.IsError, sw.ElapsedMilliseconds));
        if (!result.IsError)
        {
            foreach (var f in result.Facts)
                if (!Facts.Any(x => x.Label == f.Label)) Facts.Add(f);
            foreach (var e in result.Explanations) if (!Explanations.Contains(e)) Explanations.Add(e);
            foreach (var u in result.Unknowns) if (!Unknowns.Contains(u)) Unknowns.Add(u);
            if (result.Drafts is not null) Drafts.AddRange(result.Drafts.Where(d => Drafts.All(x => x.DraftId != d.DraftId)));
            if (result.Clarification is not null) Clarification = result.Clarification;
        }
        Results.Add((tool, result));
        ToolOutputs.Add(result.Summary);
        ToolOutputs.Add(JsonSerializer.Serialize(result.Data, TraceRecorder.Json));
        ToolOutputs.Add(JsonSerializer.Serialize(result.Facts, TraceRecorder.Json));
        return result;
    }

    private static string Short(string s)
    {
        var firstLines = string.Join(" ", s.Split('\n').Where(l => !l.StartsWith("|---")).Take(3)).Trim();
        return firstLines.Length > 240 ? firstLines[..240] + "…" : firstLines;
    }
}

public interface IAgentBrain
{
    string Mode { get; }
    Task<string> RespondAsync(TurnContext turn, string userMessage, CancellationToken ct);
}
