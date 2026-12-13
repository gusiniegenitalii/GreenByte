using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Greenbyte.Compiler;

/// <summary>
/// Запрещает обращение к опасным и недетерминированным API (ТЗ п. 6.2).
/// Это defense in depth: настоящая граница безопасности — отдельный процесс с лимитами.
/// </summary>
public static class ApiGuard
{
    private static readonly string[] ForbiddenNamespaces =
    {
        "System.IO", "System.Net", "System.Reflection", "System.Diagnostics", "System.Threading",
        "System.Runtime.InteropServices", "System.Runtime.Loader", "System.Runtime.CompilerServices",
        "System.Runtime.Intrinsics", "System.Security", "System.CodeDom", "System.Globalization",
        "Microsoft"
    };

    private static readonly HashSet<string> ForbiddenTypes = new()
    {
        "System.Environment", "System.Activator", "System.AppDomain", "System.AppContext", "System.GC",
        "System.Type", "System.Console", "System.Delegate", "System.MulticastDelegate",
        // недетерминированность симуляции
        "System.Random", "System.DateTime", "System.DateTimeOffset", "System.Guid", "System.TimeZoneInfo"
    };

    private static readonly HashSet<string> ForbiddenMethods = new() { "GetType", "DynamicInvoke" };

    public static List<CompilerDiagnostic> Check(CSharpCompilation compilation, SyntaxTree tree)
    {
        var model = compilation.GetSemanticModel(tree);
        var result = new List<CompilerDiagnostic>();
        var seen = new HashSet<int>();

        foreach (var name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
        {
            var info = model.GetSymbolInfo(name);
            var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (symbol is null || !IsForbidden(symbol)) continue;
            if (!seen.Add(name.SpanStart)) continue;

            var span = name.GetLocation().GetLineSpan();
            result.Add(new CompilerDiagnostic(
                "GB001", "Error",
                $"'{name.Identifier.ValueText}' недоступен в программах GREENBYTE. Используй игровой API (Drone).",
                span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1,
                span.EndLinePosition.Line + 1, span.EndLinePosition.Character + 1));
        }

        return result;
    }

    /// <summary>true, если символ недоступен в программах игрока (опасный или недетерминированный API).</summary>
    public static bool IsForbidden(ISymbol symbol)
    {
        var ns = symbol is INamespaceSymbol self
            ? self.ToDisplayString()
            : symbol.ContainingNamespace?.ToDisplayString() ?? "";

        foreach (var prefix in ForbiddenNamespaces)
            if (ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal))
                return true;

        var type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
        if (type is not null && ForbiddenTypes.Contains(type.OriginalDefinition.ToDisplayString()))
            return true;

        return symbol is IMethodSymbol m && ForbiddenMethods.Contains(m.Name);
    }
}
