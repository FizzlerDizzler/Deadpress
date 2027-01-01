/**
 * Loads and validates Sprint 1 JSON catalogs.
 * Pure TypeScript — no DOM / Pixi / Web Audio.
 */

import glyphsJson from '../data/glyphs.json';
import patternsJson from '../data/patterns.json';
import type { GlyphDef, GlyphId, PatternDef } from '../contracts/types';

export const CORE_GLYPH_IDS = [
  'slug_dot',
  'slug_sec',
  'slug_cog',
  'slug_amp',
  'slug_dag',
  'slug_eye',
  'slug_crown',
  'hazard_red',
] as const;

export const CORE_PATTERN_IDS = [
  'row_3',
  'col_3',
  'diag_3',
  'row_4',
  'corner_4',
  'row_5',
  'cross_5',
  'zig_5',
  'x_5',
  'frame_10',
  'masthead_15',
] as const;

export const HAZARD_GLYPH_ID: GlyphId = 'hazard_red';

interface GlyphCatalogFile {
  glyphs: GlyphDef[];
}

interface PatternCatalogFile {
  patterns: PatternDef[];
}

function assert(condition: unknown, message: string): asserts condition {
  if (!condition) {
    throw new Error(`DEADPRESS catalog: ${message}`);
  }
}

export function validateGlyphCatalog(glyphs: readonly GlyphDef[]): void {
  assert(glyphs.length === CORE_GLYPH_IDS.length, `expected ${CORE_GLYPH_IDS.length} glyphs`);
  const seen = new Set<string>();
  for (const id of CORE_GLYPH_IDS) {
    const def = glyphs.find((g) => g.id === id);
    assert(def, `missing glyph ${id}`);
    assert(!seen.has(def.id), `duplicate glyph ${def.id}`);
    seen.add(def.id);
    assert(typeof def.name === 'string' && def.name.length > 0, `${id} name`);
    assert(typeof def.symbol === 'string' && def.symbol.length > 0, `${id} symbol`);
    assert(Number.isFinite(def.baseValue) && def.baseValue >= 0, `${id} baseValue`);
    assert(Number.isFinite(def.baseWeight) && def.baseWeight > 0, `${id} baseWeight`);
    assert(def.kind === 'standard' || def.kind === 'hazard', `${id} kind`);
    assert(typeof def.visualMotif === 'string' && def.visualMotif.length > 0, `${id} visualMotif`);
  }
  const hazard = glyphs.find((g) => g.id === HAZARD_GLYPH_ID);
  assert(hazard?.kind === 'hazard', 'hazard_red must be kind hazard');
  assert(hazard?.baseValue === 0, 'hazard_red baseValue must be 0');
}

export function validatePatternCatalog(patterns: readonly PatternDef[]): void {
  assert(patterns.length === CORE_PATTERN_IDS.length, `expected ${CORE_PATTERN_IDS.length} patterns`);
  const seen = new Set<string>();
  for (const id of CORE_PATTERN_IDS) {
    const def = patterns.find((p) => p.id === id);
    assert(def, `missing pattern ${id}`);
    assert(!seen.has(def.id), `duplicate pattern ${def.id}`);
    seen.add(def.id);
    assert(typeof def.name === 'string' && def.name.length > 0, `${id} name`);
    assert(typeof def.description === 'string' && def.description.length > 0, `${id} description`);
    assert(Number.isFinite(def.multiplier) && def.multiplier > 0, `${id} multiplier`);
    assert(Number.isInteger(def.cellCount) && def.cellCount > 0, `${id} cellCount`);
    assert(Number.isInteger(def.cascadeOrder), `${id} cascadeOrder`);
    assert(Array.isArray(def.shapes) && def.shapes.length > 0, `${id} shapes`);
    for (const shape of def.shapes) {
      assert(shape.length === def.cellCount, `${id} shape length ${shape.length} != cellCount ${def.cellCount}`);
      const keys = new Set<string>();
      for (const cell of shape) {
        assert(cell.col >= 0 && cell.col <= 4, `${id} col out of range`);
        assert(cell.row >= 0 && cell.row <= 2, `${id} row out of range`);
        const key = `${cell.col},${cell.row}`;
        assert(!keys.has(key), `${id} duplicate cell ${key}`);
        keys.add(key);
      }
    }
  }
}

const glyphFile = glyphsJson as GlyphCatalogFile;
const patternFile = patternsJson as PatternCatalogFile;

validateGlyphCatalog(glyphFile.glyphs);
validatePatternCatalog(patternFile.patterns);

export const GLYPH_LIST: readonly GlyphDef[] = glyphFile.glyphs;
export const PATTERN_LIST: readonly PatternDef[] = patternFile.patterns;

export const GLYPH_CATALOG: Readonly<Record<string, GlyphDef>> = Object.fromEntries(
  GLYPH_LIST.map((g) => [g.id, g]),
);

export const PATTERN_CATALOG: Readonly<Record<string, PatternDef>> = Object.fromEntries(
  PATTERN_LIST.map((p) => [p.id, p]),
);

export function getGlyph(id: GlyphId): GlyphDef {
  const def = GLYPH_CATALOG[id];
  if (!def) {
    throw new Error(`Unknown glyph ${id}`);
  }
  return def;
}
