import { describe, expect, it } from 'vitest';
import { starsFor, type Evaluation, type LevelSummary } from '@greenbyte/game-contracts';
import { isUnlocked, nextLevel, recordRun, resumeId } from './progress';

const levels: LevelSummary[] = ['a', 'b', 'c'].map((id, i) => ({
  id, title: id.toUpperCase(), stage: 1 + i, stageTitle: 's', difficulty: 1, xp: 10
}));

const ev = (goalMet: boolean, score: number): Evaluation => ({
  goalMet, progress: 1, goal: 1, commands: 1, energySpent: 1, score, maxScore: 100,
  breakdown: { completion: 0, efficiency: 0, energy: 0, universality: 0 }, variants: []
});

describe('stars', () => {
  it.each([[false, 0, 0], [false, 99, 0], [true, 50, 1], [true, 79, 1], [true, 80, 2], [true, 94, 2], [true, 95, 3], [true, 100, 3]])(
    'goalMet=%s score=%s -> %s stars', (met, score, stars) => expect(starsFor(met, score)).toBe(stars));
});

describe('progress', () => {
  it('only the first mission is open at the start', () => {
    expect(levels.map(l => isUnlocked(levels, {}, l.id))).toEqual([true, false, false]);
  });

  it('completing a mission opens the next one, not the one after', () => {
    const p = recordRun({}, 'a', ev(true, 90));
    expect(levels.map(l => isUnlocked(levels, p, l.id))).toEqual([true, true, false]);
  });

  it('a completed mission stays open when a new one is inserted before it', () => {
    const p = { [levels[2].id]: { completed: true, bestScore: 100, stars: 3, attempts: 1 } };
    expect(isUnlocked(levels, p, levels[2].id)).toBe(true);
  });

  it('a failed run does not unlock anything but counts the attempt', () => {
    const p = recordRun({}, 'a', ev(false, 0));
    expect(p.a).toEqual({ completed: false, bestScore: 0, stars: 0, attempts: 1 });
    expect(isUnlocked(levels, p, 'b')).toBe(false);
  });

  it('best score and stars never get worse; completion is sticky', () => {
    let p = recordRun({}, 'a', ev(true, 96));
    p = recordRun(p, 'a', ev(true, 60));
    p = recordRun(p, 'a', ev(false, 0));
    expect(p.a).toEqual({ completed: true, bestScore: 96, stars: 3, attempts: 3 });
  });

  it('does not mutate the previous progress', () => {
    const before = {};
    recordRun(before, 'a', ev(true, 100));
    expect(before).toEqual({});
  });

  it('resumes from the first unfinished mission, or the last when all are done', () => {
    expect(resumeId(levels, {})).toBe('a');
    const p = recordRun(recordRun({}, 'a', ev(true, 100)), 'b', ev(true, 100));
    expect(resumeId(levels, p)).toBe('c');
    expect(resumeId(levels, recordRun(p, 'c', ev(true, 100)))).toBe('c');
  });

  it('finds the next mission', () => {
    expect(nextLevel(levels, 'a')?.id).toBe('b');
    expect(nextLevel(levels, 'c')).toBeUndefined();
  });
});
