using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Greenbyte.Application;
using Greenbyte.Application.Players;
using Greenbyte.Compiler;
using Greenbyte.Execution;
using Greenbyte.GameEngine;
using Greenbyte.LanguageServer;
using System.Text.Json;
using Greenbyte.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

if (!builder.Environment.IsDevelopment()) builder.Logging.AddJsonConsole();

var postgres = builder.Configuration.GetConnectionString("Postgres");
if (!string.IsNullOrWhiteSpace(postgres))
    builder.Services.AddPostgres(postgres);
else
    builder.Services.AddSingleton<IPlayerStore, InMemoryPlayerStore>(); // прогресс не переживёт перезапуск

builder.Services.Configure<ExecutionOptions>(builder.Configuration.GetSection("Execution"));
builder.Services.AddSingleton<CompilerService>();
builder.Services.AddSingleton<ICodeExecutor, ProcessCodeExecutor>();
builder.Services.AddSingleton<RunProgramService>();
builder.Services.AddSingleton<PlayerService>();
builder.Services.AddSingleton<LanguageService>();
builder.Services.AddSingleton<LanguageServerHost>();

var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
              ?? new[] { "http://localhost:5173" };
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("run", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("lsp", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("register", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 64 * 1024);

var app = builder.Build();

app.UseCors();
app.UseRateLimiter();

// Миграции применяются при старте, если настроена БД.
if (app.Services.GetService<MigrationRunner>() is { } migrations)
    await migrations.MigrateAsync();
else
    app.Logger.LogWarning("PostgreSQL не настроен: прогресс игроков хранится в памяти и пропадёт при перезапуске.");

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));

// ---------- каталог ----------
app.MapGet("/api/levels", (RunProgramService service) => Results.Ok(service.GetLevels()));

app.MapGet("/api/levels/{id}", (string id, RunProgramService service) =>
    service.GetLevel(id) is { } level ? Results.Ok(level) : Results.NotFound());

app.MapGet("/api/technologies", () => Results.Ok(PlayerService.TechnologyCatalog()));
app.MapGet("/api/achievements", () => Results.Ok(PlayerService.AchievementCatalog()));

// ---------- игрок (гостевой аккаунт) ----------
app.MapPost("/api/players", async (PlayerService players, CancellationToken ct) =>
{
    var (account, token) = await players.RegisterGuestAsync(ct);
    // токен показывается один раз; на сервере хранится только его хеш
    return Results.Ok(new { playerId = account.Id, username = account.Username, token });
}).RequireRateLimiting("register");

app.MapGet("/api/me", async (HttpContext http, PlayerService players, CancellationToken ct) =>
{
    var auth = await players.AuthenticateAsync(http.Request.Headers.Authorization, ct);
    if (auth.Id is not { } id) return Results.Unauthorized();
    return await players.GetMeAsync(id, ct) is { } me ? Results.Ok(me) : Results.Unauthorized();
});

app.MapPost("/api/me/technologies/{techId}", async (string techId, HttpContext http, PlayerService players, CancellationToken ct) =>
{
    var auth = await players.AuthenticateAsync(http.Request.Headers.Authorization, ct);
    if (auth.Id is not { } id) return Results.Unauthorized();

    var result = await players.UnlockTechnologyAsync(id, techId, ct);
    if (result is null) return Results.Unauthorized();
    return result.Error switch
    {
        TechUnlockError.None => Results.Ok(new { profile = result.Profile, technologies = result.Technologies }),
        TechUnlockError.Unknown => Results.NotFound(new { error = "unknown_technology" }),
        TechUnlockError.AlreadyUnlocked => Results.Conflict(new { error = "already_unlocked" }),
        TechUnlockError.PrerequisiteMissing => Results.Conflict(new { error = "prerequisite_missing" }),
        _ => Results.Conflict(new { error = "not_enough_points" })
    };
});

// ---------- библиотека программ ----------
app.MapGet("/api/programs", async (HttpContext http, PlayerService players, CancellationToken ct) =>
{
    var auth = await players.AuthenticateAsync(http.Request.Headers.Authorization, ct);
    return auth.Id is { } id ? Results.Ok(await players.ListProgramsAsync(id, ct)) : Results.Unauthorized();
});

app.MapPost("/api/programs", async (SaveProgramRequest body, HttpContext http, PlayerService players, CancellationToken ct) =>
{
    var auth = await players.AuthenticateAsync(http.Request.Headers.Authorization, ct);
    if (auth.Id is not { } id) return Results.Unauthorized();
    try
    {
        return Results.Ok(await players.SaveProgramAsync(id, body.Name, body.Source, ct));
    }
    catch (ProgramValidationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapDelete("/api/programs/{programId:guid}", async (Guid programId, HttpContext http, PlayerService players, CancellationToken ct) =>
{
    var auth = await players.AuthenticateAsync(http.Request.Headers.Authorization, ct);
    if (auth.Id is not { } id) return Results.Unauthorized();
    return await players.DeleteProgramAsync(id, programId, ct) ? Results.NoContent() : Results.NotFound();
});

// ---------- языковой сервер (LSP поверх HTTP) ----------
// Полезная нагрузка — JSON-RPC 2.0 с методами LSP; код программы не исполняется.
app.MapPost("/api/lsp", (JsonElement request, LanguageServerHost lsp) =>
    lsp.Handle(request) is { } response ? Results.Json(response) : Results.NoContent())
    .RequireRateLimiting("lsp");

// ---------- запуск программы ----------
// Без токена — анонимный запуск (ничего не сохраняется). С токеном — прогресс засчитывается.
app.MapPost("/api/run", async (RunRequest request, HttpContext http, RunProgramService runs, PlayerService players, CancellationToken ct) =>
{
    var level = Levels.Find(request.LevelId);
    if (level is null) return Results.NotFound();

    var auth = await players.AuthenticateAsync(http.Request.Headers.Authorization, ct);
    if (auth.Provided && auth.Id is null) return Results.Unauthorized();

    if (auth.Id is { } playerId && !await players.IsMissionUnlockedAsync(playerId, level.Id, ct))
        return Results.Json(new { error = "mission_locked" }, statusCode: StatusCodes.Status403Forbidden);

    var response = await runs.RunAsync(request, ct);
    if (response is null) return Results.NotFound();

    if (auth.Id is { } id)
        response = response with { Progress = await players.RecordRunAsync(id, level, response, ct) };

    return Results.Ok(response);
}).RequireRateLimiting("run");

app.Run();

public sealed record SaveProgramRequest(string? Name, string? Source);

public partial class Program;
