using Greenbyte.Sdk;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Greenbyte.Compiler;

public sealed record CompilerDiagnostic(
    string Code, string Severity, string Message,
    int Line, int Column, int EndLine, int EndColumn);

public sealed record CompileResult(
    bool Success, byte[]? Assembly, IReadOnlyList<CompilerDiagnostic> Diagnostics);

/// <summary>
/// Компилирует пользовательскую программу (top-level statements C#) в сборку.
/// Ссылки — только allowlist: CoreLib, System.Runtime, System.Collections, System.Linq и Greenbyte.Sdk.
/// Компилятор НЕ исполняет код: исполнение — в отдельном процессе (Greenbyte.Execution / Worker).
/// </summary>
public sealed class CompilerService
{
    public const int MaxCodeLength = 20_000;

    private const string GlobalUsings =
        "global using System;\n" +
        "global using System.Collections.Generic;\n" +
        "global using System.Linq;\n" +
        "global using Greenbyte.Sdk;\n";

    private static readonly string[] AllowedAssemblies =
        { "System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Linq" };

    private static readonly Lazy<MetadataReference[]> References = new(LoadReferences);

    public CompileResult Compile(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return Failure("GB000", "Программа пуста.");
        if (code.Length > MaxCodeLength)
            return Failure("GB000", $"Программа слишком длинная (максимум {MaxCodeLength} символов).");

        var (compilation, userTree) = CreateCompilation(code);

        var diagnostics = new List<CompilerDiagnostic>();
        foreach (var d in compilation.GetDiagnostics())
        {
            if (d.Severity < DiagnosticSeverity.Warning) continue;
            if (d.Location.IsInSource && d.Location.SourceTree != userTree) continue;
            diagnostics.Add(Convert(d));
        }

        if (diagnostics.Any(d => d.Severity == "Error"))
            return new CompileResult(false, null, diagnostics);

        // Семантическая проверка запрещённых API (defense in depth; основная граница — процесс).
        var violations = ApiGuard.Check(compilation, userTree);
        if (violations.Count > 0)
        {
            diagnostics.AddRange(violations);
            return new CompileResult(false, null, diagnostics);
        }

        using var ms = new MemoryStream();
        var emit = compilation.Emit(ms);
        if (!emit.Success)
        {
            foreach (var d in emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))
                diagnostics.Add(Convert(d));
            return new CompileResult(false, null, diagnostics);
        }

        return new CompileResult(true, ms.ToArray(), diagnostics);
    }

    /// <summary>Компиляция без Emit: быстрые диагностики для редактора (языковой сервер).</summary>
    public IReadOnlyList<CompilerDiagnostic> Diagnose(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return Array.Empty<CompilerDiagnostic>();
        if (code.Length > MaxCodeLength)
            return new[] { new CompilerDiagnostic("GB000", "Error", $"Программа слишком длинная (максимум {MaxCodeLength} символов).", 1, 1, 1, 1) };

        var (compilation, userTree) = CreateCompilation(code);
        var result = new List<CompilerDiagnostic>();
        foreach (var d in compilation.GetDiagnostics())
        {
            if (d.Severity < DiagnosticSeverity.Warning) continue;
            if (d.Location.IsInSource && d.Location.SourceTree != userTree) continue;
            result.Add(Convert(d));
        }
        if (result.All(d => d.Severity != "Error"))
            result.AddRange(ApiGuard.Check(compilation, userTree));
        return result;
    }

    /// <summary>
    /// Единая сборка компиляции пользовательской программы: те же ссылки, глобальные using и опции,
    /// что при запуске, — поэтому редактор и запуск всегда видят одно и то же.
    /// </summary>
    public static (CSharpCompilation Compilation, SyntaxTree UserTree) CreateCompilation(string code)
    {
        var parse = new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.None, SourceCodeKind.Regular);
        var userTree = CSharpSyntaxTree.ParseText(code, parse, path: "program.cs");
        var usingsTree = CSharpSyntaxTree.ParseText(GlobalUsings, parse, path: "usings.g.cs");

        var compilation = CSharpCompilation.Create(
            "UserProgram",
            new[] { usingsTree, userTree },
            References.Value,
            new CSharpCompilationOptions(
                OutputKind.ConsoleApplication,
                optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: false,
                checkOverflow: true,
                nullableContextOptions: NullableContextOptions.Disable,
                deterministic: true));
        return (compilation, userTree);
    }

    private static CompilerDiagnostic Convert(Diagnostic d)
    {
        if (!d.Location.IsInSource)
            return new CompilerDiagnostic(d.Id, d.Severity.ToString(), d.GetMessage(), 1, 1, 1, 1);

        var span = d.Location.GetLineSpan();
        return new CompilerDiagnostic(d.Id, d.Severity.ToString(), d.GetMessage(),
            span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1,
            span.EndLinePosition.Line + 1, span.EndLinePosition.Character + 1);
    }

    private static CompileResult Failure(string code, string message) =>
        new(false, null, new[] { new CompilerDiagnostic(code, "Error", message, 1, 1, 1, 1) });

    private static MetadataReference[] LoadReferences()
    {
        var tpa = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string)?
            .Split(Path.PathSeparator) ?? Array.Empty<string>();

        var refs = tpa
            .Where(p => AllowedAssemblies.Contains(Path.GetFileNameWithoutExtension(p), StringComparer.OrdinalIgnoreCase))
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToList();

        // документация SDK (Greenbyte.Sdk.xml рядом с dll) — для подсказок в редакторе
        var sdkPath = typeof(Drone).Assembly.Location;
        var xml = Path.ChangeExtension(sdkPath, ".xml");
        refs.Add(File.Exists(xml)
            ? MetadataReference.CreateFromFile(sdkPath, documentation: new XmlFileDocumentationProvider(xml))
            : MetadataReference.CreateFromFile(sdkPath));
        return refs.ToArray();
    }
}
