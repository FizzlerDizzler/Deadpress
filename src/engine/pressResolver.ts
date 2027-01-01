/**
 * 5×3 Brass Linotype Press resolver.
 * Pure TypeScript: weighted roll, Pressure, Hidden Pity Valve,
 * overlapping pattern scoring, and Redacted Bar Blackout detection.
 */

import {
  PRESS_COLS,
  PRESS_ROWS,
  type DieId,
  type GlyphDef,
  type GlyphId,
  type GridCoord,
  type PatternDef,
  type PatternId,
  type PressCell,
  type PressCol,
  type PressColumnCells,
  type PressGrid,
  type PressRow,
  type PullResult,
  type ScoringPatternHit,
} from '../contracts/types';
import { GLYPH_CATALOG, GLYPH_LIST, HAZARD_GLYPH_ID, PATTERN_LIST, getGlyph } from './catalog';
import type { SeededRng } from './rng';

export const PRESS_CELL_COUNT = PRESS_COLS * PRESS_ROWS;

export interface ResolvePressPullOptions {
  rng: SeededRng;
  pullIndex: number;
  /** Readable Pressure before the Hidden Pity Valve. */
  pressure: number;
  /** Consecutive dead pulls before this pull. */
  consecutiveMisses: number;
  consecutiveHits?: number;
  editionMult?: number;
  glyphMult?: number;
  /** Unbanked Impressions already sitting in the current cycle. */
  unbankedImpressions?: number;
  /**
   * When set, a 3+ Redacted Bar Blackout is detected but does not wipe.
   * Sprint 2 Bypass Fuse / Sabotage Dies plug in here.
   */
  blackoutBypassDieId?: DieId | null;
  inkCost?: number;
  redactedWeightBonus?: number;
  glyphs?: readonly GlyphDef[];
  patterns?: readonly PatternDef[];
}

export interface ScoredSheet {
  patternHits: ScoringPatternHit[];
  rawImpressions: number;
  redactedCount: number;
  redactedWarning: boolean;
  triggeredBlackout: boolean;
}

const ALL_COORDS: GridCoord[] = [];
for (let col = 0; col < PRESS_COLS; col += 1) {
  for (let row = 0; row < PRESS_ROWS; row += 1) {
    ALL_COORDS.push({ col: col as PressCol, row: row as PressRow });
  }
}

/** Pity Pressure applied on this pull, given misses before it. */
export function computePityBonus(consecutiveMisses: number): number {
  if (consecutiveMisses < 3) return 0;
  return 3 + (consecutiveMisses - 3);
}

export function glyphWeight(def: GlyphDef, redactedWeightBonus = 0): number {
  const bonus = def.kind === 'hazard' ? redactedWeightBonus : 0;
  return Math.max(0, def.baseWeight + bonus);
}

export function pickWeightedGlyph(
  rng: SeededRng,
  glyphs: readonly GlyphDef[] = GLYPH_LIST,
  redactedWeightBonus = 0,
): GlyphId {
  let total = 0;
  const weights = glyphs.map((def) => {
    const w = glyphWeight(def, redactedWeightBonus);
    total += w;
    return w;
  });
  if (total <= 0) {
    throw new Error('Glyph pool has no positive weight');
  }
  let roll = rng.next() * total;
  for (let i = 0; i < glyphs.length; i += 1) {
    roll -= weights[i];
    if (roll <= 0) return glyphs[i].id;
  }
  return glyphs[glyphs.length - 1].id;
}

export function emptyMutableGrid(): GlyphId[][] {
  return Array.from({ length: PRESS_COLS }, () => Array<GlyphId>(PRESS_ROWS).fill('slug_dot'));
}

export function toPressGrid(cols: GlyphId[][]): PressGrid {
  return [
    cols[0] as unknown as PressColumnCells,
    cols[1] as unknown as PressColumnCells,
    cols[2] as unknown as PressColumnCells,
    cols[3] as unknown as PressColumnCells,
    cols[4] as unknown as PressColumnCells,
  ];
}

