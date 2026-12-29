import { starsFor, type Evaluation, type LevelSummary } from '@greenbyte/game-contracts';

export interface MissionProgress { completed: boolean; bestScore: number; stars: number; attempts: number }
export type ProgressMap = Record<string, MissionProgress>;

// Временное локальное хранилище прогресса. Серверное сохранение (БД) подключается следующим шагом Фазы 5.
const KEY = 'greenbyte:progress:v1';

export function loadProgress(): ProgressMap {
  try {
    const raw = localStorage.getItem(KEY);
    return raw ? (JSON.parse(raw) as ProgressMap) : {};
  } catch { return {}; }
}

export function saveProgress(progress: ProgressMap): void {
  try { localStorage.setItem(KEY, JSON.stringify(progress)); } catch { /* хранилище недоступно */ }
}

/** Чистая функция: учитывает результат запуска. Лучший результат не ухудшается. */
export function recordRun(progress: ProgressMap, id: string, ev: Evaluation): ProgressMap {
  const prev = progress[id] ?? { completed: false, bestScore: 0, stars: 0, attempts: 0 };
  return {
    ...progress,
    [id]: {
      completed: prev.completed || ev.goalMet,
      bestScore: Math.max(prev.bestScore, ev.goalMet ? ev.score : 0),
      stars: Math.max(prev.stars, starsFor(ev.goalMet, ev.score)),
      attempts: prev.attempts + 1
    }
  };
}

/** Последовательность обучения: первая миссия открыта всегда, следующая — после выполнения предыдущей. Пройденная не закрывается, если курс пополнился. */
export function isUnlocked(levels: LevelSummary[], progress: ProgressMap, id: string): boolean {
  const i = levels.findIndex(l => l.id === id);
  if (i <= 0) return i === 0 || levels.length === 0;
  return !!progress[id]?.completed || !!progress[levels[i - 1].id]?.completed;
}

/** С какой миссии продолжить: первая невыполненная; если всё пройдено — последняя. */
export function resumeId(levels: LevelSummary[], progress: ProgressMap): string {
  const next = levels.find(l => !progress[l.id]?.completed);
  return (next ?? levels[levels.length - 1]).id;
}

export function nextLevel(levels: LevelSummary[], id: string): LevelSummary | undefined {
  const i = levels.findIndex(l => l.id === id);
  return i >= 0 ? levels[i + 1] : undefined;
}
