import { useGame } from '../store/gameStore';
import { isMockMode } from '../services/api';

export function TopBar() {
  const hud = useGame(s => s.hud);
  const level = useGame(s => s.level);
  const phase = useGame(s => s.phase);
  const speed = useGame(s => s.speed);
  const setSpeed = useGame(s => s.setSpeed);
  const run = useGame(s => s.run);
  const stop = useGame(s => s.stop);
  const reset = useGame(s => s.reset);
  const stepMode = useGame(s => s.stepMode);
  const setStepMode = useGame(s => s.setStepMode);
  const paused = useGame(s => s.paused);
  const step = useGame(s => s.step);

  const busy = phase === 'compiling' || phase === 'running';
  const harvest = hud ? Object.entries(hud.inventory).filter(([k]) => k !== 'Seeds') : [];
  const energyPct = hud ? Math.round((hud.energy / hud.maxEnergy) * 100) : 0;

  return (
    <header className="topbar">
      <div className="brand">GREEN<span>BYTE</span>{isMockMode && <em title="Без .NET: не настоящий C#">mock</em>}</div>
      <div className="stat" title="Энергия робота">
        ⚡ <div className="bar"><div style={{ width: `${energyPct}%` }} /></div>
        <b data-testid="energy">{hud?.energy ?? '–'}</b>
      </div>
      <div className="stat" title="Инвентарь">
        🌾 <b data-testid="inventory">{harvest.length ? harvest.map(([k, v]) => `${k} ${v}`).join(', ') : '0'}</b>
        · 🌱 <b>{hud?.inventory.Seeds ?? 0}</b>
      </div>
      <div className="stat">Уровень 1{level ? ` · ${level.title}` : ''}</div>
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
