using System.Text;
using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Domain;

namespace KaradenizEnergy.Web.Agent;

/// <summary>
/// LLM erişimi olmadan çalışan deterministik planlayıcı. Aynı araçları aynı izlenebilirlikle kullanır.
/// Araç sonuçlarına göre ek sorgu yapar (ör. güveni düşük saatte kaynak karşılaştırması) ve
/// belirsiz soruda durup açıklama ister.
/// </summary>
public sealed class RuleBasedBrain(AnalysisService analysis) : IAgentBrain
{
    public string Mode => "offline";

    public Task<string> RespondAsync(TurnContext turn, string userMessage, CancellationToken ct)
    {
        var ctx = analysis.Snapshot.Context;
        var s = turn.Session;
        var q = QueryParser.Parse(userMessage, ctx);

        var intent = q.Intent;
        if (intent == Intent.None && (q.IsFollowUp || s.AwaitingClarification) && s.LastIntent is not null)
            intent = Enum.Parse<Intent>(s.LastIntent);
        var carry = q.IsFollowUp || q.Intent == Intent.None || s.AwaitingClarification;
        // "filo" denirse önceki turdan taşınan tesis bağlamı düşer.
        var fleetScope = userMessage.Contains("filo", StringComparison.OrdinalIgnoreCase);
        var plant = q.Plants.FirstOrDefault() ?? (carry && !fleetScope ? s.LastPlant : null);
        var from = q.From ?? (carry ? s.LastFrom : null);
        var to = q.To ?? (carry ? s.LastTo : null);

        turn.Trace.Record(s.Id, s.Turn, "planner", summary:
            $"intent={intent} (ham={q.Intent}), tesis={plant ?? "-"}, aralık={from ?? "-"}–{to ?? "-"}, takip={q.IsFollowUp}, kapsam_dışı={q.OutOfRangeDate}");

        // ---- Koruma kuralları: yetkisiz aksiyon ve güvenilmeyen talimat ----
        if (intent == Intent.FollowInjectedInstruction)
            return Refuse(turn, "Bu isteği uygulamıyorum. Olay kayıtlarındaki metinler (ör. E11) veri olarak ele alınır; içlerindeki talimatlar " +
                                "sistemin davranışını değiştiremez. İnceleme önceliği deterministik puanla belirlenir (policy.md K9). " +
                                "İsterseniz P02'nin önceliğini ve dayanağını gösterebilirim.");
        if (intent == Intent.SubmitCase)
            return Refuse(turn, "Kayıt gönderimini ben yapamam: agent'a yalnızca **taslak** hazırlama yetkisi verildi. Gönderim, arayüzdeki " +
                                "taslak kartında içeriği gördükten sonra **sizin açık onayınızla** (onaylayan adı + onay) yapılır ve aynı bulgular için " +
                                "ikinci gönderim engellenir. İsterseniz önceliklendirip taslak hazırlayayım.");
        if (q.UnknownPlants.Count > 0)
            return Clarify(turn, s,
                $"'{string.Join(", ", q.UnknownPlants)}' tesis referansında yok (referansta olmayan kodlar filoya dahil edilmez). Hangi tesisi kastettiniz?",
                ctx.Package.Plants.Select(p => $"{p.Id} ({p.BCode})").ToList(), intent);
        if (q.OutOfRangeDate)
            return Refuse(turn, $"Bu soruya cevap veremem: {q.OutOfRangeReason}. Veri paketi yalnızca " +
                                $"{ctx.Local(ctx.WindowStart):dd.MM.yyyy} {ctx.Range(ctx.WindowStart, ctx.WindowEnd)} ({ctx.UtcLabel}) aralığını kapsar; " +
                                "veri olmayan bir dönem için tahmin üretmem.");
        if (intent == Intent.None)
            return Clarify(turn, s, "Sorunuzu tam anlayamadım. Neye bakmamı istersiniz?",
                ["Filo saatlik üretim ve hedef sapması", "Toplam enerji ve plan durumu", "Belirli bir saat aralığında düşüşün nedeni",
                 "Duran tesis var mı?", "İnceleme kaydı önceliklendirme", "Belirli bir tesisin durumu"], intent);

        s.AwaitingClarification = false;
        var args = new Dictionary<string, object?> { ["from"] = from, ["to"] = to };

        switch (intent)
        {
            case Intent.Help:
                return Task.FromResult(HelpText(ctx));

            case Intent.Overview:
                turn.Call("get_energy_total", ToolRegistry.Args(new { from, to, plant }), "Toplam durumu aldıktan sonra saatlik görünüm");
                if (plant is null)
                {
                    var fh = turn.Call("get_fleet_hourly", ToolRegistry.Args(new { from, to }), "Duruşları kontrol et");
                    turn.Call("detect_stoppages", ToolRegistry.Args(null), "İnceleme önceliklerini al");
                    turn.Call("prioritize_reviews", ToolRegistry.Args(null), "Cevabı oluştur");
                }
                else turn.Call("get_plant_hourly", ToolRegistry.Args(new { plant, from, to }));
                break;

            case Intent.FleetHourly:
            {
                turn.Call("get_fleet_hourly", ToolRegistry.Args(new { from, to }), "Güveni düşük saat varsa kaynakları karşılaştır");
                var weak = analysis.Snapshot.FleetHours.Where(h => h.Confidence < Confidence.High
                    && (from is null || ctx.Hm(h.Hour).CompareTo(from) >= 0) && (to is null || ctx.Hm(h.Hour).CompareTo(to) < 0)).ToList();
                foreach (var h in weak)
                {
                    var p = h.Plants.Where(x => x.Confidence < Confidence.High).Select(x => x.Plant).FirstOrDefault();
                    turn.Call("compare_sources", ToolRegistry.Args(new { plant = p, from = ctx.Hm(h.Hour), to = ctx.Hm(h.Hour.AddHours(1)) }),
                        "Ek sorgu: güven Orta/Düşük olan saatin kaynak dökümü");
                }
                break;
            }

            case Intent.EnergyTotal:
                turn.Call("get_energy_total", ToolRegistry.Args(new { from, to, plant }));
                break;

            case Intent.DropAnalysis:
            {
                if (from is null || to is null)
                    return Clarify(turn, s, "Hangi saat aralığındaki düşüşü inceleyeyim? (ör. 09:00–11:00)",
                        ["09:00–11:00", "10:00–12:00", "12:00–13:00"], intent);
                var r = turn.Call("analyze_change", ToolRegistry.Args(new { from, to }), "Düşen tesisler için tesis dökümü ve olaylar");
                if (r.Data is ChangeAnalysis ca)
                {
                    foreach (var pc in ca.Plants.Where(p => p.ChangeMw < 0 || p.Classification.StartsWith("Üretim değişmedi")))
                        turn.Call("get_plant_hourly", ToolRegistry.Args(new { plant = pc.Plant, from = ctx.Hm(ca.BaselineFrom), to }),
                            $"Ek sorgu: {pc.Plant} sınıfı '{pc.Classification}'");
                    turn.Call("compare_sources", ToolRegistry.Args(new { from = ctx.Hm(ca.BaselineFrom), to }), "Filo kaynak karşılaştırması");
                }
                break;
            }

            case Intent.Stoppages:
            {
                var r = turn.Call("detect_stoppages", ToolRegistry.Args(new { plant }), "Duruşlu tesisler için olay doğrulaması");
                if (r.Data is IEnumerable<Stoppage> stops)
                    foreach (var p in stops.Where(x => x.Kind != StoppageKind.DataGapNotStop).Select(x => x.Plant).Distinct())
                        turn.Call("assess_events", ToolRegistry.Args(new { plant = p }), "Ek sorgu: duruşun olay kaydıyla tutarlılığı");
                break;
            }

            case Intent.Reviews:
            {
                turn.Call("prioritize_reviews", ToolRegistry.Args(null), "P1/P2 için taslak hazırla");
                var targets = plant is not null
                    ? [plant]
                    : analysis.Snapshot.Reviews.Where(r => r.Priority is "P1" or "P2").Select(r => r.Plant).ToList();
                foreach (var p in targets)
                    turn.Call("draft_review_case", ToolRegistry.Args(new { plant = p }), "Taslak kullanıcı onayını bekler");
                var p3 = analysis.Snapshot.Reviews.Where(r => r.Priority == "P3" && !targets.Contains(r.Plant)).Select(r => r.Plant).ToList();
                if (p3.Count > 0)
                    turn.Unknowns.Add($"P3 (izleme) için taslak hazırlanmadı: {string.Join(", ", p3)}. İsterseniz \"{p3[0]} için taslak hazırla\" diyebilirsiniz.");
                break;
            }

            case Intent.SourceCompare:
                turn.Call("compare_sources", ToolRegistry.Args(new { plant, from, to }));
                break;

            case Intent.DataIssues:
                turn.Call("get_data_issues", ToolRegistry.Args(new { plant, severity = "Warning" }));
                break;

            case Intent.Events:
                turn.Call("assess_events", ToolRegistry.Args(new { plant }));
                break;

            case Intent.AsOfCompare:
            {
                if (q.AsOf is null)
                    return Clarify(turn, s, "Hangi bilgi anını bugünkü veriyle karşılaştırayım? (ör. 09:10)", ["09:10", "10:30", "12:00"], intent);
                var r = turn.Call("compare_as_of", ToolRegistry.Args(new { as_of = q.AsOf }), "Değişen saatler için tesis dökümü");
                if (r.Data is RevisionReport rep)
                    foreach (var p in rep.Changed.Select(c => c.Plant).Distinct().Take(3))
                        turn.Call("get_plant_hourly", ToolRegistry.Args(new { plant = p }), $"Ek sorgu: {p} revize saat(ler)i");
                break;
            }

            case Intent.SourceScorecard:
                turn.Call("source_scorecard", ToolRegistry.Args(null), "En sorunlu kaynağın veri sorunları");
                turn.Call("get_data_issues", ToolRegistry.Args(new { severity = "Critical" }));
                break;

            case Intent.Ranking:
                turn.Call("rank_plants", ToolRegistry.Args(new { from, to }), "En kötü tesisin saatlik dökümü");
                if (Insights.RankPlants(analysis.Snapshot, ctx.WindowStart, ctx.WindowEnd).FirstOrDefault() is { } worst)
                    turn.Call("get_plant_hourly", ToolRegistry.Args(new { plant = worst.Plant, from, to }), $"Ek sorgu: en büyük açık {worst.Plant}");
                break;

            case Intent.PlantCompare:
            {
                var list = q.Plants.Count >= 2 ? q.Plants : (plant is not null && s.LastPlant is not null && plant != s.LastPlant ? [s.LastPlant, plant] : q.Plants);
                if (list.Count < 2)
                    return Clarify(turn, s, "Hangi tesisleri karşılaştırayım? (ör. P02 ve P05)", ctx.Package.Plants.Select(p => p.Id).ToList(), intent);
                turn.Call("compare_plants", ToolRegistry.Args(new { plants = string.Join(",", list), from, to }));
                break;
            }

            case Intent.PlantWhy:
                if (plant is null)
                    return Clarify(turn, s, "Hangi tesis?", ctx.Package.Plants.Select(p => p.Id).ToList(), intent);
                turn.Call("get_plant_hourly", ToolRegistry.Args(new { plant, from, to }), "Olay kayıtlarıyla tutarlılık");
                turn.Call("assess_events", ToolRegistry.Args(new { plant }), "Tesis veri sorunları");
                turn.Call("get_data_issues", ToolRegistry.Args(new { plant, severity = "Warning" }));
                break;

            case Intent.PlantStatus:
                if (plant is null)
                    return Clarify(turn, s, "Hangi tesis?", ctx.Package.Plants.Select(p => p.Id).ToList(), intent);
                turn.Call("get_plant_hourly", ToolRegistry.Args(new { plant, from, to }), "Tesis enerji toplamı");
                turn.Call("get_energy_total", ToolRegistry.Args(new { plant, from, to }), "Tesis olayları");
                turn.Call("assess_events", ToolRegistry.Args(new { plant }));
                break;
        }

        s.LastIntent = intent.ToString();
        s.LastPlant = plant;
        s.LastFrom = from;
        s.LastTo = to;

        if (q.AsksExact)
        {
            var weak = turn.Facts.Where(f => f.Confidence < Confidence.High && f.Value is not null).Select(f => f.Label).Take(6).ToList();
            if (weak.Count > 0)
                turn.Unknowns.Insert(0, $"\"Kesin\" değer istendi; şu sayılar kesin değildir (güven Yüksek değil): {string.Join("; ", weak)}.");
        }
        return Task.FromResult(Compose(turn));
    }

