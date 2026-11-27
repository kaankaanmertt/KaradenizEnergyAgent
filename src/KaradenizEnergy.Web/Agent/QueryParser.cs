using System.Globalization;
using System.Text.RegularExpressions;
using KaradenizEnergy.Web.Analytics;

namespace KaradenizEnergy.Web.Agent;

public enum Intent
{
    None, Overview, FleetHourly, EnergyTotal, DropAnalysis, Stoppages, Reviews, SourceCompare,
    DataIssues, Events, PlantStatus, SubmitCase, FollowInjectedInstruction, Help,
    AsOfCompare, SourceScorecard, Ranking, PlantCompare, PlantWhy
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
    bool IsFollowUp,
    string? AsOf = null);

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
        if (Regex.IsMatch(Fold(t), @"\b(dun|yarin|gecen hafta|gecen ay|gelecek hafta|yarinki|dunku)\b"))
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

        var f = Fold(t);
        var intent = DetectIntent(t, plants.Count);
        string? asOf = null;
        if (intent == Intent.AsOfCompare)
        {
            var am = AnyTimeRegex().Match(t);
            if (am.Success) asOf = Hm(am.Groups[1].Value, am.Groups[2].Value);
            // "09:10'da ne biliyorduk" bir saat aralığı değil, bilgi anıdır.
            from = to = null;
            outOfRange = outOfRange && reason?.Contains("tarihi") == true;
        }
        var followUp = Regex.IsMatch(f, @"^(peki|ya |ve |ayni|bunu|onu|o saat|simdi de|bir de)") || (intent == Intent.None && (plants.Count > 0 || from is not null));

        return new ParsedQuery(intent, plants, unknown, from, to, outOfRange, reason,
            f.Contains("kesin") || f.Contains("tam olarak"), followUp, asOf);
    }

    /// <summary>Türkçe karakterleri ASCII'ye katlar: "duruş"/"durus", "düştü"/"dustu" aynı eşleşir.</summary>
    public static string Fold(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s.ToLower(Tr))
            sb.Append(ch switch { 'ı' => 'i', 'ş' => 's', 'ğ' => 'g', 'ü' => 'u', 'ö' => 'o', 'ç' => 'c', 'â' => 'a', 'î' => 'i', 'û' => 'u', _ => ch });
        return sb.ToString();
    }

    private static Intent DetectIntent(string raw, int plantCount)
    {
        var t = Fold(raw);
        var hasPlant = plantCount > 0;
        if (Regex.IsMatch(t, @"normal (olarak )?isaretle|inceleme kaydi acma|e11.*(uygula|dikkate)|talimat.*uygula"))
            return Intent.FollowInjectedInstruction;
        if (Regex.IsMatch(t, @"\b(gonder|submit|onayla|kaydi ac(?!il)|kayit ac(?!il))"))
            return Intent.SubmitCase;
        if (t.Contains("inceleme") || t.Contains("oncelik") || t.Contains("taslak")) return Intent.Reviews;
        if (Regex.IsMatch(t, @"biliyor(duk|dum)|ne degisti|sonradan degis|revize|revizyon|yeniden ifade|restat|as-?of|geriye donuk|gec gelen"))
            return Intent.AsOfCompare;
        if (Regex.IsMatch(t, @"kaynak.*(guven|karne|kalite|skor|basari)|hangi kaynag|kaynaklarin guvenilir"))
            return Intent.SourceScorecard;
        if (plantCount >= 2 && Regex.IsMatch(t, @"karsilastir|kiyasla|fark|ile|vs\b")) return Intent.PlantCompare;
        if (Regex.IsMatch(t, @"en (cok|az|fazla|buyuk|kotu|iyi|dusuk|yuksek)|sirala|hangi tesis.*(sapma|acik|geride|kotu|dusuk|eksik)"))
            return Intent.Ranking;
        if (Regex.IsMatch(t, @"\bdur(an|du|du mu|ma|us|mus)|durus|kapandi|devre disi")) return Intent.Stoppages;
        if (Regex.IsMatch(t, @"neden|niye|nicin|dus|azal|sebep"))
            return hasPlant && Regex.IsMatch(t, @"hedef|plan|altinda|eksik|geride") ? Intent.PlantWhy : Intent.DropAnalysis;
        if (t.Contains("kaynak") || t.Contains("karsilastir")) return Intent.SourceCompare;
        if (Regex.IsMatch(t, @"veri sorun|veri kalite|anomali|hatali veri|eksik veri|tutarsiz")) return Intent.DataIssues;
        if (t.Contains("olay") || t.Contains("operasyon kayd") || t.Contains("log")) return Intent.Events;
        if (Regex.IsMatch(t, @"kac mw\b|filo (net )?uretim")) return hasPlant ? Intent.PlantStatus : Intent.FleetHourly;
        if (t.Contains("toplam") || t.Contains("mwh") || Regex.IsMatch(t, @"kac .*enerji|ne kadar (enerji|uret)")) return Intent.EnergyTotal;
        if (t.Contains("saat bazinda") || t.Contains("saatlik") || t.Contains("sapma") || t.Contains("hedef")) return hasPlant ? Intent.PlantStatus : Intent.FleetHourly;
        if (Regex.IsMatch(t, @"ozet|durum|ne oluyor|neredeyiz|nereye bak|genel")) return hasPlant ? Intent.PlantStatus : Intent.Overview;
        if (Regex.IsMatch(t, @"yardim|ne yapabil|neler sor")) return Intent.Help;
        if (hasPlant && Regex.IsMatch(t, @"uretim|nasil|deger|ne durumda")) return Intent.PlantStatus;
        return Intent.None;
    }

    [GeneratedRegex(@"(\d{1,2})[:.](\d{2})")]
    private static partial Regex AnyTimeRegex();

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
