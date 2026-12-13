import { useEffect } from 'react';
import { CodeEditor } from '../editor/CodeEditor';
import { GameCanvas } from '../game/GameCanvas';
import { Console } from '../components/Console';
import { Panels } from '../components/Panels';
import { ResourcePanel } from '../components/ResourcePanel';
import { ResultStrip } from '../components/ResultStrip';
import { Sidebar } from '../components/Sidebar';
import { StatusBanners } from '../components/StatusBanners';
import { TabBar } from '../components/TabBar';
import { TopBar } from '../components/TopBar';
import { Toasts } from '../components/Toasts';
import { useGame } from '../store/gameStore';

export function App() {
  const bootstrap = useGame(s => s.bootstrap);
  const tab = useGame(s => s.activeTab);
  useEffect(() => { void bootstrap(); }, [bootstrap]);

  // на узких экранах видна одна секция (tab-*), на широких — все сразу
  return (
    <div className={`layout tab-${tab}`}>
      <TopBar />
      <StatusBanners />
      <Sidebar />
      <main className="map">
        <GameCanvas />
        <ResultStrip />
        <ResourcePanel />
      </main>
      <section className="editor"><CodeEditor /></section>
      <section className="bottom"><Console /></section>
      <TabBar />
      <Panels />
      <Toasts />
    </div>
  );
}
