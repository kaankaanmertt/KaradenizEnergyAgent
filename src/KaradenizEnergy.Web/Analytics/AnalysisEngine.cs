using KaradenizEnergy.Web.Data;
using KaradenizEnergy.Web.Domain;
using KaradenizEnergy.Web.Policy;

namespace KaradenizEnergy.Web.Analytics;

/// <summary>Bir veri paketi + as-of için tüm deterministik hesapların sonucu. Değişmezdir.</summary>
public sealed class AnalysisSnapshot
{
    public required AnalysisContext Context { get; init; }
    public required TelemetryNormalization Telemetry { get; init; }
    public required CentralNormalization Central { get; init; }
    public required MeterNormalization Meter { get; init; }
    public required IReadOnlyList<PlantHour> PlantHours { get; init; }
    public required IReadOnlyList<FleetHour> FleetHours { get; init; }
    public required IReadOnlyList<DataIssue> Issues { get; init; }
    public required IReadOnlyList<Stoppage> Stoppages { get; init; }
    public required IReadOnlyList<EventAssessment> EventAssessments { get; init; }
    public required IReadOnlyList<UnexplainedAnomaly> Unexplained { get; init; }
    public required IReadOnlyList<ReviewCandidate> Reviews { get; init; }

    public EnergyTotal Energy(DateTimeOffset from, DateTimeOffset to, string? plant = null) =>
        FleetAnalyzer.Energy(Context, PlantHours, from, to, plant);

    public ChangeAnalysis Change(DateTimeOffset from, DateTimeOffset to, DateTimeOffset baseFrom, DateTimeOffset baseTo) =>
        FleetAnalyzer.Change(Context, PlantHours, from, to, baseFrom, baseTo, Telemetry, Central, Meter, Issues);
}

public static class AnalysisEngine
{
    public static AnalysisSnapshot Run(DataPackage package, TrustPolicy policy, DateTimeOffset? asOf = null)
    {
        var ctx = new AnalysisContext(package, policy, asOf);
        var tel = TelemetryNormalizer.Normalize(ctx);
        var central = CentralReportNormalizer.Normalize(ctx);
        var meter = MeterNormalizer.Normalize(ctx);
        var (plantHours, reconIssues) = Reconciler.Reconcile(ctx, tel, central, meter);

        var issues = package.LoadIssues
            .Concat(tel.Issues).Concat(central.Issues).Concat(meter.Issues)
            .Concat(PlanService.Validate(ctx)).Concat(reconIssues)
            .OrderByDescending(i => i.Severity).ThenBy(i => i.Plant).ThenBy(i => i.From)
            .ToList();

        var fleet = FleetAnalyzer.Hourly(ctx, plantHours, tel, central, meter);
        var stoppages = StoppageDetector.Detect(ctx, tel, plantHours);
        var (events, unexplained) = EventCorroborator.Assess(ctx, tel, plantHours, issues, stoppages);
        var reviews = ReviewPrioritizer.Prioritize(ctx, plantHours, issues, events, unexplained, stoppages);

        return new AnalysisSnapshot
        {
            Context = ctx, Telemetry = tel, Central = central, Meter = meter,
            PlantHours = plantHours, FleetHours = fleet, Issues = issues, Stoppages = stoppages,
            EventAssessments = events, Unexplained = unexplained, Reviews = reviews
        };
    }
}
