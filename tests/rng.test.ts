import { describe, expect, it } from 'vitest';
import { createRng, SeededRng } from '../src/engine/rng';

describe('SeededRng', () => {
  it('replays the same stream for the same seed', () => {
    const a = createRng(192401);
    const b = createRng(192401);
    const seqA = Array.from({ length: 32 }, () => a.next());
    const seqB = Array.from({ length: 32 }, () => b.next());
    expect(seqA).toEqual(seqB);
    expect(a.seedStep).toBe(32);
  });

  it('diverges for different seeds', () => {
    const a = createRng(1);
    const b = createRng(2);
    const seqA = Array.from({ length: 8 }, () => a.next());
    const seqB = Array.from({ length: 8 }, () => b.next());
    expect(seqA).not.toEqual(seqB);
  });

  it('returns floats in [0, 1)', () => {
    const rng = createRng(42);
    for (let i = 0; i < 200; i += 1) {
      const n = rng.next();
      expect(n).toBeGreaterThanOrEqual(0);
      expect(n).toBeLessThan(1);
    }
  });

  it('nextInt stays inside the exclusive bound', () => {
    const rng = createRng(7);
    for (let i = 0; i < 200; i += 1) {
      const n = rng.nextInt(15);
      expect(n).toBeGreaterThanOrEqual(0);
      expect(n).toBeLessThan(15);
    }
  });

  it('shuffle is deterministic for a seed', () => {
    const a = new SeededRng(99);
    const b = new SeededRng(99);
    expect(a.shuffle([0, 1, 2, 3, 4, 5, 6, 7])).toEqual(b.shuffle([0, 1, 2, 3, 4, 5, 6, 7]));
  });

  it('clone continues from the same state', () => {
    const rng = createRng(123);
    rng.next();
    rng.next();
    const copy = rng.clone();
    expect(copy.next()).toBe(rng.next());
    expect(copy.seedStep).toBe(rng.seedStep);
  });
});
