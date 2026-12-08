import { useEffect } from 'react';
import { CodeEditor } from '../editor/CodeEditor';
import { GameCanvas } from '../game/GameCanvas';
import { Console } from '../components/Console';
import { Sidebar } from '../components/Sidebar';
import { TopBar } from '../components/TopBar';
import { useGame } from '../store/gameStore';

export function App() {
  const loadLevel = useGame(s => s.loadLevel);
  useEffect(() => { void loadLevel('level-01'); }, [loadLevel]);

  return (
    <div className="layout">
      <TopBar />
      <Sidebar />
      <main className="map"><GameCanvas /></main>
      <section className="editor"><CodeEditor /></section>
      <section className="bottom"><Console /></section>
    </div>
  );
}
