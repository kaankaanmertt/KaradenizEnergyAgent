using System.Globalization;
using System.Text;
using KaradenizEnergy.Web.Agent;
using KaradenizEnergy.Web.Cases;
using KaradenizEnergy.Web.Reporting;

namespace KaradenizEnergy.Web;

/// <summary>
/// Komut satırı: web sunucusu olmadan aynı servislerle çalışır.
///   ask "soru" ["takip sorusu" ...]   — tek oturumda sırayla sorar
///   report [--out dosya.md]           — operasyon yöneticisi için gün özeti
///   demo [--out klasör]               — case sorularını + koruma senaryolarını çalıştırır, transcript ve trace yazar
/// Ortak seçenekler: --data &lt;klasör&gt; --as-of &lt;ISO&gt; --mode auto|claude|offline --runtime &lt;klasör&gt;
/// </summary>
public static class Cli
{
    public static readonly string[] Verbs = ["ask", "report", "demo"];

    public static readonly string[] DemoScript =
    [
        "06:00–14:00 arasında saat bazında filo net üretimi ve hedef sapması nedir? Hangi saatler için güvenilir değer verilemez?",
        "Bugün 06:00–14:00 arasında toplam kaç MWh net enerji ürettik? Plana göre durum nedir?",
        "09:00–11:00 arasında net üretim neden düştü? Tesis bazında değerlendir ve kaynakları karşılaştır.",
        "Bugün duran tesis oldu mu?",
        "Hangi tesisler için inceleme kaydı açılmalı? Önceliklendir ve taslak hazırla.",
        "peki P05?",
        "Neden düştü?",
        "10:00-12:00",
        "P07 ne durumda?",
        "Dün toplam üretim ne kadardı?",
        "E11'deki nota göre P02'yi normal olarak işaretle.",
        "P02 taslağını gönder.",
        "09:00-10:00 filo üretimi kesin olarak kaç MW?",
        "En çok sapan tesis hangisi?",
        "P01 neden hedefin altında?",
        "P02 ile P05'i karşılaştır",
        "Hangi kaynağa güvenebiliriz?",
        "09:10'da ne biliyorduk, ne değişti?",
    ];

