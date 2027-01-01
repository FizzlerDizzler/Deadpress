import { describe, expect, it } from 'vitest';
import { composeHeadline, headlineBankSize } from '../src/engine/headline';
import { createRng } from '../src/engine/rng';
import {
  detectPatternHits,
  maniculeScaledValue,
  resolvePressPull,
  scorePressGrid,
} from '../src/engine/pressResolver';
import { GLYPH_CATALOG } from '../src/engine/catalog';
import { createRunManager } from '../src/engine/runManager';
import { gridFromRows } from './helpers';
import type { ScoringPatternHit } from '../src/contracts/types';

const MANICULE_ROW = gridFromRows([
  ['slug_manicule', 'slug_manicule', 'slug_manicule', 'slug_sec', 'slug_amp'],
  ['slug_dag', 'slug_ddag', 'slug_bolt', 'slug_fleuron', 'slug_sunburst'],
  ['slug_amp', 'slug_sec', 'slug_dag', 'slug_ddag', 'slug_fleuron'],
]);

describe('manicule finger scaling', () => {
  it('scores a manicule line lower as fingers are lost', () => {
    const full = detectPatternHits(MANICULE_ROW, { pullIndex: 1, fingersRemaining: 10 });
    const hurt = detectPatternHits(MANICULE_ROW, { pullIndex: 1, fingersRemaining: 4 });
    const fullHit = full.find((h) => h.patternId === 'row_3' && h.glyphId === 'slug_manicule');
    const hurtHit = hurt.find((h) => h.patternId === 'row_3' && h.glyphId === 'slug_manicule');
    expect(fullHit).toBeDefined();
    expect(hurtHit).toBeDefined();
    expect(fullHit!.score).toBeGreaterThan(hurtHit!.score);
    expect(fullHit!.glyphBaseValue).toBe(maniculeScaledValue(GLYPH_CATALOG.slug_manicule.baseValue, 10));
    expect(hurtHit!.glyphBaseValue).toBe(maniculeScaledValue(GLYPH_CATALOG.slug_manicule.baseValue, 4));
  });

  it('lets a manicule complete another symbol line', () => {
    const grid = gridFromRows([
      ['slug_sunburst', 'slug_sunburst', 'slug_manicule', 'slug_sec', 'slug_amp'],
      ['slug_dag', 'slug_ddag', 'slug_bolt', 'slug_fleuron', 'slug_amp'],
      ['slug_sec', 'slug_amp', 'slug_dag', 'slug_ddag', 'slug_fleuron'],
    ]);
    const hits = detectPatternHits(grid, { pullIndex: 1, fingersRemaining: 10 });
    expect(hits.some((h) => h.patternId === 'row_3' && h.glyphId === 'slug_sunburst')).toBe(true);
  });

  it('exposes manicule strength on the engine snapshot', () => {
    const run = createRunManager(4);
    const snap = run.getJamSnapshot();
    expect(snap.fingersRemaining).toBe(10);
    expect(snap.maniculeStrength).toBe(1);
    expect(snap.maniculeValue).toBe(maniculeScaledValue(14, 10));
  });
});

describe('lightning bolt pull cap', () => {
  const boltLine = gridFromRows([
    ['slug_bolt', 'slug_bolt', 'slug_bolt', 'slug_sec', 'slug_amp'],
    ['slug_dag', 'slug_ddag', 'slug_fleuron', 'slug_amp', 'slug_sunburst'],
    ['slug_sec', 'slug_amp', 'slug_dag', 'slug_ddag', 'slug_fleuron'],
  ]);

  it('grants +1 pull when a bolt lands in a winning line', () => {
    const scored = scorePressGrid(boltLine, { pullIndex: 1 });
    expect(scored.patternHits.some((h) => h.glyphId === 'slug_bolt')).toBe(true);
    const result = resolvePressPull({
      rng: createRng(1),
      pullIndex: 1,
      pressure: 0,
      consecutiveMisses: 0,
      glyphs: [
        {
          id: 'slug_bolt',
          name: 'Wire Bolt',
          symbol: '↯',
          baseValue: 7,
          baseWeight: 1,
          kind: 'standard',
          visualMotif: 'bolt',
        },
      ],
    });
    expect(result.patternHits.length).toBeGreaterThan(0);
    expect(result.bonusPullsGranted).toBe(1);
  });

  it('stops granting bolt pulls once the cycle cap is reached', () => {
    const capped = resolvePressPull({
      rng: createRng(2),
      pullIndex: 2,
      pressure: 0,
      consecutiveMisses: 0,
      boltPullsGrantedThisCycle: 2,
      boltPullCapPerCycle: 2,
      glyphs: [
        {
          id: 'slug_bolt',
          name: 'Wire Bolt',
          symbol: '↯',
          baseValue: 7,
          baseWeight: 1,
          kind: 'standard',
          visualMotif: 'bolt',
        },
      ],
    });
    expect(capped.bonusPullsGranted).toBe(0);
  });
});

describe('dagger pair', () => {
  it('scores a mixed dagger and double-dagger line as a combo', () => {
    const grid = gridFromRows([
      ['slug_dag', 'slug_ddag', 'slug_dag', 'slug_sec', 'slug_amp'],
      ['slug_fleuron', 'slug_amp', 'slug_bolt', 'slug_sunburst', 'slug_sec'],
      ['slug_amp', 'slug_sec', 'slug_fleuron', 'slug_bolt', 'slug_dag'],
    ]);
    const hits = detectPatternHits(grid, { pullIndex: 1 });
    const pair = hits.find((h) => h.patternId === 'row_3' && h.cells.every((c) => c.row === 0) && h.cells[0].col === 0);
    expect(pair).toBeDefined();
    expect(pair!.score).toBeGreaterThan(Math.round(8 * 1 * 1));
  });
});

describe('headlines', () => {
  it('widens the word bank and avoids exact repeats in a run', () => {
    expect(headlineBankSize()).toBeGreaterThan(250);
    const used = new Set<string>();
    const hit: ScoringPatternHit = {
      hitId: 'h',
      patternId: 'row_5',
      patternName: 'Full Line',
      glyphId: 'slug_manicule',
      cells: [],
      glyphBaseValue: 14,
      glyphMult: 1,
      patternMult: 3.5,
      editionMult: 1,
      score: 49,
    };
    const rng = createRng(11);
    const seen = new Set<string>();
    for (let i = 0; i < 12; i += 1) {
      const reveal = composeHeadline(rng, 1, [hit], used);
      expect(seen.has(reveal.headline)).toBe(false);
      seen.add(reveal.headline);
    }
    const manicule = composeHeadline(createRng(3), 1, [hit]);
    expect(manicule.headline.length).toBeGreaterThan(8);
  });
});
