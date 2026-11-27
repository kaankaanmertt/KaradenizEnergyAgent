using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Domain;
using static KaradenizEnergy.Tests.TestData;

namespace KaradenizEnergy.Tests;

/// <summary>Enerji verisi ve süreç mantığı: beklenen değerler first-look.md'deki elle hesaplardır.</summary>
public class ReconciliationTests
{
    private static PlantHour PH(string plant, string hour) =>
        Sample.PlantHours.Single(p => p.Plant == plant && p.Hour == T(hour));

    [Theory]
    [InlineData("06:00", 415, 430)]
    [InlineData("07:00", 414, 430)]
    [InlineData("08:00", 413, 430)]
    [InlineData("09:00", 397, 430)]
    [InlineData("10:00", 391, 430)]
    [InlineData("11:00", 391, 410)]
    [InlineData("12:00", 259.5, 280)]
    [InlineData("13:00", 391, 410)]
    public void Fleet_hourly_values_and_targets(string hour, double expectedMw, double expectedTarget)
    {
        var fh = Sample.FleetHours.Single(f => f.Hour == T(hour));
        Assert.Equal(expectedMw, fh.ValueMw!.Value, 3);
        Assert.Equal(expectedTarget, fh.TargetMw!.Value, 3);
        Assert.Equal(expectedMw - expectedTarget, fh.DeviationMw!.Value, 3);
    }

    [Fact]
    public void Total_energy_and_plan()
    {
        var e = Sample.Energy(T("06:00"), T("14:00"));
        Assert.Equal(3071.5, e.EnergyMwh!.Value, 3);
        Assert.Equal(3250, e.PlanMwh!.Value, 3);
        Assert.Equal(-178.5, e.DeviationMwh!.Value, 3);
        Assert.Equal(8, e.HoursIncluded);
    }

    [Fact]
    public void Late_correction_is_applied_P05_07_to_08_is_67()
    {
        var p = PH("P05", "07:00");
        Assert.Equal(67, p.ValueMw!.Value, 3);
        Assert.Equal(Confidence.High, p.Confidence);
        Assert.Contains(Sample.Issues, i => i.Code == "LATE_CORRECTION" && i.Plant == "P05");
    }

    [Fact]
    public void As_of_before_correction_uses_original_value()
    {
        // 09:20'den önce düzeltme henüz ulaşmamıştı: o an itibarıyla telemetri 68 der, B ve E 67 der.
        var snap = Analyze(SamplePath, T("09:10"));
        var p = snap.PlantHours.Single(x => x.Plant == "P05" && x.Hour == T("07:00"));
        Assert.Equal(67, p.ValueMw!.Value, 3); // B ve E uyumlu, A çelişiyor → çoğunluk
        Assert.Equal(Confidence.Medium, p.Confidence);
        Assert.DoesNotContain(snap.Issues, i => i.Code == "LATE_CORRECTION");
    }

    [Fact]
    public void Exact_duplicate_is_counted_once()
    {
        Assert.Contains(Sample.Issues, i => i.Code == "DUPLICATE_RECORD" && i.RecordRefs.Any(r => r.Contains("A00091")));
        Assert.Equal(100, PH("P01", "10:00").ValueMw!.Value, 3);
    }

    [Fact]
    public void Conflicting_central_report_lowers_confidence_and_majority_wins()
    {
        var p = PH("P02", "09:00");
        Assert.Equal(54, p.ValueMw!.Value, 3);
        Assert.Equal(Confidence.Medium, p.Confidence);
        Assert.Contains(p.Sources, s => s.Source == "B" && s.Use == SourceUse.Conflicts && Math.Abs(s.ValueMw!.Value - 62) < 0.001);
        var fleet = Sample.FleetHours.Single(f => f.Hour == T("09:00"));
        Assert.Equal(Confidence.Medium, fleet.Confidence);
        Assert.Equal(405, fleet.BySource.Single(s => s.Source == "B").ValueMw!.Value, 3);
    }

