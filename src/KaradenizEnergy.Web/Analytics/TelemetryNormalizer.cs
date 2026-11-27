using System.Text.RegularExpressions;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public enum SlotStatus { Valid, MissingValue, Invalid, Absent }

public sealed record TelemetrySlot(
    string Plant, DateTimeOffset Start, double? GrossMw, double? NetMw,
    SlotStatus Status, string? RecordRef, string? Note);

public sealed record TelemetryNormalization(
    IReadOnlyDictionary<(string Plant, DateTimeOffset Start), TelemetrySlot> Slots,
    IReadOnlyList<DataIssue> Issues)
{
    public IEnumerable<TelemetrySlot> For(string plant, DateTimeOffset from, DateTimeOffset to) =>
        Slots.Values.Where(s => s.Plant == plant && s.Start >= from && s.Start < to).OrderBy(s => s.Start);
}

/// <summary>
/// Politika K1/K3/K4: tekrar ayıklama, geç düzeltme (son ulaşan kazanır, as-of'a kadar),
/// eksik aralık/değer tespiti ve fiziksel olabilirlik kontrolü.
/// </summary>
public static partial class TelemetryNormalizer
{
    public static TelemetryNormalization Normalize(AnalysisContext ctx)
    {
        var pkg = ctx.Package;
        var policy = ctx.Policy;
        var issues = new List<DataIssue>();
        var plants = pkg.Plants.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        var step = TimeSpan.FromMinutes(policy.TelemetrySlotMinutes);

        var notArrived = pkg.Telemetry.Where(r => r.IngestedAt > ctx.AsOf).ToList();
        if (notArrived.Count > 0)
            issues.Add(new DataIssue("NOT_YET_ARRIVED", IssueSeverity.Info, "A", null, null, null,
                $"{notArrived.Count} telemetri kaydı as-of ({ctx.Hm(ctx.AsOf)}) anından sonra ulaşmış; bu analizde kullanılmadı.",
                notArrived.Select(r => $"A:{r.RecordId}").ToList(), "As-of anına göre yok sayılır."));

        var arrived = pkg.Telemetry.Where(r => r.IngestedAt <= ctx.AsOf).ToList();

        foreach (var g in arrived.Where(r => !plants.ContainsKey(r.Plant)).GroupBy(r => r.Plant))
            issues.Add(new DataIssue("UNKNOWN_PLANT_CODE", IssueSeverity.Warning, "A", g.Key, null, null,
                $"Telemetride referansta olmayan tesis kodu: {g.Key}.", g.Select(r => $"A:{r.RecordId}").ToList(),
                "Filo toplamına dahil edilmez."));

        // K1: Aynı record_id birden çok kez gelmişse: içerik aynıysa tekrar, farklıysa düzeltme.
        var chosen = new List<TelemetryRecord>();
        foreach (var g in arrived.Where(r => plants.ContainsKey(r.Plant)).GroupBy(r => r.RecordId))
        {
            var versions = g.OrderBy(r => r.IngestedAt).ThenBy(r => r.LineNo).ToList();
            var latest = versions[^1];
            var distinct = versions.Select(v => (v.Plant, v.IntervalStart, v.GrossMw, v.NetMw)).Distinct().Count();
            if (versions.Count > 1 && distinct == 1)
            {
                issues.Add(new DataIssue("DUPLICATE_RECORD", IssueSeverity.Info, "A", latest.Plant,
                    latest.IntervalStart, latest.IntervalStart + step,
                    $"{g.Key} kaydı {versions.Count} kez birebir aynı geldi.",
                    versions.Select(v => $"A:{v.RecordId}@satır{v.LineNo}").ToList(), "Tek kayıt olarak sayılır."));
            }
            else if (distinct > 1)
            {
                var first = versions[0];
                issues.Add(new DataIssue("LATE_CORRECTION", IssueSeverity.Warning, "A", latest.Plant,
                    latest.IntervalStart, latest.IntervalStart + step,
                    $"{g.Key} ({latest.Plant} {ctx.Hm(latest.IntervalStart)}) {ctx.Hm(latest.IngestedAt)}'de düzeltildi: " +
                    $"brüt/net {Fmt(first.GrossMw)}/{Fmt(first.NetMw)} → {Fmt(latest.GrossMw)}/{Fmt(latest.NetMw)} MW.",
                    versions.Select(v => $"A:{v.RecordId}@{ctx.Hm(v.IngestedAt)}").ToList(),
                    "As-of anına kadar ulaşmış en son sürüm kullanılır; önceki sürüm iz için saklanır."));
            }
            chosen.Add(latest);
        }

        // Aynı tesis/aralık için farklı record_id'ler: çakışma.
        var byKey = new Dictionary<(string, DateTimeOffset), TelemetryRecord>();
        foreach (var g in chosen.GroupBy(r => (r.Plant, r.IntervalStart)))
        {
            var list = g.OrderBy(r => r.IngestedAt).ToList();
            if (list.Count > 1 && list.Select(r => (r.GrossMw, r.NetMw)).Distinct().Count() > 1)
                issues.Add(new DataIssue("CONFLICTING_RECORDS", IssueSeverity.Warning, "A", g.Key.Plant,
                    g.Key.IntervalStart, g.Key.IntervalStart + step,
                    $"{g.Key.Plant} {ctx.Hm(g.Key.IntervalStart)} için farklı kayıt kimlikleriyle farklı değerler geldi.",
                    list.Select(r => $"A:{r.RecordId}").ToList(), "En son ulaşan kayıt kullanılır."));
            byKey[g.Key] = list[^1];
        }

        var slots = new Dictionary<(string, DateTimeOffset), TelemetrySlot>();
        var absent = new List<TelemetrySlot>();
        var missingNet = new List<TelemetrySlot>();
        var aux = new List<TelemetrySlot>();

        foreach (var plant in pkg.Plants)
        {
            var tol = policy.NetAboveGrossToleranceMw;
            foreach (var start in ctx.SlotsIn(ctx.WindowStart, ctx.WindowEnd))
            {
                if (start + step > ctx.AsOf) continue; // as-of anında henüz bitmemiş dilim: eksik sayılmaz
                TelemetrySlot slot;
                if (!byKey.TryGetValue((plant.Id, start), out var r))
                {
                    slot = new TelemetrySlot(plant.Id, start, null, null, SlotStatus.Absent, null, "Kayıt yok");
                    absent.Add(slot);
                }
                else if (r.NetMw is null)
                {
                    slot = new TelemetrySlot(plant.Id, start, r.GrossMw, null, SlotStatus.MissingValue, $"A:{r.RecordId}", "Net değer boş");
                    missingNet.Add(slot);
                }
                else if (r.GrossMw is { } gross && r.NetMw > gross + tol)
                {
                    slot = new TelemetrySlot(plant.Id, start, r.GrossMw, r.NetMw, SlotStatus.Invalid, $"A:{r.RecordId}", "Net > brüt");
                    issues.Add(new DataIssue("NET_ABOVE_GROSS", IssueSeverity.Critical, "A", plant.Id, start, start + step,
                        $"{plant.Id} {ctx.Hm(start)}: net {Fmt(r.NetMw)} MW, brüt {Fmt(r.GrossMw)} MW'tan büyük — fiziksel olarak imkânsız.",
                        [$"A:{r.RecordId}"], "Değer hesaba alınmaz; saat diğer kaynaklarla uzlaştırılır."));
                }
                else if (r.NetMw > plant.CapacityMw * policy.MaxCapacityFactor
                         || r.GrossMw > plant.CapacityMw * policy.MaxCapacityFactor * 1.2)
                {
                    slot = new TelemetrySlot(plant.Id, start, r.GrossMw, r.NetMw, SlotStatus.Invalid, $"A:{r.RecordId}", "Kapasite üstü");
                    issues.Add(new DataIssue("ABOVE_CAPACITY", IssueSeverity.Critical, "A", plant.Id, start, start + step,
                        $"{plant.Id} {ctx.Hm(start)}: net {Fmt(r.NetMw)} MW, referans kapasite {plant.CapacityMw} MW'ı aşıyor.",
                        [$"A:{r.RecordId}"], "Değer hesaba alınmaz."));
                }
                else if (r.NetMw < -policy.MaxAuxConsumptionOfCapacity * plant.CapacityMw)
                {
                    slot = new TelemetrySlot(plant.Id, start, r.GrossMw, r.NetMw, SlotStatus.Invalid, $"A:{r.RecordId}", "Aşırı negatif");
                    issues.Add(new DataIssue("NEGATIVE_BEYOND_AUX", IssueSeverity.Critical, "A", plant.Id, start, start + step,
                        $"{plant.Id} {ctx.Hm(start)}: net {Fmt(r.NetMw)} MW, iç tüketim sınırının altında.",
                        [$"A:{r.RecordId}"], "Değer hesaba alınmaz."));
                }
                else
                {
                    var note = r.NetMw < 0 ? "İç tüketim (net negatif)" : null;
                    slot = new TelemetrySlot(plant.Id, start, r.GrossMw, r.NetMw, SlotStatus.Valid, $"A:{r.RecordId}", note);
                    if (r.NetMw < 0) aux.Add(slot);
                }
                slots[(plant.Id, start)] = slot;
            }
        }

        foreach (var g in absent.GroupBy(s => s.Plant))
        foreach (var (from, to, items) in TimeRanges.Group(g, s => s.Start, step))
            issues.Add(new DataIssue("MISSING_INTERVAL", IssueSeverity.Warning, "A", g.Key, from, to,
                $"{g.Key} telemetrisinde {ctx.Range(from, to)} arası {items.Count} aralık kaydı yok.",
                IdGapHints(byKey.Values.Where(r => r.Plant == g.Key), from, to, ctx), "Saat diğer kaynaklarla uzlaştırılır; telemetri o saat için kısmi sayılır."));

        foreach (var g in missingNet.GroupBy(s => s.Plant))
        foreach (var (from, to, items) in TimeRanges.Group(g, s => s.Start, step))
            issues.Add(new DataIssue("MISSING_NET_VALUE", IssueSeverity.Warning, "A", g.Key, from, to,
                $"{g.Key} telemetrisinde {ctx.Range(from, to)} arası net değer boş ({items.Count} aralık); brüt " +
                $"{string.Join("/", items.Select(i => Fmt(i.GrossMw)).Distinct())} MW gelmeye devam ediyor.",
                items.Select(i => i.RecordRef!).ToList(),
                "Boş değer sıfır sayılmaz. Saat diğer kaynaklarla uzlaştırılır."));

        foreach (var g in aux.GroupBy(s => s.Plant))
        foreach (var (from, to, items) in TimeRanges.Group(g, s => s.Start, step))
            issues.Add(new DataIssue("AUX_CONSUMPTION", IssueSeverity.Info, "A", g.Key, from, to,
                $"{g.Key} {ctx.Range(from, to)} arası net negatif ({string.Join("/", items.Select(i => Fmt(i.NetMw)).Distinct())} MW): " +
                "ünite üretmezken iç tüketim çekiyor.",
                items.Select(i => i.RecordRef!).ToList(), "Geçerli değer olarak kullanılır (net enerjiyi azaltır)."));

        return new TelemetryNormalization(slots, issues);
    }

