import { useEffect } from 'react';
import { CodeEditor } from '../editor/CodeEditor';
import { GameCanvas } from '../game/GameCanvas';
import { Console } from '../components/Console';
import { Sidebar } from '../components/Sidebar';
import { Panels } from '../components/Panels';
import { TopBar } from '../components/TopBar';
import { Toasts } from '../components/Toasts';
import { useGame } from '../store/gameStore';

export function App() {
  const bootstrap = useGame(s => s.bootstrap);
  useEffect(() => { void bootstrap(); }, [bootstrap]);

  return (
    <div className="layout">
      <TopBar />
      <Sidebar />
      <main className="map"><GameCanvas /></main>
      <section className="editor"><CodeEditor /></section>
      <section className="bottom"><Console /></section>
      <Panels />
      <Toasts />
    </div>
  );
}
