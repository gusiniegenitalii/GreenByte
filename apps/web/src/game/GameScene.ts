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

    this.scale.on('resize', () => this.fitCamera());
    this.onReady?.();
  }

  /**
   * Подгоняет камеру под реальные границы изометрической карты: любое поле (3×4, 6×6, 8×8)
   * и любой контейнер (широкий десктоп, высокий телефон) используют место полностью.
   */
  private fitCamera() {
    if (!this.state) return;
    const w = this.scale.width;
    const h = this.scale.height;
    if (w < 50 || h < 50) return;                      // вкладка скрыта — размер ещё нулевой

    const { width: gw, height: gh } = this.state;
    const left = ORIGIN_X - gh * (TW / 2);
    const right = ORIGIN_X + gw * (TW / 2);
    const top = ORIGIN_Y - 40;                          // запас над верхним тайлом: растения и робот выше клетки
    const bottom = ORIGIN_Y + (gw + gh) * (TH / 2) + 8;
    const pad = 16;

    const zoom = Math.min((w - pad * 2) / (right - left), (h - pad * 2) / (bottom - top), 2.2);
    this.cameras.main.setZoom(zoom).centerOn((left + right) / 2, (top + bottom) / 2);
  }

  loadWorld(snapshot: WorldSnapshot) {
    this.tweens.killAll();
    this.state = structuredClone(snapshot);
    this.fitCamera();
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
        case 'uproot':
          this.drawPlants();
          this.floatText('🥀', ev.x, ev.y, '#ff6b6b');
          this.time.delayedCall(stepMs * 0.4, done);
          break;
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
        const alt = (x + y) % 2 === 0;
        g.fillStyle(groundColor(cell.terrain, alt), 1).fillPoints(pts, true);
        g.lineStyle(1, 0x2e2216, 0.8).strokePoints(pts, true);
        this.drawTerrainDecor(g, cell.terrain, top.x, top.y, x, y);
        this.drawStructure(g, cell.structure, top.x, top.y);
      }
    }
  }

  private drawTerrainDecor(g: Phaser.GameObjects.Graphics, terrain: string, tx: number, ty: number, x: number, y: number) {
    switch (terrain) {
      case 'Rock':
        g.fillStyle(0x7d8590, 1).fillTriangle(tx - 14, ty + 22, tx, ty + 2, tx + 14, ty + 22);
        g.fillStyle(0x59606a, 1).fillTriangle(tx, ty + 2, tx + 14, ty + 22, tx + 2, ty + 24);
        break;
      case 'Tree':
        g.fillStyle(0x4a3320, 1).fillRect(tx - 3, ty + 8, 6, 14);
        g.fillStyle(0x2f7d32, 1).fillCircle(tx, ty + 4, 13);
        g.fillStyle(0x3c9a40, 1).fillCircle(tx - 4, ty + 1, 8);
        break;
      case 'Water':
        g.lineStyle(1, 0xa6d8f5, 0.7)
          .lineBetween(tx - 14, ty + 14, tx - 4, ty + 18).lineBetween(tx + 2, ty + 12, tx + 12, ty + 16);
        break;
      case 'Fertile':
        g.fillStyle(0x24190f, 0.8);
        for (const [dx, dy] of [[-10, 14], [4, 10], [10, 18], [-2, 20]]) g.fillCircle(tx + dx, ty + dy + ((x + y) % 2), 1.5);
        break;
      case 'Sand':
        g.fillStyle(0xa58d52, 0.7);
        for (const [dx, dy] of [[-8, 12], [6, 14], [0, 20]]) g.fillCircle(tx + dx, ty + dy, 1.2);
        break;
      default:
        break;
    }
  }

  private drawStructure(g: Phaser.GameObjects.Graphics, structure: string, tx: number, ty: number) {
    switch (structure) {
      case 'Mill':
        g.fillStyle(0xb9a58a, 1).fillRect(tx - 12, ty + 6, 24, 16);
        g.fillStyle(0xa23b2a, 1).fillTriangle(tx - 15, ty + 7, tx, ty - 6, tx + 15, ty + 7);
        g.lineStyle(2, 0xe8e0d0, 1).lineBetween(tx + 10, ty + 6, tx + 22, ty - 4).lineBetween(tx + 10, ty + 6, tx + 22, ty + 16);
        break;
      case 'Warehouse':
        g.fillStyle(0x8a6a3b, 1).fillRect(tx - 14, ty + 4, 28, 18);
        g.fillStyle(0x5e4526, 1).fillTriangle(tx - 16, ty + 5, tx, ty - 6, tx + 16, ty + 5);
        g.fillStyle(0x3a2a14, 1).fillRect(tx - 5, ty + 11, 10, 11);
        break;
      case 'Charger':
        g.fillStyle(0x1d3b4a, 1).fillEllipse(tx, ty + 16, 40, 20);
        g.fillStyle(0xffd54f, 1)
          .fillTriangle(tx - 2, ty + 6, tx + 6, ty + 6, tx - 1, ty + 16)
          .fillTriangle(tx - 5, ty + 14, tx + 3, ty + 14, tx + 1, ty + 24);
        break;
      default:
        break;
    }
  }

  private drawPlants() {
    const s = this.state!;
    const g = this.plants.clear();
    for (const cell of s.cells) {
      if (!cell.plant) continue;
      const c = tileCenter(cell.x, cell.y);
      const look = CROP_LOOK[cell.plant.crop] ?? CROP_LOOK.Wheat;
      switch (cell.plant.stage) {
        case 0:
          g.fillStyle(0x3b2a18, 1).fillEllipse(c.x, c.y + 2, 10, 5);
          g.fillStyle(0x9be15d, 1).fillCircle(c.x, c.y, 2);
          break;
        case 1:
          g.lineStyle(2, look.leaf, 1);
          for (const dx of [-4, 0, 4]) g.lineBetween(c.x + dx, c.y + 4, c.x + dx * 1.4, c.y - 8);
          break;
        default:
          this.drawRipe(g, cell.plant.crop, c.x, c.y, look);
      }
    }
  }

  private drawRipe(g: Phaser.GameObjects.Graphics, crop: string, cx: number, cy: number, look: { leaf: number; ripe: number }) {
    switch (crop) {
      case 'Carrot':
        g.lineStyle(2, look.leaf, 1);
        for (const dx of [-5, 0, 5]) g.lineBetween(cx + dx, cy + 2, cx + dx * 1.5, cy - 12);
        g.fillStyle(look.ripe, 1).fillTriangle(cx - 5, cy + 1, cx + 5, cy + 1, cx, cy + 12);
        break;
      case 'Potato':
        g.lineStyle(2, look.leaf, 1).lineBetween(cx, cy + 2, cx, cy - 10).lineBetween(cx, cy - 4, cx - 6, cy - 9).lineBetween(cx, cy - 4, cx + 6, cy - 9);
        g.fillStyle(look.ripe, 1).fillEllipse(cx - 4, cy + 4, 9, 6).fillEllipse(cx + 5, cy + 6, 8, 5);
        break;
      case 'Corn':
        g.lineStyle(3, look.leaf, 1).lineBetween(cx, cy + 6, cx, cy - 22);
        g.lineStyle(2, look.leaf, 1).lineBetween(cx, cy - 4, cx - 9, cy - 12).lineBetween(cx, cy - 10, cx + 9, cy - 18);
        g.fillStyle(look.ripe, 1).fillEllipse(cx + 3, cy - 12, 5, 12);
        break;
      case 'Pumpkin':
        g.fillStyle(look.ripe, 1).fillEllipse(cx, cy + 2, 22, 16);
        g.lineStyle(1, 0xc25a0c, 1).lineBetween(cx - 4, cy - 5, cx - 4, cy + 9).lineBetween(cx + 4, cy - 5, cx + 4, cy + 9);
        g.fillStyle(look.leaf, 1).fillRect(cx - 1, cy - 9, 3, 5);
        break;
      default: // Wheat
        for (const dx of [-6, 0, 6]) {
          g.lineStyle(2, look.leaf, 1).lineBetween(cx + dx, cy + 5, cx + dx, cy - 14);
          g.fillStyle(look.ripe, 1).fillEllipse(cx + dx, cy - 16, 5, 11);
        }
    }
  }
}

const CROP_LOOK: Record<string, { leaf: number; ripe: number }> = {
  Wheat: { leaf: 0xc9a227, ripe: 0xffd54f },
  Carrot: { leaf: 0x7bd35a, ripe: 0xff8f3d },
  Potato: { leaf: 0x6fbf4a, ripe: 0xb68d5a },
  Corn: { leaf: 0x8bc34a, ripe: 0xf5e050 },
  Pumpkin: { leaf: 0x5fa83a, ripe: 0xff7a1a }
};

function groundColor(terrain: string, alt: boolean): number {
  switch (terrain) {
    case 'Fertile': return alt ? 0x3e3022 : 0x45362a;
    case 'Sand': return alt ? 0xc2a96b : 0xc9b177;
    case 'Water': return alt ? 0x2f6f9f : 0x3a7fb0;
    default: return alt ? 0x5a4630 : 0x634d34;
  }
}
