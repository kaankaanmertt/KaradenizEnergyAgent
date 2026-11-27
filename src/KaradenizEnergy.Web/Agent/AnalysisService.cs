using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Data;
using KaradenizEnergy.Web.Policy;

namespace KaradenizEnergy.Web.Agent;

public sealed class AppOptions
{
    /// <summary>Veri klasörü (zorunlu parametre; değerlendirmede farklı paketle çalıştırılır).</summary>
    public string DataPath { get; set; } = "data/sample";
    /// <summary>Opsiyonel bilgi anı. Boşsa telemetrinin en son ulaştığı an kullanılır.</summary>
    public DateTimeOffset? AsOf { get; set; }
    /// <summary>Çalışma çıktıları (trace, mock outbox).</summary>
    public string RuntimePath { get; set; } = "runtime";
    public LlmOptions Llm { get; set; } = new();
    public TrustPolicy Policy { get; set; } = new();
}

public sealed class LlmOptions
{
    /// <summary>auto: API anahtarı varsa Claude, yoksa offline. claude: zorunlu Claude. offline: kural tabanlı.</summary>
    public string Mode { get; set; } = "auto";
    public string Model { get; set; } = "claude-opus-5-5";
    public int MaxToolRounds { get; set; } = 8;
    public int MaxTokens { get; set; } = 16000;
}

/// <summary>Veri paketini yükler ve deterministik analiz sonucunu tutar. Thread-safe, salt-okunur.</summary>
public sealed class AnalysisService
{
    /// <summary>Etkin paket ve analiz sonucu tek nesnede tutulur; geçiş atomiktir (yarım durum görülmez).</summary>
    private sealed record State(string PackageId, string PackageName, DataPackage Package, AnalysisSnapshot Snapshot, DateTimeOffset? AsOfOverride);

    private readonly AppOptions _options;
    private readonly object _switchLock = new();
    private volatile State _state;

    public AnalysisService(AppOptions options)
    {
        _options = options;
        var pkg = DataPackageLoader.Load(options.DataPath);
        _state = new State(PackageService.ConfiguredId, Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.DataPath))),
            pkg, AnalysisEngine.Run(pkg, options.Policy, options.AsOf), options.AsOf);
    }

    public DataPackage Package => _state.Package;
    public AnalysisSnapshot Snapshot => _state.Snapshot;
    public AppOptions Options => _options;
    public string PackageId => _state.PackageId;
    public string PackageName => _state.PackageName;
    /// <summary>Kullanıcının seçtiği as-of; null ise paketin varsayılanı (telemetrinin en son ulaştığı an).</summary>
    public DateTimeOffset? AsOfOverride => _state.AsOfOverride;

    /// <summary>Aynı paketi yeniden okur; as-of verilmezse mevcut seçim korunur.</summary>
    public AnalysisSnapshot Reload(DateTimeOffset? asOf = null)
    {
        var s = _state;
        return Activate(s.PackageId, s.PackageName, s.Package.DataPath, asOf ?? s.AsOfOverride);
    }

    /// <summary>Başka bir paketi ve/veya as-of anını etkinleştirir. Klasör okunamazsa mevcut durum korunur.</summary>
    public AnalysisSnapshot Activate(string packageId, string packageName, string path, DateTimeOffset? asOf)
    {
        lock (_switchLock)
        {
            var pkg = DataPackageLoader.Load(path);
            var snap = AnalysisEngine.Run(pkg, _options.Policy, asOf);
            _state = new State(packageId, packageName, pkg, snap, asOf);
            return snap;
        }
    }
}
