import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fakeServer, fakeStorage, emptyMe } from '../test-utils';

describe('guest account + API calls', () => {
  beforeEach(() => { vi.resetModules(); vi.unstubAllGlobals(); });

  it('registers a guest on the first visit and reuses the token afterwards', async () => {
    const { data } = fakeStorage();
    const server = fakeServer();
    const api = await import('./api');

    const me = await api.loadPlayer();
    expect(me?.profile.username).toBe('guest-abc');
    expect(server.calls.filter(c => c.url === '/api/players')).toHaveLength(1);
    const token = data.get('greenbyte:token:v1');
    expect(token).toBeTruthy();
    expect(server.calls.find(c => c.url === '/api/me')?.auth).toBe(`Bearer ${token}`);

    await api.loadPlayer();                                       // второй вызов — без повторной регистрации
    expect(server.calls.filter(c => c.url === '/api/players')).toHaveLength(1);
  });

  it('creates a new guest when the stored token is no longer valid', async () => {
    const { data } = fakeStorage({ 'greenbyte:token:v1': 'stale-token' });
    const server = fakeServer({ validToken: 'something-else' });
    const api = await import('./api');

    await api.loadPlayer();
    expect(server.calls.filter(c => c.url === '/api/players')).toHaveLength(1);
    expect(data.get('greenbyte:token:v1')).not.toBe('stale-token');
  });

  it('sends the bearer token with a run and maps 403 to MissionLockedError', async () => {
    fakeStorage({ 'greenbyte:token:v1': 'tok-1' });
    const server = fakeServer();
    const api = await import('./api');

    await api.runProgram('level-01', 'Drone.Harvest();');
    const call = server.calls.find(c => c.url === '/api/run')!;
    expect(call.auth).toBe('Bearer tok-1');
    expect(call.body).toEqual({ levelId: 'level-01', code: 'Drone.Harvest();' });

    fakeServer({ lockedRun: true });
    await expect(api.runProgram('level-04', 'x')).rejects.toBeInstanceOf(api.MissionLockedError);
  });

  it('works without storage (private mode) — a token is just not remembered', async () => {
    vi.stubGlobal('localStorage', { getItem: () => { throw new Error('denied'); }, setItem: () => { throw new Error('denied'); }, removeItem: () => {} });
    fakeServer({ me: emptyMe() });
    const api = await import('./api');
    await expect(api.loadPlayer()).resolves.toBeDefined();
  });
});
