import Phaser from 'phaser';
import type { Facing, SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';
import { applyEvent } from './world';

const TW = 64; // ширина изометрического тайла
const TH = 32;
const ORIGIN_X = 320;
const ORIGIN_Y = 40;

/** Экранный вектор направления взгляда в изометрии (North = y-1, East = x+1). */
const FACING_VECTOR: Record<Facing, [number, number]> = {
  North: [1, -0.5], East: [1, 0.5], South: [-1, 0.5], West: [-1, -0.5]
};

export function tileCenter(x: number, y: number): { x: number; y: number } {
  return { x: ORIGIN_X + (x - y) * (TW / 2), y: ORIGIN_Y + (x + y) * (TH / 2) + TH / 2 };
}

export class GameScene extends Phaser.Scene {
  private state: WorldSnapshot | null = null;
  private tiles!: Phaser.GameObjects.Graphics;
  private plants!: Phaser.GameObjects.Graphics;
  private robot!: Phaser.GameObjects.Container;
  private arrow!: Phaser.GameObjects.Graphics;
  private onReady?: () => void;

  constructor() { super('GameScene'); }

  setReadyCallback(cb: () => void) { this.onReady = cb; }

  create() {
    this.cameras.main.setBackgroundColor('#101c15');
    this.tiles = this.add.graphics();
    this.plants = this.add.graphics();

    const body = this.add.graphics();
    body.fillStyle(0x000000, 0.25).fillEllipse(0, 10, 30, 12);
    body.fillStyle(0x4fc3f7, 1).fillRoundedRect(-11, -22, 22, 26, 6);
    body.fillStyle(0x0b2a3a, 1).fillRoundedRect(-7, -17, 14, 8, 3);
    body.fillStyle(0x9be15d, 1).fillCircle(-3, -13, 1.6).fillCircle(3, -13, 1.6);
    this.arrow = this.add.graphics();
    this.robot = this.add.container(0, 0, [body, this.arrow]).setDepth(10);

    this.onReady?.();
  }

  loadWorld(snapshot: WorldSnapshot) {
    this.tweens.killAll();
    this.state = structuredClone(snapshot);
    this.drawTiles();
    this.drawPlants();
    const c = tileCenter(snapshot.robot.x, snapshot.robot.y);
    this.robot.setPosition(c.x, c.y - 6);
    this.drawArrow(snapshot.robot.facing);
  }

  /** Воспроизводит события симуляции по одному. Возвращает число воспроизведённых событий. */
  async play(
    events: SimEvent[], stepMs: number, shouldStop: () => boolean,
    onEvent: (ev: SimEvent, state: WorldSnapshot) => void,
    beforeEvent: (ev: SimEvent) => Promise<void> = () => Promise.resolve()
  ): Promise<number> {
    let played = 0;
    for (const ev of events) {
      if (shouldStop() || !this.state) break;
      await beforeEvent(ev); // пошаговый режим: ждём команду «Шаг»
      if (shouldStop() || !this.state) break;
      this.state = applyEvent(this.state, ev);
      // страховка: если твины были убиты (сброс мира), не зависаем навсегда
      await Promise.race([this.animate(ev, stepMs), new Promise<void>(r => setTimeout(r, stepMs * 3 + 1000))]);
      onEvent(ev, this.state);
      played++;
    }
    return played;
  }

  stopTweens() { this.tweens.killAll(); }

  private animate(ev: SimEvent, stepMs: number): Promise<void> {
    return new Promise(resolve => {
      const done = () => resolve();
      switch (ev.type) {
        case 'move': {
          const c = tileCenter(ev.x, ev.y);
          this.tweens.add({ targets: this.robot, x: c.x, y: c.y - 6, duration: stepMs, ease: 'Sine.easeInOut', onComplete: done });
          break;
        }
        case 'turn':
          this.drawArrow(ev.facing);
          this.time.delayedCall(stepMs * 0.6, done);
          break;
        case 'harvest': {
          this.drawPlants();
          this.floatText(`+${ev.amount ?? 1} ${ev.crop}`, ev.x, ev.y, '#ffd54f');
          this.tweens.add({ targets: this.robot, scaleY: 0.85, yoyo: true, duration: stepMs / 2, onComplete: done });
          break;
        }
        case 'plant':
        case 'water':
          this.drawPlants();
          if (ev.type === 'water') this.floatText('💧', ev.x, ev.y, '#4fc3f7');
          this.time.delayedCall(stepMs * 0.7, done);
          break;
        case 'grow':
          this.drawPlants();
          this.time.delayedCall(stepMs * 0.3, done);
          break;
        case 'fail':
          this.floatText('✖', ev.x, ev.y, '#ff6b6b');
          this.tweens.add({ targets: this.robot, angle: 6, yoyo: true, duration: 70, repeat: 1, onComplete: () => { this.robot.setAngle(0); done(); } });
          break;
      }
    });
  }

  private floatText(text: string, x: number, y: number, color: string) {
    const c = tileCenter(x, y);
    const t = this.add.text(c.x, c.y - 30, text, { fontFamily: 'monospace', fontSize: '14px', color, stroke: '#000', strokeThickness: 3 })
      .setOrigin(0.5).setDepth(20);
    this.tweens.add({ targets: t, y: t.y - 24, alpha: 0, duration: 700, onComplete: () => t.destroy() });
  }

  private drawArrow(facing: Facing) {
    const [vx, vy] = FACING_VECTOR[facing];
    const len = Math.hypot(vx, vy);
    const dx = (vx / len) * 14, dy = (vy / len) * 14;
    const px = -dy * 0.45, py = dx * 0.45;
    this.arrow.clear().fillStyle(0xffd54f, 1)
      .fillTriangle(dx * 1.2, dy * 1.2 - 4, dx * 0.5 + px, dy * 0.5 + py - 4, dx * 0.5 - px, dy * 0.5 - py - 4);
  }

  private drawTiles() {
    const s = this.state!;
    const g = this.tiles.clear();
    for (let y = 0; y < s.height; y++) {
      for (let x = 0; x < s.width; x++) {
        const cell = s.cells[y * s.width + x];
        const top = { x: ORIGIN_X + (x - y) * (TW / 2), y: ORIGIN_Y + (x + y) * (TH / 2) };
        const pts = [
          new Phaser.Math.Vector2(top.x, top.y), new Phaser.Math.Vector2(top.x + TW / 2, top.y + TH / 2),
          new Phaser.Math.Vector2(top.x, top.y + TH), new Phaser.Math.Vector2(top.x - TW / 2, top.y + TH / 2)
        ];
        g.fillStyle((x + y) % 2 === 0 ? 0x5a4630 : 0x634d34, 1).fillPoints(pts, true);
        g.lineStyle(1, 0x2e2216, 0.8).strokePoints(pts, true);
        if (cell.terrain === 'Rock') {
          g.fillStyle(0x7d8590, 1).fillTriangle(top.x - 14, top.y + 22, top.x, top.y + 2, top.x + 14, top.y + 22);
          g.fillStyle(0x59606a, 1).fillTriangle(top.x, top.y + 2, top.x + 14, top.y + 22, top.x + 2, top.y + 24);
        }
      }
    }
  }

  private drawPlants() {
    const s = this.state!;
    const g = this.plants.clear();
    for (const cell of s.cells) {
      if (!cell.plant) continue;
      const c = tileCenter(cell.x, cell.y);
      switch (cell.plant.stage) {
        case 0:
          g.fillStyle(0x3b2a18, 1).fillEllipse(c.x, c.y + 2, 10, 5);
          g.fillStyle(0x9be15d, 1).fillCircle(c.x, c.y, 2);
          break;
        case 1:
          g.lineStyle(2, 0x7bd35a, 1);
          for (const dx of [-4, 0, 4]) g.lineBetween(c.x + dx, c.y + 4, c.x + dx * 1.4, c.y - 8);
          break;
        default:
          for (const dx of [-6, 0, 6]) {
            g.lineStyle(2, 0xc9a227, 1).lineBetween(c.x + dx, c.y + 5, c.x + dx, c.y - 14);
            g.fillStyle(0xffd54f, 1).fillEllipse(c.x + dx, c.y - 16, 5, 11);
          }
      }
    }
  }
}