    /// <summary>Kayıt kimliği sıralı ise eksik aralığa denk gelen atlanmış kimlikleri ipucu olarak verir.</summary>
    private static List<string> IdGapHints(IEnumerable<TelemetryRecord> plantRecords, DateTimeOffset from, DateTimeOffset to, AnalysisContext ctx)
    {
        var all = ctx.Package.Telemetry.Select(r => ParseId(r.RecordId)).Where(x => x.Num >= 0).ToList();
        if (all.Count == 0) return [];
        var prefix = all[0].Prefix;
        var width = ctx.Package.Telemetry[0].RecordId.Length - prefix.Length;
        var present = all.Select(x => x.Num).ToHashSet();
        var max = present.Max();
        var missing = Enumerable.Range(present.Min(), max - present.Min() + 1).Where(n => !present.Contains(n)).ToList();
        // Eksik kimliği komşu kayıtların zamanına göre bu aralığa bağla.
        var byNum = ctx.Package.Telemetry.Select(r => (Id: ParseId(r.RecordId).Num, r.IntervalStart)).Where(x => x.Id >= 0)
            .GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().IntervalStart);
        var hints = new List<string>();
        foreach (var n in missing)
        {
            var prev = byNum.Where(kv => kv.Key < n).OrderByDescending(kv => kv.Key).Select(kv => (DateTimeOffset?)kv.Value).FirstOrDefault();
            if (prev is { } p && p >= from.AddMinutes(-ctx.Policy.TelemetrySlotMinutes) && p < to)
                hints.Add($"A:{prefix}{n.ToString().PadLeft(width, '0')} (kimlik atlanmış)");
        }
        return hints;
    }

    private static (string Prefix, int Num) ParseId(string id)
    {
        var m = IdRegex().Match(id);
        return m.Success ? (m.Groups[1].Value, int.Parse(m.Groups[2].Value)) : (id, -1);
    }

    [GeneratedRegex(@"^([A-Za-z]+)(\d+)$")]
    private static partial Regex IdRegex();

    internal static string Fmt(double? v) => v is null ? "boş" : v.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
