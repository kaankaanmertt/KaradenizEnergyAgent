using System.Globalization;
using System.Security.Cryptography;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Data;

/// <summary>Kaynak dosyanın kimliği: yeniden üretilebilirlik ve "rapor hangi veriyle üretildi" sorusu için.</summary>
public sealed record SourceFileInfo(SourceId Source, string FileName, bool Present, int RowCount, string? Sha256);

/// <summary>Salt-okunur veri paketi. Orijinal dosyalar hiçbir koşulda değiştirilmez.</summary>
public sealed class DataPackage
{
    public required string DataPath { get; init; }
    public required IReadOnlyList<Plant> Plants { get; init; }
    public required IReadOnlyList<TelemetryRecord> Telemetry { get; init; }
    public required IReadOnlyList<CentralReportRecord> CentralReport { get; init; }
    public required IReadOnlyList<PlanRecord> Plan { get; init; }
    public required IReadOnlyList<EventRecord> Events { get; init; }
    public required IReadOnlyList<MeterReading> Meter { get; init; }
    public required IReadOnlyList<DataIssue> LoadIssues { get; init; }
    public required IReadOnlyList<SourceFileInfo> Files { get; init; }

    public Plant? FindPlant(string idOrCode) =>
        Plants.FirstOrDefault(p => string.Equals(p.Id, idOrCode, StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(p.BCode, idOrCode, StringComparison.OrdinalIgnoreCase));
}

public static class DataPackageLoader
{
    public const string TelemetryFile = "kaynak_a_telemetri.csv";
    public const string CentralFile = "kaynak_b_merkezi_rapor.csv";
    public const string ReferenceFile = "kaynak_c_tesis_referans.csv";
    public const string PlanFile = "kaynak_c_plan.csv";
    public const string EventsFile = "kaynak_d_olaylar.csv";
    public const string MeterFile = "kaynak_e_sayac.csv";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static DataPackage Load(string dataPath)
    {
        if (!Directory.Exists(dataPath))
            throw new DirectoryNotFoundException($"Veri klasörü bulunamadı: {dataPath}");

        var issues = new List<DataIssue>();
        var files = new List<SourceFileInfo>();

        var refTable = ReadTable(dataPath, ReferenceFile, SourceId.Reference, issues, files);
        var plants = new List<Plant>();
        foreach (var r in refTable?.Rows ?? [])
        {
            if (TryDouble(r.Get("net_capacity_mw"), out var cap) && !string.IsNullOrWhiteSpace(r.Get("plant")))
                plants.Add(new Plant(r.Get("plant"), r.Get("b_code"), cap));
            else
                issues.Add(RowError(SourceId.Reference, ReferenceFile, r.LineNo, "Kapasite ya da tesis kodu okunamadı"));
        }

        var telemetry = new List<TelemetryRecord>();
        foreach (var r in ReadTable(dataPath, TelemetryFile, SourceId.Telemetry, issues, files)?.Rows ?? [])
        {
            if (!TryTime(r.Get("interval_start"), out var start) || !TryTime(r.Get("ingested_at"), out var ingested))
            {
                issues.Add(RowError(SourceId.Telemetry, TelemetryFile, r.LineNo, "Zaman damgası okunamadı"));
                continue;
            }
            telemetry.Add(new TelemetryRecord(r.Get("record_id"), r.Get("plant"), start,
                NullableDouble(r.Get("gross_mw")), NullableDouble(r.Get("net_mw")), ingested, r.LineNo));
        }

        var central = new List<CentralReportRecord>();
        foreach (var r in ReadTable(dataPath, CentralFile, SourceId.CentralReport, issues, files)?.Rows ?? [])
        {
            if (!TryTime(r.Get("interval_end_utc"), out var end))
            {
                issues.Add(RowError(SourceId.CentralReport, CentralFile, r.LineNo, "Zaman damgası okunamadı"));
                continue;
            }
            var raw = r.Get("net_kw");
            central.Add(new CentralReportRecord(r.Get("record_id"), r.Get("plant_code"), end, NullableDouble(raw), raw, r.LineNo));
        }

        var plan = new List<PlanRecord>();
        foreach (var r in ReadTable(dataPath, PlanFile, SourceId.Plan, issues, files)?.Rows ?? [])
        {
            if (TryTime(r.Get("valid_from"), out var from) && TryTime(r.Get("valid_to"), out var to)
                && TryDouble(r.Get("target_net_mw"), out var target))
                plan.Add(new PlanRecord(r.Get("plant"), from, to, target, r.LineNo));
            else
                issues.Add(RowError(SourceId.Plan, PlanFile, r.LineNo, "Plan satırı okunamadı"));
        }

        var events = new List<EventRecord>();
        foreach (var r in ReadTable(dataPath, EventsFile, SourceId.Events, issues, files)?.Rows ?? [])
        {
            if (TryTime(r.Get("time"), out var t))
                events.Add(new EventRecord(r.Get("event_id"), t, r.Get("plant"), r.Get("text"), r.LineNo));
            else
                issues.Add(RowError(SourceId.Events, EventsFile, r.LineNo, "Olay zamanı okunamadı"));
        }

        var meter = new List<MeterReading>();
        foreach (var r in ReadTable(dataPath, MeterFile, SourceId.Meter, issues, files)?.Rows ?? [])
        {
            if (TryTime(r.Get("reading_time"), out var t) && TryDouble(r.Get("counter_mwh"), out var v))
                meter.Add(new MeterReading(r.Get("reading_id"), r.Get("plant"), t, v, r.LineNo));
            else
                issues.Add(RowError(SourceId.Meter, MeterFile, r.LineNo, "Sayaç okuması okunamadı"));
        }

        return new DataPackage
        {
            DataPath = Path.GetFullPath(dataPath),
            Plants = plants,
            Telemetry = telemetry,
            CentralReport = central,
            Plan = plan,
            Events = events,
            Meter = meter,
            LoadIssues = issues,
            Files = files
        };
    }

