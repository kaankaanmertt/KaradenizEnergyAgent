using System.Collections.Concurrent;
using Anthropic;

namespace KaradenizEnergy.Web.Agent;

/// <summary>
/// Oturum yönetimi ve mod seçimi. Claude kullanılabiliyorsa onunla, değilse (ya da hata/ret durumunda)
/// deterministik planlayıcıyla cevap verir; geçiş trace'e ve kullanıcıya uyarı olarak yazılır.
/// </summary>
public sealed class AgentService
{
    private readonly ConcurrentDictionary<string, AgentSession> _sessions = new();
    private readonly ToolRegistry _tools;
    private readonly TraceRecorder _trace;
    private readonly RuleBasedBrain _offline;
    private readonly IAgentBrain? _llm;
    private readonly ILogger<AgentService>? _log;

    public AgentService(AnalysisService analysis, ToolRegistry tools, TraceRecorder trace, AppOptions options,
        ILogger<AgentService>? log = null, IAgentBrain? llmOverride = null)
    {
        _tools = tools;
        _trace = trace;
        _log = log;
        _offline = new RuleBasedBrain(analysis);
        (_llm, _modeReason) = llmOverride is not null
            ? (llmOverride, "Test için verilen LLM.")
            : CreateLlm(options, tools, analysis);
    }

    private readonly string _modeReason;
    private volatile string? _lastLlmError;

    public string Mode => _llm?.Mode ?? _offline.Mode;
    public TraceRecorder Trace => _trace;

    /// <summary>Arayüzdeki mod rozeti: hangi mod, neden, son LLM hatası.</summary>
    public object ModeInfo => new
    {
        mode = _llm is null ? "deterministic" : "claude",
        label = _llm is null ? "Deterministik agent" : Mode,
        reason = _modeReason,
        lastLlmError = _lastLlmError
    };

    private static (IAgentBrain? Brain, string Reason) CreateLlm(AppOptions options, ToolRegistry tools, AnalysisService analysis)
    {
        var mode = options.Llm.Mode.ToLowerInvariant();
        if (mode == "offline")
            return (null, "Deterministik agent: soruyu araçlara kural tabanlı planlayıcı çevirir, tüm sayılar testli hesaplardan gelir. LLM anahtarı gerekmez (yapılandırma: --mode offline).");
        var hasKey = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"))
                     || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ANTHROPIC_AUTH_TOKEN"));
        if (mode == "auto" && !hasKey)
            return (null, "Deterministik agent: soruyu araçlara kural tabanlı planlayıcı çevirir, tüm sayılar testli hesaplardan gelir. LLM anahtarı gerekmez. İsteğe bağlı: ANTHROPIC_API_KEY verilirse aynı araçları Claude da kullanabilir.");
        return (new ClaudeBrain(new AnthropicClient(), options.Llm, tools, analysis),
            mode == "claude" ? $"Claude zorunlu ({options.Llm.Model}). Hata olursa deterministik planlayıcıya geçilir."
                             : $"API anahtarı bulundu; Claude ({options.Llm.Model}) kullanılıyor. Hata olursa deterministik planlayıcıya geçilir.");
    }

    /// <summary>Veri paketi değişince tüm oturumlar kapanır: eski cevaplar eski veriye aitti.</summary>
    public void ResetSessions() => _sessions.Clear();

    public AgentSession GetOrCreate(string? sessionId) =>
        _sessions.GetOrAdd(string.IsNullOrWhiteSpace(sessionId) ? NewId() : sessionId, id => new AgentSession(id));

    public static string NewId() => $"s-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}";

    public async Task<AgentAnswer> AskAsync(string? sessionId, string message, CancellationToken ct = default)
    {
        var session = GetOrCreate(sessionId);
        await session.Lock.WaitAsync(ct);
        try
        {
            session.Turn++;
            _trace.Record(session.Id, session.Turn, "user_message", summary: message);

            var brain = _llm ?? _offline;
            var turn = new TurnContext(session, _tools, _trace);
            string text;
            try
            {
                text = await brain.RespondAsync(turn, message, ct);
            }
            catch (Exception ex) when (brain != _offline && ex is not OperationCanceledException)
            {
                _log?.LogWarning(ex, "LLM başarısız; offline planlayıcıya geçiliyor");
                _trace.Record(session.Id, session.Turn, "llm_error", error: $"{ex.GetType().Name}: {ex.Message}", next: "Offline planlayıcıya geç");
                // Yarım kalmış LLM geçmişi bir sonraki turu bozmasın.
                session.LlmHistory.Clear();
                brain = _offline;
                turn = new TurnContext(session, _tools, _trace);
                _lastLlmError = $"{DateTimeOffset.Now:HH:mm} {ex.GetType().Name}: {ex.Message}";
                turn.Warnings.Add($"Claude kullanılamadı ({ex.GetType().Name}); cevap deterministik planlayıcıdan.");
                text = await _offline.RespondAsync(turn, message, ct);
            }

            if (brain != _offline)
            {
                var unsupported = NumberGuard.FindUnsupported(text, turn.ToolOutputs);
                _trace.Record(session.Id, session.Turn, "guard", summary:
                    unsupported.Count == 0 ? "Metindeki tüm sayılar araç çıktılarında bulundu." : $"Araç çıktısında olmayan sayılar: {string.Join(", ", unsupported)}");
                if (unsupported.Count > 0)
                    turn.Warnings.Add($"Doğrulanamayan sayı(lar): {string.Join(", ", unsupported)} — araç çıktılarında yok; ölçüm sonucu olarak kullanmayın.");
            }

            foreach (var d in turn.Drafts)
                _trace.Record(session.Id, session.Turn, "case_draft", summary: $"{d.DraftId} {d.Title}", next: "Kullanıcı onayı bekleniyor (gönderilmedi)");
            _trace.Record(session.Id, session.Turn, "final_answer",
                summary: text.Length > 400 ? text[..400] + "…" : text,
                next: turn.Clarification is not null ? "Açıklama bekleniyor" : turn.Drafts.Count > 0 ? "Taslak onayı" : null);

            return new AgentAnswer(session.Id, session.Turn, brain.Mode, text, turn.Facts, turn.Explanations, turn.Unknowns,
                turn.Drafts, turn.Clarification, turn.Calls, turn.Warnings);
        }
        finally
        {
            session.Lock.Release();
        }
    }
}
