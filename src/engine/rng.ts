/**
 * Deterministic seeded PRNG for the DEADPRESS press.
 * Engine code must never call the platform RNG.
 *
 * Mulberry32: 32-bit state, returns floats in [0, 1).
 */

export class SeededRng {
  private state: number;
  private steps = 0;
  readonly seed: number;

  constructor(seed: number) {
    this.seed = seed >>> 0;
    this.state = this.seed;
  }

  /** Number of `next()` draws consumed so far. */
  get seedStep(): number {
    return this.steps;
  }

  /** Next float in [0, 1). */
  next(): number {
    this.steps += 1;
    this.state = (this.state + 0x6d2b79f5) >>> 0;
    let t = Math.imul(this.state ^ (this.state >>> 15), 1 | this.state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  }

  /** Integer in [0, maxExclusive). */
  nextInt(maxExclusive: number): number {
    if (!Number.isInteger(maxExclusive) || maxExclusive <= 0) {
      throw new Error(`nextInt requires a positive integer bound, got ${maxExclusive}`);
    }
    return Math.floor(this.next() * maxExclusive);
  }

  /** In-place Fisher–Yates shuffle. Returns the same array. */
  shuffle<T>(items: T[]): T[] {
    for (let i = items.length - 1; i > 0; i -= 1) {
      const j = this.nextInt(i + 1);
      const tmp = items[i];
      items[i] = items[j];
      items[j] = tmp;
    }
    return items;
  }

  clone(): SeededRng {
    const copy = new SeededRng(this.seed);
    copy.state = this.state;
    copy.steps = this.steps;
    return copy;
  }
}

export function createRng(seed: number): SeededRng {
  return new SeededRng(seed);
}
