import { describe, expect, it } from 'vitest';
import { applyEvent } from './world';
import { mockLevel, mockRun } from '../services/mockApi';

describe('applyEvent', () => {
  it('replaying server events reproduces the final world state', () => {
    const level = mockLevel();
    const res = mockRun(level.starterCode, level);
    expect(res.status).toBe('completed');

    const replayed = res.events.reduce(applyEvent, level.world);
    expect(replayed.robot).toEqual(res.final!.robot);
    expect(replayed.cells).toEqual(res.final!.cells);
  });

  it('does not mutate the previous state', () => {
    const level = mockLevel();
    const before = JSON.stringify(level.world);
    applyEvent(level.world, { tick: 0, type: 'move', x: 1, y: 3, facing: 'East', energy: 49 });
    expect(JSON.stringify(level.world)).toBe(before);
  });
});

describe('mock run (sample program from the spec)', () => {
  it('harvests two wheat and meets the goal', () => {
    const level = mockLevel();
    const res = mockRun(level.starterCode, level);
    expect(res.events.filter(e => e.type === 'harvest')).toHaveLength(2);
    expect(res.evaluation?.goalMet).toBe(true);
    expect(res.evaluation?.score).toBe(85);
  });

  it('is deterministic', () => {
    const level = mockLevel();
    expect(mockRun(level.starterCode, level)).toEqual(mockRun(level.starterCode, level));
  });

  it('reports unknown calls as compile errors with line numbers', () => {
    const level = mockLevel();
    const res = mockRun('Drone.MoveForward();\nDrone.Fly();', level);
    expect(res.status).toBe('compile_error');
    expect(res.diagnostics[0].line).toBe(2);
  });

  it('supports simple for loops', () => {
    const level = mockLevel();
    const res = mockRun('for (int i = 0; i < 4; i++)\n{\n    Drone.MoveForward();\n    Drone.Harvest();\n}', level);
    expect(res.evaluation?.harvested).toBe(4);
  });

  it('blocked move does not spend energy', () => {
    const level = mockLevel();
    const res = mockRun('Drone.TurnLeft();\nDrone.TurnLeft();\nDrone.MoveForward();', level);
    expect(res.events.at(-1)?.type).toBe('fail');
    expect(res.final?.robot.energy).toBe(50);
  });
});
