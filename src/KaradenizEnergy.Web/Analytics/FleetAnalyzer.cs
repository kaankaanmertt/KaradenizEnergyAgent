using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public sealed record SourceTotal(string Source, double? ValueMw, int PlantsReporting, int PlantsExpected, string Note);

public sealed record FleetHour(
    DateTimeOffset Hour,
    double? ValueMw,
    Confidence Confidence,
    double? TargetMw,
    double? DeviationMw,
    double? RangeMin,
    double? RangeMax,
    IReadOnlyList<PlantHour> Plants,
    IReadOnlyList<SourceTotal> BySource,
    IReadOnlyList<string> Notes);

public sealed record EnergyTotal(
    DateTimeOffset From, DateTimeOffset To, string Scope,
    double? EnergyMwh, double? PlanMwh, double? DeviationMwh,
    Confidence Confidence, double? RangeMin, double? RangeMax,
    int HoursIncluded, int HoursExpected, IReadOnlyList<string> Notes);

public sealed record PlantChange(
    string Plant, double? BaselineMw, double? WindowMw, double? ChangeMw, double? TargetMw,
    Confidence Confidence, string Classification, IReadOnlyList<string> Evidence);

public sealed record ChangeAnalysis(
    DateTimeOffset From, DateTimeOffset To, DateTimeOffset BaselineFrom, DateTimeOffset BaselineTo,
    double? FleetBaselineMw, double? FleetWindowMw, double? FleetChangeMw,
    IReadOnlyList<PlantChange> Plants, IReadOnlyList<SourceTotal> SourceViewBaseline, IReadOnlyList<SourceTotal> SourceViewWindow);

/// <summary>Filo düzeyi toplamlar. Bir tesisin değeri yoksa filo değeri de verilmez (aralık gösterilir).</summary>
public static class FleetAnalyzer
{
    public static IReadOnlyList<FleetHour> Hourly(AnalysisContext ctx, IReadOnlyList<PlantHour> plantHours,
        TelemetryNormalization tel, CentralNormalization central, MeterNormalization meter)
    {
        var list = new List<FleetHour>();
        foreach (var h in ctx.Hours.Where(h => h.AddHours(1) <= ctx.AsOf))
        {
            var ph = plantHours.Where(p => p.Hour == h).OrderBy(p => p.Plant).ToList();
            var missing = ph.Where(p => p.ValueMw is null).ToList();
            double? value = missing.Count == 0 ? ph.Sum(p => p.ValueMw!.Value) : null;
            var confidence = ph.Count == 0 ? Confidence.None : ph.Min(p => p.Confidence);
            double? target = ph.All(p => p.TargetMw is not null) ? ph.Sum(p => p.TargetMw!.Value) : null;
            double? rmin = null, rmax = null;
            if (value is null)
            {
                rmin = ph.Sum(p => p.ValueMw ?? p.RangeMin ?? 0);
                rmax = ph.Sum(p => p.ValueMw ?? p.RangeMax ?? p.RangeMin ?? 0);
            }
            var notes = new List<string>();
            foreach (var p in ph.Where(p => p.Confidence < Confidence.High))
                notes.Add($"{p.Plant}: {p.Basis}");
            list.Add(new FleetHour(h, value, confidence, target,
                value is { } v && target is { } t ? v - t : null, rmin, rmax, ph,
                SourceTotals(ctx, h, h.AddHours(1), tel, central, meter), notes));
        }
        return list;
    }

    /// <summary>Her kaynağın kendi başına söylediği filo toplamı (uzlaştırma yapılmadan, karşılaştırma için).</summary>
    public static IReadOnlyList<SourceTotal> SourceTotals(AnalysisContext ctx, DateTimeOffset from, DateTimeOffset to,
        TelemetryNormalization tel, CentralNormalization central, MeterNormalization meter)
    {
        var plants = ctx.Package.Plants;
        var hours = ctx.Hours.Where(h => h >= from && h < to && h.AddHours(1) <= ctx.AsOf).ToList();
        if (hours.Count == 0) return [];

        double aSum = 0; var aFullPlants = 0;
        foreach (var p in plants)
        {
            var slots = tel.For(p.Id, from, to).Where(s => s.Status == SlotStatus.Valid).ToList();
            if (slots.Count > 0) aSum += slots.Average(s => s.NetMw!.Value);
            if (slots.Count == hours.Count * ctx.Policy.SlotsPerHour) aFullPlants++;
        }

        double bSum = 0; var bCount = 0;
        foreach (var p in plants)
        {
            var vals = hours.Select(h => central.Values.TryGetValue((p.Id, h), out var v) ? v.NetMw : (double?)null).ToList();
            if (vals.All(v => v is not null)) { bSum += vals.Average(v => v!.Value); bCount++; }
        }

        double eSum = 0; var eCount = 0;
        foreach (var p in plants)
        {
            var vals = hours.Select(h => meter.Values.TryGetValue((p.Id, h), out var v) ? v.ExportMwh : (double?)null).ToList();
            if (vals.All(v => v is not null)) { eSum += vals.Average(v => v!.Value); eCount++; }
        }

        return
        [
            new SourceTotal("A", aSum, aFullPlants, plants.Count,
                aFullPlants == plants.Count ? "Tüm tesisler tam kapsama" : "Eksik/boş/geçersiz dilimler ortalamadan düşüldü — toplam yanıltıcı olabilir"),
            new SourceTotal("B", bCount == plants.Count ? bSum : null, bCount, plants.Count,
                bCount == plants.Count ? "Rapordaki haliyle (birim/çelişki düzeltmesi yok)" : "Eksik kayıt nedeniyle toplam yok"),
            new SourceTotal("E", eCount == plants.Count ? eSum : null, eCount, plants.Count,
                eCount == plants.Count ? "Yalnızca ihracat (negatif net 0 görünür)" : "Eksik/kullanılamaz okuma nedeniyle toplam yok"),
        ];
    }

