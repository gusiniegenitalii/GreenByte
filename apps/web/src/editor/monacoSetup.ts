// Лёгкая сборка Monaco: ядро редактора + только C# (без TypeScript/CSS/HTML/JSON — они раздувают кэш PWA на мегабайты).
import * as monaco from 'monaco-editor/esm/vs/editor/edcore.main';
import 'monaco-editor/esm/vs/basic-languages/csharp/csharp.contribution';
import { loader } from '@monaco-editor/react';
import EditorWorker from 'monaco-editor/esm/vs/editor/editor.worker?worker';
import {
  lspRequest, document as lspDoc, LspUnavailableError,
  type LspCompletionList, type LspHover, type LspSignatureHelp
} from './lsp';
import { toMonacoCompletion, toMonacoHover, toMonacoSignatureHelp } from './lspMapping';

// Monaco собирается локально (без CDN) — нужно для PWA/офлайна.
(self as unknown as { MonacoEnvironment: monaco.Environment }).MonacoEnvironment = {
  getWorker: () => new EditorWorker()
};
loader.config({ monaco });

monaco.editor.defineTheme('greenbyte-dark', {
  base: 'vs-dark',
  inherit: true,
  rules: [
    { token: 'keyword', foreground: '9be15d' },
    { token: 'comment', foreground: '5f7a68', fontStyle: 'italic' },
    { token: 'string', foreground: 'ffd54f' },
    { token: 'number', foreground: 'ff9e64' },
    { token: 'type.identifier', foreground: '4fc3f7' }   // Drone, ScanInfo, List… (Monarch метит так имена с заглавной буквы)
  ],
  colors: {
    'editor.background': '#0d1511',
    'editorLineNumber.foreground': '#3f5a4a',
    'editor.lineHighlightBackground': '#14211a'
  }
});

// ---- запасное автодополнение: когда языковой сервер недоступен (офлайн) ----
const API: { label: string; insert: string; doc: string }[] = [
  { label: 'Drone.MoveForward', insert: 'Drone.MoveForward();', doc: 'Шаг вперёд. Энергия: 1.' },
  { label: 'Drone.MoveBackward', insert: 'Drone.MoveBackward();', doc: 'Шаг назад. Энергия: 1.' },
  { label: 'Drone.TurnLeft', insert: 'Drone.TurnLeft();', doc: 'Поворот налево.' },
  { label: 'Drone.TurnRight', insert: 'Drone.TurnRight();', doc: 'Поворот направо.' },
  { label: 'Drone.Harvest', insert: 'Drone.Harvest();', doc: 'Собрать спелое. Неспелое будет вырвано! Энергия: 2.' },
  { label: 'Drone.Plant', insert: 'Drone.Plant("Wheat");', doc: 'Посадить культуру. Энергия: 2.' },
  { label: 'Drone.Water', insert: 'Drone.Water();', doc: 'Полить растение. Энергия: 1.' },
  { label: 'Drone.Fertilize', insert: 'Drone.Fertilize();', doc: 'Удобрить: рост вдвое быстрее. Энергия: 3.' },
  { label: 'Drone.Scan', insert: 'Drone.Scan()', doc: 'Осмотреть клетку. Энергия: 1.' },
  { label: 'Drone.Process', insert: 'Drone.Process();', doc: 'Мельница: 2 Wheat → 1 Flour. Энергия: 2.' },
  { label: 'Drone.Deposit', insert: 'Drone.Deposit();', doc: 'Сдать урожай на склад. Энергия: 1.' },
  { label: 'Drone.Deliver', insert: 'Drone.Deliver();', doc: 'Выполнить заказы. Энергия: 1.' },
  { label: 'Drone.Recharge', insert: 'Drone.Recharge();', doc: 'Зарядиться на станции.' },
  { label: 'Drone.CanHarvest', insert: 'Drone.CanHarvest()', doc: 'true, если на клетке созревшее растение.' },
  { label: 'Drone.Energy', insert: 'Drone.Energy', doc: 'Текущий заряд робота.' },
  { label: 'Drone.Count', insert: 'Drone.Count("Wheat")', doc: 'Количество предмета в инвентаре.' }
];

const fallbackSuggestions = (range: monaco.IRange) => API.map(a => ({
  label: a.label, kind: monaco.languages.CompletionItemKind.Method,
  insertText: a.insert, documentation: a.doc, range
}));

/** Превращает токен отмены Monaco в AbortSignal, чтобы устаревшие запросы не копились. */
function abortOn(token: monaco.CancellationToken): AbortController {
  const controller = new AbortController();
  token.onCancellationRequested(() => controller.abort());
  return controller;
}

const isAbort = (e: unknown) => (e as Error)?.name === 'AbortError';

monaco.languages.registerCompletionItemProvider('csharp', {
  triggerCharacters: ['.'],
  provideCompletionItems: async (model, position, _ctx, token) => {
    const word = model.getWordUntilPosition(position);
    const range = new monaco.Range(position.lineNumber, word.startColumn, position.lineNumber, word.endColumn);
    try {
      const list = await lspRequest<LspCompletionList>('textDocument/completion',
        lspDoc(model.getValue(), position.lineNumber - 1, position.column - 1), abortOn(token).signal);
      return {
        incomplete: list?.isIncomplete ?? false,
        suggestions: (list?.items ?? []).map(i => toMonacoCompletion(i, range))
      };
    } catch (e) {
      if (isAbort(e)) return { suggestions: [] };
      if (e instanceof LspUnavailableError) return { suggestions: fallbackSuggestions(range) };
      return { suggestions: [] };
    }
  }
});

monaco.languages.registerHoverProvider('csharp', {
  provideHover: async (model, position, token) => {
    try {
      const hover = await lspRequest<LspHover>('textDocument/hover',
        lspDoc(model.getValue(), position.lineNumber - 1, position.column - 1), abortOn(token).signal);
      return hover ? toMonacoHover(hover) : null;
    } catch { return null; }
  }
});

monaco.languages.registerSignatureHelpProvider('csharp', {
  signatureHelpTriggerCharacters: ['(', ','],
  signatureHelpRetriggerCharacters: [')'],
  provideSignatureHelp: async (model, position, token) => {
    try {
      const help = await lspRequest<LspSignatureHelp>('textDocument/signatureHelp',
        lspDoc(model.getValue(), position.lineNumber - 1, position.column - 1), abortOn(token).signal);
      return help ? { value: toMonacoSignatureHelp(help), dispose() {} } : null;
    } catch { return null; }
  }
});

export { monaco };
