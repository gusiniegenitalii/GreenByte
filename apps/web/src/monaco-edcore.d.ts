// У лёгкой сборки редактора (edcore.main) нет собственных типов — это тот же публичный API, что у 'monaco-editor'.
declare module 'monaco-editor/esm/vs/editor/edcore.main' {
  export * from 'monaco-editor';
}