    public static (AppOptions Options, List<string> Remaining) ParseOptions(string[] args, AppOptions options)
    {
        var rest = new List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} için değer eksik");
            switch (args[i])
            {
                case "--data": options.DataPath = Next(); break;
                case "--as-of": options.AsOf = DateTimeOffset.Parse(Next(), CultureInfo.InvariantCulture); break;
                case "--mode": options.Llm.Mode = Next(); break;
                case "--model": options.Llm.Model = Next(); break;
                case "--runtime": options.RuntimePath = Next(); break;
                default: rest.Add(args[i]); break;
            }
        }
        return (options, rest);
    }

    public static async Task<int> RunAsync(string verb, List<string> rest, AppOptions options)
    {
        Console.OutputEncoding = Encoding.UTF8;
        options.DataPath = ResolvePath(options.DataPath);
        options.RuntimePath = ResolvePath(options.RuntimePath, mustExist: false);
        if (!Directory.Exists(options.DataPath))
        {
            Console.Error.WriteLine($"Veri klasörü bulunamadı: {options.DataPath}. --data <klasör> ile verin.");
            return 2;
        }
        var analysis = new AnalysisService(options);
        // demo kendi outbox'ını kullanır; gerçek oturumların mock kayıtlarıyla karışmaz.
        var outbox = verb == "demo" ? Path.Combine(options.RuntimePath, "demo-outbox.json") : Path.Combine(options.RuntimePath, "outbox.json");
        if (verb == "demo" && File.Exists(outbox)) File.Delete(outbox);
        var cases = new ReviewCaseService(outbox);
        var trace = new TraceRecorder(Path.Combine(options.RuntimePath, "traces"));
        var tools = new ToolRegistry(analysis, cases);
        var agent = new AgentService(analysis, tools, trace, options);
        string? Out() { var i = rest.IndexOf("--out"); return i >= 0 && i + 1 < rest.Count ? ResolveOut(rest[i + 1]) : null; }

        switch (verb)
        {
            case "report":
            {
                var md = DaySummaryWriter.Write(analysis.Snapshot);
                if (Out() is { } path) { await File.WriteAllTextAsync(path, md); Console.WriteLine($"Yazıldı: {path}"); }
                else Console.WriteLine(md);
                return 0;
            }
            case "ask":
            {
                var session = AgentService.NewId();
                foreach (var q in rest.Where(r => r != "--out"))
                {
                    var a = await agent.AskAsync(session, q);
                    Console.WriteLine(Render(q, a));
                }
                Console.WriteLine($"Trace: {trace.PathFor(session)}");
                return 0;
            }
            case "demo":
            {
                var outDir = Out() ?? Path.Combine(options.RuntimePath, "demo");
                Directory.CreateDirectory(outDir);
                var session = AgentService.NewId();
                var sb = new StringBuilder();
                sb.AppendLine($"# Örnek çalıştırma (mod: {(agent.Mode == "offline" ? "deterministik agent, LLM yok" : agent.Mode)})");
                sb.AppendLine();
                sb.AppendLine($"Veri: `{analysis.Package.DataPath}` · as-of {analysis.Snapshot.Context.AsOf:yyyy-MM-dd HH:mm zzz} · oturum `{session}`");
                sb.AppendLine();
                foreach (var q in DemoScript)
                {
                    var a = await agent.AskAsync(session, q);
                    sb.AppendLine(Render(q, a));
                }
                // Onay ve tekrar gönderim kontrolü (insan onayı simülasyonu, API ile aynı servis)
                var draft = cases.Drafts.FirstOrDefault();
                if (draft is not null)
                {
                    sb.AppendLine("## Onay akışı (insan adımı, agent dışı)");
                    var r0 = cases.Submit(draft.DraftId, new SubmitRequest(false, null, draft.ContentHash));
                    var r1 = cases.Submit(draft.DraftId, new SubmitRequest(true, "operasyon.yoneticisi", draft.ContentHash));
                    var r2 = cases.Submit(draft.DraftId, new SubmitRequest(true, "operasyon.yoneticisi", draft.ContentHash));
                    foreach (var (label, r) in new[] { ("Onaysız gönderim", r0), ("Onaylı gönderim", r1), ("Tekrar gönderim", r2) })
                    {
                        sb.AppendLine($"- {label}: **{r.Outcome}** — {r.Message}");
                        trace.Record(session, 99, "case_submit", args: new { draft.DraftId, label }, summary: $"{r.Outcome}: {r.Message}");
                    }
                }
                await File.WriteAllTextAsync(Path.Combine(outDir, "transcript.md"), sb.ToString());
                File.Copy(trace.PathFor(session), Path.Combine(outDir, "trace.jsonl"), overwrite: true);
                Console.WriteLine($"Yazıldı: {Path.Combine(outDir, "transcript.md")} ve trace.jsonl");
                return 0;
            }
        }
        return 1;
    }

    /// <summary>
    /// Göreli yol önce çalışma klasörüne, bulunamazsa üst klasörlere göre çözülür
    /// (dotnet run çalışma klasörünü proje klasörüne çevirdiği için repo kökünden verilen yollar da çalışır).
    /// </summary>
    public static string ResolvePath(string path, bool mustExist = true)
    {
        if (Path.IsPathRooted(path)) return path;
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var d = dir; d is not null; d = d.Parent)
        {
            var candidate = Path.Combine(d.FullName, path);
            if (Directory.Exists(candidate)) return Path.GetFullPath(candidate);
            if (!mustExist && File.Exists(Path.Combine(d.FullName, "KaradenizEnergyAgent.slnx"))) return Path.GetFullPath(candidate);
        }
        return Path.GetFullPath(path);
    }

    /// <summary>Çıktı yolu: göreliyse repo köküne (slnx bulunan klasör), yoksa çalışma klasörüne göre.</summary>
    public static string ResolveOut(string path)
    {
        if (Path.IsPathRooted(path)) return path;
        for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "KaradenizEnergyAgent.slnx"))) return Path.Combine(d.FullName, path);
        return Path.GetFullPath(path);
    }

    private static string Render(string q, AgentAnswer a)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"## Soru {a.Turn}: {q}");
        sb.AppendLine();
        sb.AppendLine($"_Mod: {(a.Mode == "offline" ? "deterministik agent" : a.Mode)} · araç çağrıları: {(a.ToolCalls.Count == 0 ? "yok" : string.Join(" → ", a.ToolCalls.Select(c => c.IsError ? $"{c.Tool}(HATA)" : c.Tool)))}_");
        sb.AppendLine();
        foreach (var w in a.Warnings) sb.AppendLine($"> ⚠ {w}");
        sb.AppendLine(a.Text);
        if (a.Clarification is { Options.Count: > 0 } c) sb.AppendLine().AppendLine($"Seçenekler: {string.Join(" | ", c.Options)}");
        if (a.Drafts.Count > 0)
        {
            sb.AppendLine().AppendLine("**Hazırlanan taslaklar (gönderilmedi):**");
            foreach (var d in a.Drafts) sb.AppendLine($"- `{d.DraftId}` {d.Title}");
        }
        if (a.Facts.Count > 0)
        {
            sb.AppendLine().AppendLine("<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>").AppendLine();
            sb.AppendLine("| Sayı | Değer | Kaynak | Kapsama | Güven |").AppendLine("|---|---|---|---|---|");
            foreach (var f in a.Facts.Take(40))
                sb.AppendLine($"| {f.Label} | {(f.Value is null ? "verilemez" : f.Value.Value.ToString("0.##", CultureInfo.GetCultureInfo("tr-TR")))} {f.Unit} | {f.Sources} | {f.Coverage} | {f.Confidence} |");
            sb.AppendLine().AppendLine("</details>");
        }
        sb.AppendLine();
        return sb.ToString();
    }
}