    private static CsvParser.Table? ReadTable(string dir, string file, SourceId source,
        List<DataIssue> issues, List<SourceFileInfo> files)
    {
        var path = Path.Combine(dir, file);
        if (!File.Exists(path))
        {
            files.Add(new SourceFileInfo(source, file, false, 0, null));
            issues.Add(new DataIssue("SOURCE_UNAVAILABLE", IssueSeverity.Critical, SourceLabels.Short(source), null, null, null,
                $"{file} bulunamadı. {SourceLabels.Name(source)} kaynağına dayanan sonuçlar üretilemez.",
                [file], "Kaynak yok sayılır; ilgili sayılar düşük güvenle ya da hiç verilmez."));
            return null;
        }

        try
        {
            var bytes = File.ReadAllBytes(path);
            var table = CsvParser.Parse(System.Text.Encoding.UTF8.GetString(bytes));
            files.Add(new SourceFileInfo(source, file, true, table.Rows.Count, Convert.ToHexString(SHA256.HashData(bytes))[..16]));
            return table;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            files.Add(new SourceFileInfo(source, file, false, 0, null));
            issues.Add(new DataIssue("SOURCE_READ_ERROR", IssueSeverity.Critical, SourceLabels.Short(source), null, null, null,
                $"{file} okunamadı: {ex.Message}", [file], "Kaynak yok sayılır."));
            return null;
        }
    }

    private static DataIssue RowError(SourceId source, string file, int line, string what) =>
        new("ROW_PARSE_ERROR", IssueSeverity.Warning, SourceLabels.Short(source), null, null, null,
            $"{file} satır {line}: {what}.", [$"{file}:{line}"], "Satır hesaplamaya alınmaz.");

    private static bool TryTime(string s, out DateTimeOffset value) =>
        DateTimeOffset.TryParse(s, Inv, DateTimeStyles.AssumeUniversal, out value);

    private static bool TryDouble(string s, out double value) =>
        double.TryParse(s, NumberStyles.Float, Inv, out value);

    private static double? NullableDouble(string s) =>
        string.IsNullOrWhiteSpace(s) ? null : TryDouble(s, out var v) ? v : null;
}
