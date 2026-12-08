import * as monaco from 'monaco-editor';
import { loader } from '@monaco-editor/react';
import EditorWorker from 'monaco-editor/esm/vs/editor/editor.worker?worker';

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
    { token: 'string', foreground: 'ffd54f' }
  ],
  colors: {
    'editor.background': '#0d1511',
    'editorLineNumber.foreground': '#3f5a4a',
    'editor.lineHighlightBackground': '#14211a'
  }
});

const API: { label: string; insert: string; doc: string }[] = [
  { label: 'Drone.MoveForward', insert: 'Drone.MoveForward();', doc: 'Шаг вперёд. Энергия: 1.' },
  { label: 'Drone.MoveBackward', insert: 'Drone.MoveBackward();', doc: 'Шаг назад. Энергия: 1.' },
  { label: 'Drone.TurnLeft', insert: 'Drone.TurnLeft();', doc: 'Поворот налево.' },
  { label: 'Drone.TurnRight', insert: 'Drone.TurnRight();', doc: 'Поворот направо.' },
  { label: 'Drone.Harvest', insert: 'Drone.Harvest();', doc: 'Собрать созревшее растение. Энергия: 2.' },
  { label: 'Drone.Plant', insert: 'Drone.Plant("Wheat");', doc: 'Посадить культуру. Энергия: 2.' },
  { label: 'Drone.Water', insert: 'Drone.Water();', doc: 'Полить растение. Энергия: 1.' },
  { label: 'Drone.CanHarvest', insert: 'Drone.CanHarvest()', doc: 'true, если на клетке созревшее растение.' },
  { label: 'Drone.IsCropReady', insert: 'Drone.IsCropReady()', doc: 'Синоним CanHarvest().' },
  { label: 'Drone.Energy', insert: 'Drone.Energy', doc: 'Текущий заряд робота.' },
  { label: 'Drone.InventoryCount', insert: 'Drone.InventoryCount', doc: 'Количество собранного урожая.' }
];

// Временное автодополнение игрового API. Полноценный C# Language Server на Roslyn — Фаза 6 ТЗ.
monaco.languages.registerCompletionItemProvider('csharp', {
  triggerCharacters: ['.'],
  provideCompletionItems: (model, position) => {
    const word = model.getWordUntilPosition(position);
    const range = new monaco.Range(position.lineNumber, word.startColumn, position.lineNumber, word.endColumn);
    return {
      suggestions: API.map(a => ({
        label: a.label, kind: monaco.languages.CompletionItemKind.Method,
        insertText: a.insert, documentation: a.doc, range
      }))
    };
  }
});

export { monaco };
