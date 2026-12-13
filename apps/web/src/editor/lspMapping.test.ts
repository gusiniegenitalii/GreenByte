import { describe, expect, it } from 'vitest';
import type { LspCompletionItem, LspDiagnostic } from './lsp';
import { INSERT_AS_SNIPPET, SEVERITY_ERROR, SEVERITY_WARNING, toMarker, toMonacoCompletion, toMonacoHover, toMonacoRange, toMonacoSignatureHelp } from './lspMapping';

const range = { startLineNumber: 3, startColumn: 7, endLineNumber: 3, endColumn: 9 };
const item = (over: Partial<LspCompletionItem> = {}): LspCompletionItem => ({
  label: 'Harvest', kind: 2, detail: 'bool Harvest()', insertText: 'Harvest()', insertTextFormat: 2, sortText: '1_Harvest', ...over
});

describe('LSP → Monaco mapping', () => {
  it('converts zero-based LSP ranges to one-based Monaco ranges', () => {
    expect(toMonacoRange({ start: { line: 0, character: 0 }, end: { line: 2, character: 5 } }))
      .toEqual({ startLineNumber: 1, startColumn: 1, endLineNumber: 3, endColumn: 6 });
  });

  it('maps LSP completion kinds to Monaco kinds (the numbering differs!)', () => {
    const kinds = (lsp: number) => toMonacoCompletion(item({ kind: lsp }), range).kind;
    expect(kinds(2)).toBe(0);     // Method
    expect(kinds(10)).toBe(9);    // Property
    expect(kinds(15)).toBe(27);   // Snippet
    expect(kinds(14)).toBe(17);   // Keyword
    expect(kinds(6)).toBe(4);     // Variable
    expect(kinds(999)).toBe(18);  // неизвестное → Text
  });

  it('marks snippet-formatted items as snippets and keeps plain text plain', () => {
    expect(toMonacoCompletion(item({ insertTextFormat: 2 }), range).insertTextRules).toBe(INSERT_AS_SNIPPET);
    expect(toMonacoCompletion(item({ insertTextFormat: 1 }), range).insertTextRules).toBeUndefined();
  });

  it('carries range, detail, documentation and sort order', () => {
    const m = toMonacoCompletion(item({ documentation: { kind: 'markdown', value: 'Собрать' } }), range);
    expect(m.range).toBe(range);
    expect(m.detail).toBe('bool Harvest()');
    expect(m.documentation).toEqual({ value: 'Собрать' });
    expect(m.sortText).toBe('1_Harvest');
  });

  it('triggers parameter hints only for methods that take arguments', () => {
    expect(toMonacoCompletion(item({ insertText: 'Plant($0)' }), range).command?.id).toBe('editor.action.triggerParameterHints');
    expect(toMonacoCompletion(item({ insertText: 'Harvest()' }), range).command).toBeUndefined();
    expect(toMonacoCompletion(item({ insertText: 'Energy', insertTextFormat: 1 }), range).command).toBeUndefined();
  });

  it('maps hover and signature help', () => {
    expect(toMonacoHover({ contents: { kind: 'markdown', value: '```csharp\nbool Harvest()\n```' } }).contents[0].value).toContain('bool Harvest()');
    const help = toMonacoSignatureHelp({
      signatures: [{ label: 'bool Plant(string crop)', parameters: [{ label: 'string crop', documentation: { kind: 'markdown', value: 'культура' } }] }],
      activeSignature: 0, activeParameter: 0
    });
    expect(help.signatures[0].parameters[0].documentation).toEqual({ value: 'культура' });
    expect(help.activeParameter).toBe(0);
  });

  it('maps diagnostics to markers with a minimum visible width', () => {
    const d = (severity: number, startCh: number, endCh: number): LspDiagnostic => ({
      range: { start: { line: 1, character: startCh }, end: { line: 1, character: endCh } },
      severity, code: 'CS1002', source: 'greenbyte', message: '; expected'
    });
    expect(toMarker(d(1, 5, 5)).severity).toBe(SEVERITY_ERROR);
    expect(toMarker(d(2, 5, 8)).severity).toBe(SEVERITY_WARNING);
    const m = toMarker(d(1, 5, 5));
    expect(m.endColumn).toBeGreaterThan(m.startColumn);      // нулевой диапазон растягивается до 1 символа
    expect(m.startLineNumber).toBe(2);
    expect(m.message).toBe('CS1002: ; expected');
  });
});
