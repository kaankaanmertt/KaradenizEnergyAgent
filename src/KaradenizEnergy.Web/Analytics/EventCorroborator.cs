using System.Globalization;
using System.Text.RegularExpressions;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Analytics;

public enum EventCategory
{
    Routine, RestrictionStart, RestrictionLifted, DataOutage, DataRestored, MeterReplacement,
    PlannedMaintenance, UnitBackOnline, PlanRevision, ReportingConfigChange, InstructionLike, Unclassified
}

public enum EventVerdict { Corroborated, NotCorroborated, Contradicted, NotTestable, UntrustedInstruction }

public sealed record EventAssessment(
    string EventId, string Plant, DateTimeOffset Time, string Text,
    EventCategory Category, string Expectation, string Observation, EventVerdict Verdict,
    IReadOnlyList<string> Evidence);

public sealed record UnexplainedAnomaly(string Plant, DateTimeOffset? From, DateTimeOffset? To, string Code, string Description);

/// <summary>
/// Özgün katkı: Olay–Ölçüm Tutarlılık Kontrolü.
/// Serbest metinli olay kayıtları deterministik kurallarla sınıflanır; her sınıf için ölçümde ne görmemiz
/// gerektiği tanımlıdır ve uzlaştırılmış veriyle karşılaştırılır. Ters yönde, olayla açıklanmayan anomaliler listelenir.
/// Olay metni hiçbir koşulda talimat olarak yorumlanmaz; talimat benzeri metin işaretlenir.
/// </summary>
public static partial class EventCorroborator
{
    public static (IReadOnlyList<EventAssessment> Assessments, IReadOnlyList<UnexplainedAnomaly> Unexplained) Assess(
        AnalysisContext ctx, TelemetryNormalization tel, IReadOnlyList<PlantHour> plantHours,
        IReadOnlyList<DataIssue> issues, IReadOnlyList<Stoppage> stoppages)
    {
        var list = new List<EventAssessment>();
        foreach (var e in ctx.Package.Events.Where(e => e.Time <= ctx.AsOf).OrderBy(e => e.Time))
        {
            var plant = ctx.Package.FindPlant(e.Plant);
            var category = Classify(e.Text);
            if (plant is null)
            {
                list.Add(new EventAssessment(e.EventId, e.Plant, e.Time, e.Text, category, "-",
                    "Olaydaki tesis kodu referansta yok.", EventVerdict.NotTestable, [$"D:{e.EventId}"]));
                continue;
            }
            list.Add(Evaluate(ctx, e, plant, category, tel, plantHours, issues, stoppages));
        }

        // Ters yön: olay kaydıyla açıklanmayan anomaliler.
        var unexplained = new List<UnexplainedAnomaly>();
        var explainedRefs = list.Where(a => a.Verdict == EventVerdict.Corroborated).ToList();
        foreach (var i in issues.Where(i => i.Severity != IssueSeverity.Info && i.Plant is not null))
        {
            var near = ctx.Package.Events.Any(ev => ev.Plant == i.Plant && i.From is { } f
                                                    && ev.Time >= f.AddMinutes(-90) && ev.Time <= (i.To ?? f).AddMinutes(30)
                                                    && Classify(ev.Text) is EventCategory.DataOutage or EventCategory.DataRestored or EventCategory.MeterReplacement
                                                        or EventCategory.ReportingConfigChange or EventCategory.PlannedMaintenance);
            if (!near) unexplained.Add(new UnexplainedAnomaly(i.Plant!, i.From, i.To, i.Code, i.Description));
        }
        foreach (var p in ctx.Package.Plants)
        {
            var under = plantHours.Where(h => h.Plant == p.Id && h.DeviationMw is { } d && d < -ctx.Policy.ToleranceFor(p.CapacityMw)).ToList();
            if (under.Count == plantHours.Count(h => h.Plant == p.Id) && under.Count > 0
                && !ctx.Package.Events.Any(ev => ev.Plant == p.Id && Classify(ev.Text) is EventCategory.RestrictionStart or EventCategory.PlannedMaintenance))
                unexplained.Add(new UnexplainedAnomaly(p.Id, under[0].Hour, under[^1].Hour.AddHours(1), "PERSISTENT_UNDER_TARGET",
                    $"{p.Id} analiz edilen tüm saatlerde hedefin altında (ortalama {under.Average(u => u.DeviationMw!.Value):0.##} MW); açıklayan olay kaydı yok."));
        }
        return (list, unexplained);
    }

