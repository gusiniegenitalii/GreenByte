import { create } from 'zustand';
import type { CompilerDiagnostic, Evaluation, LevelInfo, WorldSnapshot } from '@greenbyte/game-contracts';
import type { GameController } from '../game/GameController';
import { describeEvent } from '../game/world';
import { fetchLevel, runProgram } from '../services/api';

export interface LogLine { kind: 'info' | 'error' | 'success' | 'event'; text: string }
export type Phase = 'loading' | 'idle' | 'compiling' | 'running';

interface GameState {
  controller: GameController | null;
  level: LevelInfo | null;
  code: string;
  phase: Phase;
  speed: number; // мс на шаг
  hud: WorldSnapshot['robot'] | null;
  diagnostics: CompilerDiagnostic[];
  evaluation: Evaluation | null;
  log: LogLine[];
  stopRequested: boolean;

  setController: (c: GameController | null) => void;
  setCode: (code: string) => void;
  setSpeed: (ms: number) => void;
  loadLevel: (id: string) => Promise<void>;
  reset: () => Promise<void>;
  run: () => Promise<void>;
  stop: () => void;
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
  hud: null, diagnostics: [], evaluation: null, log: [], stopRequested: false,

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
      const level = await fetchLevel(id);
      set({
        level, code: readDraft(id) ?? level.starterCode, phase: 'idle', hud: level.world.robot,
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
    set({ hud: level.world.robot, diagnostics: [], evaluation: null, phase: 'idle',
      log: [{ kind: 'info', text: 'Мир сброшен.' }] });
    await controller?.load(level.world);
  },

  run: async () => {
    const { level, controller, code, speed } = get();
    if (!level || get().phase !== 'idle') return;

    set({ phase: 'compiling', stopRequested: false, diagnostics: [], evaluation: null,
      log: [{ kind: 'info', text: 'Компиляция…' }], hud: level.world.robot });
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

    await controller?.play(response.events, speed, () => get().stopRequested, (ev, state) => {
      set(s => ({ hud: state.robot, log: [...s.log, { kind: ev.type === 'fail' ? 'error' : 'event', text: describeEvent(ev) }] }));
    });

    const tail: LogLine[] = [];
    if (get().stopRequested) tail.push({ kind: 'info', text: 'Выполнение остановлено.' });
    else {
      if (response.status !== 'completed') {
        tail.push({ kind: 'error', text: `Программа остановлена: ${response.status}${response.error ? ` — ${response.error}` : ''}` });
      }
      const ev = response.evaluation;
      if (ev) tail.push({
        kind: ev.goalMet ? 'success' : 'info',
        text: `${ev.goalMet ? 'Задача выполнена!' : 'Задача не выполнена.'} Урожай: ${ev.harvested}/${ev.goal}, ` +
          `команд: ${ev.commands}, энергии: ${ev.energySpent}, оценка: ${ev.score}/${ev.maxScore}`
      });
    }
    set(s => ({ phase: 'idle', evaluation: get().stopRequested ? null : response.evaluation ?? null, log: [...s.log, ...tail] }));
  },

  stop: () => {
    set({ stopRequested: true });
  }
}));
