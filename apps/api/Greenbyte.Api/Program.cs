using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Greenbyte.Application;
using Greenbyte.Compiler;
using Greenbyte.Domain;
using Greenbyte.Execution;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.Configure<ExecutionOptions>(builder.Configuration.GetSection("Execution"));
builder.Services.AddSingleton<CompilerService>();
builder.Services.AddSingleton<ICodeExecutor, ProcessCodeExecutor>();
builder.Services.AddSingleton<RunProgramService>();

var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
              ?? new[] { "http://localhost:5173" };
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("run", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});

builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 64 * 1024);

var app = builder.Build();

app.UseCors();
app.UseRateLimiter();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/levels/{id}", (string id, RunProgramService service) =>
    service.GetLevel(id) is { } level ? Results.Ok(level) : Results.NotFound());

app.MapPost("/api/run", async (RunRequest request, RunProgramService service, CancellationToken ct) =>
    await service.RunAsync(request, ct) is { } response ? Results.Ok(response) : Results.NotFound())
    .RequireRateLimiting("run");

app.Run();

public partial class Program;
