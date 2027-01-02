import { describe, expect, it } from 'vitest';
import * as engine from '../src/engine';
import { createRng } from '../src/engine/rng';

describe('engine purity', () => {
  it('exposes a headless engine surface that runs without a DOM', () => {
    expect(typeof engine.resolvePressPull).toBe('function');
    expect(typeof engine.createRng).toBe('function');
    const rng = createRng(1);
    const a = rng.next();
    const b = createRng(1).next();
    expect(a).toBe(b);
    expect(a).toBeGreaterThanOrEqual(0);
    expect(a).toBeLessThan(1);
  });
});
