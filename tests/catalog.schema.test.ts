import { describe, expect, it } from 'vitest';
import glyphsJson from '../src/data/glyphs.json';
import patternsJson from '../src/data/patterns.json';
import {
  CORE_GLYPH_IDS,
  CORE_PATTERN_IDS,
  GLYPH_LIST,
  PATTERN_LIST,
  validateGlyphCatalog,
  validatePatternCatalog,
} from '../src/engine/catalog';
import type { GlyphDef, PatternDef } from '../src/contracts/types';

const GDD_GLYPHS: Record<string, { baseValue: number; baseWeight: number }> = {
  slug_fleuron: { baseValue: 2, baseWeight: 18 },
  slug_sec: { baseValue: 4, baseWeight: 15 },
  slug_amp: { baseValue: 6, baseWeight: 13 },
  slug_dag: { baseValue: 8, baseWeight: 11 },
  slug_ddag: { baseValue: 9, baseWeight: 9 },
  slug_bolt: { baseValue: 7, baseWeight: 8 },
  slug_manicule: { baseValue: 14, baseWeight: 6 },
  slug_sunburst: { baseValue: 18, baseWeight: 4 },
  slug_asterism: { baseValue: 28, baseWeight: 2 },
  hazard_red: { baseValue: 0, baseWeight: 3 },
};

const GDD_PATTERN_MULT: Record<string, number> = {
  row_3: 1.0,
  col_3: 1.2,
  diag_3: 1.5,
  row_4: 2.0,
  corner_4: 2.5,
  row_5: 3.5,
  cross_5: 4.0,
  zig_5: 4.5,
  x_5: 5.0,
  frame_10: 7.0,
  masthead_15: 12.0,
};

describe('glyphs.json schema', () => {
  it('loads 9 printer ornaments plus hazard_red', () => {
    expect(GLYPH_LIST.map((g) => g.id)).toEqual([...CORE_GLYPH_IDS]);
    expect(GLYPH_LIST).toHaveLength(10);
  });

  it('matches GDD base values and weights', () => {
    for (const glyph of GLYPH_LIST) {
      const expected = GDD_GLYPHS[glyph.id];
      expect(expected).toBeDefined();
      expect(glyph.baseValue).toBe(expected.baseValue);
      expect(glyph.baseWeight).toBe(expected.baseWeight);
    }
  });

  it('marks Redacted Bar as the hazard glyph', () => {
    const hazard = GLYPH_LIST.find((g) => g.id === 'hazard_red');
    expect(hazard?.kind).toBe('hazard');
    expect(hazard?.name).toBe('Redacted Bar');
    expect(GLYPH_LIST.filter((g) => g.kind === 'hazard')).toHaveLength(1);
  });

  it('rejects a catalog missing hazard_red', () => {
    const broken = GLYPH_LIST.filter((g) => g.id !== 'hazard_red') as GlyphDef[];
    expect(() => validateGlyphCatalog(broken)).toThrow(/expected 10 glyphs/);
  });

  it('validates the JSON module', () => {
    expect(() => validateGlyphCatalog(glyphsJson.glyphs as GlyphDef[])).not.toThrow();
  });
});

describe('patterns.json schema', () => {
  it('loads all 11 overlapping spatial patterns', () => {
    expect(PATTERN_LIST.map((p) => p.id)).toEqual([...CORE_PATTERN_IDS]);
    expect(PATTERN_LIST).toHaveLength(11);
  });

  it('matches GDD pattern multipliers', () => {
    for (const pattern of PATTERN_LIST) {
      expect(pattern.multiplier).toBe(GDD_PATTERN_MULT[pattern.id]);
    }
  });

  it('keeps every shape on the 5×3 sheet with unique cells', () => {
    expect(() => validatePatternCatalog(PATTERN_LIST)).not.toThrow();
    for (const pattern of PATTERN_LIST) {
      for (const shape of pattern.shapes) {
        expect(shape).toHaveLength(pattern.cellCount);
        for (const cell of shape) {
          expect(cell.col).toBeGreaterThanOrEqual(0);
          expect(cell.col).toBeLessThanOrEqual(4);
          expect(cell.row).toBeGreaterThanOrEqual(0);
          expect(cell.row).toBeLessThanOrEqual(2);
        }
      }
    }
  });

  it('enumerates the expected shape counts', () => {
    const counts = Object.fromEntries(PATTERN_LIST.map((p) => [p.id, p.shapes.length]));
    expect(counts).toEqual({
      row_3: 9,
      col_3: 5,
      diag_3: 6,
      row_4: 6,
      corner_4: 1,
      row_5: 3,
      cross_5: 3,
      zig_5: 2,
      x_5: 3,
      frame_10: 1,
      masthead_15: 1,
    });
  });

  it('treats frame_10 as the 5×3 outer perimeter ring', () => {
    const frame = PATTERN_LIST.find((p) => p.id === 'frame_10');
    expect(frame?.cellCount).toBe(12);
    const cells = frame?.shapes[0] ?? [];
    expect(cells.every((c) => c.row === 0 || c.row === 2 || c.col === 0 || c.col === 4)).toBe(
      true,
    );
    expect(cells.some((c) => c.col === 1 && c.row === 1)).toBe(false);
  });

  it('rejects a catalog with a broken shape length', () => {
    const broken = PATTERN_LIST.map((p) =>
      p.id === 'row_3' ? { ...p, cellCount: 99 } : p,
    ) as PatternDef[];
    expect(() => validatePatternCatalog(broken)).toThrow(/shape length/);
  });

  it('validates the JSON module', () => {
    expect(() => validatePatternCatalog(patternsJson.patterns as PatternDef[])).not.toThrow();
  });
});