    public static EnergyTotal Energy(AnalysisContext ctx, IReadOnlyList<PlantHour> plantHours,
        DateTimeOffset from, DateTimeOffset to, string? plant)
    {
        var hoursExpected = ctx.Hours.Count(h => h >= from && h < to);
        var hours = ctx.Hours.Where(h => h >= from && h < to && h.AddHours(1) <= ctx.AsOf).ToList();
        var ph = plantHours.Where(p => hours.Contains(p.Hour) && (plant is null || p.Plant == plant)).ToList();
        var notes = new List<string>();
        if (hours.Count < hoursExpected)
            notes.Add($"{hoursExpected - hours.Count} saat as-of ({ctx.Hm(ctx.AsOf)}) itibarıyla henüz kapanmadı.");

        var missing = ph.Where(p => p.ValueMw is null).ToList();
        double? energy = missing.Count == 0 && ph.Count > 0 ? ph.Sum(p => p.ValueMw!.Value) : null;
        double? plan = ph.All(p => p.TargetMw is not null) && ph.Count > 0 ? ph.Sum(p => p.TargetMw!.Value) : null;
        var confidence = ph.Count == 0 ? Confidence.None : ph.Min(p => p.Confidence);
        double? rmin = null, rmax = null;
        if (energy is null && ph.Count > 0)
        {
            rmin = ph.Sum(p => p.ValueMw ?? p.RangeMin ?? 0);
            rmax = ph.Sum(p => p.ValueMw ?? p.RangeMax ?? p.RangeMin ?? 0);
            notes.Add($"{missing.Count} tesis-saat için değer verilemedi; toplam yalnızca aralık olarak verilir.");
        }
        foreach (var p in ph.Where(p => p.Confidence == Confidence.Medium))
            notes.Add($"{p.Plant} {ctx.Range(p.Hour, p.Hour.AddHours(1))}: {p.Basis}");

        return new EnergyTotal(from, to, plant ?? "Filo", energy, plan,
            energy is { } e && plan is { } pl ? e - pl : null, confidence, rmin, rmax, hours.Count, hoursExpected, notes);
    }

    public static ChangeAnalysis Change(AnalysisContext ctx, IReadOnlyList<PlantHour> plantHours,
        DateTimeOffset from, DateTimeOffset to, DateTimeOffset baseFrom, DateTimeOffset baseTo,
        TelemetryNormalization tel, CentralNormalization central, MeterNormalization meter,
        IReadOnlyList<DataIssue> issues)
    {
        var changes = new List<PlantChange>();
        foreach (var p in ctx.Package.Plants)
        {
            var baseVals = plantHours.Where(x => x.Plant == p.Id && x.Hour >= baseFrom && x.Hour < baseTo).ToList();
            var winVals = plantHours.Where(x => x.Plant == p.Id && x.Hour >= from && x.Hour < to).ToList();
            double? b = baseVals.Count > 0 && baseVals.All(x => x.ValueMw is not null) ? baseVals.Average(x => x.ValueMw!.Value) : null;
            double? w = winVals.Count > 0 && winVals.All(x => x.ValueMw is not null) ? winVals.Average(x => x.ValueMw!.Value) : null;
            double? target = winVals.Count > 0 && winVals.All(x => x.TargetMw is not null) ? winVals.Average(x => x.TargetMw!.Value) : null;
            var conf = winVals.Concat(baseVals).Select(x => x.Confidence).DefaultIfEmpty(Confidence.None).Min();
            double? delta = b is { } bb && w is { } ww ? ww - bb : null;
            var tol = ctx.Policy.ToleranceFor(p.CapacityMw);

            var evidence = new List<string>();
            var windowIssues = issues.Where(i => i.Plant == p.Id && i.From < to && (i.To ?? i.From) > from).ToList();
            foreach (var i in windowIssues) evidence.Add($"[{i.Code}] {i.Description}");

            string cls;
            if (delta is null) cls = "Belirlenemedi (değer yok)";
            else if (delta < -tol) cls = "Gerçek düşüş (uzlaştırılmış değer)";
            else if (delta > tol) cls = "Artış";
            else if (windowIssues.Any(i => i.Code is "MISSING_NET_VALUE" or "MISSING_INTERVAL" or "UNIT_MISMATCH"))
                cls = "Üretim değişmedi; düşüş yalnızca bir kaynakta görünüyor (veri sorunu)";
            else cls = "Değişim yok";

            changes.Add(new PlantChange(p.Id, b, w, delta, target, conf, cls, evidence));
        }

        var fb = changes.All(c => c.BaselineMw is not null) ? changes.Sum(c => c.BaselineMw!.Value) : (double?)null;
        var fw = changes.All(c => c.WindowMw is not null) ? changes.Sum(c => c.WindowMw!.Value) : (double?)null;
        return new ChangeAnalysis(from, to, baseFrom, baseTo, fb, fw, fb is { } x && fw is { } y ? y - x : null, changes,
            SourceTotals(ctx, baseFrom, baseTo, tel, central, meter), SourceTotals(ctx, from, to, tel, central, meter));
    }
}
