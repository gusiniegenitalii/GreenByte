using System.Text.Json;
using Greenbyte.Domain;

// Протокол: JSON ExecutionRequest со stdin → JSON ExecutionResult в stdout. Больше ничего не пишем.
ExecutionResult result;
try
{
    var input = Console.In.ReadToEnd();
    var request = JsonSerializer.Deserialize<ExecutionRequest>(input, GreenbyteJson.Options)
                  ?? throw new InvalidOperationException("Empty request.");
    result = Greenbyte.Worker.ProgramRunner.Run(request);
}
catch (Exception ex)
{
    result = new ExecutionResult("worker_error", Array.Empty<SimEvent>(), null, null,
        $"{ex.GetType().Name}: {ex.Message}", null);
}

Console.Out.Write(JsonSerializer.Serialize(result, GreenbyteJson.Options));
return 0;
