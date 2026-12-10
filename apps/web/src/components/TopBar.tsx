import { isGoods, isSeed, type LevelSummary } from '@greenbyte/game-contracts';
import { useGame } from '../store/gameStore';
import { isMockMode } from '../services/api';
import { isUnlocked } from '../store/progress';
import { ProfileBar } from './ProfileBar';

export function TopBar() {
  const world = useGame(s => s.world);
  const level = useGame(s => s.level);
  const levels = useGame(s => s.levels);
  const progress = useGame(s => s.progress);
  const phase = useGame(s => s.phase);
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
  const inv = Object.entries(robot?.inventory ?? {}).filter(([, v]) => v > 0);
  const goods = inv.filter(([k]) => isGoods(k));
  const seeds = inv.filter(([k]) => isSeed(k)).reduce((n, [, v]) => n + v, 0);
  const fertilizer = robot?.inventory.Fertilizer ?? 0;
  const energyPct = robot ? Math.round((robot.energy / robot.maxEnergy) * 100) : 0;

  return (
    <header className="topbar">
      <div className="brand">GREEN<span>BYTE</span>{isMockMode && <em title="Без .NET: не настоящий C#">mock</em>}</div>
      <div className="stat" title="Энергия робота">
        ⚡ <div className="bar"><div style={{ width: `${energyPct}%` }} /></div>
        <b data-testid="energy">{robot?.energy ?? '–'}</b>
      </div>
      <div className="stat" title="Инвентарь робота">
        🎒 <b data-testid="inventory">{goods.length ? goods.map(([k, v]) => `${k} ${v}`).join(', ') : '—'}</b>
        · 🌱 <b>{seeds}</b>{fertilizer > 0 && <> · 🧪 <b>{fertilizer}</b></>}
      </div>
      <div className="stat" title="Кредиты">💰 <b data-testid="credits">{world?.credits ?? 0}</b></div>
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
        <select value={speed} onChange={e => setSpeed(Number(e.target.value))} aria-label="Скорость">
          <option value={600}>Медленно</option>
          <option value={350}>Нормально</option>
          <option value={120}>Быстро</option>
          <option value={20}>Мгновенно</option>
        </select>
        <label className="check" title="Выполнять по одной команде">
          <input type="checkbox" checked={stepMode} onChange={e => setStepMode(e.target.checked)} data-testid="stepmode" /> Пошагово
        </label>
        <button className="btn" onClick={step} disabled={!paused} data-testid="step">⏭ Шаг</button>
        <button className="btn primary" onClick={run} disabled={busy || phase === 'loading'} data-testid="run">▶ Run</button>
        <button className="btn" onClick={stop} disabled={phase !== 'running'}>■ Stop</button>
        <button className="btn" onClick={reset} disabled={phase === 'loading'}>↺ Reset</button>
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
