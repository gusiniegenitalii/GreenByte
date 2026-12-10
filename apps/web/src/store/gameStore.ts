import { create } from 'zustand';
import type { Advice, CompilerDiagnostic, Evaluation, LevelInfo, LevelSummary, MeResponse, ProgressUpdate, SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';
import type { GameController } from '../game/GameController';
import { describeEvent } from '../game/world';
import { fetchLevel, fetchLevels, loadPlayer, MissionLockedError, runProgram } from '../services/api';
import { isUnlocked, loadProgress, nextLevel, recordRun, resumeId, saveProgress, type ProgressMap } from './progress';

export interface Toast { id: number; kind: 'xp' | 'levelup' | 'achievement' | 'unlock'; text: string }

export type Panel = 'none' | 'achievements' | 'tech' | 'programs';

export interface LogLine { kind: 'info' | 'error' | 'success' | 'event'; text: string }
export type Phase = 'loading' | 'idle' | 'compiling' | 'running';

interface GameState {
  controller: GameController | null;
  level: LevelInfo | null;
  code: string;
  phase: Phase;
  speed: number; // мс на шаг
  levels: LevelSummary[];
  progress: ProgressMap;
  me: MeResponse | null;          // профиль с сервера (null — режим без сервера)
  toasts: Toast[];
  panel: Panel;
  setPanel: (panel: Panel) => void;
  dismissToast: (id: number) => void;
  applyServerUpdate: (update: ProgressUpdate) => void;
  setMe: (me: MeResponse) => void;
  hintsShown: number;
  advice: Advice[];
  world: WorldSnapshot | null; // текущее состояние мира в ходе воспроизведения
  diagnostics: CompilerDiagnostic[];
  evaluation: Evaluation | null;
  log: LogLine[];
  stopRequested: boolean;
  stepMode: boolean;
  paused: boolean;
  releaseStep: (() => void) | null;

  setController: (c: GameController | null) => void;
  setCode: (code: string) => void;
  setSpeed: (ms: number) => void;
  bootstrap: () => Promise<void>;
  loadLevel: (id: string) => Promise<void>;
  showHint: () => void;
  reset: () => Promise<void>;
  run: () => Promise<void>;
  stop: () => void;
  setStepMode: (on: boolean) => void;
  step: () => void;
}

const draftKey = (id: string) => `greenbyte:draft:${id}`;

function readDraft(id: string): string | null {
  try { return localStorage.getItem(draftKey(id)); } catch { return null; }
}
function writeDraft(id: string, code: string) {
  try { localStorage.setItem(draftKey(id), code); } catch { /* хранилище недоступно — работаем без черновика */ }
}

export const useGame = create<GameState>((set, get) => ({
  controller: null, level: null, code: '', phase: 'loading', speed: 350,
  levels: [], progress: loadProgress(), me: null, toasts: [], panel: 'none', hintsShown: 0, advice: [], world: null, diagnostics: [], evaluation: null, log: [], stopRequested: false,
  stepMode: false, paused: false, releaseStep: null,

  setController: controller => {
    set({ controller });
    const { level } = get();
    if (controller && level) void controller.load(level.world);
  },

  setCode: code => {
    set({ code });
    const id = get().level?.id;
    if (id) writeDraft(id, code);
  },

  setSpeed: speed => set({ speed }),

  bootstrap: async () => {
    try {
      const [levels, me] = await Promise.all([fetchLevels(), loadPlayer()]);
      // с сервером источник прогресса — профиль игрока; без сервера — локальное хранилище
      const progress = me ? progressFromMe(me) : get().progress;
      set({ levels, me, progress });
      await get().loadLevel(resumeId(levels, progress));
    } catch (e) {
      set({ phase: 'idle', log: [{ kind: 'error', text: (e as Error).message + ' — проверь, что API запущен (или используй npm run dev:mock).' }] });
    }
  },

  setMe: me => set({ me, progress: progressFromMe(me) }),

  setPanel: panel => set({ panel }),

  dismissToast: id => set(s => ({ toasts: s.toasts.filter(t => t.id !== id) })),

  /** Применяет результат засчитанного запуска (опыт, уровень, достижения) и показывает уведомления. */
  applyServerUpdate: update => {
    const toasts: Toast[] = [];
    if (update.xpGained > 0) toasts.push({ id: nextToastId(), kind: 'xp', text: `+${update.xpGained} опыта` });
    if (update.levelUp) toasts.push({ id: nextToastId(), kind: 'levelup', text: `Новый уровень: ${update.profile.level}! +1 очко технологий` });
    for (const a of update.newAchievements)
      toasts.push({ id: nextToastId(), kind: 'achievement', text: `🏆 ${a.title}` });
    if (update.unlockedMissionTitle)
      toasts.push({ id: nextToastId(), kind: 'unlock', text: `Открыта миссия «${update.unlockedMissionTitle}»` });

    set(s => ({
      toasts: [...s.toasts, ...toasts],
      me: s.me && {
        ...s.me,
        profile: update.profile,
        progress: [...s.me.progress.filter(p => p.missionId !== update.mission.missionId), update.mission],
        achievements: [...s.me.achievements, ...update.newAchievements]
      },
      progress: {
        ...s.progress,
        [update.mission.missionId]: {
          completed: update.mission.completed, bestScore: update.mission.bestScore,
          stars: update.mission.stars, attempts: update.mission.attempts
        }
      }
    }));
  },

  showHint: () => {
    const level = get().level;
    if (level) set(s => ({ hintsShown: Math.min(s.hintsShown + 1, level.hints.length) }));
  },

  loadLevel: async id => {
    const { levels, progress } = get();
    if (levels.length && !isUnlocked(levels, progress, id)) return; // миссия ещё закрыта
    set({ phase: 'loading' });
    try {
      const [level, levels] = await Promise.all([fetchLevel(id), get().levels.length ? Promise.resolve(get().levels) : fetchLevels()]);
      set({
        levels,
        level, code: readDraft(id) ?? level.starterCode, phase: 'idle', world: level.world,
        diagnostics: [], evaluation: null, advice: [], hintsShown: 0,
        log: [{ kind: 'info', text: `Миссия «${level.title}» загружена. Нажми Run.` }]
      });
      await get().controller?.load(level.world);
    } catch (e) {
      set({ phase: 'idle', log: [{ kind: 'error', text: (e as Error).message + ' — проверь, что API запущен (или используй npm run dev:mock).' }] });
    }
  },

  reset: async () => {
    const { level, controller } = get();
    if (!level) return;
    get().stop();
    set({ world: level.world, diagnostics: [], evaluation: null, advice: [], phase: 'idle',
      log: [{ kind: 'info', text: 'Мир сброшен.' }] });
    await controller?.load(level.world);
  },

  run: async () => {
    const { level, controller, code, speed } = get();
    if (!level || get().phase !== 'idle') return;

    set({ phase: 'compiling', stopRequested: false, diagnostics: [], evaluation: null, advice: [],
      log: [{ kind: 'info', text: 'Компиляция…' }], world: level.world });
    await controller?.load(level.world);

    let response;
    try {
      response = await runProgram(level.id, code);
    } catch (e) {
      set({ phase: 'idle', log: [{ kind: 'error', text: e instanceof MissionLockedError ? e.message : (e as Error).message }] });
      return;
    }

    if (response.status === 'compile_error') {
      set({
        phase: 'idle', diagnostics: response.diagnostics,
        log: [{ kind: 'error', text: 'Ошибки компиляции:' },
          ...response.diagnostics.map<LogLine>(d => ({ kind: 'error', text: `  [${d.line}:${d.column}] ${d.code}: ${d.message}` }))]
      });
      return;
    }

    set({ phase: 'running', diagnostics: response.diagnostics, advice: response.advice ?? [],
      log: [{ kind: 'success', text: 'Компиляция успешна. Запуск…' }] });

    // 'grow' — побочное событие тика; шагом считается команда робота, поэтому паузим не перед ним.
    const beforeEvent = (ev: SimEvent): Promise<void> => {
      if (!get().stepMode || get().stopRequested || ev.type === 'grow') return Promise.resolve();
      return new Promise<void>(resolve => set({ paused: true, releaseStep: resolve }));
    };

    await controller?.play(response.events, speed, () => get().stopRequested, (ev, state) => {
      set(s => ({ world: state, log: [...s.log, { kind: ev.type === 'fail' ? 'error' : 'event', text: describeEvent(ev) }] }));
    }, beforeEvent);

    const tail: LogLine[] = [];
    if (get().stopRequested) tail.push({ kind: 'info', text: 'Выполнение остановлено.' });
    else {
      if (response.status !== 'completed') {
        tail.push({ kind: 'error', text: `Программа остановлена: ${response.status}${response.error ? ` — ${response.error}` : ''}` });
      }
      const ev = response.evaluation;
      if (ev) tail.push({
        kind: ev.goalMet ? 'success' : 'info',
        text: `${ev.goalMet ? 'Задача выполнена!' : 'Задача не выполнена.'} Прогресс: ${ev.progress}/${ev.goal}, ` +
          `команд: ${ev.commands}, энергии: ${ev.energySpent}, оценка: ${ev.score}/${ev.maxScore}`
      });
    }
    // прогресс: сервер уже посчитал его сам (response.progress); без сервера — локальное хранилище
    let progress = get().progress;
    if (!get().stopRequested && response.progress) {
      get().applyServerUpdate(response.progress);
      progress = get().progress;
    } else if (!get().stopRequested && response.evaluation) {
      const wasDone = progress[level.id]?.completed;
      progress = recordRun(progress, level.id, response.evaluation);
      saveProgress(progress);
      const next = nextLevel(get().levels, level.id);
      if (response.evaluation.goalMet && !wasDone && next) {
        tail.push({ kind: 'success', text: `Открыта новая миссия: «${next.title}»` });
      }
    }
    set(s => ({
      progress, paused: false, releaseStep: null, phase: 'idle',
      evaluation: get().stopRequested ? null : response.evaluation ?? null, log: [...s.log, ...tail]
    }));
  },

  stop: () => {
    set({ stopRequested: true });
    get().step(); // освобождаем ожидание шага, чтобы цикл воспроизведения завершился
  },

  setStepMode: on => {
    set({ stepMode: on });
    if (!on) get().step(); // выключили пошаговый режим во время паузы — продолжаем в обычном режиме
  },

  step: () => {
    const release = get().releaseStep;
    if (!release) return;
    set({ paused: false, releaseStep: null });
    release();
  }
}));

let toastCounter = 0;
const nextToastId = () => ++toastCounter;

function progressFromMe(me: MeResponse): ProgressMap {
  return Object.fromEntries(me.progress.map(p => [p.missionId,
    { completed: p.completed, bestScore: p.bestScore, stars: p.stars, attempts: p.attempts }]));
}
