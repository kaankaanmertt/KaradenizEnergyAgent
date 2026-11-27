using KaradenizEnergy.Web.Agent;
using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Cases;
using KaradenizEnergy.Web.Domain;
using static KaradenizEnergy.Tests.TestData;

namespace KaradenizEnergy.Tests;

/// <summary>Ek analizler (kaynak karnesi, as-of revizyonu, sıralama) ve deterministik agent'ın genişletilmiş soru kapsamı.</summary>
public class InsightTests
{
    private static AgentService Agent()
    {
        var runtime = Path.Combine(Path.GetTempPath(), "ke-tests", Guid.NewGuid().ToString("N"));
        var options = new AppOptions { DataPath = SamplePath, RuntimePath = runtime, Llm = new LlmOptions { Mode = "offline" } };
        var analysis = new AnalysisService(options);
        var cases = new ReviewCaseService(Path.Combine(runtime, "outbox.json"));
        return new AgentService(analysis, new ToolRegistry(analysis, cases), new TraceRecorder(Path.Combine(runtime, "traces")), options);
    }

    [Fact]
    public void Source_scorecard_reflects_known_problems()
    {
        var sc = Insights.SourceScorecard(Sample).ToDictionary(s => s.Source);
        // B: P02 09–10 çelişki (1), P05 10–14 birim hatası (4 dışlama), P04 13–14 kayıt yok.
        Assert.Equal(1, sc["B"].Conflicted);
        Assert.Equal(4, sc["B"].Excluded);
        Assert.Contains("UNIT_MISMATCH", sc["B"].IssueCodes);
        // A: P03 09–11 boş, P03 13–14 geçersiz dilim, P04 08–09 eksik → 4 kısmi saat; çelişki yok.
        Assert.Equal(0, sc["A"].Conflicted);
        Assert.Equal(4, sc["A"].PartialOrMissing);
        Assert.Equal(40, sc["E"].Agreed);
    }

    [Fact]
    public void Revision_between_as_of_times_finds_late_correction()
    {
        var earlier = Analyze(SamplePath, T("09:10"));
        var r = Insights.Revisions(earlier, Sample);
        var c = Assert.Single(r.Changed);
        Assert.Equal("P05", c.Plant);
        Assert.Equal(T("07:00"), c.Hour);
        Assert.Equal(67, c.BeforeMw!.Value, 3);   // 09:10'da B+E çoğunluğu 67, güven Orta
        Assert.Equal(67, c.AfterMw!.Value, 3);    // düzeltme gelince A da 67 → güven Yüksek
        Assert.Equal(Confidence.Medium, c.BeforeConfidence);
        Assert.Equal(Confidence.High, c.AfterConfidence);
        Assert.Contains("Geç düzeltme", c.Reason);
        Assert.Equal(5, r.NewlyClosedHours.Count); // 09–14 arası
    }

    [Fact]
    public void Ranking_puts_P02_first()
    {
        var r = Insights.RankPlants(Sample, T("06:00"), T("14:00"));
        Assert.Equal("P02", r[0].Plant);
        Assert.Equal(-118, r[0].DeviationMwh!.Value, 3);
        Assert.Equal("P03", r[^1].Plant); // sapma 0
    }

    [Theory]
    [InlineData("09:10'da ne biliyorduk, ne değişti?", "compare_as_of")]
    [InlineData("Hangi kaynağa güvenebiliriz?", "source_scorecard")]
    [InlineData("En çok sapan tesis hangisi?", "rank_plants")]
    [InlineData("P02 ile P05'i karşılaştır", "compare_plants")]
    [InlineData("P01 neden hedefin altında?", "get_plant_hourly")]
    [InlineData("bugun duran tesis var mi", "detect_stoppages")]          // Türkçe karakter olmadan
    [InlineData("09:00-11:00 arasi uretim neden dustu", "analyze_change")] // Türkçe karakter olmadan
    public async Task Deterministic_agent_routes_new_questions(string question, string expectedFirstTool)
    {
        var a = await Agent().AskAsync(null, question);
        Assert.NotEmpty(a.ToolCalls);
        Assert.Equal(expectedFirstTool, a.ToolCalls[0].Tool);
        Assert.DoesNotContain(a.ToolCalls, c => c.IsError);
    }

    [Fact]
    public async Task As_of_question_without_time_asks_for_clarification()
    {
        var a = await Agent().AskAsync(null, "Sonradan ne değişti?");
        Assert.NotNull(a.Clarification);
    }

    [Fact]
    public void Turkish_folding()
    {
        Assert.Equal("dusus durus ozet", QueryParser.Fold("Düşüş DURUŞ özet"));
    }
}
