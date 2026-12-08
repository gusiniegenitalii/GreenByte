import { useEffect, useRef } from 'react';
import { GameController } from './GameController';
import { useGame } from '../store/gameStore';

export function GameCanvas() {
  const host = useRef<HTMLDivElement>(null);
  const setController = useGame(s => s.setController);

  useEffect(() => {
    if (!host.current) return;
    const controller = new GameController(host.current);
    setController(controller);
    return () => { setController(null); controller.destroy(); };
  }, [setController]);

  return <div className="game-canvas" ref={host} data-testid="game-canvas" />;
}
