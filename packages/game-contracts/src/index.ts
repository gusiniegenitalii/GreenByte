// Контракты между API (C#) и клиентом. Должны совпадать с Greenbyte.Domain/Contracts.cs (camelCase JSON).

export type Facing = 'North' | 'East' | 'South' | 'West';
export type Terrain = 'Soil' | 'Fertile' | 'Sand' | 'Rock' | 'Tree' | 'Water';
export type Structure = 'None' | 'Mill' | 'Warehouse' | 'Charger';

export interface PlantSnapshot { crop: string; stage: number }
export interface CellSnapshot {
  x: number; y: number; terrain: Terrain; structure: Structure; plant?: PlantSnapshot | null;
}
export interface RobotSnapshot {
  x: number; y: number; facing: Facing; energy: number; maxEnergy: number;
  inventory: Record<string, number>;
}
export interface OrderSnapshot {
  id: string; item: string; quantity: number; rewardCredits: number; done: boolean;
}
export interface WorldSnapshot {
  width: number; height: number; tick: number; cells: CellSnapshot[]; robot: RobotSnapshot;
  warehouse: Record<string, number>; credits: number; orders: OrderSnapshot[];
}

/** Семена в инвентаре называются «<Культура>Seed». */
export const isSeed = (item: string): boolean => item.endsWith('Seed');
export const seedOf = (crop: string): string => `${crop}Seed`;
/** Урожай и продукты переработки (без семян и удобрений). */
export const isGoods = (item: string): boolean => !isSeed(item) && item !== 'Fertilizer';

export type SimEventType =
  | 'move' | 'turn' | 'harvest' | 'plant' | 'water' | 'fertilize' | 'scan' | 'grow'
  | 'deposit' | 'consume' | 'process' | 'deliver' | 'recharge' | 'fail';

/** Для 'grow' x/y — координаты растения; для остальных — позиция робота после события. */
export interface SimEvent {
  tick: number; type: SimEventType; x: number; y: number; facing: Facing; energy: number;
  crop?: string; stage?: number; amount?: number; action?: string; reason?: string;
  reward?: number; orderId?: string;
}

export interface CompilerDiagnostic {
  code: string; severity: 'Warning' | 'Error'; message: string;
  line: number; column: number; endLine: number; endColumn: number;
}

export interface Evaluation {
  goalMet: boolean; progress: number; goal: number; commands: number; energySpent: number;
  score: number; maxScore: number; note: string;
}

export type RunStatus =
  | 'compile_error' | 'completed' | 'runtime_error' | 'command_limit' | 'timeout' | 'worker_error';

export interface RunRequest { levelId: string; code: string }
export interface RunResponse {
  status: RunStatus; diagnostics: CompilerDiagnostic[]; events: SimEvent[];
  final?: WorldSnapshot; evaluation?: Evaluation; error?: string;
  stats?: { commands: number; energySpent: number };
}

export interface LevelSummary { id: string; title: string }
export interface LevelInfo {
  id: string; title: string; description: string; starterCode: string;
  goalText: string; goalTarget: number; maxCommands: number; world: WorldSnapshot;
}
