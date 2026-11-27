using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Data;

public sealed record PackageFile(string Source, string FileName, string OriginalName, int Rows, string Sha256);

public sealed record DataPackageInfo(
    string Id, string Name, string Path, string Origin, DateTimeOffset CreatedAt,
    IReadOnlyList<PackageFile> Files, IReadOnlyList<string> Warnings);

public sealed record ImportFile(string Name, byte[] Content);

public sealed record ImportResult(
    bool Ok, DataPackageInfo? Package, IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings, IReadOnlyList<string> Ignored);

/// <summary>
/// Veri paketleri: yapılandırmadaki paket (salt-okunur) + arayüzden içe aktarılanlar.
/// İçe aktarma kuralları:
/// - Yalnızca .csv ve .zip kabul edilir; hiçbir dosya çalıştırılmaz.
/// - Dosya türü adına göre değil, başlık satırına göre tanınır (ad farklı olabilir).
/// - Zip içindeki yol bilgisi atılır; yalnızca dosya adı kullanılır (zip-slip yok), iç içe zip açılmaz.
/// - Paket runtime/packages/&lt;id&gt; altına standart adlarla kopyalanır; kaynak dosyalar değiştirilmez.
/// - Tesis referansı zorunludur; diğer eksik kaynaklar uyarıdır (analiz düşük güvenle çalışır).
/// </summary>
public sealed class PackageService
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    public const long MaxTotalBytes = 25 * 1024 * 1024;
    public const int MaxZipEntries = 50;

    /// <summary>Her kaynak için standart dosya adı ve zorunlu sütunlar.</summary>
    public static readonly IReadOnlyList<(SourceId Source, string FileName, string[] Columns)> Schema =
    [
        (SourceId.Telemetry, DataPackageLoader.TelemetryFile, ["record_id", "plant", "interval_start", "gross_mw", "net_mw", "ingested_at"]),
        (SourceId.CentralReport, DataPackageLoader.CentralFile, ["record_id", "plant_code", "interval_end_utc", "net_kw"]),
        (SourceId.Reference, DataPackageLoader.ReferenceFile, ["plant", "b_code", "net_capacity_mw"]),
        (SourceId.Plan, DataPackageLoader.PlanFile, ["plant", "valid_from", "valid_to", "target_net_mw"]),
        (SourceId.Events, DataPackageLoader.EventsFile, ["event_id", "time", "plant", "text"]),
        (SourceId.Meter, DataPackageLoader.MeterFile, ["reading_id", "plant", "reading_time", "counter_mwh"]),
    ];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _configuredPath;
    private readonly string _root;
    private readonly object _lock = new();

    public PackageService(string configuredDataPath, string runtimePath)
    {
        _configuredPath = Path.GetFullPath(configuredDataPath);
        _root = Path.Combine(runtimePath, "packages");
        Directory.CreateDirectory(_root);
    }

    public const string ConfiguredId = "config";

    public IReadOnlyList<DataPackageInfo> List()
    {
        var list = new List<DataPackageInfo> { Describe(ConfiguredId, Path.GetFileName(_configuredPath.TrimEnd('\\', '/')), _configuredPath, "Yapılandırma (--data)") };
        foreach (var dir in Directory.GetDirectories(_root).OrderByDescending(d => d))
        {
            var meta = Path.Combine(dir, "package.json");
            if (!File.Exists(meta)) continue;
            try
            {
                var info = JsonSerializer.Deserialize<DataPackageInfo>(File.ReadAllText(meta));
                if (info is not null) list.Add(info with { Path = dir });
            }
            catch (JsonException) { /* bozuk meta: listelenmez */ }
        }
        return list;
    }

    public DataPackageInfo? Find(string id) => List().FirstOrDefault(p => p.Id == id);

    private DataPackageInfo Describe(string id, string name, string path, string origin)
    {
        var files = new List<PackageFile>();
        foreach (var (source, fileName, _) in Schema)
        {
            var p = Path.Combine(path, fileName);
            if (!File.Exists(p)) continue;
            var bytes = File.ReadAllBytes(p);
            files.Add(new PackageFile(source.ToString(), fileName, fileName, CountRows(bytes), Hash(bytes)));
        }
        return new DataPackageInfo(id, name, path, origin, Directory.GetCreationTimeUtc(path), files, []);
    }

    public ImportResult Import(string? name, IReadOnlyList<ImportFile> uploads)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var ignored = new List<string>();

        // 1) Yüklenenleri düz bir (ad, içerik) listesine çevir; zip'leri güvenli biçimde aç.
        var candidates = new List<ImportFile>();
        long total = 0;
        foreach (var u in uploads)
        {
            total += u.Content.LongLength;
            var ext = Path.GetExtension(u.Name).ToLowerInvariant();
            if (ext == ".zip")
            {
                try
                {
                    using var zip = new ZipArchive(new MemoryStream(u.Content), ZipArchiveMode.Read);
                    if (zip.Entries.Count > MaxZipEntries) { errors.Add($"{u.Name}: en fazla {MaxZipEntries} dosya içerebilir."); continue; }
                    foreach (var e in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(e.Name)) continue; // klasör
                        var entryName = Path.GetFileName(e.FullName.Replace('\\', '/')); // yol bilgisi atılır (zip-slip yok)
                        if (!entryName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) { ignored.Add($"{u.Name}/{e.FullName}"); continue; }
                        if (e.Length > MaxFileBytes) { errors.Add($"{e.FullName}: {MaxFileBytes / 1024 / 1024} MB sınırını aşıyor."); continue; }
                        total += e.Length;
                        using var s = e.Open();
                        using var ms = new MemoryStream();
                        s.CopyTo(ms);
                        candidates.Add(new ImportFile(entryName, ms.ToArray()));
                    }
                }
                catch (InvalidDataException) { errors.Add($"{u.Name}: geçerli bir zip dosyası değil."); }
            }
            else if (ext == ".csv")
            {
                if (u.Content.LongLength > MaxFileBytes) { errors.Add($"{u.Name}: {MaxFileBytes / 1024 / 1024} MB sınırını aşıyor."); continue; }
                candidates.Add(u);
            }
            else ignored.Add(u.Name);
        }
        if (total > MaxTotalBytes) errors.Add($"Toplam boyut {MaxTotalBytes / 1024 / 1024} MB sınırını aşıyor.");
        if (candidates.Count == 0 && errors.Count == 0) errors.Add("Yüklenen dosyalarda CSV bulunamadı.");

        // 2) Her CSV'yi başlığına göre bir kaynağa eşle.
        var assigned = new Dictionary<SourceId, ImportFile>();
        foreach (var c in candidates)
        {
            var text = Decode(c.Content);
            if (!IsUtf8(c.Content)) warnings.Add($"{c.Name}: UTF-8 değil; metin alanlarındaki Türkçe karakterler bozuk görünebilir.");
            var header = CsvParser.Parse(text).Header.Select(h => h.Trim().ToLowerInvariant()).ToHashSet();
            var match = Schema.Where(s => s.Columns.All(header.Contains)).ToList();
            if (match.Count == 0)
            {
                var best = Schema.OrderByDescending(s => s.Columns.Count(header.Contains)).First();
                var missing = best.Columns.Where(col => !header.Contains(col)).ToList();
                errors.Add(best.Columns.Any(header.Contains)
                    ? $"{c.Name}: hiçbir kaynağın şemasına uymuyor. En yakın: {best.FileName} (eksik sütun: {string.Join(", ", missing)})."
                    : $"{c.Name}: başlık satırındaki sütunlar ({string.Join(", ", header.Take(6))}) hiçbir kaynağa ait değil.");
                continue;
            }
            var src = match.OrderByDescending(m => m.Columns.Length).First();
            if (assigned.TryGetValue(src.Source, out var dup))
            {
                errors.Add($"{c.Name} ve {dup.Name} aynı kaynağa ({src.FileName}) ait; yalnızca bir dosya verin.");
                continue;
            }
            assigned[src.Source] = c with { Content = Encoding.UTF8.GetBytes(text) };
        }

        if (!assigned.ContainsKey(SourceId.Reference))
            errors.Add($"Tesis referansı ({DataPackageLoader.ReferenceFile}: plant, b_code, net_capacity_mw) zorunlu.");
        foreach (var (source, fileName, _) in Schema.Where(s => s.Source != SourceId.Reference && !assigned.ContainsKey(s.Source)))
            warnings.Add($"{SourceLabels.Name(source)} yok ({fileName}); bu kaynağa dayanan sayılar düşük güvenle ya da hiç verilmez.");

        if (errors.Count > 0) return new ImportResult(false, null, errors, warnings, ignored);

        // 3) Standart adlarla yeni klasöre yaz, yükleyiciyle doğrula.
        lock (_lock)
        {
            var content = string.Concat(assigned.OrderBy(a => a.Key).Select(a => Hash(a.Value.Content)));
            var id = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Hash(Encoding.UTF8.GetBytes(content))[..8].ToLowerInvariant()}";
            var dir = Path.Combine(_root, id);
            Directory.CreateDirectory(dir);
            var files = new List<PackageFile>();
            foreach (var (source, file) in assigned)
            {
                var std = Schema.First(s => s.Source == source).FileName;
                File.WriteAllBytes(Path.Combine(dir, std), file.Content);
                files.Add(new PackageFile(source.ToString(), std, file.Name, CountRows(file.Content), Hash(file.Content)));
            }

            DataPackage pkg;
            try { pkg = DataPackageLoader.Load(dir); }
            catch (Exception ex)
            {
                Directory.Delete(dir, recursive: true);
                return new ImportResult(false, null, [$"Paket okunamadı: {ex.Message}"], warnings, ignored);
            }
            if (pkg.Plants.Count == 0)
            {
                Directory.Delete(dir, recursive: true);
                return new ImportResult(false, null, ["Tesis referansında geçerli satır yok."], warnings, ignored);
            }
            foreach (var i in pkg.LoadIssues.Where(i => i.Code == "ROW_PARSE_ERROR").Take(20))
                warnings.Add(i.Description);
            var rowErrors = pkg.LoadIssues.Count(i => i.Code == "ROW_PARSE_ERROR");
            if (rowErrors > 20) warnings.Add($"…ve {rowErrors - 20} okunamayan satır daha.");

            var info = new DataPackageInfo(id, string.IsNullOrWhiteSpace(name) ? id : name.Trim()[..Math.Min(name.Trim().Length, 80)],
                dir, "İçe aktarıldı", DateTimeOffset.UtcNow, files.OrderBy(f => f.FileName).ToList(), warnings);
            File.WriteAllText(Path.Combine(dir, "package.json"), JsonSerializer.Serialize(info, Json));
            return new ImportResult(true, info, [], warnings, ignored);
        }
    }

    private static string Decode(byte[] bytes)
    {
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿'); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); } // UTF-8 değilse yine de oku; satır hataları raporlanır
    }

    private static bool IsUtf8(byte[] bytes)
    {
        try { _ = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); return true; }
        catch (DecoderFallbackException) { return false; }
    }

    private static int CountRows(byte[] bytes) => Math.Max(0, CsvParser.Parse(Decode(bytes)).Rows.Count);

    private static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b))[..16];
}