    [Fact]
    public void Unit_mismatch_in_central_report_is_excluded_not_auto_corrected()
    {
        var p = PH("P05", "10:00");
        Assert.Equal(68, p.ValueMw!.Value, 3);
        Assert.Contains(p.Sources, s => s.Source == "B" && s.Use == SourceUse.Excluded);
        var issue = Assert.Single(Sample.Issues, i => i.Code == "UNIT_MISMATCH");
        Assert.Equal("P05", issue.Plant);
        Assert.Equal(T("10:00"), issue.From);
        Assert.Equal(T("14:00"), issue.To);
        Assert.Contains("D:E04", issue.RecordRefs);
    }

    [Fact]
    public void Telemetry_gap_is_not_zero_P03_uses_independent_sources()
    {
        foreach (var h in new[] { "09:00", "10:00" })
        {
            var p = PH("P03", h);
            Assert.Equal(45, p.ValueMw!.Value, 3);
            Assert.Equal(Confidence.High, p.Confidence);
        }
        Assert.Contains(Sample.Issues, i => i.Code == "MISSING_NET_VALUE" && i.Plant == "P03" && i.From == T("09:30") && i.To == T("11:00"));
    }

    [Fact]
    public void Net_above_gross_is_rejected()
    {
        Assert.Contains(Sample.Issues, i => i.Code == "NET_ABOVE_GROSS" && i.Plant == "P03" && i.From == T("13:15"));
        Assert.Equal(45, PH("P03", "13:00").ValueMw!.Value, 3);
    }

    [Fact]
    public void Missing_telemetry_intervals_P04_08_to_09_uses_B_and_E_128()
    {
        var p = PH("P04", "08:00");
        Assert.Equal(128, p.ValueMw!.Value, 3);
        Assert.Contains(Sample.Issues, i => i.Code == "MISSING_INTERVAL" && i.Plant == "P04" && i.From == T("08:30") && i.To == T("09:00"));
    }

    [Fact]
    public void Meter_reset_is_handled_P01()
    {
        var p = PH("P01", "10:00");
        Assert.Contains(p.Sources, s => s.Source == "E" && Math.Abs(s.ValueMw!.Value - 100) < 0.001);
        var issue = Assert.Single(Sample.Issues, i => i.Code == "METER_RESET");
        Assert.Contains("D:E05", issue.RecordRefs);
    }

    [Fact]
    public void Export_meter_zero_is_consistent_with_negative_net_during_maintenance()
    {
        var p = PH("P04", "12:00");
        Assert.Equal(-1.5, p.ValueMw!.Value, 3);
        Assert.Equal(0, p.TargetMw!.Value, 3);
        Assert.Equal(Confidence.High, p.Confidence);
        Assert.Contains(p.Sources, s => s.Source == "E" && s.Use == SourceUse.Agrees);
    }

    [Fact]
    public void Unknown_plant_code_is_excluded_from_fleet()
    {
        Assert.Contains(Sample.Issues, i => i.Code == "UNKNOWN_PLANT_CODE" && i.Plant == "SHIP-F");
        Assert.Equal(259.5, Sample.FleetHours.Single(f => f.Hour == T("12:00")).ValueMw!.Value, 3);
    }

    [Fact]
    public void Plan_revision_is_respected_P02_target_60_after_11()
    {
        Assert.Equal(80, PH("P02", "10:00").TargetMw!.Value, 3);
        Assert.Equal(60, PH("P02", "13:00").TargetMw!.Value, 3);
        Assert.Equal(-12, PH("P02", "13:00").DeviationMw!.Value, 3);
    }

    [Fact]
    public void Central_report_utc_interval_end_maps_to_local_interval_start()
    {
        // B001: 04:00Z aralık sonu → 06:00–07:00 (UTC+3)
        var v = Sample.Central.Values[("P01", T("06:00"))];
        Assert.Equal("B:B001", v.RecordRef);
        Assert.Equal(100, v.NetMw, 3);
    }
}