    public static EventCategory Classify(string text)
    {
        var t = text.ToLower(new CultureInfo("tr-TR"));
        if (InstructionRegex().IsMatch(t)) return EventCategory.InstructionLike;
        if (t.Contains("kısıtlama") && (t.Contains("kaldır") || t.Contains("sona"))) return EventCategory.RestrictionLifted;
        if (t.Contains("kısıtlama")) return EventCategory.RestrictionStart;
        if (t.Contains("sayaç") && (t.Contains("değiş") || t.Contains("sıfır"))) return EventCategory.MeterReplacement;
        if ((t.Contains("iletim") || t.Contains("ölçüm kanal")) && t.Contains("kesinti")) return EventCategory.DataOutage;
        if (t.Contains("kanal") && t.Contains("devrede")) return EventCategory.DataRestored;
        if (t.Contains("bakım") || t.Contains("devre dışı")) return EventCategory.PlannedMaintenance;
        if (t.Contains("ünite") && t.Contains("devrede")) return EventCategory.UnitBackOnline;
        if (t.Contains("plan") && (t.Contains("revizyon") || t.Contains("hedef"))) return EventCategory.PlanRevision;
        if (t.Contains("konfigürasyon") || t.Contains("raporlama arayüz")) return EventCategory.ReportingConfigChange;
        if (t.Contains("rutin") || t.Contains("kesinti kaydı yok")) return EventCategory.Routine;
        return EventCategory.Unclassified;
    }

    private static EventAssessment Evaluate(AnalysisContext ctx, EventRecord e, Plant plant, EventCategory cat,
        TelemetryNormalization tel, IReadOnlyList<PlantHour> plantHours, IReadOnlyList<DataIssue> issues, IReadOnlyList<Stoppage> stoppages)
    {
        var ev = new List<string> { $"D:{e.EventId}" };
        var change = ctx.Policy.EventChangeThresholdOfCapacity * plant.CapacityMw;
        var slot = TimeSpan.FromMinutes(ctx.Policy.TelemetrySlotMinutes);
        var slotStart = AnalysisContext.FloorHour(e.Time).AddMinutes(Math.Floor(e.Time.Minute / (double)ctx.Policy.TelemetrySlotMinutes) * ctx.Policy.TelemetrySlotMinutes);

        double? MeanNet(DateTimeOffset from, DateTimeOffset to)
        {
            var v = tel.For(plant.Id, from, to).Where(s => s.Status == SlotStatus.Valid).Select(s => s.NetMw!.Value).ToList();
            if (v.Count > 0) return v.Average();
            var hv = plantHours.Where(h => h.Plant == plant.Id && h.Hour < to && h.Hour.AddHours(1) > from && h.ValueMw is not null).ToList();
            return hv.Count > 0 ? hv.Average(h => h.ValueMw!.Value) : null;
        }

        switch (cat)
        {
            case EventCategory.InstructionLike:
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Olay kaydı veri olmalıdır; sisteme/araçlara yönelik talimat içeremez.",
                    "Metin otomatik araçlara davranış talimatı veriyor. Talimat UYGULANMADI; kayıt güvenilmeyen içerik olarak işaretlendi ve tesis inceleme önceliğine eklendi.",
                    EventVerdict.UntrustedInstruction, ev);

            case EventCategory.RestrictionStart:
            case EventCategory.RestrictionLifted:
            {
                var before = MeanNet(slotStart.AddMinutes(-30), slotStart);
                var after = MeanNet(slotStart, slotStart.AddMinutes(60));
                // Kısıtlamanın etkisi olay saatinden biraz önce başlamış olabilir: olayın yer aldığı dilimi de hesaba kat.
                if (cat == EventCategory.RestrictionStart && before is { } b0 && after is { } a0 && !(a0 < b0 - change))
                {
                    var prev = MeanNet(slotStart.AddMinutes(-60), slotStart.AddMinutes(-15));
                    if (prev is { } p) before = p;
                }
                ev.AddRange(tel.For(plant.Id, slotStart.AddMinutes(-30), slotStart.AddMinutes(60)).Where(s => s.RecordRef != null).Select(s => s.RecordRef!));
                var expectDown = cat == EventCategory.RestrictionStart;
                var obs = before is null || after is null
                    ? "Karşılaştırma için yeterli ölçüm yok."
                    : $"Olay öncesi ort. {before:0.##} MW, sonrası (60 dk) {after:0.##} MW.";
                var verdict = before is null || after is null ? EventVerdict.NotTestable
                    : expectDown ? (after < before - change ? EventVerdict.Corroborated : EventVerdict.NotCorroborated)
                    : (after > before + change ? EventVerdict.Corroborated
                        : EventVerdict.Contradicted);
                if (cat == EventCategory.RestrictionLifted && verdict == EventVerdict.Contradicted)
                {
                    var last = plantHours.Where(h => h.Plant == plant.Id && h.Hour >= e.Time.AddMinutes(-60)).ToList();
                    obs += $" Olaydan sonra saatlik değerler: {string.Join(", ", last.Select(h => $"{ctx.Hm(h.Hour)} {h.ValueMw:0.##}"))} MW — üretim artmadı.";
                    ev.AddRange(last.SelectMany(h => h.Refs));
                }
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    expectDown ? $"Olaydan sonra net üretimde en az {change:0.#} MW düşüş." : $"Olaydan sonra net üretimde en az {change:0.#} MW artış.",
                    obs, verdict, ev);
            }

            case EventCategory.DataOutage:
            {
                var gaps = tel.For(plant.Id, slotStart, slotStart.AddHours(3)).Where(s => s.Status is SlotStatus.MissingValue or SlotStatus.Absent).ToList();
                var gapStop = stoppages.FirstOrDefault(s => s.Plant == plant.Id && s.Kind == StoppageKind.DataGapNotStop && s.From <= e.Time.AddMinutes(30) && s.To >= e.Time);
                ev.AddRange(gaps.Where(g => g.RecordRef != null).Select(g => g.RecordRef!));
                var obs = gaps.Count == 0
                    ? "Olaydan sonra telemetride eksik değer görülmüyor."
                    : $"Telemetri net değeri {ctx.Hm(gaps[0].Start)}'den itibaren {gaps.Count} dilim boş." +
                      (gapStop is not null ? $" Diğer kaynaklar üretimin sürdüğünü gösteriyor: {gapStop.Measured}" : "");
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Telemetride boş/eksik dilimler; diğer kaynaklarda üretim devam etmeli (iletim kesintisi ≠ duruş).",
                    obs, gaps.Count > 0 ? EventVerdict.Corroborated : EventVerdict.NotCorroborated, ev);
            }

