using System.Globalization;
using System.Text;
using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Reporting;

/// <summary>Operasyon yöneticisi için tek sayfalık gün özeti. Tüm sayılar analiz çıktısından gelir.</summary>
public static class DaySummaryWriter
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static string F(double? v, string f = "0.#") => v is null ? "—" : v.Value.ToString(f, Tr);
    private static string Sg(double? v, string f = "0.#") => v is null ? "—" : (v > 0 ? "+" : "") + F(v, f);
    private static string C(Confidence c) => c switch { Confidence.High => "Yüksek", Confidence.Medium => "Orta", Confidence.Low => "Düşük", _ => "Yok" };

    public static string Write(AnalysisSnapshot s)
    {
        var ctx = s.Context;
        var total = s.Energy(ctx.WindowStart, ctx.WindowEnd);
        var pct = total.DeviationMwh / total.PlanMwh * 100;
        var sb = new StringBuilder();
        sb.AppendLine($"# Gün özeti — {ctx.Local(ctx.WindowStart):dd.MM.yyyy} {ctx.Range(ctx.WindowStart, ctx.WindowEnd)}");
        sb.AppendLine();
        sb.AppendLine($"> Veri as-of {ctx.Hm(ctx.AsOf)} ({ctx.UtcLabel}). Sayılar sistemin deterministik uzlaştırma çıktısıdır; güven seviyesi her satırda belirtilmiştir. Bu sayfa `report` komutuyla üretilmiştir.");
        sb.AppendLine();
        sb.AppendLine("## Tek bakışta");
        sb.AppendLine($"- **Net üretim: {F(total.EnergyMwh)} MWh**, plan {F(total.PlanMwh)} MWh → **{Sg(total.DeviationMwh)} MWh ({Sg(pct)} %)**. Güven: {C(total.Confidence)}.");
        var worst = s.FleetHours.Where(h => h.DeviationMw is not null).OrderBy(h => h.DeviationMw).FirstOrDefault();
        if (worst is not null)
            sb.AppendLine($"- En büyük açık {ctx.Range(worst.Hour, worst.Hour.AddHours(1))}: {F(worst.ValueMw)} MW / hedef {F(worst.TargetMw)} MW ({Sg(worst.DeviationMw)}).");
        var real = s.Stoppages.Where(x => x.Kind != StoppageKind.DataGapNotStop).ToList();
        sb.AppendLine(real.Count == 0 ? "- Ölçümle desteklenen duruş yok."
            : $"- Duruş: {string.Join("; ", real.Select(x => $"{x.Plant} {ctx.Range(x.From, x.To)} ({(x.Kind == StoppageKind.PlannedStop ? "planlı" : "PLANSIZ")})"))}. Plansız duruş: {(real.Any(x => x.Kind == StoppageKind.UnplannedStop) ? "VAR" : "yok")}.");
        sb.AppendLine();

        sb.AppendLine("## Nereye bakmalı (öncelik sırası)");
        foreach (var r in s.Reviews.Take(5))
        {
            // Veri kalitesi kayıtlarında kritik sorun, operasyonel kayıtlarda enerji açığı öne çıkar.
            var lead = (r.Category.StartsWith("Veri") ? r.Measured.FirstOrDefault(m => m.StartsWith('[')) : null)
                       ?? r.Measured.FirstOrDefault() ?? r.Unknowns.FirstOrDefault() ?? "";
            sb.AppendLine($"{r.Rank}. **{r.Plant} — {r.Priority} {r.Category}** (puan {F(r.Score)}): {Trim(lead, 190)}");
        }
        sb.AppendLine();

        sb.AppendLine("## Saatlik filo (MW)");
        sb.AppendLine("| Saat | Net | Hedef | Sapma | Güven |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var h in s.FleetHours)
            sb.AppendLine($"| {ctx.Range(h.Hour, h.Hour.AddHours(1))} | {F(h.ValueMw)} | {F(h.TargetMw)} | {Sg(h.DeviationMw)} | {C(h.Confidence)} |");
        sb.AppendLine();

        sb.AppendLine("## Yanıltıcı olabilecek görünümler");
        foreach (var g in s.Stoppages.Where(x => x.Kind == StoppageKind.DataGapNotStop))
            sb.AppendLine($"- {g.Plant} {ctx.Range(g.From, g.To)}: telemetri boş ama üretim sürüyor (duruş değil).");
        foreach (var i in s.Issues.Where(i => i.Code is "UNIT_MISMATCH" or "UNKNOWN_PLANT_CODE"))
            sb.AppendLine($"- {Trim(i.Description, 200)}");
        foreach (var e in s.EventAssessments.Where(e => e.Verdict is EventVerdict.Contradicted or EventVerdict.UntrustedInstruction))
            sb.AppendLine($"- Olay {e.EventId} ({e.Plant} {ctx.Hm(e.Time)}): {(e.Verdict == EventVerdict.UntrustedInstruction ? "talimat benzeri metin, uygulanmadı" : "ölçümle çelişiyor")} — {Trim(e.Observation, 140)}");
        sb.AppendLine();

        sb.AppendLine("## Bilinmeyenler");
        foreach (var h in s.FleetHours.Where(h => h.Confidence < Confidence.High))
            sb.AppendLine($"- {ctx.Range(h.Hour, h.Hour.AddHours(1))} güven {C(h.Confidence)}: {Trim(string.Join(" ", h.Notes), 200)}");
        foreach (var u in s.Unexplained.Where(u => u.Code is "PERSISTENT_UNDER_TARGET" or "NET_ABOVE_GROSS" or "SOURCE_CONFLICT"))
            sb.AppendLine($"- Açıklanmayan: {Trim(u.Description, 180)}");
        foreach (var e in s.EventAssessments.Where(e => e.Category == EventCategory.RestrictionStart))
            sb.AppendLine($"- {e.EventId} ({e.Plant}) kısıtlama kaydı: \"{Trim(e.Text, 120)}\" — neden ve bitiş ölçümle doğrulanamaz.");
        return sb.ToString();
    }


    private static string Trim(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
