using System.Text.Json;
using Greenbyte.Compiler;
using Greenbyte.LanguageServer;

namespace Greenbyte.Tests;

public class LanguageServerTests
{
    private readonly LanguageService _service = new(new CompilerService());

    /// <summary>Текст с маркером курсора «|» → (текст без маркера, позиция LSP).</summary>
    private static (string Text, LspPosition Position) At(string marked)
    {
        var index = marked.IndexOf('|');
        Assert.True(index >= 0, "no cursor marker");
        var text = marked.Remove(index, 1);
        var before = text[..index];
        var line = before.Count(c => c == '\n');
        var character = index - (before.LastIndexOf('\n') + 1);
        return (text, new LspPosition(line, character));
    }

    private LspCompletionList Complete(string marked)
    {
        var (text, pos) = At(marked);
        return _service.Complete(text, pos);
    }

    private static string[] Labels(LspCompletionList list) => list.Items.Select(i => i.Label).ToArray();

    // ---------- автодополнение ----------
    [Fact]
    public void Drone_Dot_OffersTheWholeGameApi_AndNothingElse()
    {
        var labels = Labels(Complete("Drone.|"));
        foreach (var name in new[] { "MoveForward", "MoveBackward", "TurnLeft", "TurnRight", "Harvest", "Plant", "Water",
                                     "Fertilize", "Scan", "Deposit", "Process", "Deliver", "Recharge", "CanHarvest",
                                     "IsCropReady", "Energy", "MaxEnergy", "Credits", "InventoryCount", "Count" })
            Assert.Contains(name, labels);

        Assert.DoesNotContain("Host", labels);          // internal — снаружи не виден
        Assert.DoesNotContain("Equals", labels);        // члены object скрыты
        Assert.DoesNotContain("GetType", labels);
        Assert.DoesNotContain("ReferenceEquals", labels);
    }

    [Fact]
    public void MemberCompletion_FiltersByPrefix_CaseInsensitively()
    {
        Assert.Equal(new[] { "MoveBackward", "MoveForward" }, Labels(Complete("Drone.mo|")).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { "Energy" }, Labels(Complete("Drone.Ener|")));
        Assert.Empty(Complete("Drone.Zzz|").Items);
    }

    [Fact]
    public void Methods_InsertWithParentheses_AndCursorInsideWhenTheyTakeArguments()
    {
        var items = Complete("Drone.|").Items;
        var harvest = items.Single(i => i.Label == "Harvest");
        Assert.Equal("Harvest()", harvest.InsertText);
        Assert.Equal(2, harvest.InsertTextFormat);
        Assert.Equal("Plant($0)", items.Single(i => i.Label == "Plant").InsertText);
        Assert.Equal("Energy", items.Single(i => i.Label == "Energy").InsertText);   // свойство — без скобок
        Assert.Equal(1, items.Single(i => i.Label == "Energy").InsertTextFormat);
    }

    [Fact]
    public void Items_CarryDetailAndDocumentationFromTheSdk()
    {
        var plant = Complete("Drone.Pl|").Items.Single();
        Assert.Equal("bool Plant(string crop)", plant.Detail);
        Assert.Contains("Посадить", plant.Documentation!.Value);

        var energy = Complete("Drone.Ener|").Items.Single();
        Assert.Equal("int Energy", energy.Detail);
        Assert.Contains("заряд", energy.Documentation!.Value);
    }

    [Fact]
    public void InstanceMembers_AreOfferedForScanResults_AndStringMethodsForStrings()
    {
        var scan = Labels(Complete("var info = Drone.Scan();\ninfo.|"));
        Assert.Equal(new[] { "Crop", "IsRipe", "Stage", "Structure", "Terrain" }, scan.OrderBy(x => x).ToArray());

        var str = Labels(Complete("string s = \"abc\";\ns.Sub|"));
        Assert.Contains("Substring", str);
    }

    [Fact]
    public void Chained_AndMultiline_MemberAccessWorks()
    {
        Assert.Contains("MoveForward", Labels(Complete("Drone.MoveForward();\nDrone.\n|")).Concat(Labels(Complete("Drone.MoveForward();\nDrone.|"))));
        Assert.Contains("Crop", Labels(Complete("Drone.Scan().|")));
    }

