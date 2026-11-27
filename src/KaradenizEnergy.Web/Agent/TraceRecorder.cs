using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KaradenizEnergy.Web.Agent;

/// <summary>Trace olayı. Model düşünce zinciri kaydedilmez; yalnızca gözlemlenebilir adımlar.</summary>
public sealed record TraceEvent(
    string SessionId,
    int Turn,
    int Seq,
    DateTimeOffset At,
    string Type,          // user_message | planner | tool_call | tool_result | tool_error | llm_call | guard | clarification | final_answer | case_draft | case_submit | refusal
    string? Tool,
    object? Args,
    string? Summary,
    long? DurationMs,
    string? Error,
    string? Next);

/// <summary>Oturum başına JSONL trace. Her satır bağımsız bir olaydır; sonradan denetlenebilir.</summary>
public sealed class TraceRecorder
{
    private readonly string _dir;
    private readonly ConcurrentDictionary<string, List<TraceEvent>> _mem = new();
    private readonly object _lock = new();

    public static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public TraceRecorder(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(dir);
    }

    public string PathFor(string sessionId) => System.IO.Path.Combine(_dir, $"{sessionId}.jsonl");

    public TraceEvent Record(string sessionId, int turn, string type, string? tool = null, object? args = null,
        string? summary = null, long? durationMs = null, string? error = null, string? next = null)
    {
        lock (_lock)
        {
            var list = _mem.GetOrAdd(sessionId, _ => []);
            var ev = new TraceEvent(sessionId, turn, list.Count + 1, DateTimeOffset.UtcNow, type, tool, args,
                summary is { Length: > 600 } ? summary[..600] + "…" : summary, durationMs, error, next);
            list.Add(ev);
            File.AppendAllText(PathFor(sessionId), JsonSerializer.Serialize(ev, Json) + Environment.NewLine);
            return ev;
        }
    }

    public IReadOnlyList<TraceEvent> Get(string sessionId)
    {
        lock (_lock) return _mem.TryGetValue(sessionId, out var l) ? l.ToList() : [];
    }
}
