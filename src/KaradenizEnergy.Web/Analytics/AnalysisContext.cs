using KaradenizEnergy.Web.Data;
using KaradenizEnergy.Web.Domain;
using KaradenizEnergy.Web.Policy;

namespace KaradenizEnergy.Web.Analytics;

/// <summary>
/// Bir analiz koşusunun sabitleri: veri, politika, "bilgi anı" (as-of) ve raporlama saat dilimi.
/// Aynı bağlamla aynı sonuç üretilir (deterministik).
/// </summary>
public sealed class AnalysisContext
{
    public DataPackage Package { get; }
    public TrustPolicy Policy { get; }
    /// <summary>Bu ana kadar merkeze ulaşmış veri kullanılır. Geç düzeltmeler bu ana göre uygulanır.</summary>
    public DateTimeOffset AsOf { get; }
    /// <summary>Ortak raporlama saati (veride +03:00). Tesisin yerel saati değildir.</summary>
    public TimeSpan ReportingOffset { get; }
    public DateTimeOffset WindowStart { get; }
    public DateTimeOffset WindowEnd { get; }
    public IReadOnlyList<DateTimeOffset> Hours { get; }

    public AnalysisContext(DataPackage package, TrustPolicy policy, DateTimeOffset? asOf = null)
    {
        Package = package;
        Policy = policy;

        ReportingOffset = package.Plan.FirstOrDefault()?.ValidFrom.Offset
                          ?? package.Telemetry.FirstOrDefault()?.IntervalStart.Offset
                          ?? TimeSpan.Zero;

        // Analiz penceresi: planın kapsadığı aralık; plan yoksa telemetrinin kapsadığı aralık.
        if (package.Plan.Count > 0)
        {
            WindowStart = package.Plan.Min(p => p.ValidFrom);
            WindowEnd = package.Plan.Max(p => p.ValidTo);
        }
        else if (package.Telemetry.Count > 0)
        {
            WindowStart = FloorHour(package.Telemetry.Min(t => t.IntervalStart));
            WindowEnd = CeilHour(package.Telemetry.Max(t => t.IntervalStart).AddMinutes(policy.TelemetrySlotMinutes));
        }
        else
        {
            WindowStart = WindowEnd = DateTimeOffset.MinValue;
        }
        WindowStart = WindowStart.ToOffset(ReportingOffset);
        WindowEnd = WindowEnd.ToOffset(ReportingOffset);

        // As-of verilmezse: telemetrinin merkeze en son ulaştığı an (veri paketinin "şimdi"si).
        AsOf = (asOf ?? (package.Telemetry.Count > 0 ? package.Telemetry.Max(t => t.IngestedAt) : WindowEnd))
            .ToOffset(ReportingOffset);

        var hours = new List<DateTimeOffset>();
        for (var h = WindowStart; h < WindowEnd; h = h.AddHours(1)) hours.Add(h);
        Hours = hours;
    }

    public string UtcLabel => $"UTC{(ReportingOffset < TimeSpan.Zero ? "-" : "+")}{ReportingOffset:hh\\:mm}";

    public DateTimeOffset Local(DateTimeOffset t) => t.ToOffset(ReportingOffset);

    public string Hm(DateTimeOffset t) => Local(t).ToString("HH:mm");

    public string Range(DateTimeOffset from, DateTimeOffset to) => $"{Hm(from)}–{Hm(to)}";

    public static DateTimeOffset FloorHour(DateTimeOffset t) =>
        new(t.Year, t.Month, t.Day, t.Hour, 0, 0, t.Offset);

    public static DateTimeOffset CeilHour(DateTimeOffset t) =>
        t.Minute == 0 && t.Second == 0 ? t : FloorHour(t).AddHours(1);

    public IEnumerable<DateTimeOffset> SlotsIn(DateTimeOffset from, DateTimeOffset to)
    {
        for (var s = from; s < to; s = s.AddMinutes(Policy.TelemetrySlotMinutes)) yield return s;
    }
}

/// <summary>Ardışık zaman dilimlerini aralıklara toplar (sorun raporlarını okunur tutmak için).</summary>
public static class TimeRanges
{
    public static List<(DateTimeOffset From, DateTimeOffset To, List<T> Items)> Group<T>(
        IEnumerable<T> items, Func<T, DateTimeOffset> start, TimeSpan step)
    {
        var result = new List<(DateTimeOffset, DateTimeOffset, List<T>)>();
        foreach (var item in items.OrderBy(start))
        {
            var s = start(item);
            if (result.Count > 0 && result[^1].Item2 == s)
            {
                var last = result[^1];
                last.Item3.Add(item);
                result[^1] = (last.Item1, s + step, last.Item3);
            }
            else result.Add((s, s + step, [item]));
        }
        return result;
    }
}
