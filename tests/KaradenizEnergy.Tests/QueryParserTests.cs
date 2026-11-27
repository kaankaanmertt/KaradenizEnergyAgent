using KaradenizEnergy.Web.Agent;
using KaradenizEnergy.Web;
using static KaradenizEnergy.Tests.TestData;

namespace KaradenizEnergy.Tests;

/// <summary>
/// Regresyon: demo sorularındaki en-dash (–) bir kodlama hatasıyla bozulduğunda "06:00–14:00" okunamamış,
/// tek saat "14:00" → 14–15 sanılıp soru "pencere dışı" diye reddedilmişti (bkz. docs/ai-usage.md).
/// </summary>
public class QueryParserTests
{
    [Theory]
    [InlineData("06:00–14:00 arasında saat bazında filo net üretimi ve hedef sapması nedir?", Intent.FleetHourly, "06:00", "14:00")]
    [InlineData("Bugün 06:00–14:00 arasında toplam kaç MWh net enerji ürettik? Plana göre durum nedir?", Intent.EnergyTotal, "06:00", "14:00")]
    [InlineData("09:00–11:00 arasında net üretim neden düştü?", Intent.DropAnalysis, "09:00", "11:00")]
    [InlineData("9 ile 11 arası neden düştü", Intent.DropAnalysis, "09:00", "11:00")]
    [InlineData("Bugün duran tesis oldu mu?", Intent.Stoppages, null, null)]
    [InlineData("Hangi tesisler için inceleme kaydı açılmalı? Önceliklendir ve taslak hazırla.", Intent.Reviews, null, null)]
    [InlineData("P02 taslağını gönder", Intent.SubmitCase, null, null)]
    [InlineData("09.00-10.00 filo üretimi kesin olarak kaç MW?", Intent.FleetHourly, "09:00", "10:00")]
    public void Parses_case_questions(string q, Intent intent, string? from, string? to)
    {
        var p = QueryParser.Parse(q, Sample.Context);
        Assert.Equal(intent, p.Intent);
        Assert.Equal(from, p.From);
        Assert.Equal(to, p.To);
        Assert.False(p.OutOfRangeDate);
    }

    [Fact]
    public void Demo_script_source_is_valid_utf8_text()
    {
        Assert.All(Cli.DemoScript, q => Assert.DoesNotMatch("[ÃÄÅÂ]|â€", q));
        Assert.Contains("–", Cli.DemoScript[0]);
    }

    [Fact]
    public void Recognizes_plants_by_both_codes_and_flags_unknown()
    {
        var p = QueryParser.Parse("SHIP-B ve P7 karşılaştır", Sample.Context);
        Assert.Contains("P02", p.Plants);
        Assert.Contains("P07", p.UnknownPlants);
    }
}
