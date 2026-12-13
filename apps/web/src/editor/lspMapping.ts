// Чистое преобразование ответов LSP в формы, которые ждёт Monaco. Без импорта monaco — тестируется в Node.
import type { LspCompletionItem, LspDiagnostic, LspHover, LspRange, LspSignatureHelp } from './lsp';

/** LSP CompletionItemKind → monaco.languages.CompletionItemKind (числа отличаются!). */
const KIND: Record<number, number> = {
  2: 0,   // Method
  3: 1,   // Function
  5: 3,   // Field
  6: 4,   // Variable
  7: 5,   // Class
  8: 7,   // Interface
  9: 8,   // Module
  10: 9,  // Property
  13: 15, // Enum
  14: 17, // Keyword
  15: 27, // Snippet
  20: 16, // EnumMember
  22: 6   // Struct
};
const MONACO_TEXT_KIND = 18;
export const INSERT_AS_SNIPPET = 4;
export const SEVERITY_ERROR = 8;
export const SEVERITY_WARNING = 4;

export interface MonacoRange { startLineNumber: number; startColumn: number; endLineNumber: number; endColumn: number }

/** LSP: строки и символы с нуля; Monaco: с единицы. */
export const toMonacoRange = (r: LspRange): MonacoRange => ({
  startLineNumber: r.start.line + 1, startColumn: r.start.character + 1,
  endLineNumber: r.end.line + 1, endColumn: r.end.character + 1
});

export function toMonacoCompletion(item: LspCompletionItem, range: MonacoRange) {
  return {
    label: item.label,
    kind: KIND[item.kind] ?? MONACO_TEXT_KIND,
    detail: item.detail,
    documentation: item.documentation ? { value: item.documentation.value } : undefined,
    insertText: item.insertText,
    insertTextRules: item.insertTextFormat === 2 ? INSERT_AS_SNIPPET : undefined,
    sortText: item.sortText,
    // метод с параметрами вставляется как «Имя($0)» — курсор внутри скобок; сразу показываем подсказку по параметрам
    command: item.insertText.endsWith('($0)')
      ? { id: 'editor.action.triggerParameterHints', title: 'Показать параметры' }
      : undefined,
    range
  };
}

export function toMonacoHover(h: LspHover) {
  return { range: h.range ? toMonacoRange(h.range) : undefined, contents: [{ value: h.contents.value }] };
}

export function toMonacoSignatureHelp(h: LspSignatureHelp) {
  return {
    signatures: h.signatures.map(s => ({
      label: s.label,
      documentation: s.documentation ? { value: s.documentation.value } : undefined,
      parameters: s.parameters.map(p => ({
        label: p.label, documentation: p.documentation ? { value: p.documentation.value } : undefined
      }))
    })),
    activeSignature: h.activeSignature,
    activeParameter: h.activeParameter
  };
}

export function toMarker(d: LspDiagnostic) {
  const r = toMonacoRange(d.range);
  return {
    severity: d.severity === 1 ? SEVERITY_ERROR : SEVERITY_WARNING,
    message: `${d.code}: ${d.message}`,
    source: d.source,
    startLineNumber: r.startLineNumber, startColumn: r.startColumn,
    endLineNumber: r.endLineNumber, endColumn: Math.max(r.endColumn, r.startColumn + 1)
  };
}
