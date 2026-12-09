import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';

vi.stubEnv('VITE_API_MODE', 'mock');

type PlayFn = (events: SimEvent[], ms: number, stop: () => boolean,
  onEvent: (ev: SimEvent, s: WorldSnapshot) => void, before?: (ev: SimEvent) => Promise<void>) => Promise<number>;

function fakeController() {
  const played: SimEvent[] = [];
  const play: PlayFn = async (events, _ms, stop, onEvent, before) => {
    for (const ev of events) {
      if (stop()) break;
      await before?.(ev);
      if (stop()) break;
      played.push(ev);
      onEvent(ev, { robot: { x: ev.x, y: ev.y, facing: ev.facing, energy: ev.energy, maxEnergy: 50, inventory: {} } } as WorldSnapshot);
    }
    return played.length;
  };
  return { played, controller: { load: async () => {}, stop: () => {}, destroy: () => {}, play } };
}

const tick = () => new Promise(r => setTimeout(r, 0));

describe('game store', () => {
  let useGame: typeof import('./gameStore').useGame;
  beforeEach(async () => {
    vi.resetModules();
    ({ useGame } = await import('./gameStore'));
    await useGame.getState().loadLevel('level-01');
  });

  it('runs the sample program to completion in normal mode', async () => {
    const { controller, played } = fakeController();
    useGame.setState({ controller: controller as never });
    await useGame.getState().run();
    expect(played.filter(e => e.type === 'harvest')).toHaveLength(2);
    expect(useGame.getState().evaluation?.goalMet).toBe(true);
    expect(useGame.getState().phase).toBe('idle');
  });

  it('step mode pauses before each command until Step is pressed', async () => {
    const { controller, played } = fakeController();
    useGame.setState({ controller: controller as never });
    useGame.getState().setStepMode(true);

    const done = useGame.getState().run();
    await tick(); await tick();
    expect(useGame.getState().paused).toBe(true);
    expect(played).toHaveLength(0);

    useGame.getState().step(); await tick();
    expect(played).toHaveLength(1);
    expect(useGame.getState().paused).toBe(true);

    useGame.getState().setStepMode(false); // продолжаем без пауз
    await done;
    expect(played.filter(e => e.type === 'harvest')).toHaveLength(2);
    expect(useGame.getState().paused).toBe(false);
  });

  it('Stop while paused ends the run without evaluation', async () => {
    const { controller, played } = fakeController();
    useGame.setState({ controller: controller as never });
    useGame.getState().setStepMode(true);

    const done = useGame.getState().run();
    await tick(); await tick();
    useGame.getState().stop();
    await done;

    expect(played).toHaveLength(0);
    expect(useGame.getState().phase).toBe('idle');
    expect(useGame.getState().evaluation).toBeNull();
  });

  it('refuses to open a locked mission', async () => {
    const levels = ['level-01', 'level-03'].map((id, i) => ({
      id, title: id, stage: 1, stageTitle: 's', difficulty: 1, xp: 10 + i
    }));
    useGame.setState({ levels, progress: {} });
    await useGame.getState().loadLevel('level-03');          // предыдущая не пройдена
    expect(useGame.getState().level?.id).toBe('level-01');
  });

  it('shows compile errors and does not play anything', async () => {
    const { controller, played } = fakeController();
    useGame.setState({ controller: controller as never, code: 'Drone.Fly();' });
    await useGame.getState().run();
    expect(played).toHaveLength(0);
    expect(useGame.getState().diagnostics[0].line).toBe(1);
  });
});
