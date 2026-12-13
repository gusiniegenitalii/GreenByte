import { useEffect, useRef } from 'react';
import { GameController } from './GameController';
import { useGame } from '../store/gameStore';

export function GameCanvas() {
  const host = useRef<HTMLDivElement>(null);
  const setController = useGame(s => s.setController);
  const activeTab = useGame(s => s.activeTab);
  const controller = useGame(s => s.controller);

  useEffect(() => {
    if (!host.current) return;
    const created = new GameController(host.current);
    setController(created);

    // контейнер меняет размер (поворот телефона, переключение вкладок) → Phaser пересчитывает масштаб
    const observer = new ResizeObserver(() => created.refresh());
    observer.observe(host.current);
    return () => { observer.disconnect(); setController(null); created.destroy(); };
  }, [setController]);

  // вкладка «Карта» стала видимой: до этого контейнер был скрыт и имел нулевой размер
  useEffect(() => { if (activeTab === 'map') controller?.refresh(); }, [activeTab, controller]);

  return <div className="game-canvas" ref={host} data-testid="game-canvas" />;
}
