using Greenbyte.Compiler;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Greenbyte.LanguageServer;

/// <summary>
/// Языковой сервис для редактора на Roslyn с ограниченным набором API (ТЗ, Фаза 6): видит только то,
/// что разрешено программе игрока (Drone, базовые типы, коллекции, LINQ). Опасные API (файлы, сеть, reflection…)
/// ни в подсказках, ни в hover не появляются — их отсекает тот же ApiGuard, что и при компиляции.
/// Сервис не исполняет код и не хранит состояние: каждый запрос несёт полный текст программы.
/// </summary>
public sealed class LanguageService(CompilerService compiler)
{
    private const int MaxItems = 60;
    private const string ScopeProbe = "__gb_probe__";

    // типы, которые полезно предлагать даже при пустом префиксе
    private static readonly HashSet<string> CuratedTypes = new() { "Drone", "ScanInfo", "List", "Dictionary", "Math" };

    // что показывать в «System.» при пустом префиксе (иначе — первые 60 типов по алфавиту, бесполезно)
    private static readonly HashSet<string> CuratedSystemTypes = new(CuratedTypes)
        { "String", "Char", "Convert", "Int32", "Int64", "Double", "Boolean", "Array" };

    private static readonly string[] Keywords =
    {
        "if", "else", "for", "foreach", "while", "do", "break", "continue", "return",
        "var", "int", "string", "bool", "double", "new", "true", "false", "null", "in"
    };

    private static readonly (string Label, string Detail, string Snippet)[] Snippets =
    {
        ("for", "цикл for", "for (int ${1:i} = 0; ${1:i} < ${2:n}; ${1:i}++)\n{\n\t$0\n}"),
        ("foreach", "цикл foreach", "foreach (var ${1:item} in ${2:items})\n{\n\t$0\n}"),
        ("while", "цикл while", "while (${1:condition})\n{\n\t$0\n}"),
        ("if", "условие if", "if (${1:condition})\n{\n\t$0\n}"),
        ("ifelse", "условие if / else", "if (${1:condition})\n{\n\t$2\n}\nelse\n{\n\t$0\n}"),
        ("method", "свой метод", "void ${1:Name}()\n{\n\t$0\n}")
    };

    // ---------------- диагностика ----------------
    public IReadOnlyList<LspDiagnostic> Diagnose(string text) =>
        compiler.Diagnose(text).Select(d =>
        {
            var start = new LspPosition(Math.Max(0, d.Line - 1), Math.Max(0, d.Column - 1));
            var end = new LspPosition(Math.Max(0, d.EndLine - 1), Math.Max(0, d.EndColumn - 1));
            if (end.Line == start.Line && end.Character <= start.Character) end = start with { Character = start.Character + 1 };
            return new LspDiagnostic(new LspRange(start, end), d.Severity == "Error" ? 1 : 2, d.Code, "greenbyte", d.Message);
        }).ToList();

    // ---------------- автодополнение ----------------
    public LspCompletionList Complete(string text, LspPosition position)
    {
        var (compilation, tree) = CompilerService.CreateCompilation(text);
        var source = tree.GetText();
        var offset = ToOffset(source, position);
        var root = tree.GetRoot();
        var empty = new LspCompletionList(false, Array.Empty<LspCompletionItem>());

        if (InsideCommentOrString(root, offset)) return empty;

        var prefixStart = offset;
        while (prefixStart > 0 && IsIdentifierChar(text[prefixStart - 1])) prefixStart--;
        var prefix = text[prefixStart..offset];

        var before = prefixStart - 1;
        while (before >= 0 && char.IsWhiteSpace(text[before])) before--;

        List<LspCompletionItem> items;
        if (before >= 0 && text[before] == '.')
        {
            items = MemberItems(compilation.GetSemanticModel(tree), root, before, offset, prefix);
        }
        else if (prefix.Length == 0)
        {
            // Пустая позиция (например, новая строка в конце файла) лежит вне тела главного метода, и Roslyn не видит
            // локальные переменные. Подставляем временный идентификатор — и ищем символы в его области видимости.
            var (patchedCompilation, patchedTree) = CompilerService.CreateCompilation(text.Insert(offset, ScopeProbe));
            items = GlobalItems(patchedCompilation.GetSemanticModel(patchedTree), offset + 1, prefix);
        }
        else
        {
            items = GlobalItems(compilation.GetSemanticModel(tree), offset, prefix);
        }

        return new LspCompletionList(items.Count >= MaxItems, items);
    }