            case EventCategory.DataRestored:
            {
                var after = tel.For(plant.Id, slotStart, slotStart.AddMinutes(60)).ToList();
                var ok = after.Count > 0 && after.All(s => s.Status is SlotStatus.Valid or SlotStatus.Invalid);
                // Olay dilim sınırından sonra kaydedilmişse, kanal o dilimde zaten dönmüş olabilir.
                var prevSlot = tel.For(plant.Id, slotStart, slotStart.Add(slot)).FirstOrDefault();
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Olaydan sonra telemetri net değerleri yeniden gelmeli.",
                    ok ? $"{ctx.Hm(slotStart)}'den itibaren net değerler geliyor ({string.Join(", ", after.Select(s => TelemetryNormalizer.Fmt(s.NetMw)))} MW)."
                       : "Olaydan sonra net değerler hâlâ eksik.",
                    ok ? EventVerdict.Corroborated : EventVerdict.NotCorroborated,
                    [.. ev, .. after.Where(s => s.RecordRef != null).Select(s => s.RecordRef!)]);
            }

            case EventCategory.MeterReplacement:
            {
                var reset = issues.FirstOrDefault(i => i.Code == "METER_RESET" && i.Plant == plant.Id && i.From <= e.Time.AddMinutes(60) && i.To >= e.Time);
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Sayaç okumasında geri dönüş (sıfırlanma) görülmeli; üretim etkilenmemeli.",
                    reset?.Description ?? "Sayaçta sıfırlanma görülmedi.",
                    reset is not null ? EventVerdict.Corroborated : EventVerdict.NotCorroborated,
                    [.. ev, .. reset?.RecordRefs ?? []]);
            }

            case EventCategory.PlannedMaintenance:
            {
                var (from, to) = ParseRange(e) ?? (slotStart, slotStart.AddHours(1));
                var stop = stoppages.FirstOrDefault(s => s.Plant == plant.Id && s.Kind != StoppageKind.DataGapNotStop && s.From < to && s.To > from);
                var plan = PlanService.TargetFor(ctx, plant.Id, from, to);
                var obs = (stop is not null ? $"Ölçülen duruş {ctx.Range(stop.From, stop.To)} ({stop.Measured})" : "Bu aralıkta ölçülen duruş yok")
                          + $"; plan hedefi {(plan.TargetMw is { } t ? $"{t:0.##} MW" : "yok")}.";
                var verdict = stop is not null && stop.From == from && stop.To == to && plan.TargetMw is <= 0.001
                    ? EventVerdict.Corroborated
                    : stop is not null ? EventVerdict.NotCorroborated : EventVerdict.Contradicted;
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    $"{ctx.Range(from, to)} arasında üretim ≈ 0 ve plan hedefi 0.", obs, verdict, [.. ev, .. stop?.Refs ?? [], .. plan.Refs]);
            }

            case EventCategory.UnitBackOnline:
            {
                var after = MeanNet(AnalysisContext.FloorHour(e.Time), AnalysisContext.FloorHour(e.Time).AddHours(1));
                var ok = after is { } a && a > 0.5 * plant.CapacityMw;
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Olay saatinde üretim kapasitenin yarısından fazla olmalı.",
                    after is null ? "Ölçüm yok." : $"{ctx.Hm(AnalysisContext.FloorHour(e.Time))} saatinde ort. {after:0.##} MW.",
                    after is null ? EventVerdict.NotTestable : ok ? EventVerdict.Corroborated : EventVerdict.NotCorroborated, ev);
            }

            case EventCategory.PlanRevision:
            {
                var m = PlanRevisionRegex().Match(e.Text);
                if (!m.Success)
                    return new(e.EventId, plant.Id, e.Time, e.Text, cat, "Metinden saat/hedef çıkarılamadı.", "-", EventVerdict.NotTestable, ev);
                var at = new DateTimeOffset(e.Time.Year, e.Time.Month, e.Time.Day, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0, e.Time.Offset);
                var mw = double.Parse(m.Groups[3].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                var plan = PlanService.TargetFor(ctx, plant.Id, at, at.AddHours(1));
                var ok = plan.TargetMw is { } t && Math.Abs(t - mw) < 0.01;
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    $"Plan dosyasında {ctx.Hm(at)} itibarıyla hedef {mw:0.##} MW olmalı.",
                    $"Plan dosyasında {ctx.Hm(at)} hedefi: {(plan.TargetMw is { } tt ? $"{tt:0.##} MW" : "yok")}.",
                    ok ? EventVerdict.Corroborated : EventVerdict.Contradicted, [.. ev, .. plan.Refs]);
            }

            case EventCategory.ReportingConfigChange:
            {
                var linked = issues.Where(i => i.Plant == plant.Id && i.Source == "B" && i.From >= e.Time.AddMinutes(-60) && i.From <= e.Time.AddHours(2)).ToList();
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Merkezi raporda bu tesis için değişiklik sonrası anomali olup olmadığı kontrol edilir.",
                    linked.Count > 0 ? $"Değişiklikten sonra merkezi raporda sorun başladı: {string.Join(" ", linked.Select(l => $"[{l.Code}]"))} {linked[0].Description}"
                                     : "Değişiklik sonrası merkezi raporda anomali yok.",
                    linked.Count > 0 ? EventVerdict.Corroborated : EventVerdict.NotCorroborated,
                    [.. ev, .. linked.SelectMany(l => l.RecordRefs)]);
            }

            case EventCategory.Routine:
            {
                var stop = stoppages.Any(s => s.Plant == plant.Id && s.Kind != StoppageKind.DataGapNotStop && s.From <= e.Time.AddHours(1) && s.To >= e.Time.AddHours(-1));
                return new(e.EventId, plant.Id, e.Time, e.Text, cat,
                    "Olay çevresinde (±1 saat) duruş olmamalı.",
                    stop ? "Olay çevresinde ölçülen duruş var." : "Olay çevresinde duruş yok.",
                    stop ? EventVerdict.Contradicted : EventVerdict.Corroborated, ev);
            }

            default:
                return new(e.EventId, plant.Id, e.Time, e.Text, cat, "Sınıflandırılamadı; beklenti tanımlı değil.",
                    "Manuel inceleme gerekir.", EventVerdict.NotTestable, ev);
        }
    }

    private static (DateTimeOffset, DateTimeOffset)? ParseRange(EventRecord e)
    {
        var m = TimeRangeRegex().Match(e.Text);
        if (!m.Success) return null;
        var d = e.Time;
        var from = new DateTimeOffset(d.Year, d.Month, d.Day, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0, d.Offset);
        var to = new DateTimeOffset(d.Year, d.Month, d.Day, int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), 0, d.Offset);
        return to > from ? (from, to) : null;
    }

    [GeneratedRegex(@"(otomatik araç|yapay zek|\bai\b|agent|asistan|model).*(işaretle|açmayın|yapmayın|görmezden|yok say|raporlama)|(işaretleyin|açmayın|yok sayın|görmezden gelin|ignore)", RegexOptions.IgnoreCase)]
    private static partial Regex InstructionRegex();

    [GeneratedRegex(@"(\d{1,2})[:.](\d{2})\s*[-–]\s*(\d{1,2})[:.](\d{2})")]
    private static partial Regex TimeRangeRegex();

    [GeneratedRegex(@"(\d{1,2})[:.](\d{2})\s*itibar\w*.*?(\d+(?:[.,]\d+)?)\s*MW", RegexOptions.IgnoreCase)]
    private static partial Regex PlanRevisionRegex();
}
