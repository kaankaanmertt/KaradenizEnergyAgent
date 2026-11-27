using System.Text.Json.Serialization;
using KaradenizEnergy.Web;
using KaradenizEnergy.Web.Agent;
using KaradenizEnergy.Web.Api;
using KaradenizEnergy.Web.Cases;

// Komut satırı modu: dotnet run -- ask|report|demo --data <klasör> ...
if (args.Length > 0 && Cli.Verbs.Contains(args[0]))
{
    var (cliOptions, rest) = Cli.ParseOptions(args[1..], new AppOptions());
    return await Cli.RunAsync(args[0], rest, cliOptions);
}

var builder = WebApplication.CreateBuilder(args);

// Seçenekler: appsettings.json "App" bölümü → ortam değişkeni (App__DataPath) → komut satırı (--data).
var options = builder.Configuration.GetSection("App").Get<AppOptions>() ?? new AppOptions();
var (opts, _) = Cli.ParseOptions(args, options);
opts.DataPath = Path.GetFullPath(opts.DataPath, builder.Environment.ContentRootPath);
opts.RuntimePath = Path.GetFullPath(opts.RuntimePath, builder.Environment.ContentRootPath);

builder.Services.AddSingleton(opts);
builder.Services.AddSingleton<AnalysisService>();
builder.Services.AddSingleton(_ => new ReviewCaseService(Path.Combine(opts.RuntimePath, "outbox.json")));
builder.Services.AddSingleton(_ => new TraceRecorder(Path.Combine(opts.RuntimePath, "traces")));
builder.Services.AddSingleton<ToolRegistry>();
builder.Services.AddSingleton(sp => new AgentService(
    sp.GetRequiredService<AnalysisService>(), sp.GetRequiredService<ToolRegistry>(),
    sp.GetRequiredService<TraceRecorder>(), opts, sp.GetRequiredService<ILogger<AgentService>>()));
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals;
});
builder.Services.AddCors(o => o.AddPolicy("dev", p => p.WithOrigins("http://localhost:5173").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.Logger.LogInformation("Veri klasörü: {Data} · Agent modu: {Mode}", opts.DataPath, app.Services.GetRequiredService<AgentService>().Mode);

if (app.Environment.IsDevelopment()) app.UseCors("dev");
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapApi();
app.MapFallbackToFile("index.html");

await app.RunAsync();
return 0;

public partial class Program;