export function rollIndependentGrid(
  rng: SeededRng,
  glyphs: readonly GlyphDef[] = GLYPH_LIST,
  redactedWeightBonus = 0,
): GlyphId[][] {
  const cols = emptyMutableGrid();
  for (let col = 0; col < PRESS_COLS; col += 1) {
    for (let row = 0; row < PRESS_ROWS; row += 1) {
      cols[col][row] = pickWeightedGlyph(rng, glyphs, redactedWeightBonus);
    }
  }
  return cols;
}

export function applyPressure(
  cols: GlyphId[][],
  pressure: number,
  targetGlyphId: GlyphId,
  rng: SeededRng,
): Set<string> {
  const forced = new Set<string>();
  const stamps = Math.max(0, Math.min(PRESS_CELL_COUNT, Math.floor(pressure)));
  if (stamps === 0) return forced;

  const order = ALL_COORDS.map((_, i) => i);
  rng.shuffle(order);
  for (let i = 0; i < stamps; i += 1) {
    const coord = ALL_COORDS[order[i]];
    cols[coord.col][coord.row] = targetGlyphId;
    forced.add(`${coord.col},${coord.row}`);
  }
  return forced;
}

export function countGlyph(grid: PressGrid, glyphId: GlyphId): number {
  let n = 0;
  for (let col = 0; col < PRESS_COLS; col += 1) {
    for (let row = 0; row < PRESS_ROWS; row += 1) {
      if (grid[col][row] === glyphId) n += 1;
    }
  }
  return n;
}

function shapeMatches(grid: PressGrid, shape: readonly GridCoord[], glyphId: GlyphId): boolean {
  return shape.every((cell) => grid[cell.col][cell.row] === glyphId);
}

export function detectPatternHits(
  grid: PressGrid,
  options: {
    pullIndex: number;
    editionMult?: number;
    glyphMult?: number;
    glyphs?: Readonly<Record<string, GlyphDef>>;
    patterns?: readonly PatternDef[];
  },
): ScoringPatternHit[] {
  const editionMult = options.editionMult ?? 1;
  const glyphMult = options.glyphMult ?? 1;
  const glyphs = options.glyphs ?? GLYPH_CATALOG;
  const patterns = [...(options.patterns ?? PATTERN_LIST)].sort(
    (a, b) => a.cascadeOrder - b.cascadeOrder,
  );

  const hits: ScoringPatternHit[] = [];
  let idx = 0;
  for (const pattern of patterns) {
    for (const shape of pattern.shapes) {
      const first = grid[shape[0].col][shape[0].row];
      if (first === HAZARD_GLYPH_ID) continue;
      if (!shapeMatches(grid, shape, first)) continue;
      const def = glyphs[first] ?? getGlyph(first);
      const score = Math.round(def.baseValue * glyphMult * pattern.multiplier * editionMult);
      hits.push({
        hitId: `hit_${options.pullIndex}_${idx}`,
        patternId: pattern.id,
        patternName: pattern.name,
        glyphId: first,
        cells: shape,
        glyphBaseValue: def.baseValue,
        glyphMult,
        patternMult: pattern.multiplier,
        editionMult,
        score,
      });
      idx += 1;
    }
  }
  return hits;
}

export function detectNearMisses(
  grid: PressGrid,
  patterns: readonly PatternDef[] = PATTERN_LIST,
): PatternId[] {
  const near = new Set<PatternId>();
  for (const pattern of patterns) {
    for (const shape of pattern.shapes) {
      const col5Cells = shape.filter((c) => c.col === 4);
      const earlier = shape.filter((c) => c.col !== 4);
      if (col5Cells.length === 0 || earlier.length === 0) continue;
      const glyphId = grid[earlier[0].col][earlier[0].row];
      if (glyphId === HAZARD_GLYPH_ID) continue;
      if (!earlier.every((c) => grid[c.col][c.row] === glyphId)) continue;
      const missing = col5Cells.filter((c) => grid[c.col][c.row] !== glyphId).length;
      // Slow-roll whenever Columns 1–4 already line up. Column 5 may complete
      // the pattern (missing 0) or miss by one cell — never telegraph a miss.
      if (missing <= 1) {
        near.add(pattern.id);
      }
    }
  }
  return [...near];
}

