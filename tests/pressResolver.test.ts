import { describe, expect, it } from 'vitest';
import { createRng } from '../src/engine/rng';
import {
  applyPressure,
  computePityBonus,
  countGlyph,
  detectNearMisses,
  detectPatternHits,
  resolvePressPull,
  scorePressGrid,
  toPressGrid,
} from '../src/engine/pressResolver';
import { countMatching, gridFromRows } from './helpers';
import type { GlyphDef } from '../src/contracts/types';

const HAZARD_ONLY: GlyphDef = {
  id: 'hazard_red',
  name: 'Redacted Bar',
  symbol: '███',
  baseValue: 0,
  baseWeight: 1,
  kind: 'hazard',
  visualMotif: 'Thick black ink smear',
};

function pull(seed: number, extras: Partial<Parameters<typeof resolvePressPull>[0]> = {}) {
  return resolvePressPull({
    rng: createRng(seed),
    pullIndex: 1,
    pressure: 0,
    consecutiveMisses: 0,
    ...extras,
  });
}

describe('pity valve', () => {
  it('stays closed for the first two misses', () => {
    expect(computePityBonus(0)).toBe(0);
    expect(computePityBonus(1)).toBe(0);
    expect(computePityBonus(2)).toBe(0);
  });

  it('vents +3 after 3 dead pulls and +1 per additional miss', () => {
    expect(computePityBonus(3)).toBe(3);
    expect(computePityBonus(4)).toBe(4);
    expect(computePityBonus(5)).toBe(5);
    expect(computePityBonus(8)).toBe(8);
  });
});

describe('deterministic seeds', () => {
  it('replays the same 5×3 sheet and score for one seed', () => {
    const a = pull(192401, { pressure: 3 });
    const b = pull(192401, { pressure: 3 });
    expect(a.grid).toEqual(b.grid);
    expect(a.patternHits).toEqual(b.patternHits);
    expect(a.totalImpressions).toBe(b.totalImpressions);
    expect(a.pressureTargetGlyphId).toBe(b.pressureTargetGlyphId);
    expect(a.seedStep).toBe(b.seedStep);
  });

  it('changes the sheet when the seed changes', () => {
    const a = pull(1, { pressure: 2 });
    const b = pull(2, { pressure: 2 });
    expect(a.grid).not.toEqual(b.grid);
  });
});

describe('Pressure guarantees', () => {
  it('forces at least P matching cells of the target glyph', () => {
    for (const pressure of [1, 3, 8, 15]) {
      const result = pull(4242 + pressure, { pressure });
      expect(result.pressureApplied).toBe(pressure);
      expect(result.pressureTargetGlyphId).not.toBeNull();
      const forced = Math.min(pressure, 12);
      expect(countMatching(result.grid, result.pressureTargetGlyphId!)).toBeGreaterThanOrEqual(
        forced,
      );
      expect(result.cells.filter((c) => c.forcedByPressure)).toHaveLength(forced);
    }
  });

  it('does not pick a target or force cells at Pressure 0', () => {
    const result = pull(11, { pressure: 0, consecutiveMisses: 0 });
    expect(result.pressureApplied).toBe(0);
    expect(result.pityValveBonus).toBe(0);
    expect(result.pressureTargetGlyphId).toBeNull();
    expect(result.cells.every((c) => !c.forcedByPressure)).toBe(true);
  });

  it('adds pity Pressure on top of base Pressure after 3 misses', () => {
    const result = pull(77, { pressure: 2, consecutiveMisses: 3 });
    expect(result.pityValveBonus).toBe(3);
    expect(result.pressureApplied).toBe(5);
    expect(countGlyph(result.grid, result.pressureTargetGlyphId!)).toBeGreaterThanOrEqual(5);
  });

  it('stamps unique cells when applying Pressure', () => {
    const rng = createRng(5);
    const cols = [
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
    ];
    const forced = applyPressure(cols, 8, 'slug_sunburst', rng);
    expect(forced.size).toBe(8);
    expect(countMatching(toPressGrid(cols), 'slug_sunburst')).toBe(8);
  });
});

