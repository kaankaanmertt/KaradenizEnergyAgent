using System.Globalization;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public enum SourceUse { Selected, Agrees, Conflicts, Excluded, Partial, Missing }

public sealed record SourceReading(
    string Source, double? ValueMw, double Coverage, SourceUse Use, IReadOnlyList<string> Refs, string? Note);

/// <summary>Bir tesisin bir saatlik uzlaştırılmış net ortalama gücü (MW; 1 saat için MWh ile aynı sayı).</summary>
public sealed record PlantHour(
    string Plant,
    DateTimeOffset Hour,
    double? ValueMw,
    Confidence Confidence,
    string Basis,
    IReadOnlyList<SourceReading> Sources,
    double? TargetMw,
    double? DeviationMw,
    double? RangeMin,
    double? RangeMax,
    IReadOnlyList<string> Notes)
{
    public IEnumerable<string> Refs => Sources.Where(s => s.Use is SourceUse.Selected or SourceUse.Agrees).SelectMany(s => s.Refs);
}

/// <summary>
/// Politika K2/K3/K5/K6: kaynakları tolerans içinde karşılaştırır, en geniş uyumlu kümeyi seçer,
/// tek kaynakta ya da çelişkide güveni düşürür, uzlaşma yoksa kesin değer vermeyi reddeder.
/// </summary>
public static class Reconciler
{
    private sealed record Candidate(string Source, double Value, IReadOnlyList<string> Refs, bool ExportOnly, bool Assumption, string? Note);