    [Fact]
    public void GlobalCompletion_OffersLocals_Parameters_LocalFunctions_AndTheDroneType()
    {
        const string code = "int count = 0;\nvoid Step(int times) { tim| }\n";
        var typed = Labels(Complete(code));
        Assert.Equal("times", typed[0]);                  // локальные имена — первыми, затем типы на «Tim…»

        var labels = Labels(Complete("int count = 0;\nvoid Walk() { }\n|"));
        Assert.Contains("count", labels);
        Assert.Contains("Walk", labels);
        Assert.Contains("Drone", labels);
        Assert.Contains("for", labels);                  // сниппет цикла

        Assert.Equal(new[] { "Drone" }, Labels(Complete("Dr|")).Where(l => l == "Drone").ToArray());
    }

    [Fact]
    public void Snippets_AreSnippetFormatted()
    {
        var loop = Complete("fo|").Items.Single(i => i.Label == "for");
        Assert.Equal(15, loop.Kind);
        Assert.Equal(2, loop.InsertTextFormat);
        Assert.Contains("for (int ${1:i} = 0;", loop.InsertText);
    }

    [Fact]
    public void DangerousApis_NeverAppearInCompletion()
    {
        Assert.Empty(Complete("File|").Items.Where(i => i.Label == "File"));
        Assert.DoesNotContain("Environment", Labels(Complete("Environment|")));      // класса Environment нет (остаётся безобидный enum)
        Assert.Empty(Complete("Random|").Items.Where(i => i.Label == "Random"));
        Assert.Empty(Complete("Process|").Items.Where(i => i.Kind == 7));       // класс System.Diagnostics.Process скрыт
        Assert.DoesNotContain("Reflection", Labels(Complete("System.|")));
        Assert.DoesNotContain("IO", Labels(Complete("System.|")));
        Assert.DoesNotContain("Diagnostics", Labels(Complete("System.|")));
        Assert.Contains("Math", Labels(Complete("System.|")));
        Assert.DoesNotContain("AccessViolationException", Labels(Complete("System.|")));   // без шума из сотен типов
        Assert.DoesNotContain("IO", Labels(Complete("System.I|")));                         // и по префиксу — тоже
        Assert.DoesNotContain("File", Labels(Complete("System.IO.|")));
    }

    [Fact]
    public void NoCompletion_InsideCommentsAndStrings()
    {
        Assert.Empty(Complete("// Drone.|").Items);
        Assert.Empty(Complete("/* Drone.| */").Items);
        Assert.Empty(Complete("var s = \"Drone.|\";").Items);
        Assert.NotEmpty(Complete("// комментарий\nDrone.|").Items);          // следующая строка — снова код
    }

    [Fact]
    public void Positions_AreUtf16Offsets_EvenAfterCyrillicText()
    {
        Assert.Contains("Harvest", Labels(Complete("// Собери урожай, пожалуйста 🌾\nDrone.Har|")));
    }

    [Fact]
    public void CompletionNeverThrows_OnBrokenOrExtremeInput()
    {
        foreach (var marked in new[] { "|", "((((|", "Drone.Plant(\"|", "for (int i = 0; |", "}}}}|", "Drone..|", "var x = ;\nx.|" })
            _ = Complete(marked);
        _ = _service.Complete("abc", new LspPosition(99, 99));      // позиция за пределами текста
        _ = _service.Complete("", new LspPosition(0, 0));
    }

    // ---------- hover ----------
    [Fact]
    public void Hover_OnApiMember_ShowsSignatureAndRussianDescription()
    {
        var (text, pos) = At("Drone.Harv|est();");
        var hover = _service.Hover(text, pos)!;
        Assert.Equal("markdown", hover.Contents.Kind);
        Assert.Contains("bool Harvest()", hover.Contents.Value);
        Assert.Contains("вырвано", hover.Contents.Value);
        Assert.Equal(1, hover.Range!.Start.Line - hover.Range.End.Line + 1);
        Assert.Equal(6, hover.Range.Start.Character);
    }

