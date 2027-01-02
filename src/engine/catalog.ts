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
import decreesJson from '../data/decrees.json';
import slugsJson from '../data/slugs.json';
import dispatchJson from '../data/dispatch.json';
import loadoutsJson from '../data/loadouts.json';
import type {
  CensorDecree,
  CycleModeConfig,
  DieDef,
  DieId,
  DispatchNodeType,
  GlyphDef,
  GlyphId,
  LivingSlugDef,
  LivingSlugId,
  PatternDef,
  PressLoadoutDef,
  SlugMood,
} from '../contracts/types';

export const CORE_GLYPH_IDS = [
  'slug_fleuron',
  'slug_sec',
  'slug_amp',
  'slug_dag',
  'slug_ddag',
  'slug_bolt',
  'slug_manicule',
  'slug_sunburst',
  'slug_asterism',
  'hazard_red',
] as const;

export const FILLER_GLYPH_ID: GlyphId = 'slug_fleuron';
export const MANICULE_GLYPH_ID: GlyphId = 'slug_manicule';
export const ASTERISM_GLYPH_ID: GlyphId = 'slug_asterism';
export const BOLT_GLYPH_ID: GlyphId = 'slug_bolt';
export const DAGGER_GLYPH_ID: GlyphId = 'slug_dag';
export const DOUBLE_DAGGER_GLYPH_ID: GlyphId = 'slug_ddag';
export const STARTING_CLAMPS = 2;
export const MAX_CLAMPS = 5;
export const HOLD_HEAT_PER_CLAMP = 0.12;
export const HOLD_JAM_BY_COUNT = [0, 0.08, 0.18, 0.34, 0.55, 0.86] as const;
export const CLAMP_QUOTA_FRACTION = 0.02;

export function holdRefusalReason(clampCount: number): string {
  return `CLAMP LIMIT: ${clampCount}`;
}

export function clampPriceForQuota(quota: number): number {
  return Math.max(2, Math.round(quota * CLAMP_QUOTA_FRACTION));
}

export function holdJamChance(heldCount: number): number {
  const n = Math.max(0, Math.min(5, Math.floor(heldCount)));
  return HOLD_JAM_BY_COUNT[n] ?? 0;
}

/** Typical unheld pull pays about 30 Impressions. A locked full sheet is priced against that. */
export const FULL_SCREEN_REPRINT_TARGET = 34;

export function fullScreenReprintJam(fullScreenScore: number): number {
  if (fullScreenScore <= 0) return holdJamChance(5);
  const jam = 1 - FULL_SCREEN_REPRINT_TARGET / fullScreenScore;
  return Math.min(0.985, Math.max(holdJamChance(5), jam));
}

export function clampReadout(clampsOwned: number, heldCount: number, jamChance = holdJamChance(heldCount)): string {
  const pct = Math.round(jamChance * 100);
  return `CLAMP ${clampsOwned}/${MAX_CLAMPS} — +${pct}% JAM`;
}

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

