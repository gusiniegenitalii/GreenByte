// Генерирует JSON-фикстуры для фронтенд-тестов: программа → РЕАЛЬНЫЙ ответ API (компилятор + Worker + движок).
// Тесты клиента проверяют, что reducer applyEvent воспроизводит итоговое состояние мира из этих событий.
// Запуск: dotnet run --project tools/FixtureGenerator -- apps/web/src/test-fixtures
using System.Text.Json;
using Greenbyte.Application;
using Greenbyte.Compiler;
using Greenbyte.Domain;
using Greenbyte.Execution;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

var outDir = args.Length > 0 ? args[0] : "fixtures";
Directory.CreateDirectory(outDir);

var service = new RunProgramService(
    new CompilerService(),
    new ProcessCodeExecutor(Options.Create(new ExecutionOptions()), NullLogger<ProcessCodeExecutor>.Instance),
    NullLogger<RunProgramService>.Instance);

var programs = new (string Name, string Level, string Code)[]
{
    ("level-01-sample", "level-01", service.GetLevel("level-01")!.StarterCode),
    ("level-02-solution", "level-02", """
        for (int i = 0; i < 4; i++) { Drone.MoveForward(); Drone.Harvest(); }
        Drone.MoveForward();
        Drone.Process(); Drone.Process();
        Drone.MoveForward(); Drone.MoveForward();
        Drone.Deposit(); Drone.Deliver();
        """),
    // «песочница»: ошибки, зарядка, посадка, удобрение, полив, скан, рост, сбор, блокировка водой
    ("level-02-sandbox", "level-02", """
        Drone.Recharge();
        Drone.TurnRight();
        Drone.MoveForward(); Drone.MoveForward();
        Drone.Recharge();
        Drone.TurnLeft();
        Drone.MoveForward();
        Drone.Plant("Carrot");
        Drone.Fertilize();
        Drone.Water();
        var info = Drone.Scan();
        Drone.TurnLeft();
        Drone.Harvest();
        Drone.MoveForward(); Drone.MoveForward(); Drone.MoveForward();
        """)
};

foreach (var (name, levelId, code) in programs)
{
    var run = await service.RunAsync(new RunRequest(levelId, code), CancellationToken.None)
              ?? throw new InvalidOperationException($"Unknown level {levelId}");
    if (run.Status != "completed")
        throw new InvalidOperationException($"{name}: {run.Status} {run.Error} {string.Join(';', run.Diagnostics.Select(d => d.Message))}");

    var fixture = new { levelId, code, level = service.GetLevel(levelId), run };
    await File.WriteAllTextAsync(Path.Combine(outDir, name + ".json"),
        JsonSerializer.Serialize(fixture, new JsonSerializerOptions(GreenbyteJson.Options) { WriteIndented = false }));
    Console.WriteLine($"{name}: {run.Events.Count} events, goalMet={run.Evaluation?.GoalMet}");
}
