import { useEffect, useRef } from 'react';
import Editor, { type OnMount } from '@monaco-editor/react';
import { monaco } from './monacoSetup';
import { useGame } from '../store/gameStore';

export function CodeEditor() {
  const code = useGame(s => s.code);
  const setCode = useGame(s => s.setCode);
  const diagnostics = useGame(s => s.diagnostics);
  const editorRef = useRef<monaco.editor.IStandaloneCodeEditor | null>(null);

  const onMount: OnMount = editor => { editorRef.current = editor; };

  // ошибки компиляции → маркеры в редакторе
  useEffect(() => {
    const model = editorRef.current?.getModel();
    if (!model) return;
    monaco.editor.setModelMarkers(model, 'greenbyte', diagnostics.map(d => ({
      severity: d.severity === 'Error' ? monaco.MarkerSeverity.Error : monaco.MarkerSeverity.Warning,
      message: `${d.code}: ${d.message}`,
      startLineNumber: d.line, startColumn: d.column, endLineNumber: d.endLine, endColumn: Math.max(d.endColumn, d.column + 1)
    })));
  }, [diagnostics]);

  return (
    <Editor
      language="csharp"
      theme="greenbyte-dark"
      value={code}
      onChange={v => setCode(v ?? '')}
      onMount={onMount}
      options={{
        fontSize: 14, minimap: { enabled: false }, automaticLayout: true, tabSize: 4,
        scrollBeyondLastLine: false, folding: true, lineNumbers: 'on', wordWrap: 'on', padding: { top: 8 }
      }}
    />
  );
}
