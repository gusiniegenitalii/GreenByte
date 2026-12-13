import type { LevelSummary } from '@greenbyte/game-contracts';
import { useGame } from '../store/gameStore';
import { isMockMode } from '../services/api';
import { isUnlocked } from '../store/progress';
import { installApp } from '../pwa';
import { ProfileBar } from './ProfileBar';

export function TopBar() {
  const world = useGame(s => s.world);
  const level = useGame(s => s.level);
  const levels = useGame(s => s.levels);
  const progress = useGame(s => s.progress);
  const phase = useGame(s => s.phase);
  const online = useGame(s => s.online);
  const canInstall = useGame(s => s.canInstall);
  const speed = useGame(s => s.speed);
  const setSpeed = useGame(s => s.setSpeed);
  const run = useGame(s => s.run);
  const stop = useGame(s => s.stop);
  const reset = useGame(s => s.reset);
  const loadLevel = useGame(s => s.loadLevel);
  const stepMode = useGame(s => s.stepMode);
  const setStepMode = useGame(s => s.setStepMode);
  const paused = useGame(s => s.paused);
  const step = useGame(s => s.step);

  const busy = phase === 'compiling' || phase === 'running';
  const robot = world?.robot;
  const energyPct = robot ? Math.round((robot.energy / robot.maxEnergy) * 100) : 0;
  const canRun = !busy && phase !== 'loading' && (online || isMockMode);

  return (
    <header className="topbar">
      <div className="brand">GREEN<span>BYTE</span>{isMockMode && <em title="Без .NET: не настоящий C#">mock</em>}</div>

      <div className="stats">
        <div className="stat" title="Энергия робота">
          ⚡ <div className="bar"><div style={{ width: `${energyPct}%` }} /></div>
          <b data-testid="energy">{robot?.energy ?? '–'}</b>
        </div>
        <div className="stat" title="Кредиты">💰 <b data-testid="credits">{world?.credits ?? 0}</b></div>
        {canInstall && <button className="btn small install" onClick={() => void installApp()} data-testid="install">⬇ Установить</button>}
      </div>

      <select className="mission-select" value={level?.id ?? ''} onChange={e => void loadLevel(e.target.value)}
              disabled={busy} aria-label="Миссия" data-testid="mission-select">
        {groupByStage(levels).map(group => (
          <optgroup key={group.stage} label={`Этап ${group.stage}. ${group.title}`}>
            {group.items.map(({ level: l, index }) => {
              const unlocked = isUnlocked(levels, progress, l.id);
              const p = progress[l.id];
              const mark = !unlocked ? '🔒' : p?.completed ? '✔' + '★'.repeat(p.stars) : '○';
              return <option key={l.id} value={l.id} disabled={!unlocked}>{`${mark} ${index + 1}. ${l.title}`}</option>;
            })}
          </optgroup>
        ))}
      </select>

      <ProfileBar />

      <div className="controls">
        <button className="btn primary run" onClick={run} disabled={!canRun} data-testid="run"
                title={online ? 'Запустить программу' : 'Нет соединения с сервером'}>▶ Run</button>
        <button className="btn" onClick={stop} disabled={phase !== 'running'} data-testid="stop" aria-label="Остановить">■<span className="lbl"> Stop</span></button>
        <button className="btn" onClick={reset} disabled={phase === 'loading'} data-testid="reset" aria-label="Сбросить мир">↺<span className="lbl"> Reset</span></button>
        <label className="check" title="Выполнять по одной команде">
          <input type="checkbox" checked={stepMode} onChange={e => setStepMode(e.target.checked)} data-testid="stepmode" aria-label="Пошаговый режим" />
          <span className="lbl">Пошагово</span><span className="ico">👣</span>
        </label>
        <button className="btn" onClick={step} disabled={!paused} data-testid="step" aria-label="Следующая команда">⏭<span className="lbl"> Шаг</span></button>
        <select value={speed} onChange={e => setSpeed(Number(e.target.value))} aria-label="Скорость" className="speed">
          <option value={600}>🐢 Медленно</option>
          <option value={350}>🚶 Нормально</option>
          <option value={120}>🏃 Быстро</option>
          <option value={20}>⚡ Мгновенно</option>
        </select>
      </div>
    </header>
  );
}

function groupByStage(levels: LevelSummary[]) {
  const groups: { stage: number; title: string; items: { level: LevelSummary; index: number }[] }[] = [];
  levels.forEach((level, index) => {
    let g = groups.find(x => x.stage === level.stage);
    if (!g) { g = { stage: level.stage, title: level.stageTitle, items: [] }; groups.push(g); }
    g.items.push({ level, index });
  });
  return groups;
}