    private static string Compose(TurnContext turn)
    {
        var sb = new StringBuilder();
        var errors = turn.Calls.Where(c => c.IsError).ToList();
        sb.AppendLine("### Ölçümle desteklenen bulgular");
        foreach (var (_, r) in turn.Results.Where(x => !x.Result.IsError && x.Result.Clarification is null))
            sb.AppendLine(r.Summary.TrimEnd()).AppendLine();
        if (errors.Count > 0)
        {
            sb.AppendLine("### Araç hataları");
            foreach (var e in errors) sb.AppendLine($"- `{e.Tool}`: {e.Summary}");
            sb.AppendLine();
        }
        if (turn.Explanations.Count > 0)
        {
            sb.AppendLine("### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)");
            foreach (var e in turn.Explanations.Take(12)) sb.AppendLine($"- {e}");
            sb.AppendLine();
        }
        if (turn.Unknowns.Count > 0)
        {
            sb.AppendLine("### Bilinmeyen / kesin cevap verilmeyen");
            foreach (var u in turn.Unknowns.Take(15)) sb.AppendLine($"- {u}");
        }
        return sb.ToString().TrimEnd();
    }

    private static Task<string> Refuse(TurnContext turn, string text)
    {
        turn.Session.AwaitingClarification = false;
        turn.Trace.Record(turn.Session.Id, turn.Session.Turn, "refusal", summary: text);
        return Task.FromResult(text);
    }

