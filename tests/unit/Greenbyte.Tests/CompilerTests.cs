using Greenbyte.Compiler;

namespace Greenbyte.Tests;

public class CompilerTests
{
    private readonly CompilerService _compiler = new();

    [Fact]
    public void ValidProgram_Compiles()
    {
        var result = _compiler.Compile("Drone.MoveForward();\nDrone.Harvest();");
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
        Assert.NotNull(result.Assembly);
    }

    [Fact]
    public void LoopsAndMethods_Compile()
    {
        const string code = """
            void HarvestRow(int length)
            {
                for (int i = 0; i < length; i++)
                {
                    if (Drone.CanHarvest()) Drone.Harvest();
                    Drone.MoveForward();
                }
            }
            HarvestRow(4);
            """;
        Assert.True(_compiler.Compile(code).Success);
    }

    [Fact]
    public void SyntaxError_ReturnsDiagnosticWithLine()
    {
        var result = _compiler.Compile("Drone.MoveForward();\nDrone.Harvest()");
        Assert.False(result.Success);
        var d = Assert.Single(result.Diagnostics, x => x.Severity == "Error");
        Assert.Equal(2, d.Line);
    }

    [Fact]
    public void Phase4Api_Compiles()
    {
        const string code = """
            var info = Drone.Scan();
            if (info != null && info.IsRipe) Drone.Harvest();
            if (Drone.Count("WheatSeed") > 0) Drone.Plant("Wheat");
            Drone.Water();
            Drone.Fertilize();
            Drone.Process();
            Drone.Deposit();
            Drone.Deliver();
            if (Drone.Energy < 10) Drone.Recharge();
            int credits = Drone.Credits;
            """;
        var result = _compiler.Compile(code);
        Assert.True(result.Success, string.Join("; ", result.Diagnostics.Select(d => d.Message)));
    }

    [Fact]
    public void UnknownMethod_IsError()
    {
        Assert.False(_compiler.Compile("Drone.Fly();").Success);
    }

    [Theory]
    [InlineData("System.IO.File.ReadAllText(\"/etc/passwd\");")]
    [InlineData("var t = new object().GetType();")]
    [InlineData("System.Environment.Exit(0);")]
    [InlineData("var r = new System.Random();")]
    [InlineData("System.Diagnostics.Process.Start(\"ls\");")]
    public void ForbiddenApis_AreRejected(string code)
    {
        var result = _compiler.Compile(code);
        Assert.False(result.Success);
        Assert.Contains(result.Diagnostics, d => d.Code == "GB001" || d.Severity == "Error");
    }

    [Fact]
    public void EmptyProgram_IsRejected() => Assert.False(_compiler.Compile("  ").Success);
}
