import type {
  AchievementView, LevelInfo, LevelSummary, MeResponse, PlayerRegistration, ProfileView, RunResponse,
  SavedProgram, TechnologyView
} from '@greenbyte/game-contracts';
import { mockLevel, mockLevels, mockRun } from './mockApi';
import { isCachedByServiceWorker, reportConnectivity } from './connectivity';

const mock = import.meta.env.VITE_API_MODE === 'mock';
export const isMockMode = mock;

// ---------- гостевой аккаунт ----------
// Токен выдаётся сервером один раз; на сервере хранится только его хеш.
const TOKEN_KEY = 'greenbyte:token:v1';

// Если localStorage недоступен (приватный режим), токен живёт в памяти до перезагрузки страницы.
let memoryToken: string | null = null;

const readToken = (): string | null => {
  try { const stored = localStorage.getItem(TOKEN_KEY); if (stored) return stored; } catch { /* нет хранилища */ }
  return memoryToken;
};

const writeToken = (t: string | null) => {
  memoryToken = t;
  try { if (t) localStorage.setItem(TOKEN_KEY, t); else localStorage.removeItem(TOKEN_KEY); } catch { /* нет хранилища */ }
};

function headers(json = false): HeadersInit {
  const h: Record<string, string> = {};
  const token = readToken();
  if (token) h.Authorization = `Bearer ${token}`;
  if (json) h['Content-Type'] = 'application/json';
  return h;
}

/** Сервер недоступен (нет сети). Редактор и черновики при этом продолжают работать. */
export class OfflineError extends Error {
  constructor() { super('Нет соединения с сервером. Код сохраняется на устройстве, запуск программ вернётся вместе с сетью.'); }
}

/** fetch, который превращает сетевой сбой в OfflineError (HTTP-ошибки остаются обычными ответами). */
async function request(input: string, init?: RequestInit): Promise<Response> {
  try {
    const res = await fetch(input, init);
    if (!isCachedByServiceWorker(input)) reportConnectivity(true);
    return res;
  } catch (e) {
    if ((e as Error).name === 'AbortError') throw e;
    reportConnectivity(false);
    throw new OfflineError();
  }
}

export class MissionLockedError extends Error {
  constructor() { super('Эта миссия ещё закрыта: сначала выполни предыдущую.'); }
}

async function register(): Promise<void> {
  const res = await request('/api/players', { method: 'POST' });
  if (!res.ok) throw new Error(`Не удалось создать профиль (${res.status})`);
  writeToken(((await res.json()) as PlayerRegistration).token);
}

const ME_CACHE_KEY = 'greenbyte:me:v1';

/**
 * Профиль игрока; при первом запуске (или если токен устарел) создаёт гостя. null — режим без сервера.
 * Без сети отдаёт последнюю сохранённую копию профиля, чтобы приложение открывалось офлайн.
 */
export async function loadPlayer(): Promise<MeResponse | null> {
  if (mock) return null;
  try {
    if (!readToken()) await register();

    let res = await request('/api/me', { headers: headers() });
    if (res.status === 401) { writeToken(null); await register(); res = await request('/api/me', { headers: headers() }); }
    if (!res.ok) throw new Error(`Не удалось загрузить профиль (${res.status})`);

    const me = (await res.json()) as MeResponse;
    try { localStorage.setItem(ME_CACHE_KEY, JSON.stringify(me)); } catch { /* нет хранилища */ }
    return me;
  } catch (e) {
    if (e instanceof OfflineError) {
      try { const cached = localStorage.getItem(ME_CACHE_KEY); if (cached) return JSON.parse(cached) as MeResponse; } catch { /* битый кэш */ }
    }
    throw e;
  }
}

// ---------- каталог ----------
export async function fetchLevels(): Promise<LevelSummary[]> {
  if (mock) return mockLevels();
  const res = await request('/api/levels');
  if (!res.ok) throw new Error(`Не удалось загрузить список уровней (${res.status})`);
  return res.json();
}

export async function fetchLevel(id: string): Promise<LevelInfo> {
  if (mock) return mockLevel();
  const res = await request(`/api/levels/${encodeURIComponent(id)}`);
  if (!res.ok) throw new Error(`Не удалось загрузить уровень (${res.status})`);
  return res.json();
}

export async function runProgram(levelId: string, code: string): Promise<RunResponse> {
  if (mock) return mockRun(code, mockLevel());
  const res = await request('/api/run', { method: 'POST', headers: headers(true), body: JSON.stringify({ levelId, code }) });
  if (res.status === 429) throw new Error('Слишком много запусков. Подожди минуту.');
  if (res.status === 403) throw new MissionLockedError();
  if (!res.ok) throw new Error(`Ошибка сервера (${res.status})`);
  return res.json();
}

// ---------- достижения, технологии, программы ----------
async function getJson<T>(url: string): Promise<T> {
  const res = await request(url, { headers: headers() });
  if (!res.ok) throw new Error(`Ошибка сервера (${res.status})`);
  return res.json();
}

export const fetchAchievements = (): Promise<AchievementView[]> => getJson('/api/achievements');
export const fetchTechnologies = (): Promise<TechnologyView[]> => getJson('/api/technologies');
export const fetchPrograms = (): Promise<SavedProgram[]> => getJson('/api/programs');

export async function unlockTechnology(id: string): Promise<{ profile: ProfileView; technologies: string[] }> {
  const res = await request(`/api/me/technologies/${encodeURIComponent(id)}`, { method: 'POST', headers: headers() });
  if (res.status === 409) {
    const { error } = (await res.json()) as { error: string };
    throw new Error(({
      not_enough_points: 'Не хватает очков технологий.',
      prerequisite_missing: 'Сначала изучи предыдущую ступень ветки.',
      already_unlocked: 'Эта технология уже изучена.'
    } as Record<string, string>)[error] ?? 'Не удалось изучить технологию.');
  }
  if (!res.ok) throw new Error(`Ошибка сервера (${res.status})`);
  return res.json();
}

export async function saveProgram(name: string, source: string): Promise<SavedProgram> {
  const res = await request('/api/programs', { method: 'POST', headers: headers(true), body: JSON.stringify({ name, source }) });
  if (res.status === 400) throw new Error(((await res.json()) as { error: string }).error);
  if (!res.ok) throw new Error(`Ошибка сервера (${res.status})`);
  return res.json();
}

export async function deleteProgram(id: string): Promise<void> {
  const res = await request(`/api/programs/${id}`, { method: 'DELETE', headers: headers() });
  if (!res.ok && res.status !== 404) throw new Error(`Ошибка сервера (${res.status})`);
}
