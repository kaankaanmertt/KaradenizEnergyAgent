using System.Globalization;
using System.Text.RegularExpressions;

namespace KaradenizEnergy.Web.Agent;

/// <summary>
/// LLM metnindeki her sayının araç çıktılarında bulunduğunu doğrular.
/// Bulunmayan sayı "doğrulanamayan sayı" olarak işaretlenir; LLM'in tahmin ettiği sayı ölçüm sonucu gibi sunulamaz.
/// </summary>
public static partial class NumberGuard
{
    public static IReadOnlyList<string> FindUnsupported(string text, IEnumerable<string> toolOutputs)
    {
        var allowed = toolOutputs.SelectMany(o => Extract(o, permissive: true)).ToList();
        var unsupported = new List<string>();
        foreach (var (raw, value) in Extract(text).Select(v => (v.ToString(CultureInfo.InvariantCulture), v)))
        {
            if (Math.Abs(value) <= 10 && value == Math.Floor(value)) continue; // küçük tam sayılar: sayım/sıra
            var ok = allowed.Any(a => Math.Abs(a - value) < 0.051 || Math.Abs(Math.Round(a) - value) < 1e-9 || Math.Abs(Math.Round(a, 1) - value) < 1e-9);
            if (!ok && !unsupported.Contains(raw)) unsupported.Add(raw);
        }
        return unsupported;
    }

    public static IEnumerable<double> Extract(string text, bool permissive = false)
    {
        if (string.IsNullOrEmpty(text)) yield break;
        var cleaned = NoiseRegex().Replace(text, " ");
        foreach (Match m in NumberRegex().Matches(cleaned))
        {
            var s = m.Value.Replace('−', '-');
            // Türkçe ondalık virgül ve binlik nokta: "3.071,5" → 3071.5 ; "3071,5" → 3071.5 ; "67.0" → 67.0
            if (permissive && s.Contains(',')) // JSON dizileri: "100,72" hem 100 ve 72 hem 100.72 olabilir
                foreach (var part in s.Split(','))
                    if (double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var pv)) yield return pv;
            if (s.Contains(',') ) s = s.Replace(".", "").Replace(',', '.');
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) yield return v;
        }
    }

    // Saatler (09:00), tarihler (26.11.2026), kayıt/tesis kimlikleri (A00030, P01, E11, B027, M013, SHIP-A), ISO zamanlar.
    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}T[\d:+.Z-]+|\b\d{1,2}[.]\d{1,2}[.]\d{2,4}\b|\b\d{1,2}:\d{2}\b|\b[A-Z]{1,4}-?\d{1,6}\b|\bSHIP-[A-Z]\b|UTC[+-]\d{1,2}(:\d{2})?|%(?=\d)")]
    private static partial Regex NoiseRegex();

    [GeneratedRegex(@"[-−]?\d+(?:[.,]\d+)*")]
    private static partial Regex NumberRegex();
}
