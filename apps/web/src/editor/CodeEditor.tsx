import { useEffect, useRef, useState } from 'react';
import Editor, { type OnMount } from '@monaco-editor/react';
import { monaco } from './monacoSetup';
import { lspRequest, document as lspDoc, type LspDiagnostic } from './lsp';
import { toMarker } from './lspMapping';
import { useGame } from '../store/gameStore';

const DIAGNOSTIC_DELAY_MS = 500;

export function CodeEditor() {
  const code = useGame(s => s.code);
  const setCode = useGame(s => s.setCode);
  const diagnostics = useGame(s => s.diagnostics);
  const focus = useGame(s => s.focus);
  const resetCode = useGame(s => s.resetCode);
  const draftSavedAt = useGame(s => s.draftSavedAt);
  const online = useGame(s => s.online);
  const editorRef = useRef<monaco.editor.IStandaloneCodeEditor | null>(null);
  const [confirmReset, setConfirmReset] = useState(false);

  const onMount: OnMount = editor => { editorRef.current = editor; };

  // ошибки последнего запуска (с сервера) → маркеры владельца «greenbyte»
  useEffect(() => {
    const model = editorRef.current?.getModel();
    if (!model) return;
    monaco.editor.setModelMarkers(model, 'greenbyte', diagnostics.map(d => ({
      severity: d.severity === 'Error' ? monaco.MarkerSeverity.Error : monaco.MarkerSeverity.Warning,
      message: `${d.code}: ${d.message}`,
      startLineNumber: d.line, startColumn: d.column, endLineNumber: d.endLine, endColumn: Math.max(d.endColumn, d.column + 1)
    })));
  }, [diagnostics]);

  // живая диагностика языкового сервера: ошибки подчёркиваются во время набора, без запуска программы
  useEffect(() => {
    const model = editorRef.current?.getModel();
    if (!model) return;
    const controller = new AbortController();
    const timer = setTimeout(async () => {
      try {
        const result = await lspRequest<{ items: LspDiagnostic[] }>('textDocument/diagnostic', lspDoc(code, 0, 0), controller.signal);
        if (!controller.signal.aborted)
          monaco.editor.setModelMarkers(model, 'lsp', (result?.items ?? []).map(toMarker));
      } catch { /* сервер недоступен — остаётся только диагностика запуска */ }
    }, DIAGNOSTIC_DELAY_MS);
    return () => { clearTimeout(timer); controller.abort(); };
  }, [code, online]);

  // переход к строке по клику на ошибку в консоли
  useEffect(() => {
    const editor = editorRef.current;
    if (!editor || !focus) return;
    editor.revealLineInCenter(focus.line);
    editor.setPosition({ lineNumber: focus.line, column: focus.column });
    editor.focus();
  }, [focus]);

  // двойное нажатие «Сбросить» (первое — подтверждение), чтобы не потерять код случайно
  useEffect(() => {
    if (!confirmReset) return;
    const t = setTimeout(() => setConfirmReset(false), 3000);
    return () => clearTimeout(t);
  }, [confirmReset]);

  return (
    <div className="editor-wrap">
      <div className="editor-bar">
        <span className="muted" data-testid="draft-status" aria-live="polite">
          {draftSavedAt ? `✓ Черновик сохранён ${new Date(draftSavedAt).toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' })}` : 'Черновик сохраняется автоматически'}
        </span>
        <button className={confirmReset ? 'btn small danger' : 'btn small'} data-testid="reset-code"
                onClick={() => { if (confirmReset) { resetCode(); setConfirmReset(false); } else setConfirmReset(true); }}>
          {confirmReset ? 'Точно сбросить?' : '↺ К стартовому коду'}
        </button>
      </div>
      <div className="editor-body">
        <Editor
          language="csharp"
          theme="greenbyte-dark"
          value={code}
          onChange={v => setCode(v ?? '')}
          onMount={onMount}
          options={{
            fontSize: 14, minimap: { enabled: false }, automaticLayout: true, tabSize: 4,
            scrollBeyondLastLine: false, folding: true, lineNumbers: 'on', wordWrap: 'on', padding: { top: 8 },
            quickSuggestions: { other: true, comments: false, strings: false },
            suggest: { showWords: false },
            fixedOverflowWidgets: true
          }}
        />
      </div>
    </div>
  );
}
