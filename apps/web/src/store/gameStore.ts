import { create } from 'zustand';
import type { CompilerDiagnostic, Evaluation, LevelInfo, LevelSummary, SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';
import type { GameController } from '../game/GameController';
import { describeEvent } from '../game/world';
import { fetchLevel, fetchLevels, runProgram } from '../services/api';

export interface LogLine { kind: 'info' | 'error' | 'success' | 'event'; text: string }
export type Phase = 'loading' | 'idle' | 'compiling' | 'running';

interface GameState {
  controller: GameController | null;
  level: LevelInfo | null;
  code: string;
  phase: Phase;
  speed: number; // мс на шаг
  levels: LevelSummary[];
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
  loadLevel: (id: string) => Promise<void>;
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
  levels: [], world: null, diagnostics: [], evaluation: null, log: [], stopRequested: false,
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

  loadLevel: async id => {
    set({ phase: 'loading' });
    try {
      const [level, levels] = await Promise.all([fetchLevel(id), get().levels.length ? Promise.resolve(get().levels) : fetchLevels()]);
      set({
        levels,
        level, code: readDraft(id) ?? level.starterCode, phase: 'idle', world: level.world,
        diagnostics: [], evaluation: null,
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
    set({ world: level.world, diagnostics: [], evaluation: null, phase: 'idle',
      log: [{ kind: 'info', text: 'Мир сброшен.' }] });
    await controller?.load(level.world);
  },

  run: async () => {
    const { level, controller, code, speed } = get();
    if (!level || get().phase !== 'idle') return;

    set({ phase: 'compiling', stopRequested: false, diagnostics: [], evaluation: null,
      log: [{ kind: 'info', text: 'Компиляция…' }], world: level.world });
    await controller?.load(level.world);

    let response;
    try {
      response = await runProgram(level.id, code);
    } catch (e) {
      set({ phase: 'idle', log: [{ kind: 'error', text: (e as Error).message }] });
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

    set({ phase: 'running', diagnostics: response.diagnostics,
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
    set(s => ({ phase: 'idle', evaluation: get().stopRequested ? null : response.evaluation ?? null, log: [...s.log, ...tail] }));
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