    private static List<LspCompletionItem> MemberItems(SemanticModel model, SyntaxNode root, int dotIndex, int offset, string prefix)
    {
        var dot = root.FindToken(dotIndex);
        if (!dot.IsKind(SyntaxKind.DotToken) || dot.Parent is not MemberAccessExpressionSyntax access) return new();

        var info = model.GetSymbolInfo(access.Expression);
        var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();

        INamespaceOrTypeSymbol? container;
        bool staticContext;
        switch (symbol)
        {
            case INamespaceSymbol ns: container = ns; staticContext = true; break;
            case ITypeSymbol t: container = t; staticContext = true; break;
            default:
                container = model.GetTypeInfo(access.Expression).Type;
                staticContext = false;
                break;
        }
        if (container is null or IErrorTypeSymbol) return new();

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<LspCompletionItem>();
        foreach (var s in model.LookupSymbols(offset, container, includeReducedExtensionMethods: true))
        {
            if (!MatchesPrefix(s.Name, prefix) || !IsUsefulMember(s) || ApiGuard.IsForbidden(s)) continue;
            if (container is not INamespaceSymbol && s is not INamedTypeSymbol && s.IsStatic != staticContext) continue;
            if (container is INamespaceSymbol && prefix.Length == 0 && s is INamedTypeSymbol t && !CuratedSystemTypes.Contains(t.Name)) continue;
            if (seen.Add(s.Name)) items.Add(ToItem(s));
        }
        return items.OrderBy(i => i.SortText, StringComparer.Ordinal).Take(MaxItems).ToList();
    }

    private static List<LspCompletionItem> GlobalItems(SemanticModel model, int offset, string prefix)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<LspCompletionItem>();

        foreach (var s in model.LookupSymbols(offset))
        {
            if (!MatchesPrefix(s.Name, prefix) || s.IsImplicitlyDeclared || ApiGuard.IsForbidden(s)) continue;

            var relevant = s switch
            {
                ILocalSymbol or IParameterSymbol or IRangeVariableSymbol => true,
                IMethodSymbol { MethodKind: MethodKind.LocalFunction } => true,
                INamedTypeSymbol t => prefix.Length > 0 || CuratedTypes.Contains(t.Name),
                _ => false
            };
            if (relevant && seen.Add(s.Name)) items.Add(ToItem(s));
        }

        // у if/for/foreach/while есть сниппеты — отдельное ключевое слово было бы дублем
        var snippetLabels = Snippets.Select(x => x.Label).ToHashSet();
        foreach (var k in Keywords.Where(k => !snippetLabels.Contains(k) && MatchesPrefix(k, prefix)))
            if (seen.Add(k)) items.Add(new LspCompletionItem(k, Kinds.Keyword, "ключевое слово", null, k, 1, "5_" + k));

        foreach (var (label, detail, snippet) in Snippets.Where(x => MatchesPrefix(x.Label, prefix)))
            items.Add(new LspCompletionItem(label, Kinds.Snippet, detail, null, snippet, 2, "6_" + label));

