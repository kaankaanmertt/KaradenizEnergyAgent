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
    private readonly AppOptions _options;
    private volatile AnalysisSnapshot _snapshot;

    public AnalysisService(AppOptions options)
    {
        _options = options;
        Package = DataPackageLoader.Load(options.DataPath);
        _snapshot = AnalysisEngine.Run(Package, options.Policy, options.AsOf);
    }

    public DataPackage Package { get; private set; }
    public AnalysisSnapshot Snapshot => _snapshot;
    public AppOptions Options => _options;

    public AnalysisSnapshot Reload(DateTimeOffset? asOf = null)
    {
        Package = DataPackageLoader.Load(_options.DataPath);
        _snapshot = AnalysisEngine.Run(Package, _options.Policy, asOf ?? _options.AsOf);
        return _snapshot;
    }
}
