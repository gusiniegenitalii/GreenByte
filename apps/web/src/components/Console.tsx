import { useEffect, useRef } from 'react';
import { useGame } from '../store/gameStore';

export function Console() {
  const log = useGame(s => s.log);
  const clear = useGame(s => s.clearLog);
  const jumpTo = useGame(s => s.jumpTo);
  const end = useRef<HTMLDivElement>(null);
  useEffect(() => { end.current?.scrollIntoView({ block: 'nearest' }); }, [log]);

  return (
    <div className="console-wrap">
      <div className="console-bar">
        <span>Консоль</span>
        <button className="btn small" onClick={clear} disabled={log.length === 0} data-testid="console-clear">Очистить</button>
      </div>
      <div className="console" role="log" aria-live="polite" data-testid="console">
        {log.map((l, i) => l.at ? (
          // ошибка компиляции: клик переносит курсор редактора на нужную строку
          <button key={i} className="log log-error log-link" onClick={() => jumpTo(l.at!.line, l.at!.column)}
                  title="Перейти к строке в редакторе" data-testid="console-error">{l.text}</button>
        ) : (
          <div key={i} className={`log log-${l.kind}`}>{l.text}</div>
        ))}
        <div ref={end} />
      </div>
    </div>
  );
}
