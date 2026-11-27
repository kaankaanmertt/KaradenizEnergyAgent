using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public enum StoppageKind { PlannedStop, UnplannedStop, DataGapNotStop }

public sealed record Stoppage(
    string Plant, DateTimeOffset From, DateTimeOffset To, StoppageKind Kind,
    Confidence Confidence, string Measured, string Explanation, string Unknown, IReadOnlyList<string> Refs);

/// <summary>
/// Politika K7: "Durma" ölçümle tanımlanır (brüt ≈ 0 ya da uzlaştırılmış net ≤ eşik).
/// Telemetri boşluğu tek başına duruş değildir; diğer kaynaklar üretim gösteriyorsa "veri kesintisi" olarak ayrılır.
/// Planlı/plansız ayrımı plan hedefinden yapılır; olay metni yalnızca destekleyici kanıttır.
/// </summary>
public static class StoppageDetector
{
    public static IReadOnlyList<Stoppage> Detect(AnalysisContext ctx, TelemetryNormalization tel,
        IReadOnlyList<PlantHour> plantHours)
    {
        var result = new List<Stoppage>();
        var step = TimeSpan.FromMinutes(ctx.Policy.TelemetrySlotMinutes);

        foreach (var plant in ctx.Package.Plants)
        {
            var threshold = ctx.Policy.StopThresholdOfCapacity * plant.CapacityMw;

            // 1) Ölçülen duruş: geçerli telemetride brüt ≈ 0 veya net ≤ eşik.
            var stopSlots = tel.Slots.Values
                .Where(s => s.Plant == plant.Id && s.Status == SlotStatus.Valid
                            && ((s.GrossMw ?? double.MaxValue) <= threshold || s.NetMw <= threshold))
                .ToList();

            // 2) Telemetri yoksa uzlaştırılmış saat değeri eşik altındaysa da duruş say.
            var hourStops = plantHours.Where(p => p.Plant == plant.Id && p.ValueMw is { } v && v <= threshold
                                                  && !stopSlots.Any(s => s.Start >= p.Hour && s.Start < p.Hour.AddHours(1)))
                .SelectMany(p => ctx.SlotsIn(p.Hour, p.Hour.AddHours(1))
                    .Select(st => new TelemetrySlot(plant.Id, st, null, p.ValueMw, SlotStatus.Valid, p.Refs.FirstOrDefault(), "uzlaştırılmış saat")))
                .ToList();

            foreach (var (from, to, items) in TimeRanges.Group(stopSlots.Concat(hourStops), s => s.Start, step))
            {
                var target = PlanService.TargetFor(ctx, plant.Id, from, to);
                var planned = target.TargetMw is { } t && t <= threshold;
                var events = RelatedEvents(ctx, plant.Id, from, to);
                var hourValues = plantHours.Where(p => p.Plant == plant.Id && p.Hour >= AnalysisContext.FloorHour(from) && p.Hour < to).ToList();
                var conf = hourValues.Count > 0 ? hourValues.Min(p => p.Confidence) : Confidence.Low;
                var nets = items.Select(i => i.NetMw).Where(v => v is not null).Distinct().ToList();
                result.Add(new Stoppage(plant.Id, from, to,
                    planned ? StoppageKind.PlannedStop : StoppageKind.UnplannedStop, conf,
                    $"{ctx.Range(from, to)} brüt ≈ 0, net {string.Join("/", nets.Select(n => $"{n:0.##}"))} MW " +
                    $"(kaynaklar: {string.Join(", ", hourValues.SelectMany(h => h.Sources.Where(s => s.Use is SourceUse.Selected or SourceUse.Agrees)).Select(s => s.Source).Distinct())}).",
                    planned
                        ? $"Plan hedefi bu aralıkta {target.TargetMw:0.##} MW → planlı duruş." + (events.Count > 0 ? $" Olay kayıtları: {string.Join(", ", events)}." : "")
                        : "Plan hedefi sıfır değil → plansız duruş adayı." + (events.Count > 0 ? $" İlgili olay kayıtları: {string.Join(", ", events)}." : " Açıklayan olay kaydı yok."),
                    planned ? "Bakımın teknik kapsamı ölçümle doğrulanamaz." : "Duruş nedeni veride yok.",
                    [.. items.Select(i => i.RecordRef ?? "").Where(r => r != "").Distinct(), .. target.Refs, .. events]));
            }

            // 3) Veri kesintisi ama üretim sürüyor: net boş/eksik dilimler, saat uzlaştırması üretim gösteriyor.
            var gapSlots = tel.Slots.Values.Where(s => s.Plant == plant.Id && s.Status is SlotStatus.MissingValue or SlotStatus.Absent).ToList();
            foreach (var (from, to, items) in TimeRanges.Group(gapSlots, s => s.Start, step))
            {
                var hours = plantHours.Where(p => p.Plant == plant.Id && p.Hour < to && p.Hour.AddHours(1) > from).ToList();
                if (hours.Count == 0 || hours.Any(h => h.ValueMw is null || h.ValueMw <= threshold)) continue;
                var events = RelatedEvents(ctx, plant.Id, from.AddMinutes(-30), to.AddMinutes(30));
                var supporting = hours.SelectMany(h => h.Sources.Where(s => s.Use is SourceUse.Selected or SourceUse.Agrees && s.Source != "A"))
                    .Select(s => s.Source).Distinct().ToList();
                var gross = items.Select(i => i.GrossMw).Where(g => g is not null).Distinct().ToList();
                result.Add(new Stoppage(plant.Id, from, to, StoppageKind.DataGapNotStop, hours.Min(h => h.Confidence),
                    $"{ctx.Range(from, to)} telemetri net değeri yok ({items.Count} dilim)" +
                    (gross.Count > 0 ? $"; brüt {string.Join("/", gross.Select(g => $"{g:0.##}"))} MW gelmeye devam ediyor" : "") +
                    $". {string.Join(" ve ", supporting)} aynı saatlerde {string.Join("/", hours.Select(h => $"{h.ValueMw:0.##}").Distinct())} MW gösteriyor.",
                    "Duruş değil, ölçüm/iletim kesintisi." + (events.Count > 0 ? $" Olay kayıtları: {string.Join(", ", events)}." : ""),
                    "Kesinti süresince telemetrinin 15 dakikalık profili bilinmiyor; saatlik değer diğer kaynaklardan.",
                    [.. items.Select(i => i.RecordRef ?? "").Where(r => r != ""), .. hours.SelectMany(h => h.Refs), .. events]));
            }
        }
        return result.OrderBy(s => s.From).ThenBy(s => s.Plant).ToList();
    }

    private static List<string> RelatedEvents(AnalysisContext ctx, string plant, DateTimeOffset from, DateTimeOffset to) =>
        ctx.Package.Events.Where(e => e.Plant == plant && e.Time >= from.AddMinutes(-30) && e.Time <= to.AddMinutes(30))
            .Select(e => $"D:{e.EventId}").ToList();
}
