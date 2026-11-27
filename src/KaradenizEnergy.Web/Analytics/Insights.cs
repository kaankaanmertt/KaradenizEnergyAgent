using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public sealed record SourceScore(
    string Source, int PlantHours, int Agreed, int Conflicted, int Excluded, int PartialOrMissing,
    double AgreementRate, IReadOnlyList<string> IssueCodes, IReadOnlyList<string> WorstPlants, string Verdict);

public sealed record RevisionChange(
    string Plant, DateTimeOffset Hour, double? BeforeMw, double? AfterMw,
    Confidence BeforeConfidence, Confidence AfterConfidence, string Reason, IReadOnlyList<string> Refs);

public sealed record RevisionReport(
    DateTimeOffset EarlierAsOf, DateTimeOffset LaterAsOf,
    IReadOnlyList<RevisionChange> Changed, IReadOnlyList<DateTimeOffset> NewlyClosedHours,
    double? EarlierEnergyMwh, double? LaterEnergyMwhSameHours);

public sealed record PlantRank(
    string Plant, double? EnergyMwh, double? PlanMwh, double? DeviationMwh, double? DeviationPct,
    int CriticalIssues, int WarningIssues, Confidence Confidence);

/// <summary>
/// Ek göstergeler (case'te istenmeyen, raporlama ekibi için):
/// - Kaynak güvenilirlik karnesi: her kaynağın uzlaştırmaya ne sıklıkla uyduğu, çeliştiği, dışlandığı.
/// - As-of revizyon farkı: iki bilgi anı arasında hangi tesis-saat sayısı değişti (rapor yeniden ifadesi).
/// - Tesis sıralaması: plan sapması ve veri sorunlarına göre.
/// </summary>
public static class Insights
{
    public static IReadOnlyList<SourceScore> SourceScorecard(AnalysisSnapshot s)
    {
        var list = new List<SourceScore>();
        foreach (var src in new[] { "A", "B", "E" })
        {
            var readings = s.PlantHours.Select(p => (p.Plant, R: p.Sources.FirstOrDefault(x => x.Source == src))).ToList();
            int Count(Func<SourceUse?, bool> f) => readings.Count(r => f(r.R?.Use));
            var agreed = Count(u => u is SourceUse.Selected or SourceUse.Agrees);
            var conflicted = Count(u => u is SourceUse.Conflicts);
            var excluded = Count(u => u is SourceUse.Excluded);
            var partial = Count(u => u is SourceUse.Partial or SourceUse.Missing or null);
            var total = readings.Count;
            var rate = total == 0 ? 0 : (double)agreed / total;
            var worst = readings.Where(r => r.R is null || r.R.Use is not (SourceUse.Selected or SourceUse.Agrees))
                .GroupBy(r => r.Plant).OrderByDescending(g => g.Count()).Take(3)
                .Select(g => $"{g.Key} ({g.Count()} saat)").ToList();
            var codes = s.Issues.Where(i => i.Source.Split('/').Contains(src)).Select(i => i.Code).Distinct().OrderBy(c => c).ToList();
            var verdict = rate >= 0.95 ? "Güvenilir" : rate >= 0.8 ? "Dikkatli kullan" : "Tek başına raporlamaya uygun değil";
            list.Add(new SourceScore(src, total, agreed, conflicted, excluded, partial, Math.Round(rate, 3), codes, worst, verdict));
        }
        return list;
    }

    public static RevisionReport Revisions(AnalysisSnapshot earlier, AnalysisSnapshot later)
    {
        var before = earlier.PlantHours.ToDictionary(p => (p.Plant, p.Hour));
        var changes = new List<RevisionChange>();
        var newlyClosed = later.Context.Hours.Where(h => h.AddHours(1) <= later.Context.AsOf && h.AddHours(1) > earlier.Context.AsOf).ToList();

        foreach (var p in later.PlantHours)
        {
            if (!before.TryGetValue((p.Plant, p.Hour), out var b)) continue;
            var valueChanged = b.ValueMw != p.ValueMw && !(b.ValueMw is { } x && p.ValueMw is { } y && Math.Abs(x - y) < 1e-9);
            if (!valueChanged && b.Confidence == p.Confidence) continue;

            var relatedIssues = later.Issues.Where(i => i.Plant == p.Plant && i.From < p.Hour.AddHours(1) && (i.To ?? i.From) > p.Hour)
                .Where(i => !earlier.Issues.Any(e => e.Code == i.Code && e.Plant == i.Plant && e.From == i.From))
                .ToList();
            var reason = relatedIssues.FirstOrDefault(i => i.Code == "LATE_CORRECTION") is { } lc
                ? $"Geç düzeltme ulaştı: {lc.Description}"
                : relatedIssues.Count > 0
                    ? $"Sonradan gelen veri: {string.Join(", ", relatedIssues.Select(i => i.Code).Distinct())}"
                    : "Sonradan ulaşan kaynak verisi (B/E saatlik kayıtları ya da telemetri) uzlaştırmayı değiştirdi.";
            changes.Add(new RevisionChange(p.Plant, p.Hour, b.ValueMw, p.ValueMw, b.Confidence, p.Confidence, reason,
                relatedIssues.SelectMany(i => i.RecordRefs).Distinct().ToList()));
        }

        var sameHours = earlier.FleetHours.Select(f => f.Hour).ToHashSet();
        var e1 = earlier.FleetHours.All(f => f.ValueMw is not null) ? earlier.FleetHours.Sum(f => f.ValueMw!.Value) : (double?)null;
        var laterSame = later.FleetHours.Where(f => sameHours.Contains(f.Hour)).ToList();
        var e2 = laterSame.All(f => f.ValueMw is not null) ? laterSame.Sum(f => f.ValueMw!.Value) : (double?)null;
        return new RevisionReport(earlier.Context.AsOf, later.Context.AsOf, changes.OrderBy(c => c.Hour).ThenBy(c => c.Plant).ToList(), newlyClosed, e1, e2);
    }

    public static IReadOnlyList<PlantRank> RankPlants(AnalysisSnapshot s, DateTimeOffset from, DateTimeOffset to)
    {
        return s.Context.Package.Plants.Select(p =>
        {
            var e = s.Energy(from, to, p.Id);
            var pct = e.DeviationMwh is { } d && e.PlanMwh is { } pl && pl != 0 ? d / pl * 100 : (double?)null;
            var iss = s.Issues.Where(i => i.Plant == p.Id).ToList();
            return new PlantRank(p.Id, e.EnergyMwh, e.PlanMwh, e.DeviationMwh, pct is null ? null : Math.Round(pct.Value, 2),
                iss.Count(i => i.Severity == IssueSeverity.Critical), iss.Count(i => i.Severity == IssueSeverity.Warning), e.Confidence);
        }).OrderBy(r => r.DeviationMwh ?? double.MaxValue).ToList();
    }
}