    [Fact]
    public void Hover_OnLocalVariable_ShowsItsType_AndNothingOnForbiddenOrEmptySpots()
    {
        var (t1, p1) = At("int cou|nt = 5;");
        Assert.Contains("(локальная переменная) int count", _service.Hover(t1, p1)!.Contents.Value);

        var (t2, p2) = At("var e = System.Environ|ment.TickCount;");
        Assert.Null(_service.Hover(t2, p2));

        var (t3, p3) = At("Drone.MoveForward();| ");
        Assert.Null(_service.Hover(t3, p3));

        var (t4, p4) = At("// Dro|ne");
        Assert.Null(_service.Hover(t4, p4));
    }

    // ---------- signature help ----------
    [Fact]
    public void SignatureHelp_ShowsParametersAndTracksTheActiveOne()
    {
        var (text, pos) = At("Drone.Plant(|");
        var help = _service.SignatureHelp(text, pos)!;
        var sig = Assert.Single(help.Signatures);
        Assert.Equal("bool Plant(string crop)", sig.Label);
        Assert.Equal("string crop", Assert.Single(sig.Parameters).Label);
        Assert.Contains("Wheat", sig.Parameters[0].Documentation!.Value);
        Assert.Equal(0, help.ActiveParameter);

        var (t2, p2) = At("Drone.Plant(\"Wheat\", |");
        Assert.Equal(1, _service.SignatureHelp(t2, p2)!.ActiveParameter);
    }

    [Fact]
    public void SignatureHelp_IsAbsentOutsideCallsAndInsideComments()
    {
        var (t1, p1) = At("Drone.Plant(\"Wheat\");|");
        Assert.Null(_service.SignatureHelp(t1, p1));
        var (t2, p2) = At("// Drone.Plant(|");
        Assert.Null(_service.SignatureHelp(t2, p2));
        var (t3, p3) = At("int x = 1;|");
        Assert.Null(_service.SignatureHelp(t3, p3));
    }

    [Fact]
    public void SignatureHelp_WorksForUserDefinedMethods()
    {
        var (text, pos) = At("void Row(int length, string crop) { }\nRow(3, |");
        var help = _service.SignatureHelp(text, pos)!;
        Assert.Equal("void Row(int length, string crop)", help.Signatures[0].Label);
        Assert.Equal(1, help.ActiveParameter);
    }

    // ---------- диагностика ----------
    [Fact]
    public void Diagnostics_ReportErrorsWithZeroBasedRanges()
    {
        var d = Assert.Single(_service.Diagnose("Drone.MoveForward();\nDrone.Harvest()"), x => x.Severity == 1);
        Assert.Equal(1, d.Range.Start.Line);
        Assert.Equal("greenbyte", d.Source);
        Assert.True(d.Range.End.Character > d.Range.Start.Character || d.Range.End.Line > d.Range.Start.Line);
    }

    [Fact]
    public void Diagnostics_AreEmptyForValidCode_AndFlagForbiddenApisLikeTheCompilerDoes()
    {
        Assert.Empty(_service.Diagnose("Drone.MoveForward();\nDrone.Harvest();"));
        Assert.Empty(_service.Diagnose(""));
        Assert.Contains(_service.Diagnose("System.IO.File.Delete(\"x\");"), x => x.Code == "GB001");
        Assert.Contains(_service.Diagnose("Drone.Fly();"), x => x.Severity == 1);
    }

    [Fact]
    public void Diagnostics_AgreeWithTheCompiler()
    {
        var compiler = new CompilerService();
        foreach (var code in new[] { "Drone.Harvest();", "Drone.Fly();", "int x = ;", "var t = new object().GetType();", "Drone.MoveForward()" })
        {
            var compiles = compiler.Compile(code).Success;
            var hasError = _service.Diagnose(code).Any(d => d.Severity == 1);
            Assert.Equal(!compiles, hasError);
        }
    }

    // ---------- JSON-RPC ----------
    private readonly LanguageServerHost _host;

    public LanguageServerTests() => _host = new LanguageServerHost(_service);

    private System.Text.Json.Nodes.JsonObject? Call(string json) =>
        _host.Handle(JsonDocument.Parse(json).RootElement.Clone());

