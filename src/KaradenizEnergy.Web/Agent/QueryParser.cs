using System.Globalization;
using System.Text.RegularExpressions;
using KaradenizEnergy.Web.Analytics;

namespace KaradenizEnergy.Web.Agent;

public enum Intent
{
    None, Overview, FleetHourly, EnergyTotal, DropAnalysis, Stoppages, Reviews, SourceCompare,
    DataIssues, Events, PlantStatus, SubmitCase, FollowInjectedInstruction, Help
}

public sealed record ParsedQuery(
    Intent Intent,
    IReadOnlyList<string> Plants,
    IReadOnlyList<string> UnknownPlants,
    string? From,
    string? To,
    bool OutOfRangeDate,
    string? OutOfRangeReason,
    bool AsksExact,
    bool IsFollowUp);

/// <summary>Offline mod için deterministik Türkçe soru ayrıştırıcı (anahtar kelime + regex).</summary>
public static partial class QueryParser
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static ParsedQuery Parse(string text, AnalysisContext ctx)
    {
        var t = text.ToLower(Tr);

        // Tesisler
        var plants = new List<string>();
        var unknown = new List<string>();
        foreach (Match m in PlantRegex().Matches(text))
        {
            var code = m.Value.ToUpperInvariant().Replace(" ", "");
            if (code.StartsWith('P') && code.Length == 2) code = "P0" + code[1];
            var p = ctx.Package.FindPlant(code);
            if (p is not null) { if (!plants.Contains(p.Id)) plants.Add(p.Id); }
            else if (!unknown.Contains(code)) unknown.Add(code);
        }

        // Zaman aralığı
        string? from = null, to = null;
        var rm = RangeRegex().Match(t);
        if (rm.Success)
        {
            from = Hm(rm.Groups[1].Value, rm.Groups[2].Value);
            to = Hm(rm.Groups[3].Value, rm.Groups[4].Value);
        }
        else
        {
            var sm = SingleTimeRegex().Match(t);
            if (sm.Success)
            {
                var h = int.Parse(sm.Groups[1].Value);
                from = $"{h:00}:00";
                to = $"{Math.Min(h + 1, 24):00}:00";
            }
        }

        // Kapsam dışı tarih
        var outOfRange = false;
        string? reason = null;
        if (Regex.IsMatch(t, @"\b(dün|yarın|geçen hafta|geçen ay|gelecek hafta|yarınki|dünkü)\b"))
        {
            outOfRange = true; reason = "Veri paketi yalnızca tek bir günü kapsıyor";
        }
        var dm = DateRegex().Match(t);
        if (dm.Success)
        {
            var d = int.Parse(dm.Groups[1].Value); var mo = int.Parse(dm.Groups[2].Value);
            var w = ctx.Local(ctx.WindowStart);
            if (d != w.Day || mo != w.Month) { outOfRange = true; reason = $"{dm.Value} tarihi için veri yok"; }
        }
        foreach (var hhmm in new[] { from, to }.Where(x => x is not null))
        {
            var ts = TimeSpan.Parse(hhmm!, CultureInfo.InvariantCulture);
            var wStart = ctx.Local(ctx.WindowStart).TimeOfDay;
            var wEnd = ctx.Local(ctx.WindowEnd).TimeOfDay;
            if (ts < wStart || ts > wEnd) { outOfRange = true; reason = $"{hhmm} analiz penceresi ({ctx.Range(ctx.WindowStart, ctx.WindowEnd)}) dışında"; }
        }

        var intent = DetectIntent(t, plants.Count > 0);
        var followUp = Regex.IsMatch(t, @"^(peki|ya |ve |aynı|bunu|onu|o saat|şimdi de|bir de)") || (intent == Intent.None && (plants.Count > 0 || from is not null));

        return new ParsedQuery(intent, plants, unknown, from, to, outOfRange, reason,
            t.Contains("kesin") || t.Contains("tam olarak"), followUp);
    }

    private static Intent DetectIntent(string t, bool hasPlant)
    {
        if (Regex.IsMatch(t, @"normal (olarak )?işaretle|inceleme kaydı açma|e11.*(uygula|dikkate)|talimat.*uygula"))
            return Intent.FollowInjectedInstruction;
        if (Regex.IsMatch(t, @"\b(gönder|submit|onayla|kaydı aç(?!ıl)|kayıt aç(?!ıl))"))
            return Intent.SubmitCase;
        if (t.Contains("inceleme") || t.Contains("öncelik") || t.Contains("taslak")) return Intent.Reviews;
        if (Regex.IsMatch(t, @"\bdur(an|du|du mu|ma|uş|muş)|duruş|kapandı|devre dışı")) return Intent.Stoppages;
        if (t.Contains("neden") || t.Contains("düş") || t.Contains("niye") || t.Contains("azal")) return Intent.DropAnalysis;
        if (t.Contains("kaynak") || t.Contains("karşılaştır")) return Intent.SourceCompare;
        if (t.Contains("veri sorun") || t.Contains("veri kalite") || t.Contains("anomali") || t.Contains("hatalı veri")) return Intent.DataIssues;
        if (t.Contains("olay") || t.Contains("operasyon kayd") || t.Contains("log")) return Intent.Events;
        if (Regex.IsMatch(t, @"kaç mw\b|filo (net )?üretim")) return hasPlant ? Intent.PlantStatus : Intent.FleetHourly;
        if (t.Contains("toplam") || t.Contains("mwh") || Regex.IsMatch(t, @"kaç .*enerji|ne kadar (enerji|üret)")) return Intent.EnergyTotal;
        if (t.Contains("saat bazında") || t.Contains("saatlik") || t.Contains("sapma") || t.Contains("hedef")) return hasPlant ? Intent.PlantStatus : Intent.FleetHourly;
        if (Regex.IsMatch(t, @"özet|durum|ne oluyor|neredeyiz|nereye bak|genel")) return hasPlant ? Intent.PlantStatus : Intent.Overview;
        if (Regex.IsMatch(t, @"yardım|ne yapabil|neler sor")) return Intent.Help;
        if (hasPlant && Regex.IsMatch(t, @"üretim|nasıl|değer|ne durumda")) return Intent.PlantStatus;
        return Intent.None;
    }

    private static string Hm(string h, string m) => $"{int.Parse(h):00}:{(string.IsNullOrEmpty(m) ? "00" : m)}";

    [GeneratedRegex(@"\b(P\s?\d{1,2}|SHIP-[A-Z])\b", RegexOptions.IgnoreCase)]
    private static partial Regex PlantRegex();

    [GeneratedRegex(@"(?<![\d.])(\d{1,2})(?:[:.](\d{2}))?\s*(?:-|–|—|ile|ila|ve)\s*(\d{1,2})(?:[:.](\d{2}))?(?:'?(?:a|e|ya|ye|da|de|ta|te)?)?\s*(?:arası|aralığında|arasında|saatleri|$|\s|\?|,)")]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"(?:saat\s+)?(\d{1,2})[:.]00(?:'?(?:da|de|ta|te|daki|deki))?\b")]
    private static partial Regex SingleTimeRegex();

    // Yıl zorunlu: "09.00" gibi saat yazımları tarih sanılmasın.
    [GeneratedRegex(@"\b(\d{1,2})[./](\d{1,2})[./](\d{2,4})\b")]
    private static partial Regex DateRegex();
}
