using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Data;
using KaradenizEnergy.Web.Policy;

namespace KaradenizEnergy.Tests;

public static class TestData
{
    public static string SamplePath
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "data", "sample")))
                dir = dir.Parent;
            return dir is null
                ? throw new DirectoryNotFoundException("data/sample bulunamadı")
                : Path.Combine(dir.FullName, "data", "sample");
        }
    }

    private static readonly Lazy<AnalysisSnapshot> Cached = new(() => Analyze(SamplePath));

    public static AnalysisSnapshot Sample => Cached.Value;

    public static AnalysisSnapshot Analyze(string path, DateTimeOffset? asOf = null) =>
        AnalysisEngine.Run(DataPackageLoader.Load(path), new TrustPolicy(), asOf);

    public static DateTimeOffset T(string hhmm) => DateTimeOffset.Parse($"2026-11-26T{hhmm}:00+03:00");

    /// <summary>Örnek paketi geçici bir klasöre kopyalar; testler kopyayı bozabilir, orijinal değişmez.</summary>
    public static string CopyToTemp(Action<string>? mutate = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "ke-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(SamplePath)) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
        mutate?.Invoke(dir);
        return dir;
    }
}
