import { vi } from 'vitest';
import type { LevelInfo, LevelSummary, MeResponse, RunResponse } from '@greenbyte/game-contracts';
import level01 from './test-fixtures/level-01-sample.json';

export const fixture = level01 as unknown as { level: LevelInfo; run: RunResponse };

export function fakeStorage(initial: Record<string, string> = {}) {
  const data = new Map(Object.entries(initial));
  const storage = {
    getItem: (k: string) => data.get(k) ?? null,
    setItem: (k: string, v: string) => void data.set(k, v),
    removeItem: (k: string) => void data.delete(k)
  };
  vi.stubGlobal('localStorage', storage);
  return { data, storage };
}

export const summaries: LevelSummary[] = ['level-01', 'level-03', 'level-04'].map((id, i) => ({
  id, title: `Миссия ${i + 1}`, stage: 1, stageTitle: 'Первые команды', difficulty: 1, xp: 50
}));

export const emptyMe = (over: Partial<MeResponse> = {}): MeResponse => ({
  profile: { username: 'guest-abc', level: 1, experience: 0, xpForCurrentLevel: 0, xpForNextLevel: 100, techPointsAvailable: 0, maxLevel: false },
  progress: [], achievements: [], technologies: [], ...over
});

export interface Call { method: string; url: string; auth: string | null; body?: unknown }

/** Фейковый сервер: проверяет токен, отвечает как настоящий API. */
export function fakeServer(opts: { me?: MeResponse; validToken?: string; runResponse?: RunResponse; lockedRun?: boolean } = {}) {
  const calls: Call[] = [];
  let me = opts.me ?? emptyMe();
  const valid = { token: opts.validToken ?? 'tok-1' };

  const json = (status: number, body: unknown) => Promise.resolve(new Response(JSON.stringify(body), {
    status, headers: { 'Content-Type': 'application/json' }
  }));

  vi.stubGlobal('fetch', async (input: string, init: RequestInit = {}) => {
    const url = String(input);
    const method = init.method ?? 'GET';
    const auth = (init.headers as Record<string, string> | undefined)?.Authorization ?? null;
    calls.push({ method, url, auth, body: init.body ? JSON.parse(String(init.body)) : undefined });

    if (url === '/api/players' && method === 'POST') { valid.token = 'tok-' + calls.length; return json(200, { playerId: 'p', username: 'guest-abc', token: valid.token }); }
    if (url === '/api/me') return auth === `Bearer ${valid.token}` ? json(200, me) : json(401, {});
    if (url === '/api/levels') return json(200, summaries);
    if (url.startsWith('/api/levels/')) return json(200, { ...fixture.level, id: decodeURIComponent(url.split('/').pop()!) });
    if (url === '/api/run') {
      if (opts.lockedRun) return json(403, { error: 'mission_locked' });
      return auth === `Bearer ${valid.token}` ? json(200, opts.runResponse ?? fixture.run) : json(401, {});
    }
    return json(404, {});
  });

  return { calls, setMe: (m: MeResponse) => { me = m; }, valid };
}
