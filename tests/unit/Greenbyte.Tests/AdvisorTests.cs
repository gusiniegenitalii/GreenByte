using Greenbyte.Compiler;

namespace Greenbyte.Tests;

public class AdvisorTests
{
    private const string Repeated =
        "Drone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\n";

    [Fact]
    public void RepeatedBlock_AtLoopStage_SuggestsALoop()
    {
        var advice = CodeAdvisor.Analyze(Repeated, stage: 3);
        var a = Assert.Single(advice);
        Assert.Equal("GBA002", a.Code);
        Assert.Equal(1, a.Line);
    }

    [Fact]
    public void RepeatedSingleStatement_SuggestsFor()
    {
        var advice = CodeAdvisor.Analyze("Drone.TurnLeft();\nDrone.TurnLeft();\nDrone.TurnLeft();\nDrone.TurnLeft();\n", stage: 3);
        Assert.Equal("GBA001", Assert.Single(advice).Code);
    }

    [Fact]
    public void BeforeLoopsAreTaught_NoAdvice()
    {
        Assert.Equal(0, CodeAdvisor.Analyze(Repeated, stage: 2).Count);
        Assert.Equal(0, CodeAdvisor.Analyze(Repeated, stage: 1).Count);
    }

    [Fact]
    public void CodeWithALoop_OrOnlyTwoRepeats_GetsNoAdvice()
    {
        Assert.Equal(0, CodeAdvisor.Analyze("for (int i = 0; i < 5; i++) { Drone.MoveForward(); Drone.Harvest(); }", 3).Count);
        Assert.Equal(0, CodeAdvisor.Analyze("Drone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\n", 3).Count);
    }

    [Fact]
    public void RepeatsInsideBlocks_AreFoundToo()
    {
        const string code = "if (Drone.CanHarvest())\n{\n    Drone.Water();\n    Drone.Water();\n    Drone.Water();\n}\n";
        Assert.Equal("GBA001", Assert.Single(CodeAdvisor.Analyze(code, 3)).Code);
    }

    [Fact]
    public void SyntaxErrors_DoNotCrashTheAdvisor() =>
        Assert.Equal(0, CodeAdvisor.Analyze("Drone.MoveForward(", 3).Count);
}
