using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public sealed record CentralValue(string Plant, DateTimeOffset HourStart, double NetMw, string RawNet, string RecordRef);

public sealed record CentralNormalization(
    IReadOnlyDictionary<(string Plant, DateTimeOffset Hour), CentralValue> Values,
    IReadOnlyList<DataIssue> Issues);

/// <summary>
/// B kaynağı: kW → MW, UTC aralık sonu → raporlama saatinde aralık başı, B kodu → tesis.
/// Birim hatası tespiti diğer kaynaklara ihtiyaç duyduğu için uzlaştırıcıda yapılır.
/// </summary>
public static class CentralReportNormalizer
{
    public static CentralNormalization Normalize(AnalysisContext ctx)
    {
        var pkg = ctx.Package;
        var issues = new List<DataIssue>();
        var values = new Dictionary<(string, DateTimeOffset), CentralValue>();

        var usable = pkg.CentralReport.Where(r => r.IntervalEndUtc <= ctx.AsOf).ToList();

        foreach (var g in usable.Where(r => pkg.FindPlant(r.PlantCode) is null).GroupBy(r => r.PlantCode))
        {
            var hours = g.Select(r => ctx.Local(r.IntervalEndUtc.AddHours(-1))).OrderBy(h => h).ToList();
            issues.Add(new DataIssue("UNKNOWN_PLANT_CODE", IssueSeverity.Warning, "B", g.Key, hours[0], hours[^1].AddHours(1),
                $"Merkezi raporda tesis referansında olmayan kod: {g.Key} ({ctx.Range(hours[0], hours[^1].AddHours(1))}, " +
                $"{string.Join("/", g.Select(r => r.RawNet).Distinct())} kW).",
                g.Select(r => $"B:{r.RecordId}").ToList(),
                "Filo toplamına dahil edilmez. Referans verisi güncellenene kadar ayrı gösterilir."));
        }

        foreach (var r in usable)
        {
            var plant = pkg.FindPlant(r.PlantCode);
            if (plant is null) continue;
            var hour = ctx.Local(r.IntervalEndUtc.AddHours(-1));
            if (r.NetKw is null)
            {
                issues.Add(new DataIssue("MISSING_NET_VALUE", IssueSeverity.Warning, "B", plant.Id, hour, hour.AddHours(1),
                    $"{plant.Id} ({r.PlantCode}) {ctx.Range(hour, hour.AddHours(1))} merkezi rapor değeri okunamadı: '{r.RawNet}'.",
                    [$"B:{r.RecordId}"], "Saat diğer kaynaklarla uzlaştırılır."));
                continue;
            }
            var v = new CentralValue(plant.Id, hour, r.NetKw.Value / 1000.0, r.RawNet, $"B:{r.RecordId}");
            if (values.TryGetValue((plant.Id, hour), out var existing))
            {
                issues.Add(new DataIssue("DUPLICATE_HOUR", IssueSeverity.Warning, "B", plant.Id, hour, hour.AddHours(1),
                    $"{plant.Id} {ctx.Range(hour, hour.AddHours(1))} için birden fazla merkezi rapor kaydı var.",
                    [existing.RecordRef, v.RecordRef], "Dosyadaki son kayıt kullanılır."));
            }
            values[(plant.Id, hour)] = v;
        }

        foreach (var plant in pkg.Plants)
        {
            var missing = ctx.Hours.Where(h => h.AddHours(1) <= ctx.AsOf && !values.ContainsKey((plant.Id, h))).ToList();
            foreach (var (from, to, _) in TimeRanges.Group(missing, h => h, TimeSpan.FromHours(1)))
                issues.Add(new DataIssue("MISSING_HOURLY_RECORD", IssueSeverity.Warning, "B", plant.Id, from, to,
                    $"{plant.Id} ({plant.BCode}) için {ctx.Range(from, to)} merkezi rapor kaydı yok.",
                    [], "Saat diğer kaynaklarla uzlaştırılır."));
        }

        return new CentralNormalization(values, issues);
    }
}