export const STARTER_DIE_IDS = [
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

export const EXPANSION_DIE_IDS = [
  'boiler_governor',
  'relief_spring',
  'overpressure_manifold',
  'brass_spacer_wedge',
  'galley_proof_roller',
  'rotary_drum',
  'guillotine_shunt',
  'iron_knuckle_block',
  'martyrs_typeblock',
  'censors_prism',
  'smugglers_chase',
  'black_ink_siphon',
] as const;

export const CORE_DIE_IDS = [...STARTER_DIE_IDS, ...EXPANSION_DIE_IDS] as const;

export const CORE_LIVING_SLUG_IDS = [
  'slug_proofreader',
  'slug_seditious_amp',
  'slug_blank_lead',
] as const;

export const ALL_DISPATCH_NODE_TYPES: readonly DispatchNodeType[] = [
  'standard_press',
  'supply_cache',
  'smelter_crucible',
  'shady_slug',
  'editor_directive',
  'overtime_gauntlet',
  'final_override',
] as const;

const SLUG_MOODS: readonly SlugMood[] = ['calm', 'uneasy', 'angered', 'mocking'] as const;

export interface EngineDecreeDef extends CensorDecree {
  readonly minEdition: number;
  readonly redactedWeightDelta: number;
  readonly cleanSheetMult: number;
  readonly redactedWarningFlatPenalty: number;
  readonly fiveCellPatternMult: number;
  readonly fourPlusPatternMult: number;
  readonly extraHoldJamPerClamp: number;
  readonly unheldPressureBonus: number;
  readonly glyphBaseDelta: Readonly<Record<string, number>>;
}

export interface EngineLivingSlugDef extends LivingSlugDef {
  readonly clueId: string;
  readonly speechByMood: Readonly<Record<SlugMood, readonly string[]>>;
  readonly onFingerLostLines: readonly string[];
  readonly onCrucibleHoverLines: readonly string[];
  readonly onGraftedAngerLines: readonly string[];
  readonly onTightCheckLines: readonly string[];
  readonly onLockedRackLines: readonly string[];
}

export interface DispatchRouteTemplate {
  readonly templateId: string;
  readonly lane: 0 | 1 | 2;
  readonly type: DispatchNodeType;
  readonly minEdition: number;
  readonly title: string;
  readonly description: string;
  readonly rewardSummary: string;
  readonly riskSummary?: string;
  readonly stampBonus?: number;
  readonly redactedWeightDelta?: number;
  readonly grantsCrucibleVisit?: boolean;
  readonly grantsLivingSlugId?: LivingSlugId;
  readonly quotaModifier?: number;
}

export interface EnginePressLoadoutDef extends PressLoadoutDef {
  readonly leftFingersLost: number;
  readonly rightFingersLost: number;
  readonly startingStampsDelta: number;
  readonly pressureDelta: number;
  readonly redactedWeightDelta: number;
  readonly startingSlugId: LivingSlugId | null;
  readonly startingDieId: DieId | null;
}

interface DecreeCatalogFile {
  decrees: EngineDecreeDef[];
}

interface LivingSlugCatalogFile {
  slugs: EngineLivingSlugDef[];
}

interface DispatchCatalogFile {
  routes: DispatchRouteTemplate[];
}

interface LoadoutCatalogFile {
  loadouts: EnginePressLoadoutDef[];
}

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
  quotaCurve?: {
    firstQuota: number;
    baseJump: number;
    quadraticDivisor: number;
    swing: number;
    surplusScripDivisor: number;
  };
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
  const archetypeCounts: Record<string, number> = {
    pressure: 0,
    ink_scaling: 0,
    crucible_flesh: 0,
    sabotage: 0,
  };
  for (const id of CORE_DIE_IDS) {
    const def = dies.find((d) => d.id === id);
    assert(def, `missing die ${id}`);
    assert(!seen.has(def.id), `duplicate die ${def.id}`);
    seen.add(def.id);
    assert(typeof def.id === 'string' && def.id.length > 0, `${id} id`);
    assert(typeof def.name === 'string' && def.name.length > 0, `${id} name`);
    assert(typeof def.description === 'string' && def.description.length > 0, `${id} description`);
    assert(Number.isFinite(def.stampCost) && def.stampCost > 0, `${id} stampCost`);
    assert(
      def.coreEtching &&
        typeof def.coreEtching.effectKey === 'string' &&
        def.coreEtching.effectKey.length > 0,
      `${id} etching`,
    );
    assert(
      Object.prototype.hasOwnProperty.call(archetypeCounts, def.archetype),
      `${id} archetype ${def.archetype}`,
    );
    archetypeCounts[def.archetype] = (archetypeCounts[def.archetype] ?? 0) + 1;
  }
  for (const [archetype, count] of Object.entries(archetypeCounts)) {
    assert(count === 6, `expected 6 dies for archetype ${archetype}, got ${count}`);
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

export function validateDecreeCatalog(decrees: readonly EngineDecreeDef[]): void {
  assert(decrees.length > 0, 'need at least 1 decree');
  const seen = new Set<string>();
  for (const def of decrees) {
    assert(typeof def.id === 'string' && def.id.length > 0, 'decree id');
    assert(!seen.has(def.id), `duplicate decree ${def.id}`);
    seen.add(def.id);
    assert(typeof def.title === 'string' && def.title.length > 0, `${def.id} title`);
    assert(typeof def.ruleSummary === 'string' && def.ruleSummary.length > 0, `${def.id} ruleSummary`);
    assert(
      def.severity === 'advisory' || def.severity === 'strict' || def.severity === 'lethal',
      `${def.id} severity`,
    );
    assert(Number.isInteger(def.minEdition) && def.minEdition >= 1, `${def.id} minEdition`);
    assert(Number.isFinite(def.redactedWeightDelta), `${def.id} redactedWeightDelta`);
    assert(Number.isFinite(def.cleanSheetMult) && def.cleanSheetMult > 0, `${def.id} cleanSheetMult`);
    assert(
      Number.isFinite(def.redactedWarningFlatPenalty) && def.redactedWarningFlatPenalty >= 0,
      `${def.id} redactedWarningFlatPenalty`,
    );
    assert(
      Number.isFinite(def.fiveCellPatternMult) && def.fiveCellPatternMult > 0,
      `${def.id} fiveCellPatternMult`,
    );
    assert(
      Number.isFinite(def.fourPlusPatternMult) && def.fourPlusPatternMult > 0,
      `${def.id} fourPlusPatternMult`,
    );
    assert(
      Number.isFinite(def.extraHoldJamPerClamp) && def.extraHoldJamPerClamp >= 0,
      `${def.id} extraHoldJamPerClamp`,
    );
    assert(Number.isFinite(def.unheldPressureBonus), `${def.id} unheldPressureBonus`);
    assert(def.glyphBaseDelta && typeof def.glyphBaseDelta === 'object', `${def.id} glyphBaseDelta`);
    for (const [glyphId, delta] of Object.entries(def.glyphBaseDelta)) {
      assert(typeof glyphId === 'string' && glyphId.length > 0, `${def.id} glyphBaseDelta key`);
      assert(Number.isFinite(delta), `${def.id} glyphBaseDelta.${glyphId}`);
    }
  }
}

export function validateLivingSlugCatalog(slugs: readonly EngineLivingSlugDef[]): void {
  assert(slugs.length >= CORE_LIVING_SLUG_IDS.length, `expected at least ${CORE_LIVING_SLUG_IDS.length} living slugs`);
  const seen = new Set<string>();
  for (const def of slugs) {
    assert(typeof def.id === 'string' && def.id.length > 0, 'slug id');
    assert(!seen.has(def.id), `duplicate slug ${def.id}`);
    seen.add(def.id);
    assert(typeof def.glyphId === 'string' && def.glyphId.length > 0, `${def.id} glyphId`);
    assert(typeof def.clueId === 'string' && def.clueId.length > 0, `${def.id} clueId`);
    assert(typeof def.name === 'string' && def.name.length > 0, `${def.id} name`);
    assert(typeof def.temperament === 'string' && def.temperament.length > 0, `${def.id} temperament`);
    assert(typeof def.effectDescription === 'string' && def.effectDescription.length > 0, `${def.id} effectDescription`);
    assert(
      typeof def.angeredEffectDescription === 'string' && def.angeredEffectDescription.length > 0,
      `${def.id} angeredEffectDescription`,
    );
    assert(Number.isFinite(def.baseWeight) && def.baseWeight > 0, `${def.id} baseWeight`);
    assert(Number.isFinite(def.baseValue) && def.baseValue >= 0, `${def.id} baseValue`);
    assert(def.speechByMood && typeof def.speechByMood === 'object', `${def.id} speechByMood`);
    for (const mood of SLUG_MOODS) {
      const lines = def.speechByMood[mood];
      assert(Array.isArray(lines) && lines.length >= 2, `${def.id} speechByMood.${mood}`);
      for (const line of lines) {
        assert(typeof line === 'string' && line.length > 0, `${def.id} speechByMood.${mood} line`);
      }
    }
    const reactiveLineKeys = [
      'onFingerLostLines',
      'onCrucibleHoverLines',
      'onGraftedAngerLines',
      'onTightCheckLines',
      'onLockedRackLines',
    ] as const;
    for (const key of reactiveLineKeys) {
      const lines = def[key];
      assert(Array.isArray(lines) && lines.length >= 2, `${def.id} ${key}`);
      for (const line of lines) {
        assert(typeof line === 'string' && line.length > 0, `${def.id} ${key} line`);
      }
    }
  }
  for (const id of CORE_LIVING_SLUG_IDS) {
    assert(seen.has(id), `missing living slug ${id}`);
  }
}

export function validateDispatchCatalog(routes: readonly DispatchRouteTemplate[]): void {
  assert(routes.length > 0, 'need at least 1 dispatch route');
  const seen = new Set<string>();
  const seenTypes = new Set<DispatchNodeType>();
  const earlyByLane = new Set<number>();
  for (const route of routes) {
    assert(typeof route.templateId === 'string' && route.templateId.length > 0, 'route templateId');
    assert(!seen.has(route.templateId), `duplicate route ${route.templateId}`);
    seen.add(route.templateId);
    assert(route.lane === 0 || route.lane === 1 || route.lane === 2, `${route.templateId} lane`);
    assert(ALL_DISPATCH_NODE_TYPES.includes(route.type), `${route.templateId} type`);
    seenTypes.add(route.type);
    assert(Number.isInteger(route.minEdition) && route.minEdition >= 1, `${route.templateId} minEdition`);
    if (route.minEdition <= 2) {
      earlyByLane.add(route.lane);
    }
    assert(typeof route.title === 'string' && route.title.length > 0, `${route.templateId} title`);
    assert(typeof route.description === 'string' && route.description.length > 0, `${route.templateId} description`);
    assert(typeof route.rewardSummary === 'string' && route.rewardSummary.length > 0, `${route.templateId} rewardSummary`);
    const combined = `${route.title} ${route.description} ${route.rewardSummary} ${route.riskSummary ?? ''}`.toLowerCase();
    assert(!combined.includes('sprint 3') && !combined.includes('stub'), `${route.templateId} placeholder text`);
    if (route.stampBonus !== undefined) {
      assert(Number.isFinite(route.stampBonus), `${route.templateId} stampBonus`);
    }
    if (route.redactedWeightDelta !== undefined) {
      assert(Number.isFinite(route.redactedWeightDelta), `${route.templateId} redactedWeightDelta`);
    }
    if (route.quotaModifier !== undefined) {
      assert(Number.isFinite(route.quotaModifier) && route.quotaModifier > 0, `${route.templateId} quotaModifier`);
    }
  }
  for (const type of ALL_DISPATCH_NODE_TYPES) {
    assert(seenTypes.has(type), `missing dispatch node type ${type}`);
  }
  for (const lane of [0, 1, 2] as const) {
    assert(earlyByLane.has(lane), `lane ${lane} needs at least one route with minEdition <= 2`);
  }
}

export function validateLoadoutCatalog(loadouts: readonly EnginePressLoadoutDef[]): void {
  assert(loadouts.length > 0, 'need at least 1 loadout');
  const seen = new Set<string>();
  for (const def of loadouts) {
    assert(typeof def.id === 'string' && def.id.length > 0, 'loadout id');
    assert(!seen.has(def.id), `duplicate loadout ${def.id}`);
    seen.add(def.id);
    assert(typeof def.name === 'string' && def.name.length > 0, `${def.id} name`);
    assert(typeof def.tagline === 'string' && def.tagline.length > 0, `${def.id} tagline`);
    assert(typeof def.modifierSummary === 'string' && def.modifierSummary.length > 0, `${def.id} modifierSummary`);
    assert(
      Number.isInteger(def.leftFingersLost) && def.leftFingersLost >= 0 && def.leftFingersLost <= 5,
      `${def.id} leftFingersLost`,
    );
    assert(
      Number.isInteger(def.rightFingersLost) && def.rightFingersLost >= 0 && def.rightFingersLost <= 5,
      `${def.id} rightFingersLost`,
    );
    assert(
      def.startingFingers === 10 - def.leftFingersLost - def.rightFingersLost,
      `${def.id} startingFingers mismatch`,
    );
    assert(
      Number.isInteger(def.startingClamps) && def.startingClamps >= 1 && def.startingClamps <= MAX_CLAMPS,
      `${def.id} startingClamps`,
    );
    assert(Number.isFinite(def.startingStampsDelta), `${def.id} startingStampsDelta`);
    assert(Number.isFinite(def.pressureDelta), `${def.id} pressureDelta`);
    assert(Number.isFinite(def.redactedWeightDelta), `${def.id} redactedWeightDelta`);
    assert(def.startingSlugId === null || typeof def.startingSlugId === 'string', `${def.id} startingSlugId`);
    assert(def.startingDieId === null || typeof def.startingDieId === 'string', `${def.id} startingDieId`);
    assert(typeof def.unlocked === 'boolean', `${def.id} unlocked`);
  }
}

const glyphFile = glyphsJson as GlyphCatalogFile;
const patternFile = patternsJson as PatternCatalogFile;
const dieFile = diesJson as unknown as DieCatalogFile;
const quotaFile = quotasJson as unknown as QuotaCatalogFile;
const decreeFile = decreesJson as unknown as DecreeCatalogFile;
const livingSlugFile = slugsJson as unknown as LivingSlugCatalogFile;
const dispatchFile = dispatchJson as unknown as DispatchCatalogFile;
const loadoutFile = loadoutsJson as unknown as LoadoutCatalogFile;

validateGlyphCatalog(glyphFile.glyphs);
validatePatternCatalog(patternFile.patterns);
validateDieCatalog(dieFile.dies);
validateQuotaCatalog(quotaFile);
validateDecreeCatalog(decreeFile.decrees);
validateLivingSlugCatalog(livingSlugFile.slugs);
validateDispatchCatalog(dispatchFile.routes);
validateLoadoutCatalog(loadoutFile.loadouts);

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

export const DECREE_LIST: readonly EngineDecreeDef[] = decreeFile.decrees;
export const DECREE_CATALOG: Readonly<Record<string, EngineDecreeDef>> = Object.fromEntries(
  DECREE_LIST.map((d) => [d.id, d]),
);

export const LIVING_SLUG_LIST: readonly EngineLivingSlugDef[] = livingSlugFile.slugs;
export const LIVING_SLUG_CATALOG: Readonly<Record<string, EngineLivingSlugDef>> = Object.fromEntries(
  LIVING_SLUG_LIST.map((s) => [s.id, s]),
);

export const DISPATCH_ROUTE_LIST: readonly DispatchRouteTemplate[] = dispatchFile.routes;

export const PRESS_LOADOUT_LIST: readonly EnginePressLoadoutDef[] = loadoutFile.loadouts;
export const PRESS_LOADOUT_CATALOG: Readonly<Record<string, EnginePressLoadoutDef>> = Object.fromEntries(
  PRESS_LOADOUT_LIST.map((l) => [l.id, l]),
);

// Cross-catalog reference checks
for (const slug of LIVING_SLUG_LIST) {
  assert(Boolean(GLYPH_CATALOG[slug.glyphId]), `slug ${slug.id} references unknown glyph ${slug.glyphId}`);
}
for (const route of DISPATCH_ROUTE_LIST) {
  if (route.grantsLivingSlugId) {
    assert(
      Boolean(LIVING_SLUG_CATALOG[route.grantsLivingSlugId]),
      `route ${route.templateId} references unknown slug ${route.grantsLivingSlugId}`,
    );
  }
}
for (const loadout of PRESS_LOADOUT_LIST) {
  if (loadout.startingSlugId) {
    assert(
      Boolean(LIVING_SLUG_CATALOG[loadout.startingSlugId]),
      `loadout ${loadout.id} references unknown slug ${loadout.startingSlugId}`,
    );
  }
  if (loadout.startingDieId) {
    assert(
      Boolean(DIE_CATALOG[loadout.startingDieId]),
      `loadout ${loadout.id} references unknown die ${loadout.startingDieId}`,
    );
  }
}

export interface TickerCatalog {
  run_start: string[];
  near_miss: string[];
  jam: string[];
  big_hit: string[];
  finger_lost: string[];
  quota_barely: string[];
  shop_buy: string[];
  manicule_hit: string[];
  asterism_jackpot: string[];
  hold_refused: string[];
  quota_reveal: string[];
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
  censor_decree: string[];
  slug_mutated: string[];
  dispatch_route: string[];
  loadout_selected: string[];
  extra_pulls_buy: string[];
  breaker_short: string[];
  breaker_solved: string[];
  true_override_win: string[];
  shift_survived_trapped: string[];
  slug_grafted: string[];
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
  brassClamp?: { id: string; name: string; description: string; quotaFraction: number };
  extraPulls?: {
    id: string;
    name: string;
    description: string;
    inkCost: number;
    bonusPulls: number;
  };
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