    public static (IReadOnlyList<PlantHour> Hours, IReadOnlyList<DataIssue> Issues) Reconcile(
        AnalysisContext ctx, TelemetryNormalization tel, CentralNormalization central, MeterNormalization meter)
    {
        var result = new List<PlantHour>();
        var issues = new List<DataIssue>();
        var unitMismatch = new List<(string Plant, DateTimeOffset Hour, string Raw, double Ref, string RecordRef)>();
        var policy = ctx.Policy;

        foreach (var plant in ctx.Package.Plants)
        foreach (var h in ctx.Hours)
        {
            if (h.AddHours(1) > ctx.AsOf) continue; // saat henüz kapanmadı
            var tol = policy.ToleranceFor(plant.CapacityMw);
            var readings = new List<SourceReading>();
            var notes = new List<string>();
            var candidates = new List<Candidate>();

            // --- A: telemetri ---
            var slots = tel.For(plant.Id, h, h.AddHours(1)).ToList();
            var valid = slots.Where(s => s.Status == SlotStatus.Valid).ToList();
            var coverage = (double)valid.Count / policy.SlotsPerHour;
            double? aVal = valid.Count > 0 ? valid.Average(s => s.NetMw!.Value) : null;
            var aRefs = slots.Where(s => s.RecordRef != null).Select(s => s.RecordRef!).ToList();
            var aFull = coverage >= policy.FullCoverageThreshold;
            var aPartialUsable = !aFull && coverage >= policy.MinPartialCoverage;
            if (aFull) candidates.Add(new Candidate("A", aVal!.Value, aRefs, false, false, null));
            else
            {
                var bad = slots.Where(s => s.Status != SlotStatus.Valid)
                    .Select(s => $"{ctx.Hm(s.Start)} {s.Note?.ToLowerInvariant()}").ToList();
                var missingCount = policy.SlotsPerHour - slots.Count;
                if (missingCount > 0) bad.Add($"{missingCount} dilim kayıt yok");
                notes.Add($"Telemetri kapsaması %{coverage * 100:0} ({string.Join(", ", bad)}).");
            }

            // --- B: merkezi rapor ---
            Candidate? bCand = null;
            if (central.Values.TryGetValue((plant.Id, h), out var b))
            {
                var reference = aVal ?? (meter.Values.TryGetValue((plant.Id, h), out var em) ? em.ExportMwh : (double?)null);
                var rawAsMw = double.TryParse(b.RawNet, NumberStyles.Float, CultureInfo.InvariantCulture, out var raw) ? raw : double.NaN;
                if (Math.Abs(b.NetMw) < policy.UnitMismatchLowRatio * plant.CapacityMw && reference is { } rf
                    && rf > 0.2 * plant.CapacityMw && Math.Abs(rawAsMw - rf) <= tol)
                {
                    readings.Add(new SourceReading("B", b.NetMw, 1, SourceUse.Excluded, [b.RecordRef],
                        $"Muhtemel birim hatası: '{b.RawNet}' kW = {b.NetMw:0.###} MW; değer MW olarak yazılmış gibi ({b.RawNet} MW ≈ diğer kaynaklar)."));
                    unitMismatch.Add((plant.Id, h, b.RawNet, rf, b.RecordRef));
                }
                else if (b.NetMw > plant.CapacityMw * policy.MaxCapacityFactor
                         || b.NetMw < -policy.MaxAuxConsumptionOfCapacity * plant.CapacityMw)
                {
                    readings.Add(new SourceReading("B", b.NetMw, 1, SourceUse.Excluded, [b.RecordRef], "Fiziksel sınır dışı"));
                }
                else bCand = new Candidate("B", b.NetMw, [b.RecordRef], false, false, null);
            }
            else readings.Add(new SourceReading("B", null, 0, SourceUse.Missing, [], "Kayıt yok"));
            if (bCand != null) candidates.Add(bCand);

            // --- E: ihracat sayacı ---
            if (meter.Values.TryGetValue((plant.Id, h), out var e))
                candidates.Add(new Candidate("E", e.ExportMwh, e.Refs, true, e.ResetAssumed, e.Note));
            else readings.Add(new SourceReading("E", null, 0, SourceUse.Missing, [], "Okuma yok / kullanılamaz"));

            // --- Uzlaştırma ---
            double? value = null;
            Confidence confidence;
            string basis;
            double? rmin = null, rmax = null;
            HashSet<Candidate> chosen = [];
            Candidate? rep = null;

            if (candidates.Count == 0)
            {
                if (aPartialUsable)
                {
                    value = aVal;
                    confidence = Confidence.Low;
                    basis = $"Yalnızca kısmi telemetri (%{coverage * 100:0}); bağımsız doğrulama yok.";
                }
                else
                {
                    confidence = Confidence.None;
                    basis = "Kullanılabilir kaynak yok; değer verilmez.";
                }
            }
            else
            {
                var best = candidates
                    .Select(c => candidates.Where(o => Agree(c, o, tol)).ToList())
                    .OrderByDescending(cl => cl.Count)
                    .ThenByDescending(cl => cl.Any(x => x.Source == "A"))
                    .ThenByDescending(cl => cl.Any(x => x.Source == "B"))
                    .First();

                if (best.Count >= 2)
                {
                    rep = best.OrderBy(c => Priority(c.Source)).First();
                    value = rep.Value;
                    chosen = [.. best];
                    var conflicts = candidates.Except(best).ToList();
                    var assumptionOnly = best.Count == 2 && best.Any(c => c.Assumption);
                    confidence = conflicts.Count > 0 || assumptionOnly ? Confidence.Medium : Confidence.High;
                    basis = $"{string.Join(" ve ", best.Select(c => c.Source))} tolerans (±{tol:0.#} MW) içinde uyumlu";
                    if (conflicts.Count > 0)
                    {
                        basis += $"; {string.Join(", ", conflicts.Select(c => c.Source))} çelişiyor";
                        foreach (var c in conflicts)
                            issues.Add(new DataIssue("SOURCE_CONFLICT", IssueSeverity.Warning, c.Source, plant.Id, h, h.AddHours(1),
                                $"{plant.Id} {ctx.Range(h, h.AddHours(1))}: {c.Source} {c.Value:0.##} MW, " +
                                $"{string.Join(" ve ", best.Select(x => $"{x.Source} {x.Value:0.##}"))} ile çelişiyor (fark {Math.Abs(c.Value - value.Value):0.##} MW).",
                                [.. c.Refs, .. best.SelectMany(x => x.Refs)],
                                $"Çoğunluk değeri ({value:0.##} MW) kullanılır, güven 'Orta'ya düşer."));
                    }
                    if (assumptionOnly) basis += "; sayaç değeri varsayım içeriyor";
                    basis += ".";
                    if (aPartialUsable && aVal is { } pa && Math.Abs(pa - value.Value) > tol)
                        notes.Add($"Kısmi telemetri ortalaması ({pa:0.##} MW) seçilen değerden farklı; eksik dilimler nedeniyle hesaba alınmadı.");
                }
                else if (candidates.Count == 1)
                {
                    var single = candidates[0];
                    value = single.Value;
                    chosen = [single];
                    rep = single;
                    var partialAgrees = aPartialUsable && aVal is { } pa && Math.Abs(Math.Max(pa, single.ExportOnly ? 0 : pa) - single.Value) <= tol;
                    confidence = partialAgrees && !single.Assumption ? Confidence.Medium : Confidence.Low;
                    basis = partialAgrees
                        ? $"Tek tam kaynak ({single.Source}) + kısmi telemetri uyumlu."
                        : $"Tek kaynak ({single.Source}); bağımsız doğrulama yok.";
                    if (single.ExportOnly) notes.Add("Sayaç yalnızca ihracatı ölçer; negatif net (iç tüketim) görünmez.");
                }
                else
                {
                    confidence = Confidence.None;
                    rmin = candidates.Min(c => c.Value);
                    rmax = candidates.Max(c => c.Value);
                    basis = $"Kaynaklar uzlaşmıyor ({string.Join(", ", candidates.Select(c => $"{c.Source} {c.Value:0.##}"))}); kesin değer verilmez.";
                    issues.Add(new DataIssue("UNRESOLVED_CONFLICT", IssueSeverity.Critical, "A/B/E", plant.Id, h, h.AddHours(1),
                        $"{plant.Id} {ctx.Range(h, h.AddHours(1))}: hiçbir iki kaynak uyumlu değil. {basis}",
                        candidates.SelectMany(c => c.Refs).ToList(), "Değer verilmez; aralık gösterilir, inceleme gerekir."));
                }
            }

            foreach (var c in candidates)
            {
                var use = ReferenceEquals(c, rep) ? SourceUse.Selected : chosen.Contains(c) ? SourceUse.Agrees : SourceUse.Conflicts;
                readings.Add(new SourceReading(c.Source, c.Value, c.Source == "A" ? coverage : 1, use, c.Refs, c.Note));
            }
            if (!aFull)
                readings.Add(new SourceReading("A", aVal, coverage, SourceUse.Partial, aRefs,
                    coverage == 0 ? "Telemetri yok" : $"Kapsama %{coverage * 100:0}"));

            if (value is null && rmin is null && aVal is { } onlyA)
            {
                rmin = rmax = onlyA;
            }

            var target = PlanService.TargetFor(ctx, plant.Id, h, h.AddHours(1));
            result.Add(new PlantHour(plant.Id, h, value, confidence, basis,
                readings.OrderBy(r => r.Source).ToList(), target.TargetMw,
                value is { } vv && target.TargetMw is { } t ? vv - t : null, rmin, rmax, notes));
        }

        foreach (var g in unitMismatch.GroupBy(u => u.Plant))
        foreach (var (from, to, items) in TimeRanges.Group(g, u => u.Hour, TimeSpan.FromHours(1)))
        {
            var related = ctx.Package.Events
                .Where(ev => ev.Plant == g.Key && ev.Time <= from.AddMinutes(30) && ev.Time >= from.AddHours(-2)
                             && (ev.Text.Contains("konfigürasyon", StringComparison.OrdinalIgnoreCase) || ev.Text.Contains("rapor", StringComparison.OrdinalIgnoreCase)))
                .Select(ev => $"D:{ev.EventId}").ToList();
            issues.Add(new DataIssue("UNIT_MISMATCH", IssueSeverity.Critical, "B", g.Key, from, to,
                $"{g.Key} merkezi raporu {ctx.Range(from, to)} arası '{items[0].Raw}' kW bildiriyor (≈{double.Parse(items[0].Raw, CultureInfo.InvariantCulture) / 1000:0.###} MW). " +
                $"Telemetri/sayaç ≈{items[0].Ref:0.##} MW. Değer büyük olasılıkla MW biriminde yazılmış (kW sütununa)." +
                (related.Count > 0 ? $" Zamanlama {string.Join(", ", related)} ile örtüşüyor." : ""),
                [.. items.Select(i => i.RecordRef), .. related],
                "B değeri bu saatlerde hesaba alınmaz; otomatik ×1000 düzeltme yapılmaz (iş birimi teyidi gerekir)."));
        }

        return (result, issues);
    }

    private static int Priority(string source) => source switch { "A" => 0, "B" => 1, _ => 2 };

    private static bool Agree(Candidate x, Candidate y, double tol)
    {
        if (ReferenceEquals(x, y)) return true;
        // Sayaç yalnızca ihracatı ölçer: karşılaştırmada diğer kaynağın negatif değeri 0 sayılır.
        var xv = y.ExportOnly && !x.ExportOnly ? Math.Max(x.Value, 0) : x.Value;
        var yv = x.ExportOnly && !y.ExportOnly ? Math.Max(y.Value, 0) : y.Value;
        return Math.Abs(xv - yv) <= tol;
    }
}