public sealed record MeterHour(
    string Plant, DateTimeOffset HourStart, double ExportMwh, IReadOnlyList<string> Refs, bool ResetAssumed, string? Note);

public sealed record MeterNormalization(
    IReadOnlyDictionary<(string Plant, DateTimeOffset Hour), MeterHour> Values,
    IReadOnlyList<DataIssue> Issues);

/// <summary>
/// E kaynağı: kümülatif ihracat sayacının saatlik farkı = o saatte dışarı verilen enerji (MWh = ort. MW).
/// Sayaç yalnızca ihracatı sayar: negatif net (iç tüketim) sayaçta 0 görünür.
/// </summary>
public static class MeterNormalizer
{
    public static MeterNormalization Normalize(AnalysisContext ctx)
    {
        var pkg = ctx.Package;
        var issues = new List<DataIssue>();
        var values = new Dictionary<(string, DateTimeOffset), MeterHour>();

        foreach (var plant in pkg.Plants)
        {
            var readings = pkg.Meter.Where(m => m.Plant == plant.Id && m.ReadingTime <= ctx.AsOf)
                .GroupBy(m => m.ReadingTime).ToDictionary(g => g.Key, g => g.Last());
            var missing = new List<DateTimeOffset>();

            foreach (var h in ctx.Hours)
            {
                if (h.AddHours(1) > ctx.AsOf) continue;
                if (!readings.TryGetValue(h, out var r0) || !readings.TryGetValue(h.AddHours(1), out var r1))
                {
                    missing.Add(h);
                    continue;
                }

                var delta = r1.CounterMwh - r0.CounterMwh;
                var refs = new List<string> { $"E:{r0.ReadingId}", $"E:{r1.ReadingId}" };
                var maxPlausible = plant.CapacityMw * ctx.Policy.MaxCapacityFactor;

                if (delta < 0)
                {
                    // Sayaç geri gitti: değişim/sıfırlama. Yeni okuma tek saatte mümkün bir değer ise
                    // sayacın saat başında 0'dan başladığı varsayılır (olay kaydıyla desteklenirse belirtilir).
                    var supporting = pkg.Events.Where(e => e.Plant == plant.Id
                            && e.Text.Contains("sayaç", StringComparison.OrdinalIgnoreCase)
                            && Math.Abs((e.Time - h).TotalMinutes) <= 90)
                        .Select(e => $"D:{e.EventId}").ToList();
                    if (r1.CounterMwh >= 0 && r1.CounterMwh <= maxPlausible)
                    {
                        values[(plant.Id, h)] = new MeterHour(plant.Id, h, r1.CounterMwh, [.. refs, .. supporting], true,
                            "Sayaç sıfırlandı; yeni sayacın saat başında 0'dan başladığı varsayıldı");
                        issues.Add(new DataIssue("METER_RESET", IssueSeverity.Warning, "E", plant.Id, h, h.AddHours(1),
                            $"{plant.Id} sayacı {ctx.Hm(h)}–{ctx.Hm(h.AddHours(1))} arasında {r0.CounterMwh:0.0} → {r1.CounterMwh:0.0} MWh geri gitti " +
                            (supporting.Count > 0 ? $"(olay kaydı: {string.Join(", ", supporting)})." : "(destekleyen olay kaydı yok)."),
                            [.. refs, .. supporting],
                            $"Saatlik enerji = yeni okuma ({r1.CounterMwh:0.0} MWh), değişimin saat başında olduğu varsayımıyla. " +
                            "Saat içinde değiştiyse eksik sayar; bu saatte sayaç tek başına yeterli değildir."));
                    }
                    else
                    {
                        issues.Add(new DataIssue("METER_NEGATIVE_DELTA", IssueSeverity.Critical, "E", plant.Id, h, h.AddHours(1),
                            $"{plant.Id} sayacı {ctx.Hm(h)} saatinde açıklanamayan biçimde geri gitti ({delta:0.0} MWh).",
                            refs, "Bu saat için sayaç kullanılmaz."));
                    }
                    continue;
                }

                if (delta > maxPlausible)
                {
                    issues.Add(new DataIssue("METER_JUMP", IssueSeverity.Critical, "E", plant.Id, h, h.AddHours(1),
                        $"{plant.Id} sayacı {ctx.Hm(h)} saatinde {delta:0.0} MWh arttı; kapasite ({plant.CapacityMw} MW) ile mümkün değil.",
                        refs, "Bu saat için sayaç kullanılmaz."));
                    continue;
                }

                values[(plant.Id, h)] = new MeterHour(plant.Id, h, delta, refs, false, null);
            }

            foreach (var (from, to, _) in TimeRanges.Group(missing, h => h, TimeSpan.FromHours(1)))
                issues.Add(new DataIssue("MISSING_METER_READING", IssueSeverity.Warning, "E", plant.Id, from, to,
                    $"{plant.Id} sayaç okuması eksik; {ctx.Range(from, to)} saatlik enerji hesaplanamadı.", [],
                    "Saat diğer kaynaklarla uzlaştırılır."));
        }

        return new MeterNormalization(values, issues);
    }
}

