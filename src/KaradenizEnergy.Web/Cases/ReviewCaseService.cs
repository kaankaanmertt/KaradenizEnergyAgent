using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KaradenizEnergy.Web.Analytics;

namespace KaradenizEnergy.Web.Cases;

public enum CaseStatus { Draft, Submitted }

public sealed record ReviewCaseDraft(
    string DraftId,
    string Plant,
    string Priority,
    string Category,
    string Title,
    IReadOnlyList<string> Measured,
    IReadOnlyList<string> PossibleExplanations,
    IReadOnlyList<string> Unknowns,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<string> ScoreBreakdown,
    string IdempotencyKey,
    string ContentHash,
    string DataAsOf,
    DateTimeOffset CreatedAt,
    CaseStatus Status,
    string? SubmittedCaseId = null,
    string? ApprovedBy = null,
    DateTimeOffset? SubmittedAt = null);

public sealed record SubmitRequest(bool Confirm, string? ApprovedBy, string? ContentHash);

public enum SubmitOutcome { Submitted, Duplicate, NotConfirmed, NotFound, StaleDraft }

public sealed record SubmitResult(SubmitOutcome Outcome, string Message, ReviewCaseDraft? Draft, string? CaseId);

/// <summary>
/// İnceleme kaydı taslakları ve mock gönderim.
/// Kurallar: (1) Agent yalnızca taslak üretir; gönderim aracı agent'a verilmez.
/// (2) Gönderim açık kullanıcı onayı (confirm=true + onaylayan adı) ister.
/// (3) Onay, görülen taslağın içerik özetine (ContentHash) bağlanır; taslak değiştiyse reddedilir.
/// (4) Aynı tesis + kategori + bulgu kodları için ikinci gönderim idempotency anahtarıyla engellenir.
/// </summary>
public sealed class ReviewCaseService
{
    private readonly ConcurrentDictionary<string, ReviewCaseDraft> _drafts = new();
    private readonly object _submitLock = new();
    private readonly string _outboxPath;
    private readonly TimeProvider _time;

    public ReviewCaseService(string outboxPath, TimeProvider? time = null)
    {
        _outboxPath = outboxPath;
        _time = time ?? TimeProvider.System;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outboxPath))!);
    }

    /// <summary>Veri paketi değişince taslaklar atılır; gönderilmiş kayıtlar (outbox) korunur.</summary>
    public void ClearDrafts() => _drafts.Clear();

    public IReadOnlyList<ReviewCaseDraft> Drafts => _drafts.Values.OrderBy(d => d.CreatedAt).ToList();

    public ReviewCaseDraft? Get(string draftId) => _drafts.TryGetValue(draftId, out var d) ? d : null;

    public ReviewCaseDraft CreateDraft(ReviewCandidate c, AnalysisContext ctx)
    {
        var title = $"[{c.Priority}] {c.Plant} — {c.Category} incelemesi ({ctx.Local(ctx.WindowStart):dd.MM.yyyy} {ctx.Range(ctx.WindowStart, ctx.WindowEnd)})";
        var idemKey = Hash($"{c.Plant}|{c.Category}|{ctx.WindowStart:O}|{string.Join(",", c.ReasonCodes)}");
        var content = Hash(JsonSerializer.Serialize(new { title, c.Measured, c.PossibleExplanations, c.Unknowns, c.Evidence }));

        // Aynı içerikli taslak zaten varsa yenisini üretme (agent tekrar çağırsa da tek taslak kalır).
        var existing = _drafts.Values.FirstOrDefault(d => d.ContentHash == content);
        if (existing is not null) return existing;

        var draft = new ReviewCaseDraft($"DRF-{content[..8]}", c.Plant, c.Priority, c.Category, title,
            c.Measured, c.PossibleExplanations, c.Unknowns, c.Evidence, c.ScoreBreakdown,
            idemKey, content, ctx.AsOf.ToString("O"), _time.GetUtcNow(), CaseStatus.Draft);
        _drafts[draft.DraftId] = draft;
        return draft;
    }

    public SubmitResult Submit(string draftId, SubmitRequest request)
    {
        if (!_drafts.TryGetValue(draftId, out var draft))
            return new(SubmitOutcome.NotFound, $"Taslak bulunamadı: {draftId}", null, null);
        if (!request.Confirm || string.IsNullOrWhiteSpace(request.ApprovedBy))
            return new(SubmitOutcome.NotConfirmed, "Gönderim için açık onay (confirm=true) ve onaylayan kişi gerekir.", draft, null);
        if (!string.Equals(request.ContentHash, draft.ContentHash, StringComparison.Ordinal))
            return new(SubmitOutcome.StaleDraft, "Onaylanan içerik taslağın güncel hâliyle eşleşmiyor; taslağı yeniden inceleyin.", draft, null);

        lock (_submitLock)
        {
            var outbox = LoadOutbox();
            var dup = outbox.FirstOrDefault(o => o.IdempotencyKey == draft.IdempotencyKey);
            if (dup is not null)
                return new(SubmitOutcome.Duplicate,
                    $"Bu bulgular için kayıt zaten gönderilmiş: {dup.SubmittedCaseId} ({dup.SubmittedAt:HH:mm}, onaylayan {dup.ApprovedBy}). Tekrar gönderilmedi.",
                    dup, dup.SubmittedCaseId);

            var caseId = $"INC-{_time.GetUtcNow():yyyyMMdd}-{draft.IdempotencyKey[..6]}";
            var submitted = draft with
            {
                Status = CaseStatus.Submitted, SubmittedCaseId = caseId,
                ApprovedBy = request.ApprovedBy!.Trim(), SubmittedAt = _time.GetUtcNow()
            };
            outbox.Add(submitted);
            File.WriteAllText(_outboxPath, JsonSerializer.Serialize(outbox, JsonOptions));
            _drafts[draftId] = submitted;
            return new(SubmitOutcome.Submitted, $"Mock kayıt oluşturuldu: {caseId}", submitted, caseId);
        }
    }

    public IReadOnlyList<ReviewCaseDraft> Outbox() { lock (_submitLock) return LoadOutbox(); }

    private List<ReviewCaseDraft> LoadOutbox()
    {
        if (!File.Exists(_outboxPath)) return [];
        try { return JsonSerializer.Deserialize<List<ReviewCaseDraft>>(File.ReadAllText(_outboxPath), JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
}