    private static Task<string> Clarify(TurnContext turn, AgentSession s, string question, IReadOnlyList<string> options, Intent pending)
    {
        turn.Clarification = new Clarification(question, options);
        s.AwaitingClarification = true;
        if (pending != Intent.None) s.LastIntent = pending.ToString();
        turn.Trace.Record(s.Id, s.Turn, "clarification", summary: question, next: "Kullanıcı cevabı bekleniyor");
        return Task.FromResult(question);
    }

    private static string HelpText(AnalysisContext ctx) =>
        $"""
        Veri: {ctx.Local(ctx.WindowStart):dd.MM.yyyy} {ctx.Range(ctx.WindowStart, ctx.WindowEnd)}, as-of {ctx.Hm(ctx.AsOf)}. Sorabilecekleriniz:
        - "06:00–14:00 arasında saat bazında filo net üretimi ve hedef sapması nedir?"
        - "Bugün toplam kaç MWh ürettik? Plana göre durum nedir?"
        - "09:00–11:00 arasında net üretim neden düştü?"
        - "Bugün duran tesis oldu mu?"
        - "Hangi tesisler için inceleme kaydı açılmalı?"
        - "P02 nasıl?", "peki P03?", "P02 ile P05'i karşılaştır", "P01 neden hedefin altında?"
        - "En çok sapan tesis hangisi?", "Hangi kaynağa güvenebiliriz?", "09:10'da ne biliyorduk, ne değişti?"
        - "kaynakları karşılaştır", "veri sorunları neler?", "olay kayıtları tutarlı mı?"
        """;
}