public sealed record PlanTarget(double? TargetMw, double Coverage, IReadOnlyList<string> Refs);

/// <summary>Plan hedefi: geçerlilik aralığı [from, to). Saat içinde değişirse zaman ağırlıklı ortalama alınır.</summary>
public static class PlanService
{
    public static PlanTarget TargetFor(AnalysisContext ctx, string plant, DateTimeOffset from, DateTimeOffset to)
    {
        var total = (to - from).TotalMinutes;
        double covered = 0, weighted = 0;
        var refs = new List<string>();
        foreach (var p in ctx.Package.Plan.Where(p => p.Plant == plant && p.ValidFrom < to && p.ValidTo > from))
        {
            var s = p.ValidFrom > from ? p.ValidFrom : from;
            var e = p.ValidTo < to ? p.ValidTo : to;
            var mins = (e - s).TotalMinutes;
            covered += mins;
            weighted += mins * p.TargetNetMw;
            refs.Add($"C:plan satır{p.LineNo}");
        }
        if (covered <= 0) return new PlanTarget(null, 0, refs);
        // Üst üste binen plan satırları kapsamayı 1'in üstüne çıkarabilir: bu durumda değer verilmez.
        if (covered > total + 0.01) return new PlanTarget(null, covered / total, refs);
        return new PlanTarget(covered >= total - 0.01 ? weighted / covered : null, covered / total, refs);
    }

    public static IReadOnlyList<DataIssue> Validate(AnalysisContext ctx)
    {
        var issues = new List<DataIssue>();
        foreach (var g in ctx.Package.Plan.GroupBy(p => p.Plant))
        {
            var list = g.OrderBy(p => p.ValidFrom).ToList();
            for (var i = 1; i < list.Count; i++)
                if (list[i].ValidFrom < list[i - 1].ValidTo)
                    issues.Add(new DataIssue("PLAN_OVERLAP", IssueSeverity.Critical, "C", g.Key, list[i].ValidFrom, list[i - 1].ValidTo,
                        $"{g.Key} plan satırları çakışıyor.", [$"C:plan satır{list[i - 1].LineNo}", $"C:plan satır{list[i].LineNo}"],
                        "Çakışan saatlerde hedef verilmez."));
        }
        foreach (var plant in ctx.Package.Plants)
            if (ctx.Hours.Any(h => PlanService.TargetFor(ctx, plant.Id, h, h.AddHours(1)).TargetMw is null))
                issues.Add(new DataIssue("PLAN_GAP", IssueSeverity.Warning, "C", plant.Id, null, null,
                    $"{plant.Id} için analiz penceresinin bir kısmında plan hedefi yok.", [], "O saatlerde sapma hesaplanmaz."));
        return issues;
    }
}
