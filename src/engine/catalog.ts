/**
 * Loads and validates Sprint 1 JSON catalogs.
 * Pure TypeScript — no DOM / Pixi / Web Audio.
 */

import glyphsJson from '../data/glyphs.json';
import patternsJson from '../data/patterns.json';
import diesJson from '../data/dies.json';
import quotasJson from '../data/quotas.json';
import tickerJson from '../data/ticker.json';
import shopJson from '../data/shop.json';
import type {
  CycleModeConfig,
  DieDef,
  GlyphDef,
  GlyphId,
  PatternDef,
} from '../contracts/types';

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

export const CORE_DIE_IDS = [
  'brass_caliper',
  'steam_regulator',
  'heavy_flywheel',
  'double_strike_roller',
  'lead_type_case',
  'halftone_screen',
  'slag_ladle',
  'hot_mold',
  'tourniquet_clamp',
  'censors_razor',
  'bypass_fuse',
  'underground_pamphlet',
] as const;

interface GlyphCatalogFile {
  glyphs: GlyphDef[];
}

interface PatternCatalogFile {
  patterns: PatternDef[];
}

interface DieCatalogFile {
  dies: DieDef[];
}

export interface QuotaEditionDef {
  editionNumber: number;
  editionTitle: string;
  finalQuota: number;
}

export interface QuotaCatalogFile {
  defaultPressure: number;
  startingImpressions: number;
  startingStamps: number;
  jamRuleset?: boolean;
  totalEditions: number;
  proofCheckCycle1Ratio: number;
  proofCheckCycle2Ratio: number;
  cycle3MissPenaltyFingers: number;
  overtimeAllowed: boolean;
  overtimePulls: number;
  maxPullsPerRun: number;
  maxTriggerSteps: number;
  modes: CycleModeConfig[];
  editions: QuotaEditionDef[];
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

export function validateDieCatalog(dies: readonly DieDef[]): void {
  assert(dies.length === CORE_DIE_IDS.length, `expected ${CORE_DIE_IDS.length} dies`);
  const seen = new Set<string>();
  for (const id of CORE_DIE_IDS) {
    const def = dies.find((d) => d.id === id);
    assert(def, `missing die ${id}`);
    assert(!seen.has(def.id), `duplicate die ${def.id}`);
    seen.add(def.id);
    assert(typeof def.name === 'string' && def.name.length > 0, `${id} name`);
    assert(typeof def.description === 'string' && def.description.length > 0, `${id} description`);
    assert(Number.isFinite(def.stampCost) && def.stampCost > 0, `${id} stampCost`);
    assert(def.coreEtching && typeof def.coreEtching.effectKey === 'string', `${id} etching`);
  }
}

export function validateQuotaCatalog(quotas: QuotaCatalogFile): void {
  assert(quotas.proofCheckCycle1Ratio === 0.25, 'cycle 1 proof check must be 25%');
  assert(quotas.proofCheckCycle2Ratio === 0.6, 'cycle 2 proof check must be 60%');
  assert(quotas.editions.length >= 3, 'need at least 3 edition quotas');
  assert(quotas.modes.some((m) => m.mode === 'full_press' && m.pulls >= 4 && m.stampReward === 1), 'full press');
  assert(
    quotas.modes.some((m) => m.mode === 'short_edition' && m.pulls >= 3 && m.stampReward === 3),
    'short edition',
  );
  for (const edition of quotas.editions) {
    assert(edition.finalQuota > 0, `edition ${edition.editionNumber} quota`);
  }
}

const glyphFile = glyphsJson as GlyphCatalogFile;
const patternFile = patternsJson as PatternCatalogFile;
const dieFile = diesJson as unknown as DieCatalogFile;
const quotaFile = quotasJson as unknown as QuotaCatalogFile;

validateGlyphCatalog(glyphFile.glyphs);
validatePatternCatalog(patternFile.patterns);
validateDieCatalog(dieFile.dies);
validateQuotaCatalog(quotaFile);

export const GLYPH_LIST: readonly GlyphDef[] = glyphFile.glyphs;
export const PATTERN_LIST: readonly PatternDef[] = patternFile.patterns;

export const GLYPH_CATALOG: Readonly<Record<string, GlyphDef>> = Object.fromEntries(
  GLYPH_LIST.map((g) => [g.id, g]),
);

export const PATTERN_CATALOG: Readonly<Record<string, PatternDef>> = Object.fromEntries(
  PATTERN_LIST.map((p) => [p.id, p]),
);

export const DIE_LIST: readonly DieDef[] = dieFile.dies;
export const DIE_CATALOG: Readonly<Record<string, DieDef>> = Object.fromEntries(
  DIE_LIST.map((d) => [d.id, d]),
);
export const QUOTAS: QuotaCatalogFile = quotaFile;

export interface TickerCatalog {
  run_start: string[];
  near_miss: string[];
  jam: string[];
  big_hit: string[];
  finger_lost: string[];
  quota_barely: string[];
  shop_buy: string[];
  editionStart: string[];
  cycleCommit: string[];
  proofWarn: string[];
  proofPass: string[];
  proofFail: string[];
  blackout: string[];
  blackoutBypass: string[];
  fingerLoss: string[];
  gameOver: string[];
  shopOpen: string[];
  shopBuy: string[];
  overtime: string[];
  jamWin: string[];
}

export interface CylinderUpgradeDef {
  id: string;
  name: string;
  description: string;
  stampCost: number;
  effectKey: string;
  amount: number;
}

export interface ShopCatalog {
  offerCount: number;
  restockInkCost: number;
  cylinderUpgrades: CylinderUpgradeDef[];
  bypassFuse: { id: string; name: string; description: string; stampCost: number };
}

export const TICKER: TickerCatalog = tickerJson as TickerCatalog;
export const SHOP: ShopCatalog = shopJson as ShopCatalog;

export function getDie(id: string): DieDef {
  const def = DIE_CATALOG[id];
  if (!def) throw new Error(`Unknown die ${id}`);
  return def;
}

export function getGlyph(id: GlyphId): GlyphDef {
  const def = GLYPH_CATALOG[id];
  if (!def) {
    throw new Error(`Unknown glyph ${id}`);
  }
  return def;
}
