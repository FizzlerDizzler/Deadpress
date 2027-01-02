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
  type LivingSlugInstance,
  type PatternDef,
  type PatternId,
  type PressCell,
  type PressCol,
  type PressColumnCells,
  type PressGrid,
  type PressRow,
  type PullResult,
  type ScoringPatternHit,
  type TriggeredEffectLog,
} from '../contracts/types';
import {
  BOLT_GLYPH_ID,
  DAGGER_GLYPH_ID,
  DOUBLE_DAGGER_GLYPH_ID,
  FILLER_GLYPH_ID,
  GLYPH_CATALOG,
  GLYPH_LIST,
  HAZARD_GLYPH_ID,
  MANICULE_GLYPH_ID,
  MAX_CLAMPS,
  PATTERN_LIST,
  getGlyph,
} from './catalog';
import type { SeededRng } from './rng';

export const PRESS_CELL_COUNT = PRESS_COLS * PRESS_ROWS;

export interface PressDecreeModifiers {
  readonly id: string;
  readonly title: string;
  readonly redactedWeightDelta?: number;
  readonly cleanSheetMult?: number;
  readonly redactedWarningFlatPenalty?: number;
  readonly fiveCellPatternMult?: number;
  readonly fourPlusPatternMult?: number;
  readonly glyphBaseDelta?: Readonly<Record<string, number>>;
}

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
  heldColumns?: readonly [boolean, boolean, boolean, boolean, boolean];
  previousGrid?: PressGrid | null;
  leverJamChance?: number;
  glyphBaseBonus?: Readonly<Record<string, number>>;
  hazardWildFor?: GlyphId | null;
  bonusPullsOnBypass?: number;
  /** Functional fingers remaining (0–10). Scales manicule value. */
  fingersRemaining?: number;
  boltPullsGrantedThisCycle?: number;
  boltPullCapPerCycle?: number;
  maxHeldColumns?: number;
  activeDecree?: PressDecreeModifiers | null;
  activeSlugs?: readonly LivingSlugInstance[];
}

export const BOLT_PULL_CAP_PER_CYCLE = 2;
export const DAGGER_PAIR_MULT = 1.6;

export function maniculeStrength(fingersRemaining: number): number {
  const fingers = Math.max(0, Math.min(10, fingersRemaining));
  return fingers / 10;
}

export function maniculeScaledValue(baseValue: number, fingersRemaining: number): number {
  return Math.max(2, Math.round(baseValue * Math.max(0.2, maniculeStrength(fingersRemaining))));
}

export function clampHeldColumns(
  held: readonly boolean[] | undefined,
  maxHeld = MAX_CLAMPS,
): [boolean, boolean, boolean, boolean, boolean] {
  const next: [boolean, boolean, boolean, boolean, boolean] = [false, false, false, false, false];
  let kept = 0;
  const cap = Math.max(0, Math.min(MAX_CLAMPS, maxHeld));
  for (let col = 0; col < 5; col += 1) {
    if (held?.[col] && kept < cap) {
      next[col] = true;
      kept += 1;
    }
  }
  return next;
}

