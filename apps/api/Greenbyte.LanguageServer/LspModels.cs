namespace Greenbyte.LanguageServer;

// Подмножество типов Language Server Protocol 3.17 (имена полей — как в спецификации, camelCase при сериализации).
public sealed record LspPosition(int Line, int Character);
public sealed record LspRange(LspPosition Start, LspPosition End);

/// <summary>Severity: 1 — ошибка, 2 — предупреждение (как в LSP DiagnosticSeverity).</summary>
public sealed record LspDiagnostic(LspRange Range, int Severity, string Code, string Source, string Message);

public sealed record MarkupContent(string Kind, string Value);

/// <summary>InsertTextFormat: 1 — обычный текст, 2 — сниппет ($0, ${1:имя}).</summary>
public sealed record LspCompletionItem(
    string Label, int Kind, string? Detail, MarkupContent? Documentation,
    string InsertText, int InsertTextFormat, string SortText);

public sealed record LspCompletionList(bool IsIncomplete, IReadOnlyList<LspCompletionItem> Items);
public sealed record LspHover(MarkupContent Contents, LspRange? Range);

public sealed record LspParameter(string Label, MarkupContent? Documentation);
public sealed record LspSignature(string Label, MarkupContent? Documentation, IReadOnlyList<LspParameter> Parameters);
public sealed record LspSignatureHelp(IReadOnlyList<LspSignature> Signatures, int ActiveSignature, int ActiveParameter);

/// <summary>Значения CompletionItemKind из LSP.</summary>
internal static class Kinds
{
    public const int Method = 2, Function = 3, Field = 5, Variable = 6, Class = 7, Interface = 8,
        Module = 9, Property = 10, Enum = 13, Keyword = 14, Snippet = 15, EnumMember = 20, Struct = 22;
}
