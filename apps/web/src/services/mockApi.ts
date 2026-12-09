// DEV-ТОЛЬКО: упрощённая имитация API для работы без .NET (VITE_API_MODE=mock).
// Это НЕ настоящий C#: распознаются только вызовы Drone.* и простые циклы for.
// Источник правды — серверная симуляция (Greenbyte.GameEngine); здесь она дублируется минимально.
import type {
  CompilerDiagnostic, Facing, LevelInfo, LevelSummary, RunResponse, SimEvent, WorldSnapshot
} from '@greenbyte/game-contracts';

const FACINGS: Facing[] = ['North', 'East', 'South', 'West'];
const DELTAS = [[0, -1], [1, 0], [0, 1], [-1, 0]];
const STARTER =
  '// Робот BYTE стоит лицом на восток.\nDrone.MoveForward();\nDrone.Harvest();\nDrone.MoveForward();\nDrone.Harvest();\n';

export function mockLevels(): LevelSummary[] {
  return [{ id: 'level-01', title: 'Первый урожай', stage: 1, stageTitle: 'Первые команды', difficulty: 1, xp: 50 }];
}

export function mockLevel(): LevelInfo {
  const width = 8, height = 8;
  const cells = Array.from({ length: width * height }, (_, i) => ({
    x: i % width, y: Math.floor(i / width), terrain: 'Soil' as const, structure: 'None' as const, plant: undefined as { crop: string; stage: number } | undefined
  }));
  const at = (x: number, y: number) => cells[y * width + x];
  for (let x = 1; x <= 4; x++) at(x, 3).plant = { crop: 'Wheat', stage: 2 };
  (at(5, 3) as { terrain: string }).terrain = 'Rock';
  (at(6, 1) as { terrain: string }).terrain = 'Rock';
  (at(2, 6) as { terrain: string }).terrain = 'Rock';
  at(3, 5).plant = { crop: 'Wheat', stage: 1 };
  at(4, 5).plant = { crop: 'Wheat', stage: 0 };
  const world: WorldSnapshot = {
    width, height, tick: 0, cells,
    robot: { x: 0, y: 3, facing: 'East', energy: 50, maxEnergy: 50, inventory: { WheatSeed: 5 } },
    warehouse: {}, credits: 0, orders: []
  };
  return {
    id: 'level-01', title: 'Первый урожай',
    description: 'Станция GREEN-01 пробуждается. Подойди к созревшей пшенице и собери 2 колоса. Чем меньше действий, тем выше оценка.',
    starterCode: STARTER, goalText: 'Собрать 2 колоса пшеницы', goalTarget: 2, maxCommands: 500,
    stage: 1, stageTitle: 'Первые команды', difficulty: 1, xp: 50, hiddenTests: 0,
    dialog: [{ speaker: 'BYTE', text: 'Mock-режим: доступна только первая миссия.' }],
    concept: { title: 'Команда — это вызов метода', text: 'Команды выполняются сверху вниз.', example: 'Drone.MoveForward();\nDrone.Harvest();' },
    hints: ['Шагни вперёд и собери колос.', 'Drone.MoveForward(); Drone.Harvest();', 'Повтори дважды.'], world
  };
}

type Call = { name: string; arg?: string; line: number };

