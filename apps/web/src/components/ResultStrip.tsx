import { useGame } from '../store/gameStore';

/** Короткий итог последнего запуска под картой (на телефоне виден, не уходя с вкладки «Карта»). */
export function ResultStrip() {
  const ev = useGame(s => s.evaluation);
  const phase = useGame(s => s.phase);
  const goalText = useGame(s => s.level?.goalText);

  if (phase === 'running' || phase === 'compiling')
    return <div className="strip" data-testid="result-strip">⏳ Выполняется…</div>;
  if (!ev)
    return <div className="strip muted" data-testid="result-strip">Цель: {goalText ?? '…'}</div>;

  return (
    <div className={ev.goalMet ? 'strip ok' : 'strip fail'} data-testid="result-strip">
      {ev.goalMet ? '✔ Выполнено' : '✖ Не выполнено'} · {ev.progress}/{ev.goal} · оценка <b>{ev.score}</b>/{ev.maxScore}
    </div>
  );
}
