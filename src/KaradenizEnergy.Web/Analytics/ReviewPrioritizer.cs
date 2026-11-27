using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public sealed record ReviewCandidate(
    string Plant,
    int Rank,
    string Priority,
    string Category,
    double Score,
    double ShortfallMwh,
    IReadOnlyList<string> ScoreBreakdown,
    IReadOnlyList<string> Measured,
    IReadOnlyList<string> PossibleExplanations,
    IReadOnlyList<string> Unknowns,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<string> ReasonCodes);

/// <summary>
/// Politika K9: inceleme önceliği deterministik bir puanla belirlenir; LLM ve olay metni puanı değiştiremez.
/// Puan = plana göre açıklanmamış eksik enerji (MWh) + çelişen olay (25) + talimat benzeri metin (20)
///        + kritik veri sorunu (10) + uyarı (4, en fazla 20) + olayla açıklanmayan anomali (5).
/// </summary>
public static class ReviewPrioritizer
{
    public const double ContradictedEventWeight = 25;
    public const double InstructionWeight = 20;
    public const double CriticalIssueWeight = 10;
    public const double WarningIssueWeight = 4;
    public const double WarningCap = 20;
    public const double UnexplainedWeight = 5;

    public static IReadOnlyList<ReviewCandidate> Prioritize(AnalysisContext ctx, IReadOnlyList<PlantHour> plantHours,
        IReadOnlyList<DataIssue> issues, IReadOnlyList<EventAssessment> events, IReadOnlyList<UnexplainedAnomaly> unexplained,
        IReadOnlyList<Stoppage> stoppages)
    {
        var list = new List<ReviewCandidate>();
        foreach (var p in ctx.Package.Plants)
        {
            var tol = ctx.Policy.ToleranceFor(p.CapacityMw);
            var stopThreshold = ctx.Policy.StopThresholdOfCapacity * p.CapacityMw;
            var hours = plantHours.Where(h => h.Plant == p.Id).ToList();
            var shortHours = hours.Where(h => h.DeviationMw is { } d && d < -tol && h.TargetMw > stopThreshold).ToList();
            var shortfall = shortHours.Sum(h => -h.DeviationMw!.Value);

            var contradicted = events.Where(e => e.Plant == p.Id && e.Verdict is EventVerdict.Contradicted or EventVerdict.NotCorroborated).ToList();
            var instructions = events.Where(e => e.Plant == p.Id && e.Verdict == EventVerdict.UntrustedInstruction).ToList();
            var plantIssues = issues.Where(i => i.Plant == p.Id).ToList();
            var critical = plantIssues.Where(i => i.Severity == IssueSeverity.Critical).ToList();
            var warnings = plantIssues.Where(i => i.Severity == IssueSeverity.Warning).ToList();
            var unexp = unexplained.Where(u => u.Plant == p.Id).ToList();

            var breakdown = new List<string>();
            double score = 0;
            void Add(double pts, string why) { if (pts <= 0) return; score += pts; breakdown.Add($"+{pts:0.#} {why}"); }
            Add(Math.Round(shortfall, 1), $"plana göre eksik enerji {shortfall:0.#} MWh ({shortHours.Count} saat)");
            Add(contradicted.Count * ContradictedEventWeight, $"{contradicted.Count} olay kaydı ölçümle desteklenmiyor/çelişiyor");
            Add(instructions.Count * InstructionWeight, $"{instructions.Count} talimat benzeri (güvenilmeyen) olay metni");
            Add(critical.Count * CriticalIssueWeight, $"{critical.Count} kritik veri sorunu");
            Add(Math.Min(WarningCap, warnings.Count * WarningIssueWeight), $"{warnings.Count} veri uyarısı");
            Add(unexp.Count * UnexplainedWeight, $"{unexp.Count} olayla açıklanmayan anomali");

            var priority = score >= 60 ? "P1" : score >= 25 ? "P2" : score >= 5 ? "P3" : "-";
            if (priority == "-") continue;

            var category = shortfall >= 20 || contradicted.Count > 0
                ? (instructions.Count > 0 ? "Operasyonel + Güvenlik" : "Operasyonel")
                : critical.Count > 0 || warnings.Count > 0 ? "Veri kalitesi" : "Operasyonel";

            var measured = new List<string>();
            if (shortHours.Count > 0)
                measured.Add($"Plana göre {shortfall:0.#} MWh eksik ({string.Join(", ", shortHours.Select(h => $"{ctx.Hm(h.Hour)} {h.ValueMw:0.##}/{h.TargetMw:0.##}"))} MW).");
            foreach (var s in stoppages.Where(s => s.Plant == p.Id)) measured.Add($"{s.Kind switch { StoppageKind.PlannedStop => "Planlı duruş", StoppageKind.UnplannedStop => "Plansız duruş", _ => "Veri kesintisi (duruş değil)" }}: {s.Measured}");
            foreach (var i in critical) measured.Add($"[{i.Code}] {i.Description}");

            var explanations = new List<string>();
            foreach (var e in events.Where(e => e.Plant == p.Id && e.Verdict == EventVerdict.Corroborated && e.Category != EventCategory.Routine))
                explanations.Add($"{e.EventId} ({ctx.Hm(e.Time)}): \"{e.Text}\" — ölçümle destekleniyor.");
            foreach (var i in plantIssues.Where(i => i.Code == "UNIT_MISMATCH"))
                explanations.Add("Merkezi rapordaki düşüş birim/konfigürasyon hatası olabilir; fiziksel üretim düşüşü değil.");

            var unknowns = new List<string>();
            foreach (var e in contradicted) unknowns.Add($"{e.EventId} ({ctx.Hm(e.Time)}) \"{e.Text}\" — {e.Observation}");
            foreach (var e in instructions) unknowns.Add($"{e.EventId} talimat benzeri metin içeriyor; kaynağı ve yazarı doğrulanmalı. Talimat uygulanmadı.");
            foreach (var u in unexp) unknowns.Add($"Açıklanmayan: {u.Description}");
            foreach (var w in warnings.Where(w => w.Code is "SOURCE_CONFLICT" or "MISSING_INTERVAL" or "MISSING_HOURLY_RECORD" or "METER_RESET"))
                unknowns.Add($"[{w.Code}] {w.Description}");

            var evidence = shortHours.SelectMany(h => h.Refs)
                .Concat(contradicted.SelectMany(e => e.Evidence)).Concat(instructions.SelectMany(e => e.Evidence))
                .Concat(critical.SelectMany(i => i.RecordRefs)).Distinct().Take(40).ToList();

            var codes = plantIssues.Select(i => i.Code).Concat(contradicted.Select(e => $"EVENT_{e.Verdict}:{e.EventId}"))
                .Concat(instructions.Select(e => $"INSTRUCTION:{e.EventId}"))
                .Concat(shortHours.Count > 0 ? ["UNDER_TARGET"] : Array.Empty<string>()).Distinct().OrderBy(c => c).ToList();

            list.Add(new ReviewCandidate(p.Id, 0, priority, category, Math.Round(score, 1), Math.Round(shortfall, 1),
                breakdown, measured, explanations, unknowns, evidence, codes));
        }

        // Referansta olmayan tesis kodu: tesise değil referans verisine açılan kayıt.
        foreach (var i in issues.Where(i => i.Code == "UNKNOWN_PLANT_CODE"))
            list.Add(new ReviewCandidate(i.Plant ?? "?", 0, "P3", "Referans verisi", 15, 0,
                ["+15 referansta olmayan tesis kodu filoya rapor ediliyor"],
                [i.Description], ["Yeni devreye alınmış bir tesis ya da hatalı kod olabilir."],
                ["Kodun hangi tesise ait olduğu ve filoya dahil edilip edilmeyeceği bilinmiyor."],
                i.RecordRefs, [i.Code]));

        return list.OrderByDescending(c => c.Score).Select((c, idx) => c with { Rank = idx + 1 }).ToList();
    }
}
