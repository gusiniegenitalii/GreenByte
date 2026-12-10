import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { MeResponse, ProgressUpdate, SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';
import { emptyMe, fakeServer, fakeStorage, fixture } from '../test-utils';

const profile = (level: number, xp: number) => ({
  username: 'guest-abc', level, experience: xp, xpForCurrentLevel: 0, xpForNextLevel: 100, techPointsAvailable: level - 1, maxLevel: false
});

const update = (over: Partial<ProgressUpdate> = {}): ProgressUpdate => ({
  xpGained: 70, levelUp: false, profile: profile(1, 70),
  mission: { missionId: 'level-01', completed: true, bestScore: 100, stars: 3, attempts: 1 },
  newAchievements: [{ id: 'first-mission', title: 'Первые шаги', description: '' }],
  unlockedMissionId: 'level-03', unlockedMissionTitle: 'Миссия 2', ...over
});

function fakeController() {
  return {
    load: async () => {}, stop: () => {}, destroy: () => {},
    play: async (events: SimEvent[], _ms: number, stop: () => boolean,
                 onEvent: (e: SimEvent, s: WorldSnapshot) => void) => {
      for (const ev of events) { if (stop()) break; onEvent(ev, fixture.level.world); }
      return events.length;
    }
  };
}

describe('store in server mode', () => {
  let useGame: typeof import('./gameStore').useGame;
  beforeEach(async () => {
    vi.resetModules(); vi.unstubAllGlobals();
  });

  async function boot(me: MeResponse) {
    const storage = fakeStorage();
    const server = fakeServer({ me, runResponse: { ...fixture.run, progress: update() } });
    ({ useGame } = await import('./gameStore'));
    useGame.setState({ controller: fakeController() as never });
    await useGame.getState().bootstrap();
    return { server, storage };
  }

  it('takes progress from the server profile and resumes at the first unfinished mission', async () => {
    await boot(emptyMe({ progress: [{ missionId: 'level-01', completed: true, bestScore: 90, stars: 2, attempts: 3 }] }));
    const s = useGame.getState();
    expect(s.progress['level-01']).toEqual({ completed: true, bestScore: 90, stars: 2, attempts: 3 });
    expect(s.level?.id).toBe('level-03');
    expect(s.me?.profile.username).toBe('guest-abc');
  });

  it('applies the server result of a run: toasts, profile, progress; nothing is written to local progress', async () => {
    const { storage } = await boot(emptyMe());
    await useGame.getState().run();

    const s = useGame.getState();
    expect(s.me?.profile.experience).toBe(70);
    expect(s.progress['level-01'].stars).toBe(3);
    expect(s.me?.achievements.map(a => a.id)).toEqual(['first-mission']);
    expect(s.toasts.map(t => t.kind)).toEqual(['xp', 'achievement', 'unlock']);
    expect(storage.data.has('greenbyte:progress:v1')).toBe(false);
  });

  it('level-up produces a dedicated toast', async () => {
    await boot(emptyMe());
    useGame.getState().applyServerUpdate(update({ levelUp: true, profile: profile(2, 140), newAchievements: [], unlockedMissionTitle: null }));
    expect(useGame.getState().toasts.map(t => t.kind)).toEqual(['xp', 'levelup']);
    expect(useGame.getState().me?.profile.level).toBe(2);
  });

  it('no experience, no toast; dismissing removes a toast', async () => {
    await boot(emptyMe());
    useGame.getState().applyServerUpdate(update({ xpGained: 0, newAchievements: [], unlockedMissionTitle: null }));
    expect(useGame.getState().toasts).toHaveLength(0);

    useGame.getState().applyServerUpdate(update());
    const [first] = useGame.getState().toasts;
    useGame.getState().dismissToast(first.id);
    expect(useGame.getState().toasts.some(t => t.id === first.id)).toBe(false);
  });

  it('replacing a mission progress row does not duplicate it', async () => {
    await boot(emptyMe({ progress: [{ missionId: 'level-01', completed: true, bestScore: 60, stars: 1, attempts: 1 }] }));
    useGame.getState().applyServerUpdate(update({ mission: { missionId: 'level-01', completed: true, bestScore: 100, stars: 3, attempts: 2 } }));
    const rows = useGame.getState().me!.progress.filter(p => p.missionId === 'level-01');
    expect(rows).toHaveLength(1);
    expect(rows[0].attempts).toBe(2);
  });
});
