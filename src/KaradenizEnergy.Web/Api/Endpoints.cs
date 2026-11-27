using KaradenizEnergy.Web.Agent;
using KaradenizEnergy.Web.Analytics;
using KaradenizEnergy.Web.Cases;
using KaradenizEnergy.Web.Data;
using KaradenizEnergy.Web.Reporting;

namespace KaradenizEnergy.Web.Api;

public sealed record ChatRequest(string? SessionId, string Message);
public sealed record DraftRequest(string Plant);
public sealed record ActivateRequest(string PackageId, string? AsOf);

public static class Endpoints
{
    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/meta", (AnalysisService a, AgentService agent) =>
        {
            var c = a.Snapshot.Context;
            return Results.Ok(new
            {
                dataPath = a.Package.DataPath,
                window = new { from = c.WindowStart, to = c.WindowEnd },
                asOf = c.AsOf,
                reportingOffset = c.ReportingOffset.ToString(@"hh\:mm"),
                plants = a.Package.Plants,
                files = a.Package.Files,
                llmMode = agent.Mode,
                agentMode = agent.ModeInfo,
                package = new { id = a.PackageId, name = a.PackageName, asOfOverride = a.AsOfOverride },
                policy = a.Options.Policy
            });
        });

        api.MapGet("/dashboard", (AnalysisService a) =>
        {
            var s = a.Snapshot;
            var c = s.Context;
            var total = s.Energy(c.WindowStart, c.WindowEnd);
            return Results.Ok(new
            {
                asOf = c.AsOf,
                window = new { from = c.WindowStart, to = c.WindowEnd },
                total,
                plantTotals = a.Package.Plants.Select(p => s.Energy(c.WindowStart, c.WindowEnd, p.Id)),
                fleetHours = s.FleetHours.Select(f => new
                {
                    f.Hour, f.ValueMw, f.TargetMw, f.DeviationMw, f.Confidence, f.RangeMin, f.RangeMax, f.BySource, f.Notes
                }),
                plantHours = s.PlantHours,
                issues = s.Issues,
                stoppages = s.Stoppages,
                events = s.EventAssessments,
                unexplained = s.Unexplained,
                reviews = s.Reviews
            });
        });

        api.MapGet("/insights", (AnalysisService a) =>
        {
            var s = a.Snapshot;
            return Results.Ok(new
            {
                sources = Insights.SourceScorecard(s),
                ranking = Insights.RankPlants(s, s.Context.WindowStart, s.Context.WindowEnd)
            });
        });

        api.MapPost("/chat", async (ChatRequest req, AgentService agent, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Message)) return Results.BadRequest(new { error = "Mesaj boş." });
            if (req.Message.Length > 2000) return Results.BadRequest(new { error = "Mesaj çok uzun (en fazla 2000 karakter)." });
            return Results.Ok(await agent.AskAsync(req.SessionId, req.Message.Trim(), ct));
        });

        api.MapGet("/sessions/{id}/trace", (string id, AgentService agent) => Results.Ok(agent.Trace.Get(id)));

        api.MapGet("/cases", (ReviewCaseService cases) => Results.Ok(new { drafts = cases.Drafts, outbox = cases.Outbox() }));

        api.MapPost("/cases/draft", (DraftRequest req, AnalysisService a, ReviewCaseService cases) =>
        {
            var c = a.Snapshot.Reviews.FirstOrDefault(r => string.Equals(r.Plant, a.Package.FindPlant(req.Plant)?.Id ?? req.Plant, StringComparison.OrdinalIgnoreCase));
            return c is null
                ? Results.NotFound(new { error = $"{req.Plant} için inceleme gerektiren bulgu yok." })
                : Results.Ok(cases.CreateDraft(c, a.Snapshot.Context));
        });

        // Gönderim yalnızca insan onayıyla: agent'ın bu uca erişimi yoktur (araç olarak tanımlı değildir).
        api.MapPost("/cases/{draftId}/submit", (string draftId, SubmitRequest req, ReviewCaseService cases, TraceRecorder trace) =>
        {
            var r = cases.Submit(draftId, req);
            trace.Record("cases", 0, "case_submit", args: new { draftId, req.Confirm, req.ApprovedBy }, summary: $"{r.Outcome}: {r.Message}");
            return r.Outcome switch
            {
                SubmitOutcome.Submitted => Results.Ok(r),
                SubmitOutcome.Duplicate => Results.Conflict(r),
                SubmitOutcome.NotFound => Results.NotFound(r),
                _ => Results.BadRequest(r)
            };
        });

        api.MapGet("/report/day-summary", (AnalysisService a) => Results.Text(DaySummaryWriter.Write(a.Snapshot), "text/markdown; charset=utf-8"));

        // ---- Veri paketleri: listeleme, içe aktarma, etkinleştirme (as-of dahil) ----
        api.MapGet("/packages", (PackageService p, AnalysisService a) =>
            Results.Ok(new { active = a.PackageId, asOfOverride = a.AsOfOverride, packages = p.List() }));

        api.MapPost("/packages/import", async (HttpRequest req, PackageService p) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest(new { error = "multipart/form-data bekleniyor." });
            var form = await req.ReadFormAsync();
            if (form.Files.Count == 0) return Results.BadRequest(new { error = "Dosya seçilmedi." });
            var uploads = new List<ImportFile>();
            foreach (var f in form.Files)
            {
                if (f.Length > PackageService.MaxTotalBytes) return Results.BadRequest(new { error = $"{f.FileName} çok büyük." });
                using var ms = new MemoryStream();
                await f.CopyToAsync(ms);
                uploads.Add(new ImportFile(Path.GetFileName(f.FileName), ms.ToArray()));
            }
            var result = p.Import(form["name"].FirstOrDefault(), uploads);
            return result.Ok ? Results.Ok(result) : Results.UnprocessableEntity(result);
        }).DisableAntiforgery();

        api.MapPost("/packages/activate", (ActivateRequest req, PackageService p, AnalysisService a, AgentService agent, ReviewCaseService cases, TraceRecorder trace) =>
        {
            var pkg = p.Find(req.PackageId);
            if (pkg is null) return Results.NotFound(new { error = $"Paket bulunamadı: {req.PackageId}" });
            DateTimeOffset? asOf = null;
            if (!string.IsNullOrWhiteSpace(req.AsOf))
            {
                if (!DateTimeOffset.TryParse(req.AsOf, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t))
                    return Results.BadRequest(new { error = $"As-of okunamadı: {req.AsOf}" });
                asOf = t;
            }
            var changed = pkg.Id != a.PackageId;
            var s = a.Activate(pkg.Id, pkg.Name, pkg.Path, asOf);
            agent.ResetSessions();
            if (changed) cases.ClearDrafts();
            trace.Record("packages", 0, "package_activate", args: new { pkg.Id, pkg.Name, asOf },
                summary: $"{pkg.Name}: {s.Context.Package.Plants.Count} tesis, {s.Issues.Count} veri sorunu, as-of {s.Context.AsOf:yyyy-MM-dd HH:mm zzz}");
            return Results.Ok(new { active = pkg.Id, asOf = s.Context.AsOf, plants = s.Context.Package.Plants.Count, issues = s.Issues.Count });
        });
    }
}
