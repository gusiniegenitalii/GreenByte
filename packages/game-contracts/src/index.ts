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
  | 'move' | 'turn' | 'harvest' | 'uproot' | 'plant' | 'water' | 'fertilize' | 'scan' | 'grow'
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

export interface ScoreBreakdown { completion: number; efficiency: number; energy: number; universality: number }
export interface VariantResult { name: string; passed: boolean }
export interface Evaluation {
  goalMet: boolean; progress: number; goal: number; commands: number; energySpent: number;
  score: number; maxScore: number; breakdown: ScoreBreakdown; variants: VariantResult[];
}

/** Совет по структуре кода. Не влияет на оценку. */
export interface Advice { code: string; message: string; line: number }

/** Звёзды за миссию: 0 — не выполнена, 1 — выполнена, 2 — хорошо (≥80), 3 — отлично (≥95). */
export const starsFor = (goalMet: boolean, score: number): number =>
  !goalMet ? 0 : score >= 95 ? 3 : score >= 80 ? 2 : 1;

export type RunStatus =
  | 'compile_error' | 'completed' | 'runtime_error' | 'command_limit' | 'timeout' | 'worker_error';

export interface RunRequest { levelId: string; code: string }
export interface RunResponse {
  status: RunStatus; diagnostics: CompilerDiagnostic[]; events: SimEvent[];
  final?: WorldSnapshot; evaluation?: Evaluation; error?: string;
  stats?: { commands: number; energySpent: number };
  advice: Advice[];
  /** Только для авторизованного игрока: что засчитано за этот запуск. */
  progress?: ProgressUpdate;
}

export interface LevelSummary {
  id: string; title: string; stage: number; stageTitle: string; difficulty: number; xp: number;
}
export interface DialogLine { speaker: string; text: string }
export interface Concept { title: string; text: string; example: string }
export interface LevelInfo {
  id: string; title: string; description: string; starterCode: string;
  goalText: string; goalTarget: number; maxCommands: number;
  stage: number; stageTitle: string; difficulty: number; xp: number; hiddenTests: number;
  dialog: DialogLine[]; concept?: Concept | null; hints: string[];
  world: WorldSnapshot;
}

// ---------- игрок: прогресс, опыт, достижения, технологии, программы ----------
export interface ProfileView {
  username: string; level: number; experience: number;
  xpForCurrentLevel: number; xpForNextLevel: number; techPointsAvailable: number; maxLevel: boolean;
}
export interface MissionProgressView {
  missionId: string; completed: boolean; bestScore: number; stars: number; attempts: number;
}
export interface AchievementView { id: string; title: string; description: string }
export interface MeResponse {
  profile: ProfileView; progress: MissionProgressView[]; achievements: AchievementView[]; technologies: string[];
}
export interface ProgressUpdate {
  xpGained: number; levelUp: boolean; profile: ProfileView; mission: MissionProgressView;
  newAchievements: AchievementView[]; unlockedMissionId?: string | null; unlockedMissionTitle?: string | null;
}
export interface TechnologyView {
  id: string; branch: string; title: string; description: string; cost: number;
  requires?: string | null; effects: string[];
}
export interface SavedProgram { id: string; name: string; source: string; updatedAt: string }
export interface PlayerRegistration { playerId: string; username: string; token: string }
