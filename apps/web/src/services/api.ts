import type { LevelInfo, RunResponse } from '@greenbyte/game-contracts';
import { mockLevel, mockRun } from './mockApi';

const mock = import.meta.env.VITE_API_MODE === 'mock';
export const isMockMode = mock;

export async function fetchLevel(id: string): Promise<LevelInfo> {
  if (mock) return mockLevel();
  const res = await fetch(`/api/levels/${encodeURIComponent(id)}`);
  if (!res.ok) throw new Error(`Не удалось загрузить уровень (${res.status})`);
  return res.json();
}

export async function runProgram(levelId: string, code: string): Promise<RunResponse> {
  if (mock) return mockRun(code, mockLevel());
  const res = await fetch('/api/run', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ levelId, code })
  });
  if (res.status === 429) throw new Error('Слишком много запусков. Подожди минуту.');
  if (!res.ok) throw new Error(`Ошибка сервера (${res.status})`);
  return res.json();
}