describe('overlapping pattern math', () => {
  it('scores a 5-long row plus its 4-long and 3-long sub-patterns', () => {
    const grid = gridFromRows([
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
      ['slug_sec', 'slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_sunburst'],
    ]);
    const hits = detectPatternHits(grid, { pullIndex: 1, editionMult: 1, glyphMult: 1 });
    const ids = hits.map((h) => h.patternId);
    expect(ids.filter((id) => id === 'row_5')).toHaveLength(1);
    expect(ids.filter((id) => id === 'row_4')).toHaveLength(2);
    expect(ids.filter((id) => id === 'row_3')).toHaveLength(3);

    const rowHits = hits.filter((h) => h.glyphId === 'slug_fleuron');
    const expected =
      Math.round(2 * 1 * 3.5 * 1) +
      Math.round(2 * 1 * 2.0 * 1) * 2 +
      Math.round(2 * 1 * 1.0 * 1) * 3;
    expect(rowHits.reduce((sum, h) => sum + h.score, 0)).toBe(expected);
    expect(expected).toBe(21);
  });

  it('uses Glyph Base × Glyph Mult × Pattern Mult × Edition Mult', () => {
    const grid = gridFromRows([
      ['slug_sunburst', 'slug_sunburst', 'slug_sunburst', 'slug_sec', 'slug_amp'],
      ['slug_amp', 'slug_dag', 'slug_manicule', 'slug_fleuron', 'slug_sec'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_fleuron'],
    ]);
    const hits = detectPatternHits(grid, { pullIndex: 4, editionMult: 1.5, glyphMult: 2 });
    const row3 = hits.find((h) => h.patternId === 'row_3' && h.glyphId === 'slug_sunburst');
    expect(row3).toBeDefined();
    expect(row3?.score).toBe(Math.round(18 * 2 * 1.0 * 1.5));
  });

  it('does not score Redacted Bar lines', () => {
    const grid = gridFromRows([
      ['hazard_red', 'hazard_red', 'hazard_red', 'slug_fleuron', 'slug_sec'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_sunburst'],
      ['slug_sec', 'slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule'],
    ]);
    const hits = detectPatternHits(grid, { pullIndex: 1 });
    expect(hits.every((h) => h.glyphId !== 'hazard_red')).toBe(true);
  });

  it('scores a full masthead as every overlapping pattern on identical cells', () => {
    const grid = gridFromRows([
      ['slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_manicule'],
      ['slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_manicule'],
      ['slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_manicule'],
    ]);
    const scored = scorePressGrid(grid, { pullIndex: 1 });
    const ids = new Set(scored.patternHits.map((h) => h.patternId));
    expect(ids.has('masthead_15')).toBe(true);
    expect(ids.has('frame_10')).toBe(true);
    expect(ids.has('row_5')).toBe(true);
    expect(scored.patternHits.length).toBeGreaterThan(20);
    expect(scored.rawImpressions).toBeGreaterThan(0);
  });
});

describe('Redacted Bar Blackout', () => {
  it('warns on 1–2 bars without wiping', () => {
    const grid = gridFromRows([
      ['hazard_red', 'slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_sec'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_sunburst'],
      ['hazard_red', 'slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule'],
    ]);
    const scored = scorePressGrid(grid, { pullIndex: 1 });
    expect(scored.redactedCount).toBe(2);
    expect(scored.redactedWarning).toBe(true);
    expect(scored.triggeredBlackout).toBe(false);
    expect(scored.rawImpressions).toBeGreaterThan(0);
  });

  it('detects a 3+ Blackout and wipes unbanked Impressions', () => {
    const grid = gridFromRows([
      ['hazard_red', 'hazard_red', 'hazard_red', 'slug_fleuron', 'slug_fleuron'],
      ['slug_fleuron', 'slug_sec', 'slug_amp', 'slug_amp', 'slug_dag'],
      ['slug_manicule', 'slug_sunburst', 'slug_sec', 'slug_amp', 'slug_amp'],
    ]);
    const scored = scorePressGrid(grid, { pullIndex: 1 });
    expect(scored.redactedCount).toBe(3);
    expect(scored.triggeredBlackout).toBe(true);
    expect(scored.redactedWarning).toBe(false);

    const wiped = resolvePressPull({
      rng: createRng(9),
      pullIndex: 2,
      pressure: 15,
      consecutiveMisses: 0,
      unbankedImpressions: 40,
      glyphs: [HAZARD_ONLY],
    });
    expect(wiped.redactedCount).toBe(15);
    expect(wiped.triggeredBlackout).toBe(true);
    expect(wiped.blackoutBypassedByDieId).toBeNull();
    expect(wiped.totalImpressions).toBe(0);
    expect(wiped.impressionsBurned).toBe(40);
  });

  it('does not wipe when a Bypass is installed', () => {
    const blackoutBypass = resolvePressPull({
      rng: createRng(3),
      pullIndex: 3,
      pressure: 15,
      consecutiveMisses: 0,
      unbankedImpressions: 40,
      blackoutBypassDieId: 'bypass_fuse',
      glyphs: [HAZARD_ONLY],
    });
    expect(blackoutBypass.triggeredBlackout).toBe(true);
    expect(blackoutBypass.blackoutBypassedByDieId).toBe('bypass_fuse');
    expect(blackoutBypass.impressionsBurned).toBe(0);
    expect(blackoutBypass.totalImpressions).toBe(0);
  });
});

describe('Column 5 slow-roll', () => {
  it('flags slow-roll when Columns 1–4 line up and Column 5 completes the row', () => {
    const grid = gridFromRows([
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
      ['slug_sec', 'slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_sunburst'],
    ]);
    const near = detectNearMisses(grid);
    expect(near).toContain('row_5');
  });

  it('flags slow-roll when Columns 1–4 line up and Column 5 misses by one', () => {
    const grid = gridFromRows([
      ['slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_fleuron', 'slug_sec'],
      ['slug_sec', 'slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_sunburst'],
    ]);
    const near = detectNearMisses(grid);
    expect(near).toContain('row_5');
  });

  it('does not flag slow-roll when Columns 1–4 are not lined up', () => {
    const grid = gridFromRows([
      ['slug_fleuron', 'slug_fleuron', 'slug_sec', 'slug_fleuron', 'slug_fleuron'],
      ['slug_sec', 'slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule'],
      ['slug_amp', 'slug_amp', 'slug_dag', 'slug_manicule', 'slug_sunburst'],
    ]);
    expect(detectNearMisses(grid)).not.toContain('row_5');
  });

  it('sets column5SlowRoll on a live pull without requiring a miss', () => {
    let sawComplete = false;
    let sawMiss = false;
    for (let seed = 1; seed <= 400; seed += 1) {
      const result = resolvePressPull({
        rng: createRng(seed),
        pullIndex: 1,
        pressure: 8,
        consecutiveMisses: 0,
      });
      const rowLined =
        result.grid[0][0] === result.grid[1][0] &&
        result.grid[1][0] === result.grid[2][0] &&
        result.grid[2][0] === result.grid[3][0] &&
        result.grid[0][0] !== 'hazard_red';
      if (!rowLined) continue;
      expect(result.column5SlowRoll).toBe(true);
      expect(result.nearMissPatterns).toContain('row_5');
      if (result.grid[4][0] === result.grid[0][0]) sawComplete = true;
      else sawMiss = true;
      if (sawComplete && sawMiss) break;
    }
    expect(sawComplete).toBe(true);
    expect(sawMiss).toBe(true);
  });
});

describe('dead-pull streak tracking', () => {
  it('resets consecutive misses after a scoring pull and increments on a dead pull', () => {
    let misses = 0;
    let sawHit = false;
    let sawMiss = false;
    for (let seed = 1; seed <= 80; seed += 1) {
      const result = pull(seed, { pressure: 0, consecutiveMisses: misses });
      if (result.patternHits.length > 0) {
        expect(result.consecutiveMisses).toBe(0);
        sawHit = true;
        misses = 0;
      } else {
        expect(result.consecutiveMisses).toBe(misses + 1);
        sawMiss = true;
        misses = result.consecutiveMisses;
      }
      if (sawHit && sawMiss) break;
    }
    expect(sawHit).toBe(true);
    expect(sawMiss).toBe(true);
  });
});
