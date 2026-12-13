import Phaser from 'phaser';
import type { SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';
import { GameScene } from './GameScene';

/** Тонкая обёртка над Phaser.Game: React работает только с этим API. */
export class GameController {
  private game: Phaser.Game;
  private scene = new GameScene();
  private ready: Promise<void>;

  constructor(parent: HTMLElement) {
    this.ready = new Promise(resolve => this.scene.setReadyCallback(resolve));
    this.game = new Phaser.Game({
      type: Phaser.AUTO,
      parent,
      // холст всегда равен контейнеру; камера сцены сама подгоняет карту под доступное место
      // min: пока вкладка «Карта» скрыта, контейнер имеет нулевой размер — холст нулевого размера ломает WebGL
      scale: { mode: Phaser.Scale.RESIZE, width: '100%', height: '100%', min: { width: 160, height: 160 } },
      backgroundColor: '#101c15',
      scene: this.scene,
      render: { antialias: false, pixelArt: true }
    });
  }

  /** Пересчитать масштаб холста (вкладка стала видимой, окно/контейнер изменили размер). */
  refresh() { this.game.scale.refresh(); }

  async load(world: WorldSnapshot) {
    await this.ready;
    this.scene.loadWorld(world);
  }

  async play(
    events: SimEvent[], stepMs: number, shouldStop: () => boolean,
    onEvent: (ev: SimEvent, state: WorldSnapshot) => void,
    beforeEvent?: (ev: SimEvent) => Promise<void>
  ) {
    await this.ready;
    return this.scene.play(events, stepMs, shouldStop, onEvent, beforeEvent);
  }

  stop() { this.scene.stopTweens(); }
  destroy() { this.game.destroy(true); }
}
