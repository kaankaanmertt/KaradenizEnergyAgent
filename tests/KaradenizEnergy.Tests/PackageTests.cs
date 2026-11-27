using System.IO.Compression;
using System.Text;
using KaradenizEnergy.Web.Agent;
using KaradenizEnergy.Web.Data;
using static KaradenizEnergy.Tests.TestData;

namespace KaradenizEnergy.Tests;

/// <summary>Veri paketi içe aktarma: şema doğrulama, güvenli zip açma, etkinleştirme, orijinalin korunması.</summary>
public class PackageTests
{
    private static (PackageService Svc, string Runtime) Create()
    {
        var runtime = Path.Combine(Path.GetTempPath(), "ke-tests", Guid.NewGuid().ToString("N"));
        return (new PackageService(SamplePath, runtime), runtime);
    }

    private static List<ImportFile> SampleCsvs(Func<string, string>? rename = null) =>
        Directory.GetFiles(SamplePath, "*.csv")
            .Select(f => new ImportFile(rename?.Invoke(Path.GetFileName(f)) ?? Path.GetFileName(f), File.ReadAllBytes(f)))
            .ToList();

    private static byte[] Zip(IEnumerable<(string Name, byte[] Content)> entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in entries)
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(content);
            }
        return ms.ToArray();
    }

    [Fact]
    public void Import_recognizes_files_by_header_even_with_different_names()
    {
        var (svc, _) = Create();
        var r = svc.Import("yeniden adlandırılmış", SampleCsvs(n => "dosya_" + n.GetHashCode().ToString("x") + ".csv"));
        Assert.True(r.Ok, string.Join(" | ", r.Errors));
        Assert.Equal(6, r.Package!.Files.Count);
        Assert.Contains(r.Package.Files, f => f.FileName == DataPackageLoader.TelemetryFile);
        Assert.Contains(svc.List(), p => p.Id == r.Package.Id);
    }

    [Fact]
    public void Zip_entries_with_paths_cannot_escape_package_folder()
    {
        var (svc, runtime) = Create();
        var entries = Directory.GetFiles(SamplePath, "*.csv")
            .Select(f => ("../../../" + Path.GetFileName(f), File.ReadAllBytes(f)))
            .Append(("../../kotu.exe", Encoding.UTF8.GetBytes("MZ")))
            .ToList();
        var r = svc.Import("zip", [new ImportFile("paket.zip", Zip(entries))]);
        Assert.True(r.Ok, string.Join(" | ", r.Errors));
        Assert.Contains(r.Ignored, i => i.Contains("kotu.exe"));
        Assert.False(File.Exists(Path.Combine(runtime, "kotu.exe")));
        Assert.All(Directory.GetFiles(r.Package!.Path), f => Assert.StartsWith(Path.GetFullPath(r.Package.Path), Path.GetFullPath(f)));
    }

    [Fact]
    public void Missing_reference_is_rejected_missing_other_source_is_warning()
    {
        var (svc, _) = Create();
        var noRef = svc.Import("x", SampleCsvs().Where(f => f.Name != DataPackageLoader.ReferenceFile).ToList());
        Assert.False(noRef.Ok);
        Assert.Contains(noRef.Errors, e => e.Contains("referans"));

        var noB = svc.Import("x", SampleCsvs().Where(f => f.Name != DataPackageLoader.CentralFile).ToList());
        Assert.True(noB.Ok);
        Assert.Contains(noB.Warnings, w => w.Contains("Merkezi rapor"));
    }

    [Fact]
    public void Wrong_header_is_rejected_with_missing_columns()
    {
        var (svc, _) = Create();
        var files = SampleCsvs();
        var bad = new ImportFile("telemetri.csv", Encoding.UTF8.GetBytes("record_id,plant,start,gross,net\nA1,P01,x,1,1\n"));
        var r = svc.Import("x", [.. files.Where(f => f.Name != DataPackageLoader.TelemetryFile), bad]);
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("telemetri.csv") && e.Contains("interval_start"));
    }

    [Fact]
    public void Duplicate_source_and_non_csv_files_are_handled()
    {
        var (svc, _) = Create();
        var files = SampleCsvs();
        var r = svc.Import("x", [.. files, files[0] with { Name = "kopya.csv" }, new ImportFile("not.txt", [1, 2])]);
        Assert.False(r.Ok);
        Assert.Contains(r.Errors, e => e.Contains("aynı kaynağa"));
        Assert.Contains("not.txt", r.Ignored);
    }

    [Fact]
    public void Activating_imported_package_changes_analysis_and_keeps_original_intact()
    {
        var (svc, runtime) = Create();
        var before = Directory.GetFiles(SamplePath).ToDictionary(f => f, File.ReadAllBytes);

        // Yeni paket: P01 telemetrisi 100 yerine 90 (net), B ve E de 90'a uyacak şekilde değil — sadece A değişir.
        var modified = SampleCsvs().Select(f => f.Name == DataPackageLoader.ReferenceFile
            ? f with { Content = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(f.Content).Replace("P05,SHIP-E,80", "P05,SHIP-E,80\nP06,SHIP-F,40")) }
            : f).ToList();
        var r = svc.Import("SHIP-F eklendi", modified);
        Assert.True(r.Ok, string.Join(" | ", r.Errors));

        var options = new AppOptions { DataPath = SamplePath, RuntimePath = runtime, Llm = new LlmOptions { Mode = "offline" } };
        var analysis = new AnalysisService(options);
        Assert.Equal(259.5, analysis.Snapshot.FleetHours.Single(h => h.Hour == T("12:00")).ValueMw!.Value, 3);

        analysis.Activate(r.Package!.Id, r.Package.Name, r.Package.Path, null);
        Assert.Equal(r.Package.Id, analysis.PackageId);
        Assert.Equal(6, analysis.Package.Plants.Count);
        Assert.DoesNotContain(analysis.Snapshot.Issues, i => i.Code == "UNKNOWN_PLANT_CODE" && i.Plant == "SHIP-F");

        analysis.Activate(PackageService.ConfiguredId, "sample", SamplePath, T("09:10"));
        Assert.Equal(T("09:10"), analysis.Snapshot.Context.AsOf);

        foreach (var (f, bytes) in before) Assert.Equal(bytes, File.ReadAllBytes(f));
    }

    [Fact]
    public void Mode_info_explains_offline_reason()
    {
        var runtime = Path.Combine(Path.GetTempPath(), "ke-tests", Guid.NewGuid().ToString("N"));
        var options = new AppOptions { DataPath = SamplePath, RuntimePath = runtime, Llm = new LlmOptions { Mode = "offline" } };
        var analysis = new AnalysisService(options);
        var cases = new KaradenizEnergy.Web.Cases.ReviewCaseService(Path.Combine(runtime, "o.json"));
        var agent = new AgentService(analysis, new ToolRegistry(analysis, cases), new TraceRecorder(Path.Combine(runtime, "t")), options);
        var json = System.Text.Json.JsonSerializer.Serialize(agent.ModeInfo);
        Assert.Contains("offline", json);
        Assert.Contains("Yap", json); // "Yapılandırmada offline seçildi"
    }
}
