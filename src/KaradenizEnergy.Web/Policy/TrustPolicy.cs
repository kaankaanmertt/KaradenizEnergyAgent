namespace KaradenizEnergy.Web.Policy;

/// <summary>
/// Veri güven politikası parametreleri. Her alan docs/policy.md'deki bir karara karşılık gelir.
/// Değerler iş biriminden bilgi gelene kadar varsayımdır; konfigürasyondan değiştirilebilir.
/// </summary>
public sealed class TrustPolicy
{
    /// <summary>K2: İki kaynağın "uyumlu" sayılması için mutlak tolerans (MW).</summary>
    public double AbsoluteToleranceMw { get; init; } = 0.5;

    /// <summary>K2: Kapasiteye oranla tolerans. Uygulanan tolerans = max(mutlak, oran × kapasite).</summary>
    public double RelativeToleranceOfCapacity { get; init; } = 0.005;

    /// <summary>K4: Kapasitenin bu katını aşan değer fiziksel olarak şüphelidir ve hesaba alınmaz.</summary>
    public double MaxCapacityFactor { get; init; } = 1.10;

    /// <summary>K4: Net, brütü bu kadar aşarsa (MW) kayıt fiziksel olarak imkânsızdır.</summary>
    public double NetAboveGrossToleranceMw { get; init; } = 0.1;

    /// <summary>K4: İç tüketim olarak kabul edilen en düşük negatif net (kapasite oranı).</summary>
    public double MaxAuxConsumptionOfCapacity { get; init; } = 0.05;

    /// <summary>K3: Telemetri saatlik değeri ancak bu kapsama ile "tam" kaynak sayılır.</summary>
    public double FullCoverageThreshold { get; init; } = 1.0;

    /// <summary>K3: Bu kapsamanın altındaki kısmi telemetri hiç kullanılmaz.</summary>
    public double MinPartialCoverage { get; init; } = 0.5;

    /// <summary>K5: B'de birim hatası şüphesi: değer kapasitenin bu oranından küçük, diğer kaynak büyükse.</summary>
    public double UnitMismatchLowRatio { get; init; } = 0.02;

    /// <summary>K7: Duruş eşiği (kapasite oranı). Bunun altındaki üretim "durmuş" sayılır.</summary>
    public double StopThresholdOfCapacity { get; init; } = 0.02;

    /// <summary>K8: Olay doğrulamasında "anlamlı değişim" eşiği (kapasite oranı).</summary>
    public double EventChangeThresholdOfCapacity { get; init; } = 0.05;

    /// <summary>Telemetri aralık uzunluğu (dakika).</summary>
    public int TelemetrySlotMinutes { get; init; } = 15;

    public double ToleranceFor(double capacityMw) =>
        Math.Max(AbsoluteToleranceMw, RelativeToleranceOfCapacity * capacityMw);

    public int SlotsPerHour => 60 / TelemetrySlotMinutes;
}
