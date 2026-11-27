namespace KaradenizEnergy.Web.Domain;

/// <summary>Bağımsız veri kaynakları. Harf kodları veri paketindeki dosya adlarıyla eşleşir.</summary>
public enum SourceId
{
    Telemetry,      // A: saha telemetrisi, 15 dk, MW
    CentralReport,  // B: merkezi rapor, 1 saat, kW, UTC aralık sonu
    Plan,           // C: üretim planı
    Reference,      // C: tesis referansı
    Events,         // D: serbest metin operasyon kayıtları
    Meter           // E: ihracat sayacı, kümülatif MWh
}

public static class SourceLabels
{
    public static string Short(SourceId s) => s switch
    {
        SourceId.Telemetry => "A",
        SourceId.CentralReport => "B",
        SourceId.Plan => "C-plan",
        SourceId.Reference => "C-ref",
        SourceId.Events => "D",
        SourceId.Meter => "E",
        _ => s.ToString()
    };

    public static string Name(SourceId s) => s switch
    {
        SourceId.Telemetry => "Telemetri (A)",
        SourceId.CentralReport => "Merkezi rapor (B)",
        SourceId.Plan => "Plan (C)",
        SourceId.Reference => "Tesis referansı (C)",
        SourceId.Events => "Olay kayıtları (D)",
        SourceId.Meter => "İhracat sayacı (E)",
        _ => s.ToString()
    };
}

/// <summary>Bir sayının ne kadar savunulabilir olduğu.</summary>
public enum Confidence
{
    /// <summary>Değer verilemez: kaynak yok ya da kaynaklar uzlaşmıyor.</summary>
    None = 0,
    /// <summary>Tek kaynak ya da eksik kapsama; yön gösterir, rapora girmez.</summary>
    Low = 1,
    /// <summary>Çoğunluk uyumlu ama en az bir kaynak çelişiyor ya da varsayım içeriyor.</summary>
    Medium = 2,
    /// <summary>En az iki bağımsız, tam kapsamalı kaynak tolerans içinde uyumlu.</summary>
    High = 3
}

public enum IssueSeverity { Info, Warning, Critical }

public sealed record Plant(string Id, string BCode, double CapacityMw);

// ---- Ham kayıtlar (dosyadan okunduğu gibi; satır numarası izlenebilirlik için tutulur) ----

public sealed record TelemetryRecord(
    string RecordId, string Plant, DateTimeOffset IntervalStart,
    double? GrossMw, double? NetMw, DateTimeOffset IngestedAt, int LineNo);

public sealed record CentralReportRecord(
    string RecordId, string PlantCode, DateTimeOffset IntervalEndUtc,
    double? NetKw, string RawNet, int LineNo);

public sealed record PlanRecord(
    string Plant, DateTimeOffset ValidFrom, DateTimeOffset ValidTo, double TargetNetMw, int LineNo);

public sealed record EventRecord(string EventId, DateTimeOffset Time, string Plant, string Text, int LineNo);

public sealed record MeterReading(string ReadingId, string Plant, DateTimeOffset ReadingTime, double CounterMwh, int LineNo);

/// <summary>Tespit edilen veri sorunu. Kod sabittir; testler ve politika kodla eşleşir.</summary>
public sealed record DataIssue(
    string Code,
    IssueSeverity Severity,
    string Source,
    string? Plant,
    DateTimeOffset? From,
    DateTimeOffset? To,
    string Description,
    IReadOnlyList<string> RecordRefs,
    string Handling);

/// <summary>Tek bir ölçülmüş/türetilmiş sayı ve dayanağı. Arayüz ve trace bunları olduğu gibi gösterir.</summary>
public sealed record Fact(
    string Label,
    double? Value,
    string Unit,
    string Sources,
    string Coverage,
    Confidence Confidence,
    IReadOnlyList<string> Refs,
    string? Note = null);

public static class Units
{
    public const string Mw = "MW";
    public const string Mwh = "MWh";
}