function parse(code: string): { calls: Call[]; diagnostics: CompilerDiagnostic[] } {
  const calls: Call[] = [];
  const diagnostics: CompilerDiagnostic[] = [];
  const lines = code.split('\n');
  const known = ['MoveForward', 'MoveBackward', 'TurnLeft', 'TurnRight', 'Harvest', 'Water', 'Plant'];
  const stack: { count: number; start: number }[] = [];

  lines.forEach((raw, i) => {
    const line = raw.replace(/\/\/.*$/, '').trim();
    if (!line) return;
    const loop = line.match(/^for\s*\(\s*int\s+\w+\s*=\s*0\s*;\s*\w+\s*<\s*(\d+)\s*;\s*\w+\+\+\s*\)\s*\{?$/);
    if (loop) { stack.push({ count: Number(loop[1]), start: calls.length }); return; }
    if (line === '{') return;
    if (line === '}') {
      const loopInfo = stack.pop();
      if (loopInfo) {
        const body = calls.slice(loopInfo.start);
        for (let k = 1; k < loopInfo.count; k++) calls.push(...body);
      }
      return;
    }
    const m = line.match(/^Drone\.(\w+)\(\s*(?:"(\w+)")?\s*\)\s*;$/);
    if (!m || !known.includes(m[1])) {
      diagnostics.push({
        code: 'MOCK', severity: 'Error', line: i + 1, column: 1, endLine: i + 1, endColumn: raw.length + 1,
        message: 'Mock-режим понимает только вызовы Drone.*(); и простые for-циклы. Для настоящего C# запусти API.'
      });
      return;
    }
    calls.push({ name: m[1], arg: m[2], line: i + 1 });
  });
  return { calls, diagnostics };
}

export function mockRun(code: string, level: LevelInfo): RunResponse {
  const { calls, diagnostics } = parse(code);
  if (diagnostics.length) return { status: 'compile_error', diagnostics, events: [], advice: [] };

  const w = structuredClone(level.world);
  const r = w.robot;
  const events: SimEvent[] = [];
  let commands = 0, spent = 0;
  const cell = () => w.cells[r.y * w.width + r.x];
  const emit = (type: SimEvent['type'], extra: Partial<SimEvent> = {}) =>
    events.push({ tick: w.tick, type, x: r.x, y: r.y, facing: r.facing, energy: r.energy, ...extra });
  const spend = (c: number) => (r.energy < c ? false : ((r.energy -= c), (spent += c), true));
  const fail = (action: string, reason: string) => { emit('fail', { action, reason }); w.tick++; };

  for (const call of calls) {
    commands++;
    if (commands > level.maxCommands) {
      return { status: 'command_limit', diagnostics: [], events, final: w, error: 'Превышен лимит команд.', advice: [] };
    }
    const f = FACINGS.indexOf(r.facing);
    switch (call.name) {
      case 'MoveForward': case 'MoveBackward': {
        const d = DELTAS[(f + (call.name === 'MoveForward' ? 0 : 2)) % 4];
        const nx = r.x + d[0], ny = r.y + d[1];
        if (nx < 0 || ny < 0 || nx >= w.width || ny >= w.height || w.cells[ny * w.width + nx].terrain === 'Rock') { fail(call.name, 'blocked'); break; }
        if (!spend(1)) { fail(call.name, 'no_energy'); break; }
        r.x = nx; r.y = ny; emit('move'); w.tick++; break;
      }
      case 'TurnLeft': r.facing = FACINGS[(f + 3) % 4]; emit('turn'); w.tick++; break;
      case 'TurnRight': r.facing = FACINGS[(f + 1) % 4]; emit('turn'); w.tick++; break;
      case 'Harvest': {
        const c = cell();
        if (!c.plant || c.plant.stage < 2) { fail('Harvest', 'nothing_to_harvest'); break; }
        if (!spend(2)) { fail('Harvest', 'no_energy'); break; }
        const crop = c.plant.crop; c.plant = undefined;
        r.inventory[crop] = (r.inventory[crop] ?? 0) + 1;
        emit('harvest', { crop, amount: 1 }); w.tick++; break;
      }
      default: fail(call.name, 'not_supported_in_mock');
    }
  }

  const harvested = Math.min(r.inventory.Wheat ?? 0, level.goalTarget);
  const met = harvested >= level.goalTarget;
  const eff = met ? Math.round(20 * Math.min(1, 4 / Math.max(commands, 1))) : 0;
  const en = met ? Math.round(15 * Math.min(1, 6 / Math.max(spent, 1))) : 0;
  const completion = met ? 50 : 0;
  const universality = met ? 15 : 0;
  const score = completion + eff + en + universality;
  return {
    status: 'completed', diagnostics: [], events, final: w,
    evaluation: {
      goalMet: met, progress: harvested, goal: level.goalTarget, commands, energySpent: spent, score, maxScore: 100,
      breakdown: { completion, efficiency: eff, energy: en, universality }, variants: []
    },
    stats: { commands, energySpent: spent },
    advice: []
  };
}
