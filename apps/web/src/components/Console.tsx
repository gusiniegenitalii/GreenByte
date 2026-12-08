import { useEffect, useRef } from 'react';
import { useGame } from '../store/gameStore';

export function Console() {
  const log = useGame(s => s.log);
  const end = useRef<HTMLDivElement>(null);
  useEffect(() => { end.current?.scrollIntoView({ block: 'nearest' }); }, [log]);

  return (
    <div className="console" role="log" aria-live="polite" data-testid="console">
      {log.map((l, i) => <div key={i} className={`log log-${l.kind}`}>{l.text}</div>)}
      <div ref={end} />
    </div>
  );
}