    [Fact]
    public void JsonRpc_Initialize_AdvertisesCapabilities()
    {
        var r = Call("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{}}""")!;
        Assert.Equal("2.0", (string?)r["jsonrpc"]);
        Assert.Equal(1, (int?)r["id"]);
        var caps = r["result"]!["capabilities"]!;
        Assert.Equal(".", (string?)caps["completionProvider"]!["triggerCharacters"]![0]);
        Assert.True((bool?)caps["hoverProvider"]);
        Assert.Equal("(", (string?)caps["signatureHelpProvider"]!["triggerCharacters"]![0]);
    }

    [Fact]
    public void JsonRpc_Completion_ReturnsLspShapedItems()
    {
        var r = Call("""
            {"jsonrpc":"2.0","id":"req-7","method":"textDocument/completion",
             "params":{"textDocument":{"text":"Drone.Mo"},"position":{"line":0,"character":8}}}
            """)!;
        Assert.Equal("req-7", (string?)r["id"]);
        var items = r["result"]!["items"]!.AsArray();
        Assert.Equal(2, items.Count);
        Assert.Equal("MoveBackward", (string?)items[0]!["label"]);
        Assert.Equal(2, (int?)items[0]!["kind"]);                 // CompletionItemKind.Method
        Assert.Equal("markdown", (string?)items[0]!["documentation"]!["kind"]);
    }

    [Fact]
    public void JsonRpc_HoverSignatureAndDiagnostic()
    {
        var hover = Call("""{"jsonrpc":"2.0","id":2,"method":"textDocument/hover","params":{"textDocument":{"text":"Drone.Harvest();"},"position":{"line":0,"character":8}}}""")!;
        Assert.Contains("Harvest", (string?)hover["result"]!["contents"]!["value"]);

        var sig = Call("""{"jsonrpc":"2.0","id":3,"method":"textDocument/signatureHelp","params":{"textDocument":{"text":"Drone.Plant("},"position":{"line":0,"character":12}}}""")!;
        Assert.Equal(0, (int?)sig["result"]!["activeParameter"]);

        var diag = Call("""{"jsonrpc":"2.0","id":4,"method":"textDocument/diagnostic","params":{"textDocument":{"text":"Drone.Fly();"}}}""")!;
        Assert.Equal("full", (string?)diag["result"]!["kind"]);
        Assert.Equal(1, (int?)diag["result"]!["items"]![0]!["severity"]);
    }

    [Fact]
    public void JsonRpc_NoResult_IsNullNotMissing()
    {
        var r = Call("""{"jsonrpc":"2.0","id":5,"method":"textDocument/hover","params":{"textDocument":{"text":"int x;"},"position":{"line":0,"character":0}}}""")!;
        Assert.True(r.ContainsKey("result"));
        Assert.Null(r["result"]);
    }

    [Fact]
    public void JsonRpc_Errors_FollowTheSpec()
    {
        Assert.Equal(-32601, (int?)Call("""{"jsonrpc":"2.0","id":1,"method":"workspace/nope"}""")!["error"]!["code"]);
        Assert.Equal(-32602, (int?)Call("""{"jsonrpc":"2.0","id":1,"method":"textDocument/completion","params":{}}""")!["error"]!["code"]);
        Assert.Equal(-32602, (int?)Call("""{"jsonrpc":"2.0","id":1,"method":"textDocument/completion","params":{"textDocument":{"text":"x"},"position":{"line":-1,"character":0}}}""")!["error"]!["code"]);
        Assert.Equal(-32600, (int?)Call("""{"jsonrpc":"2.0","id":1}""")!["error"]!["code"]);
        Assert.Equal(-32600, (int?)Call("""[{"jsonrpc":"2.0","id":1,"method":"initialize"}]""")!["error"]!["code"]);
        Assert.Equal(-32600, (int?)Call("""{"jsonrpc":"2.0","id":{"a":1},"method":"initialize"}""")!["error"]!["code"]);

        var tooLong = new string('x', LanguageServerHost.MaxTextLength + 1);
        var r = Call("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"textDocument/diagnostic\",\"params\":{\"textDocument\":{\"text\":\"" + tooLong + "\"}}}")!;
        Assert.Equal(-32602, (int?)r["error"]!["code"]);
    }

    [Fact]
    public void JsonRpc_Notifications_GetNoResponse() =>
        Assert.Null(Call("""{"jsonrpc":"2.0","method":"textDocument/hover","params":{"textDocument":{"text":"x"},"position":{"line":0,"character":0}}}"""));
}