        return items.OrderBy(i => i.SortText, StringComparer.Ordinal).Take(MaxItems).ToList();
    }

    private static bool IsUsefulMember(ISymbol s) =>
        !s.IsImplicitlyDeclared
        && s.ContainingType?.SpecialType != SpecialType.System_Object
        && s is not (IMethodSymbol { MethodKind: not MethodKind.Ordinary and not MethodKind.LocalFunction })
        && s.Kind is SymbolKind.Method or SymbolKind.Property or SymbolKind.Field or SymbolKind.NamedType or SymbolKind.Namespace;

    private static LspCompletionItem ToItem(ISymbol s)
    {
        var doc = DocText.Summary(s);
        var markup = doc.Length > 0 ? new MarkupContent("markdown", doc) : null;
        var (kind, sortGroup) = s switch
        {
            IMethodSymbol { MethodKind: MethodKind.LocalFunction } => (Kinds.Function, "0"),
            IMethodSymbol => (Kinds.Method, "1"),
            IPropertySymbol => (Kinds.Property, "2"),
            IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } => (Kinds.EnumMember, "2"),
            IFieldSymbol => (Kinds.Field, "2"),
            ILocalSymbol or IParameterSymbol or IRangeVariableSymbol => (Kinds.Variable, "0"),
            INamespaceSymbol => (Kinds.Module, "4"),
            INamedTypeSymbol { TypeKind: TypeKind.Enum } => (Kinds.Enum, "3"),
            INamedTypeSymbol { TypeKind: TypeKind.Interface } => (Kinds.Interface, "3"),
            INamedTypeSymbol { TypeKind: TypeKind.Struct } => (Kinds.Struct, "3"),
            INamedTypeSymbol => (Kinds.Class, "3"),
            _ => (Kinds.Variable, "4")
        };

        string insert = s.Name;
        var format = 1;
        if (s is IMethodSymbol m)
        {
            format = 2;
            insert = m.Parameters.Length == 0 ? $"{m.Name}()" : $"{m.Name}($0)";
        }

        return new LspCompletionItem(s.Name, kind, Describe(s), markup, insert, format, sortGroup + "_" + s.Name);
    }

    // ---------------- hover ----------------
    public LspHover? Hover(string text, LspPosition position)
    {
        var (compilation, tree) = CompilerService.CreateCompilation(text);
        var source = tree.GetText();
        var offset = ToOffset(source, position);
        var root = tree.GetRoot();
        if (InsideCommentOrString(root, offset + 1)) return null;

        var token = root.FindToken(Math.Min(offset, Math.Max(0, root.FullSpan.End - 1)));
        if (!token.IsKind(SyntaxKind.IdentifierToken) || token.Parent is null) return null;

        var model = compilation.GetSemanticModel(tree);
        var symbol = model.GetSymbolInfo(token.Parent).Symbol
                     ?? model.GetDeclaredSymbol(token.Parent)
                     ?? model.GetSymbolInfo(token.Parent).CandidateSymbols.FirstOrDefault();
        if (symbol is null || ApiGuard.IsForbidden(symbol)) return null;

        var body = "```csharp\n" + Describe(symbol) + "\n```";
        var summary = DocText.Summary(symbol);
        if (summary.Length > 0) body += "\n\n" + summary;

        return new LspHover(new MarkupContent("markdown", body), ToRange(source, token.Span));
    }

    // ---------------- подсказки сигнатур ----------------
    public LspSignatureHelp? SignatureHelp(string text, LspPosition position)
    {
        var (compilation, tree) = CompilerService.CreateCompilation(text);
        var source = tree.GetText();
        var offset = ToOffset(source, position);
        var root = tree.GetRoot();
        if (InsideCommentOrString(root, offset)) return null;

        var token = root.FindToken(Math.Max(0, offset - 1));
        var args = token.Parent?.AncestorsAndSelf().OfType<ArgumentListSyntax>()
            .FirstOrDefault(a => a.OpenParenToken.Span.End <= offset
                                 && (a.CloseParenToken.IsMissing || offset <= a.CloseParenToken.SpanStart));
        if (args?.Parent is not InvocationExpressionSyntax call) return null;

        var model = compilation.GetSemanticModel(tree);
        var overloads = model.GetMemberGroup(call.Expression).OfType<IMethodSymbol>()
            .Where(m => !ApiGuard.IsForbidden(m)).OrderBy(m => m.Parameters.Length).ToList();
        if (overloads.Count == 0) return null;

        var activeParameter = args.Arguments.GetSeparators().Count(c => c.Span.End <= offset);
        var chosen = model.GetSymbolInfo(call).Symbol as IMethodSymbol;
        var active = chosen is null ? overloads.FindIndex(m => m.Parameters.Length > activeParameter) : overloads.FindIndex(m => SymbolEqualityComparer.Default.Equals(m, chosen));

        var signatures = overloads.Select(m =>
        {
            var summary = DocText.Summary(m);
            return new LspSignature(
                Describe(m),
                summary.Length > 0 ? new MarkupContent("markdown", summary) : null,
                m.Parameters.Select(p =>
                {
                    var d = DocText.Param(m, p.Name);
                    return new LspParameter($"{p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)} {p.Name}",
                        d.Length > 0 ? new MarkupContent("markdown", d) : null);
                }).ToList());
        }).ToList();

        return new LspSignatureHelp(signatures, Math.Max(active, 0), activeParameter);
    }

    // ---------------- вспомогательное ----------------
    private static string Describe(ISymbol s)
    {
        string T(ITypeSymbol t) => t.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        return s switch
        {
            IMethodSymbol m => $"{T(m.ReturnType)} {m.Name}({string.Join(", ", m.Parameters.Select(p => $"{T(p.Type)} {p.Name}"))})",
            IPropertySymbol p => $"{T(p.Type)} {p.Name}",
            IFieldSymbol f => $"{T(f.Type)} {f.Name}",
            ILocalSymbol l => $"(локальная переменная) {T(l.Type)} {l.Name}",
            IParameterSymbol p => $"(параметр) {T(p.Type)} {p.Name}",
            INamedTypeSymbol t => $"{TypeKeyword(t)} {t.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}",
            INamespaceSymbol n => $"namespace {n.ToDisplayString()}",
            _ => s.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
        };
    }

    private static string TypeKeyword(INamedTypeSymbol t) => t.TypeKind switch
    {
        TypeKind.Enum => "enum", TypeKind.Interface => "interface", TypeKind.Struct => "struct",
        _ => t.IsStatic ? "static class" : "class"
    };

    private static bool MatchesPrefix(string name, string prefix) =>
        prefix.Length == 0 || name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static int ToOffset(SourceText source, LspPosition p)
    {
        var line = Math.Clamp(p.Line, 0, source.Lines.Count - 1);
        var lineInfo = source.Lines[line];
        return lineInfo.Start + Math.Clamp(p.Character, 0, lineInfo.Span.Length);
    }

    private static LspRange ToRange(SourceText source, TextSpan span)
    {
        var s = source.Lines.GetLinePosition(span.Start);
        var e = source.Lines.GetLinePosition(span.End);
        return new LspRange(new LspPosition(s.Line, s.Character), new LspPosition(e.Line, e.Character));
    }

    private static bool InsideCommentOrString(SyntaxNode root, int offset)
    {
        if (offset <= 0) return false;

        var trivia = root.FindTrivia(offset - 1);
        if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && offset > trivia.SpanStart && offset <= trivia.Span.End) return true;
        if (trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) && offset > trivia.SpanStart && offset < trivia.Span.End) return true;

        var token = root.FindToken(offset - 1);
        if (token.Kind() is SyntaxKind.StringLiteralToken or SyntaxKind.InterpolatedStringTextToken
            or SyntaxKind.InterpolatedStringStartToken or SyntaxKind.SingleLineRawStringLiteralToken
            or SyntaxKind.MultiLineRawStringLiteralToken or SyntaxKind.CharacterLiteralToken)
        {
            var closed = token.Text.Length > 1 && token.Text.EndsWith('"');
            return offset > token.SpanStart && (offset < token.Span.End || (offset == token.Span.End && !closed));
        }
        return false;
    }
}