export function scorePressGrid(
  grid: PressGrid,
  options: {
    pullIndex: number;
    editionMult?: number;
    glyphMult?: number;
    glyphs?: Readonly<Record<string, GlyphDef>>;
    patterns?: readonly PatternDef[];
  },
): ScoredSheet {
  const patternHits = detectPatternHits(grid, options);
  const rawImpressions = patternHits.reduce((sum, hit) => sum + hit.score, 0);
  let redactedCount = 0;
  for (let col = 0; col < PRESS_COLS; col += 1) {
    for (let row = 0; row < PRESS_ROWS; row += 1) {
      if (grid[col][row] === HAZARD_GLYPH_ID) redactedCount += 1;
    }
  }
  return {
    patternHits,
    rawImpressions,
    redactedCount,
    redactedWarning: redactedCount > 0 && redactedCount < 3,
    triggeredBlackout: redactedCount >= 3,
  };
}

function buildCells(grid: PressGrid, forced: Set<string>): PressCell[] {
  const cells: PressCell[] = [];
  for (let col = 0; col < PRESS_COLS; col += 1) {
    for (let row = 0; row < PRESS_ROWS; row += 1) {
      cells.push({
        col: col as PressCol,
        row: row as PressRow,
        glyphId: grid[col][row],
        forcedByPressure: forced.has(`${col},${row}`),
        lockedByHold: false,
      });
    }
  }
  return cells;
}

export function resolvePressPull(options: ResolvePressPullOptions): PullResult {
  const glyphs = options.glyphs ?? GLYPH_LIST;
  const patterns = options.patterns ?? PATTERN_LIST;
  const glyphMap: Record<string, GlyphDef> = Object.fromEntries(glyphs.map((g) => [g.id, g]));
  const editionMult = options.editionMult ?? 1;
  const glyphMult = options.glyphMult ?? 1;
  const consecutiveHitsBefore = options.consecutiveHits ?? 0;
  const pityValveBonus = computePityBonus(options.consecutiveMisses);
  const pressureApplied = Math.max(0, options.pressure) + pityValveBonus;
  const redactedWeightBonus = options.redactedWeightBonus ?? 0;

  const cols = rollIndependentGrid(options.rng, glyphs, redactedWeightBonus);

  let pressureTargetGlyphId: GlyphId | null = null;
  let forced = new Set<string>();
  if (pressureApplied > 0) {
    pressureTargetGlyphId = pickWeightedGlyph(options.rng, glyphs, redactedWeightBonus);
    forced = applyPressure(cols, pressureApplied, pressureTargetGlyphId, options.rng);
  }

  const grid = toPressGrid(cols);
  const scored = scorePressGrid(grid, {
    pullIndex: options.pullIndex,
    editionMult,
    glyphMult,
    glyphs: glyphMap,
    patterns,
  });

  const bypassed = Boolean(options.blackoutBypassDieId) && scored.triggeredBlackout;
  const wipe = scored.triggeredBlackout && !bypassed;
  const unbanked = options.unbankedImpressions ?? 0;
  const totalImpressions = wipe ? 0 : scored.rawImpressions;
  const impressionsBurned = wipe ? unbanked + scored.rawImpressions : 0;

  const hit = scored.patternHits.length > 0;
  const consecutiveMisses = hit ? 0 : options.consecutiveMisses + 1;
  const consecutiveHits = hit ? consecutiveHitsBefore + 1 : 0;
  const nearMissPatterns = detectNearMisses(grid, patterns);
  const column5SlowRoll =
    nearMissPatterns.includes('row_5') || nearMissPatterns.includes('masthead_15');

  return {
    pullIndex: options.pullIndex,
    seedStep: options.rng.seedStep,
    grid,
    cells: buildCells(grid, forced),
    pressureApplied,
    pityValveBonus,
    pressureTargetGlyphId,
    nearMissPatterns,
    column5SlowRoll,
    patternHits: scored.patternHits,
    totalImpressions,
    redactedCount: scored.redactedCount,
    redactedWarning: scored.redactedWarning,
    triggeredBlackout: scored.triggeredBlackout,
    blackoutBypassedByDieId: bypassed ? (options.blackoutBypassDieId ?? null) : null,
    impressionsBurned,
    bonusPullsGranted: 0,
    inkCost: options.inkCost ?? 0,
    consecutiveMisses,
    consecutiveHits,
    leverJammed: false,
    triggeredEffects: [],
    tickerMessages: [],
  };
}