export function countHeld(held: readonly boolean[] | undefined): number {
  return (held ?? []).filter(Boolean).length;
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
  return Array.from({ length: PRESS_COLS }, () => Array<GlyphId>(PRESS_ROWS).fill(FILLER_GLYPH_ID));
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
  heldColumns: readonly boolean[] = [false, false, false, false, false],
): Set<string> {
  const forced = new Set<string>();
  const open = ALL_COORDS.filter((coord) => !heldColumns[coord.col]);
  // Leave open cells unforced so Pressure alone cannot paint a full sheet.
  const stamps = Math.max(0, Math.min(Math.max(0, open.length - 3), Math.floor(pressure)));
  if (stamps === 0) return forced;

  const order = open.map((_, i) => i);
  rng.shuffle(order);
  for (let i = 0; i < stamps; i += 1) {
    const coord = open[order[i]];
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

function isManicule(cell: GlyphId): boolean {
  return cell === MANICULE_GLYPH_ID;
}

function isDaggerFamily(cell: GlyphId): boolean {
  return cell === DAGGER_GLYPH_ID || cell === DOUBLE_DAGGER_GLYPH_ID;
}

function cellCountsAs(
  cell: GlyphId,
  target: GlyphId,
  hazardWildFor: GlyphId | null,
  pairMode: boolean,
): boolean {
  if (cell === target) return true;
  if (isManicule(cell) && target !== HAZARD_GLYPH_ID) return true;
  if (pairMode && isDaggerFamily(cell) && isDaggerFamily(target)) return true;
  if (pairMode && isManicule(cell) && isDaggerFamily(target)) return true;
  return Boolean(hazardWildFor && cell === HAZARD_GLYPH_ID && target === hazardWildFor);
}

function resolveShapeGlyph(
  grid: PressGrid,
  shape: readonly GridCoord[],
  hazardWildFor: GlyphId | null,
): { glyphId: GlyphId; pair: boolean } | null {
  const ids = shape.map((cell) => grid[cell.col][cell.row]);
  const concrete = ids.filter((id) => id !== HAZARD_GLYPH_ID && !isManicule(id));
  const hasDag = concrete.includes(DAGGER_GLYPH_ID);
  const hasDdag = concrete.includes(DOUBLE_DAGGER_GLYPH_ID);
  const onlyDaggers = concrete.length > 0 && concrete.every((id) => isDaggerFamily(id));
  if (onlyDaggers && hasDag && hasDdag) {
    return { glyphId: DAGGER_GLYPH_ID, pair: true };
  }
  if (concrete.length > 0) {
    const target = concrete[0];
    if (concrete.every((id) => id === target)) return { glyphId: target, pair: false };
    return null;
  }
  if (ids.every((id) => isManicule(id) || id === HAZARD_GLYPH_ID) && ids.some(isManicule)) {
    return { glyphId: MANICULE_GLYPH_ID, pair: false };
  }
  if (hazardWildFor && ids.every((id) => id === HAZARD_GLYPH_ID)) {
    return { glyphId: hazardWildFor, pair: false };
  }
  return null;
}

function shapeMatchesWild(
  grid: PressGrid,
  shape: readonly GridCoord[],
  glyphId: GlyphId,
  hazardWildFor: GlyphId | null,
  pairMode: boolean,
): boolean {
  return shape.every((cell) =>
    cellCountsAs(grid[cell.col][cell.row], glyphId, hazardWildFor, pairMode),
  );
}

export function detectPatternHits(
  grid: PressGrid,
  options: {
    pullIndex: number;
    editionMult?: number;
    glyphMult?: number;
    glyphs?: Readonly<Record<string, GlyphDef>>;
    patterns?: readonly PatternDef[];
    glyphBaseBonus?: Readonly<Record<string, number>>;
    hazardWildFor?: GlyphId | null;
    fingersRemaining?: number;
    activeDecree?: PressDecreeModifiers | null;
  },
): ScoringPatternHit[] {
  const editionMult = options.editionMult ?? 1;
  const glyphMult = options.glyphMult ?? 1;
  const glyphs = options.glyphs ?? GLYPH_CATALOG;
  const patterns = [...(options.patterns ?? PATTERN_LIST)].sort(
    (a, b) => a.cascadeOrder - b.cascadeOrder,
  );
  const glyphBaseBonus = options.glyphBaseBonus ?? {};
  const hazardWildFor = options.hazardWildFor ?? null;
  const fingersRemaining = options.fingersRemaining ?? 10;
  const activeDecree = options.activeDecree ?? null;
  const decreeGlyphDelta = activeDecree?.glyphBaseDelta;

  const hits: ScoringPatternHit[] = [];
  let idx = 0;
  for (const pattern of patterns) {
    const effectivePatternMult = activeDecree
      ? pattern.multiplier *
        (pattern.cellCount === 5 ? (activeDecree.fiveCellPatternMult ?? 1) : 1) *
        (pattern.cellCount >= 4 ? (activeDecree.fourPlusPatternMult ?? 1) : 1)
      : pattern.multiplier;
    for (const shape of pattern.shapes) {
      const resolved = resolveShapeGlyph(grid, shape, hazardWildFor);
      if (!resolved) continue;
      const target = resolved.glyphId;
      if (!shapeMatchesWild(grid, shape, target, hazardWildFor, resolved.pair)) continue;
      const def = glyphs[target] ?? getGlyph(target);
      let baseValue =
        def.baseValue + (glyphBaseBonus[target] ?? 0) + (decreeGlyphDelta?.[target] ?? 0);
      if (decreeGlyphDelta && target !== HAZARD_GLYPH_ID && def.kind !== 'hazard') {
        baseValue = Math.max(1, baseValue);
      }
      if (target === MANICULE_GLYPH_ID) {
        baseValue = maniculeScaledValue(baseValue, fingersRemaining);
      }
      if (resolved.pair) {
        const ddag = glyphs[DOUBLE_DAGGER_GLYPH_ID] ?? getGlyph(DOUBLE_DAGGER_GLYPH_ID);
        const dagBase = decreeGlyphDelta
          ? Math.max(1, def.baseValue + (decreeGlyphDelta[target] ?? 0))
          : def.baseValue;
        const ddagBase = decreeGlyphDelta
          ? Math.max(1, ddag.baseValue + (decreeGlyphDelta[DOUBLE_DAGGER_GLYPH_ID] ?? 0))
          : ddag.baseValue;
        baseValue = Math.round(((dagBase + ddagBase) / 2) * DAGGER_PAIR_MULT);
      }
      const score = Math.round(baseValue * glyphMult * effectivePatternMult * editionMult);
      hits.push({
        hitId: `hit_${options.pullIndex}_${idx}`,
        patternId: pattern.id,
        patternName: pattern.name,
        glyphId: resolved.pair ? DOUBLE_DAGGER_GLYPH_ID : target,
        cells: shape,
        glyphBaseValue: baseValue,
        glyphMult,
        patternMult: effectivePatternMult,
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
      const rawId = grid[earlier[0].col][earlier[0].row];
      const glyphId =
        rawId === MANICULE_GLYPH_ID
          ? earlier.map((c) => grid[c.col][c.row]).find((id) => id !== MANICULE_GLYPH_ID && id !== HAZARD_GLYPH_ID) ??
            MANICULE_GLYPH_ID
          : rawId;
      if (glyphId === HAZARD_GLYPH_ID) continue;
      if (!earlier.every((c) => cellCountsAs(grid[c.col][c.row], glyphId, null, isDaggerFamily(glyphId)))) {
        continue;
      }
      const missing = col5Cells.filter(
        (c) => !cellCountsAs(grid[c.col][c.row], glyphId, null, isDaggerFamily(glyphId)),
      ).length;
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
    glyphBaseBonus?: Readonly<Record<string, number>>;
    hazardWildFor?: GlyphId | null;
    fingersRemaining?: number;
    activeDecree?: PressDecreeModifiers | null;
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

function hitContainsCell(hit: ScoringPatternHit, coord: GridCoord): boolean {
  return hit.cells.some((c) => c.col === coord.col && c.row === coord.row);
}

function hitHasAdjacentCell(hit: ScoringPatternHit, coord: GridCoord): boolean {
  return hit.cells.some(
    (c) => Math.abs(c.col - coord.col) + Math.abs(c.row - coord.row) === 1,
  );
}

function buildCells(
  grid: PressGrid,
  forced: Set<string>,
  heldColumns: readonly boolean[] = [false, false, false, false, false],
  activeSlugs?: readonly LivingSlugInstance[],
): PressCell[] {
  const slugByCoord = new Map<string, LivingSlugInstance['slugId']>();
  if (activeSlugs && activeSlugs.length > 0) {
    for (const slug of activeSlugs) {
      if (slug.cell) {
        slugByCoord.set(`${slug.cell.col},${slug.cell.row}`, slug.slugId);
      }
    }
  }
  const cells: PressCell[] = [];
  for (let col = 0; col < PRESS_COLS; col += 1) {
    for (let row = 0; row < PRESS_ROWS; row += 1) {
      const key = `${col},${row}`;
      const livingSlugId = slugByCoord.get(key);
      cells.push({
        col: col as PressCol,
        row: row as PressRow,
        glyphId: grid[col][row],
        forcedByPressure: forced.has(key),
        lockedByHold: Boolean(heldColumns[col]),
        ...(livingSlugId ? { livingSlugId } : {}),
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
  const activeDecree = options.activeDecree ?? null;
  const activeSlugs = options.activeSlugs ?? [];
  const redactedWeightBonus =
    (options.redactedWeightBonus ?? 0) + (activeDecree?.redactedWeightDelta ?? 0);

  const jamChance = options.leverJamChance ?? 0;
  if (jamChance > 0 && options.rng.next() < jamChance) {
    const held = options.previousGrid;
    const jamGrid =
      held ??
      toPressGrid([
        ['slug_fleuron', 'slug_fleuron', 'slug_fleuron'],
        ['slug_sec', 'slug_sec', 'slug_sec'],
        ['slug_amp', 'slug_amp', 'slug_amp'],
        ['slug_dag', 'slug_dag', 'slug_dag'],
        ['slug_ddag', 'slug_ddag', 'slug_ddag'],
      ]);
    return {
      pullIndex: options.pullIndex,
      seedStep: options.rng.seedStep,
      grid: jamGrid,
      cells: buildCells(jamGrid, new Set(), options.heldColumns, activeSlugs),
      pressureApplied: 0,
      pityValveBonus,
      pressureTargetGlyphId: null,
      nearMissPatterns: [],
      column5SlowRoll: false,
      patternHits: [],
      totalImpressions: 0,
      redactedCount: 0,
      redactedWarning: false,
      triggeredBlackout: false,
      blackoutBypassedByDieId: null,
      impressionsBurned: 0,
      bonusPullsGranted: 0,
      inkCost: 0,
      consecutiveMisses: options.consecutiveMisses,
      consecutiveHits: consecutiveHitsBefore,
      leverJammed: true,
      triggeredEffects: [],
      tickerMessages: [],
    };
  }

  const heldColumns = clampHeldColumns(options.heldColumns, options.maxHeldColumns ?? MAX_CLAMPS);
  const cols = emptyMutableGrid();
  for (let col = 0; col < PRESS_COLS; col += 1) {
    if (heldColumns[col] && options.previousGrid) {
      cols[col] = [
        options.previousGrid[col][0],
        options.previousGrid[col][1],
        options.previousGrid[col][2],
      ];
    } else {
      for (let row = 0; row < PRESS_ROWS; row += 1) {
        cols[col][row] = pickWeightedGlyph(options.rng, glyphs, redactedWeightBonus);
      }
    }
  }

  let pressureTargetGlyphId: GlyphId | null = null;
  let forced = new Set<string>();
  if (pressureApplied > 0) {
    pressureTargetGlyphId = pickWeightedGlyph(options.rng, glyphs, redactedWeightBonus);
    forced = applyPressure(cols, pressureApplied, pressureTargetGlyphId, options.rng, heldColumns);
  }

  if (activeSlugs.length > 0) {
    for (const slug of activeSlugs) {
      if (
        slug.slugId === 'slug_blank_lead' &&
        !slug.angered &&
        slug.cell &&
        !heldColumns[slug.cell.col]
      ) {
        cols[slug.cell.col][slug.cell.row] = MANICULE_GLYPH_ID;
      }
    }
  }

  const grid = toPressGrid(cols);
  const scored = scorePressGrid(grid, {
    pullIndex: options.pullIndex,
    editionMult,
    glyphMult,
    glyphs: glyphMap,
    patterns,
    glyphBaseBonus: options.glyphBaseBonus,
    hazardWildFor: options.hazardWildFor,
    fingersRemaining: options.fingersRemaining,
    activeDecree,
  });

  const bypassed = Boolean(options.blackoutBypassDieId) && scored.triggeredBlackout;
  const wipe = scored.triggeredBlackout && !bypassed;
  const unbanked = options.unbankedImpressions ?? 0;

  let patternHits = scored.patternHits;
  const triggeredEffects: TriggeredEffectLog[] = [];
  let flatSlugBonus = 0;

  if (!wipe && activeSlugs.length > 0) {
    for (const slug of activeSlugs) {
      const slugCell = slug.cell;
      if (!slugCell) continue;
      if (slug.slugId === 'slug_proofreader') {
        const mult = slug.angered ? 0.8 : 1.25;
        let affectedCount = 0;
        patternHits = patternHits.map((hit) => {
          if (hitContainsCell(hit, slugCell)) {
            affectedCount += 1;
            return { ...hit, score: Math.round(hit.score * mult) };
          }
          return hit;
        });
        if (affectedCount > 0) {
          triggeredEffects.push({
            sourceType: 'living_slug',
            sourceId: slug.slugId,
            label: slug.def.name,
            deltaDescription: `x${mult} on ${affectedCount} line(s)`,
          });
        }
        if (
          !slug.angered &&
          slugCell.row === 1 &&
          (grid[slugCell.col][slugCell.row] === 'slug_sec' || affectedCount > 0)
        ) {
          triggeredEffects.push({
            sourceType: 'living_slug',
            sourceId: 'slug_proofreader_center',
            label: `${slug.def.name} (Center Row)`,
            deltaDescription: '+1 Pressure next pull',
          });
        }
      } else if (slug.slugId === 'slug_seditious_amp') {
        if (!slug.angered && patternHits.some((hit) => hitContainsCell(hit, slugCell))) {
          flatSlugBonus += 6;
          triggeredEffects.push({
            sourceType: 'living_slug',
            sourceId: slug.slugId,
            label: slug.def.name,
            deltaDescription: '+6 IMP',
          });
        }
        if (!slug.angered && grid[slugCell.col][slugCell.row] === 'slug_amp') {
          let doubledAny = false;
          patternHits = patternHits.map((hit) => {
            if (hitHasAdjacentCell(hit, slugCell)) {
              doubledAny = true;
              return { ...hit, score: Math.round(hit.score * 2) };
            }
            return hit;
          });
          if (doubledAny) {
            triggeredEffects.push({
              sourceType: 'living_slug',
              sourceId: slug.slugId,
              label: `${slug.def.name} (Adjacent x2)`,
              deltaDescription: 'x2 adjacent glyph score',
            });
          }
        }
      } else if (slug.slugId === 'slug_blank_lead') {
        if (!slug.angered && patternHits.some((hit) => hitContainsCell(hit, slugCell))) {
          flatSlugBonus += 4;
          triggeredEffects.push({
            sourceType: 'living_slug',
            sourceId: slug.slugId,
            label: slug.def.name,
            deltaDescription: '+4 IMP',
          });
        }
      }
    }
  }

  let totalImpressions = wipe ? 0 : Math.max(0, scored.rawImpressions);
  if (!wipe && (activeSlugs.length > 0 || activeDecree)) {
    const adjustedPatternSum = patternHits.reduce((sum, hit) => sum + hit.score, 0);
    totalImpressions = adjustedPatternSum + flatSlugBonus;
    if (activeDecree) {
      const cleanSheetMult = activeDecree.cleanSheetMult ?? 1;
      if (scored.redactedCount === 0 && cleanSheetMult !== 1 && scored.rawImpressions > 0) {
        totalImpressions = Math.round(totalImpressions * cleanSheetMult);
        const pct = Math.round((cleanSheetMult - 1) * 100);
        triggeredEffects.push({
          sourceType: 'etching',
          sourceId: activeDecree.id,
          label: activeDecree.title,
          deltaDescription: `${pct >= 0 ? '+' : ''}${pct}% clean sheet`,
        });
      }
      const warnPenalty = activeDecree.redactedWarningFlatPenalty ?? 0;
      if (scored.redactedWarning && warnPenalty > 0) {
        totalImpressions = Math.max(0, totalImpressions - warnPenalty);
        triggeredEffects.push({
          sourceType: 'etching',
          sourceId: activeDecree.id,
          label: activeDecree.title,
          deltaDescription: `-${warnPenalty} IMP (redacted warning)`,
        });
      }
    }
    totalImpressions = Math.max(0, totalImpressions);
  }

  const impressionsBurned = wipe ? unbanked + scored.rawImpressions : 0;
  const boltCap = options.boltPullCapPerCycle ?? BOLT_PULL_CAP_PER_CYCLE;
  const boltUsed = options.boltPullsGrantedThisCycle ?? 0;
  const boltInWinningLine =
    !wipe &&
    patternHits.some((hit) =>
      hit.cells.some((cell) => grid[cell.col][cell.row] === BOLT_GLYPH_ID),
    );
  const boltPull = boltInWinningLine && boltUsed < boltCap ? 1 : 0;
  const bonusPullsGranted = (bypassed ? (options.bonusPullsOnBypass ?? 0) : 0) + boltPull;

  const hit = patternHits.length > 0;
  const consecutiveMisses = hit ? 0 : options.consecutiveMisses + 1;
  const consecutiveHits = hit ? consecutiveHitsBefore + 1 : 0;
  const nearMissPatterns = detectNearMisses(grid, patterns);
  const column5SlowRoll =
    nearMissPatterns.includes('row_5') || nearMissPatterns.includes('masthead_15');

  return {
    pullIndex: options.pullIndex,
    seedStep: options.rng.seedStep,
    grid,
    cells: buildCells(grid, forced, heldColumns, activeSlugs),
    pressureApplied,
    pityValveBonus,
    pressureTargetGlyphId,
    nearMissPatterns,
    column5SlowRoll,
    patternHits,
    totalImpressions,
    redactedCount: scored.redactedCount,
    redactedWarning: scored.redactedWarning,
    triggeredBlackout: scored.triggeredBlackout,
    blackoutBypassedByDieId: bypassed ? (options.blackoutBypassDieId ?? null) : null,
    impressionsBurned,
    bonusPullsGranted,
    inkCost: options.inkCost ?? 0,
    consecutiveMisses,
    consecutiveHits,
    leverJammed: false,
    triggeredEffects,
    tickerMessages: [],
  };
}
