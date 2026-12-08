using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Greenbyte.Domain;
using Microsoft.Extensions.Logging;

namespace Greenbyte.Execution;

public sealed class ExecutionOptions
{
    public string DotnetPath { get; set; } = "dotnet";
    public string WorkerPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "Greenbyte.Worker.dll");
    public int TimeoutMs { get; set; } = 5000;
    public long MaxMemoryBytes { get; set; } = 256L * 1024 * 1024;
    public int MaxParallelRuns { get; set; } = 4;
    public int MaxOutputChars { get; set; } = 4_000_000;
}

public interface ICodeExecutor
{
    Task<ExecutionResult> ExecuteAsync(ExecutionRequest request, CancellationToken ct);
}

/// <summary>
/// Запускает пользовательскую сборку в ОТДЕЛЬНОМ процессе (Greenbyte.Worker): пустое окружение,
/// жёсткий лимит кучи (DOTNET_GCHeapHardLimit), лимит времени с принудительным Kill всего дерева,
/// ограничение объёма вывода. В продакшене процесс должен дополнительно жить в контейнере
/// без сети/привилегий (см. docs/architecture/security.md).
/// </summary>
public sealed class ProcessCodeExecutor : ICodeExecutor
{
    private readonly ExecutionOptions _options;
    private readonly SemaphoreSlim _slots;
    private readonly ILogger<ProcessCodeExecutor> _logger;

    public ProcessCodeExecutor(Microsoft.Extensions.Options.IOptions<ExecutionOptions> options, ILogger<ProcessCodeExecutor> logger)
    {
        _logger = logger;
        _options = options.Value;
        _slots = new SemaphoreSlim(Math.Max(1, _options.MaxParallelRuns));
    }

    public async Task<ExecutionResult> ExecuteAsync(ExecutionRequest request, CancellationToken ct)
    {
        await _slots.WaitAsync(ct);
        try
        {
            return await RunAsync(request, ct);
        }
        finally
        {
            _slots.Release();
        }
    }

    private async Task<ExecutionResult> RunAsync(ExecutionRequest request, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _options.DotnetPath,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8
        };
        psi.ArgumentList.Add(_options.WorkerPath);

        // Пустое окружение: никаких секретов API в процессе с пользовательским кодом.
        psi.Environment.Clear();
        foreach (var key in new[] { "PATH", "DOTNET_ROOT" })
            if (Environment.GetEnvironmentVariable(key) is { } value)
                psi.Environment[key] = value;
        psi.Environment["HOME"] = Path.GetTempPath();
        psi.Environment["DOTNET_GCHeapHardLimit"] = "0x" + _options.MaxMemoryBytes.ToString("X");
        psi.Environment["DOTNET_gcServer"] = "0";
        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["DOTNET_NOLOGO"] = "1";

        using var process = new Process { StartInfo = psi };
        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            return Error("worker_error", $"Не удалось запустить исполнитель: {ex.Message}");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_options.TimeoutMs);

        try
        {
            var json = JsonSerializer.Serialize(request, GreenbyteJson.Options);
            await process.StandardInput.WriteAsync(json.AsMemory(), timeout.Token);
            process.StandardInput.Close();

            var stdout = ReadLimitedAsync(process.StandardOutput, _options.MaxOutputChars, timeout.Token);
            var stderr = ReadLimitedAsync(process.StandardError, 64_000, timeout.Token);

            await process.WaitForExitAsync(timeout.Token);
            var output = await stdout;
            var errors = await stderr;

            if (output is null)
                return Error("worker_error", "Исполнитель вернул слишком большой результат.");

            if (string.IsNullOrWhiteSpace(output))
                return Error("runtime_error",
                    $"Программа аварийно завершилась (код {process.ExitCode}). {Truncate(errors, 300)}".Trim());

            return JsonSerializer.Deserialize<ExecutionResult>(output, GreenbyteJson.Options)
                   ?? Error("worker_error", "Пустой ответ исполнителя.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Worker killed: timeout {Timeout} ms", _options.TimeoutMs);
            return Error("timeout",
                $"Превышен лимит времени ({_options.TimeoutMs} мс). Возможно, в программе бесконечный цикл.");
        }
        catch (JsonException ex)
        {
            return Error("worker_error", $"Некорректный ответ исполнителя: {ex.Message}");
        }
        finally
        {
            KillTree(process);
        }
    }

    private static async Task<string?> ReadLimitedAsync(StreamReader reader, int maxChars, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var buffer = new char[8192];
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(), ct)) > 0)
        {
            if (sb.Length + read > maxChars) return null;
            sb.Append(buffer, 0, read);
        }
        return sb.ToString();
    }

    private static void KillTree(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
        catch
        {
            // процесс уже завершился
        }
    }

    private static string Truncate(string? s, int max) =>
        string.IsNullOrEmpty(s) ? "" : s.Length <= max ? s : s[..max];

    private static ExecutionResult Error(string status, string message) =>
        new(status, Array.Empty<SimEvent>(), null, null, message, null);
}
