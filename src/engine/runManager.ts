/**
 * Edition / cycle / economy / guillotine / crucible run manager.
 * Implements DeadpressEngine against shared contracts.
 */

import {
  PRESS_COLS,
  PRESS_ROWS,
  type AccessibilitySettings,
  type BunkerPuzzleState,
  type CensorDecree,
  type ColumnGraft,
  type CycleMode,
  type CycleState,
  type DeadpressEngine,
  type DieInstance,
  type DispatchBoardState,
  type DispatchNode,
  type DumbwaiterOffer,
  type DumbwaiterState,
  type EditionQuota,
  type EngineEvents,
  type EtchingDef,
  type GameState,
  type GridCoord,
  type HandSide,
  type LivingSlugId,
  type LivingSlugInstance,
  type PressCol,
  type PressLoadoutId,
  type PressRow,
  type ProofCheck,
  type PullResult,
  type ScoringPatternHit,
  type SlugMood,
  type TriggeredEffectLog,
} from '../contracts/types';
import {
  ASTERISM_GLYPH_ID,
  DECREE_LIST,
  DIE_CATALOG,
  DIE_LIST,
  DISPATCH_ROUTE_LIST,
  GLYPH_CATALOG,
  LIVING_SLUG_CATALOG,
  LIVING_SLUG_LIST,
  MANICULE_GLYPH_ID,
  MAX_CLAMPS,
  PATTERN_CATALOG,
  PRESS_LOADOUT_CATALOG,
  PRESS_LOADOUT_LIST,
  fullScreenReprintJam,
  QUOTAS,
  SHOP,
  STARTING_CLAMPS,
  clampPriceForQuota,
  clampReadout,
  getDie,
  holdJamChance,
  holdRefusalReason,
  type EngineDecreeDef,
  type EngineLivingSlugDef,
  type EnginePressLoadoutDef,
} from './catalog';
import {
  DEFAULT_QUOTA_CURVE,
  rollFirstQuota,
  rollNextQuota,
  surplusScrip,
  type QuotaCurveDef,
} from './quotaCurve';
import { maniculeScaledValue, maniculeStrength } from './pressResolver';
import { makeTickerMessage, pickTickerLine, type TickerPool } from './ticker';
import { composeHeadline } from './headline';
import type {
  EditorTrigger,
  HeadlineReveal,
  JamEngineEvents,
  JamRunSnapshot,
  QuotaRevealEvent,
} from './jamTypes';
import { toContractEditorTrigger } from './jamTypes';
import type { TickerMessage, TickerSpeaker } from '../contracts/types';
import {
  applyBloodInkRate,
  castBrassSplint,
  createHandState,
  severFinger,
} from './handState';
import { resolvePressPull, scorePressGrid } from './pressResolver';
import { createRng, type SeededRng } from './rng';

const DEFAULT_SETTINGS: AccessibilitySettings = {
  crtHalftoneEnabled: true,
  ditherEnabled: true,
  reducedFlashing: false,
  sfxMuted: false,
  masterVolume: 0.65,
};

const REQUIRED_FUSE_ORDER: readonly number[] = [0, 1, 2];

function createPuzzleState(
  initialClueIds: readonly string[] = [],
  restoreCipher = false,
): BunkerPuzzleState {
  return {
    brassPlateOpened: false,
    cipherClueText: restoreCipher
      ? 'CONDUIT ORDER: MAIN BUS A -> PRESS RELAY B -> OVERRIDE C'
      : null,
    discoveredClueIds: [...initialClueIds],
    fuseSlots: [
      { slotIndex: 0, label: 'MAIN BUS A', installedFuseId: null, powered: false },
      { slotIndex: 1, label: 'PRESS RELAY B', installedFuseId: null, powered: false },
      { slotIndex: 2, label: 'OVERRIDE C', installedFuseId: null, powered: false },
    ],
    ownedFuseIds: [],
    breakerSequenceSolved: false,
    archiveDrawers: [
      { drawerId: 'drawer_1', label: 'PROOF LEDGER', locked: false, opened: false },
      { drawerId: 'drawer_2', label: 'EDITOR DIRECTIVES', locked: true, opened: false },
    ],
    hasMasterOverrideKey: false,
    finalOverrideArmed: false,
    fuseActivationOrder: [],
    requiredFuseOrder: [0, 1, 2],
    lastShortCircuit: false,
  };
}

function toContractDecree(def: EngineDecreeDef): CensorDecree {
  return {
    id: def.id,
    title: def.title,
    ruleSummary: def.ruleSummary,
    severity: def.severity,
    ...(def.penaltyTag !== undefined ? { penaltyTag: def.penaltyTag } : {}),
  };
}

function moodTone(mood: SlugMood): TickerMessage['tone'] {
  if (mood === 'angered') return 'danger';
  if (mood === 'uneasy') return 'warning';
  if (mood === 'mocking') return 'whisper';
  return 'neutral';
}

function rollDecree(replayRng: SeededRng, editionNumber: number, previousId?: string): EngineDecreeDef {
  const eligible = DECREE_LIST.filter((d) => d.minEdition <= editionNumber);
  const nonRepeat = previousId ? eligible.filter((d) => d.id !== previousId) : eligible;
  const pool = nonRepeat.length > 0 ? nonRepeat : eligible.length > 0 ? eligible : DECREE_LIST;
  return pool[replayRng.nextInt(pool.length)];
}

function createDispatchBoard(
  edition: number,
  visible: boolean,
  replayRng: SeededRng,
): DispatchBoardState {
  const nodes: DispatchNode[] = ([0, 1, 2] as const).map((lane) => {
    const eligible = DISPATCH_ROUTE_LIST.filter((r) => r.lane === lane && r.minEdition <= edition);
    const fallback = DISPATCH_ROUTE_LIST.filter((r) => r.lane === lane);
    const pool = eligible.length > 0 ? eligible : fallback;
    const template = pool[replayRng.nextInt(pool.length)];
    return {
      id: `node_${edition}_${lane}_${template.templateId}`,
      lane,
      type: template.type,
      title: template.title,
      description: template.description,
      rewardSummary: template.rewardSummary,
      ...(template.riskSummary !== undefined ? { riskSummary: template.riskSummary } : {}),
      ...(template.stampBonus !== undefined ? { stampBonus: template.stampBonus } : {}),
      ...(template.redactedWeightDelta !== undefined
        ? { redactedWeightDelta: template.redactedWeightDelta }
        : {}),
      ...(template.grantsCrucibleVisit !== undefined
        ? { grantsCrucibleVisit: template.grantsCrucibleVisit }
        : {}),
      ...(template.grantsLivingSlugId !== undefined
        ? { grantsLivingSlugId: template.grantsLivingSlugId }
        : {}),
      ...(template.quotaModifier !== undefined ? { quotaModifier: template.quotaModifier } : {}),
      nextNodeIds: [],
      visited: false,
      available: visible,
    };
  });
  return { visible, currentEdition: edition, nodes, selectedNodeId: null };
}

function createExtraPullOffer(sold = false): DumbwaiterOffer | null {
  const cfg = SHOP.extraPulls;
  if (!cfg) return null;
  return {
    offerId: 'offer_extra_pulls',
    kind: 'extra_pulls',
    name: cfg.name,
    description: cfg.description,
    currency: 'ink',
    cost: cfg.inkCost,
    sold,
  };
}

function rollShopOffers(
  rng: SeededRng,
  restocksUsed: number,
  canPurchase: boolean,
  clampOffer?: DumbwaiterOffer | null,
  slugOffer?: DumbwaiterOffer | null,
): DumbwaiterState {
  const pool: DumbwaiterOffer[] = [
    ...DIE_LIST.map((die) => ({
      offerId: `offer_${die.id}`,
      kind: (die.id === 'bypass_fuse' ? 'bypass_fuse' : 'type_die') as DumbwaiterOffer['kind'],
      name: die.name,
      description: die.description,
      currency: 'stamps' as const,
      cost: die.stampCost,
      dieDef: die,
      sold: false,
    })),
    ...SHOP.cylinderUpgrades.map((up) => ({
      offerId: `offer_${up.id}`,
      kind: 'cylinder_upgrade' as const,
      name: up.name,
      description: up.description,
      currency: 'stamps' as const,
      cost: up.stampCost,
      sold: false,
    })),
    {
      offerId: `offer_${SHOP.bypassFuse.id}`,
      kind: 'bypass_fuse',
      name: SHOP.bypassFuse.name,
      description: SHOP.bypassFuse.description,
      currency: 'stamps',
      cost: SHOP.bypassFuse.stampCost,
      dieDef: DIE_CATALOG[SHOP.bypassFuse.id],
      sold: false,
    },
  ];
  const picked: DumbwaiterOffer[] = [];
  const used = new Set<string>();
  let guard = 0;
  while (picked.length < SHOP.offerCount && guard < 40) {
    guard += 1;
    const offer = pool[rng.nextInt(pool.length)];
    if (used.has(offer.offerId)) continue;
    used.add(offer.offerId);
    picked.push(offer);
  }
  if (clampOffer && picked.length > 0) {
    picked[picked.length - 1] = clampOffer;
  }
  if (slugOffer && restocksUsed > 0 && picked.length > 0) {
    const slot = clampOffer && picked.length > 1 ? picked.length - 2 : 0;
    picked[slot] = slugOffer;
  }
  return {
    offers: picked,
    restockInkCost: SHOP.restockInkCost,
    restocksUsedThisEdition: restocksUsed,
    canPurchase,
    extraPullOffer: createExtraPullOffer(false),
  };
}

function cloneEtching(etching: EtchingDef): EtchingDef {
  return { ...etching, params: { ...etching.params } };
}

function instantiateDie(dieId: string, slotIndex: number, seq: number): DieInstance {
  const def = getDie(dieId);
  return {
    instanceId: `die_${seq}_${dieId}`,
    dieId: def.id,
    name: def.name,
    archetype: def.archetype,
    description: def.description,
    iconKey: def.iconKey,
    slotIndex,
    lockedByHandInjury: false,
    etchings: [cloneEtching(def.coreEtching)],
    maxEtchings: 2,
  };
}

function quotaCurve(): QuotaCurveDef {
  return QUOTAS.quotaCurve ?? DEFAULT_QUOTA_CURVE;
}

function makeQuota(
  editionNumber: number,
  finalQuota: number,
  decree?: EngineDecreeDef,
): EditionQuota {
  const row =
    QUOTAS.editions.find((e) => e.editionNumber === editionNumber) ??
    QUOTAS.editions[QUOTAS.editions.length - 1];
  const t1 = Math.round(finalQuota * QUOTAS.proofCheckCycle1Ratio);
  const t2 = Math.round(finalQuota * QUOTAS.proofCheckCycle2Ratio);
  const proofChecks: ProofCheck[] = [
    { cycleNumber: 1, ratio: QUOTAS.proofCheckCycle1Ratio, targetImpressions: t1, passed: false, failed: false, fingerPenaltyOnMiss: 1 },
    { cycleNumber: 2, ratio: QUOTAS.proofCheckCycle2Ratio, targetImpressions: t2, passed: false, failed: false, fingerPenaltyOnMiss: 1 },
    { cycleNumber: 3, ratio: 1, targetImpressions: finalQuota, passed: false, failed: false, fingerPenaltyOnMiss: QUOTAS.cycle3MissPenaltyFingers },
  ];
  return {
    editionNumber,
    editionTitle: row.editionTitle,
    finalQuota,
    proofCheckCycle1Ratio: QUOTAS.proofCheckCycle1Ratio,
    proofCheckCycle2Ratio: QUOTAS.proofCheckCycle2Ratio,
    proofCheckCycle1Target: t1,
    proofCheckCycle2Target: t2,
    proofChecks,
    cycle3MissPenaltyFingers: QUOTAS.cycle3MissPenaltyFingers,
    overtimeAllowed: QUOTAS.overtimeAllowed,
    ...(decree ? { activeDecree: toContractDecree(decree) } : {}),
  };
}

function emptyCycle(quota: EditionQuota): CycleState {
  return {
    editionNumber: quota.editionNumber,
    cycleNumber: 1,
    isOvertime: false,
    selectedMode: 'full_press',
    availableModes: QUOTAS.modes,
    pullsTotal: QUOTAS.modes.find((m) => m.mode === 'full_press')?.pulls ?? 7,
    pullsRemaining: QUOTAS.modes.find((m) => m.mode === 'full_press')?.pulls ?? 7,
    pullsUsed: 0,
    unbankedImpressions: 0,
    bankedImpressions: 0,
    currentCheckpointTarget: quota.proofCheckCycle1Target,
    currentCheckpointPassed: false,
    guillotineArmed: false,
    pendingGuillotineChops: 0,
    heldColumns: [false, false, false, false, false],
    pressure: QUOTAS.defaultPressure,
    pityValvePressure: 0,
    consecutiveMisses: 0,
    consecutiveHits: 0,
    redactedBarWeightBonus: 0,
    crucibleUsedThisEdition: false,
    roomSwivelUnlocked: false,
    pendingBonusPulls: 0,
  };
}

function activeDies(dies: readonly DieInstance[], maxSlots: number): DieInstance[] {
  return dies.map((die, index) => ({
    ...die,
    lockedByHandInjury: index >= maxSlots,
  }));
}

function unlockedDies(dies: readonly DieInstance[]): DieInstance[] {
  return dies.filter((d) => !d.lockedByHandInjury);
}

function activeEtchings(
  allDies: readonly DieInstance[],
  grafts: readonly ColumnGraft[],
  slugs: readonly LivingSlugInstance[],
): Array<{ etching: EtchingDef; grafted: boolean }> {
  const out: Array<{ etching: EtchingDef; grafted: boolean }> = [];
  for (const die of unlockedDies(allDies)) {
    die.etchings.forEach((etching, index) => {
      out.push({ etching, grafted: index > 0 });
    });
  }
  for (const graft of grafts) {
    out.push({ etching: graft.etching, grafted: true });
  }
  for (const slug of slugs) {
    for (const etching of slug.graftedEtchings) {
      out.push({ etching, grafted: true });
    }
  }
  const blankLead = slugs.find((s) => s.slugId === 'slug_blank_lead' && !s.angered);
  const slot1 = allDies[0];
  if (blankLead && slot1 && !slot1.lockedByHandInjury && slot1.etchings[0]) {
    out.push({ etching: slot1.etchings[0], grafted: false });
  }
  return out;
}

function hasActiveEffect(
  allDies: readonly DieInstance[],
  grafts: readonly ColumnGraft[],
  slugs: readonly LivingSlugInstance[],
  key: string,
): boolean {
  return activeEtchings(allDies, grafts, slugs).some((entry) => entry.etching.effectKey === key);
}

function activeEffectAmount(
  allDies: readonly DieInstance[],
  grafts: readonly ColumnGraft[],
  slugs: readonly LivingSlugInstance[],
  key: string,
  fallback: number,
  hotMold: boolean,
): number {
  let total = 0;
  for (const { etching, grafted } of activeEtchings(allDies, grafts, slugs)) {
    if (etching.effectKey !== key) continue;
    const raw = Number(etching.params.amount ?? fallback);
    total += grafted && hotMold ? raw * 1.25 : raw;
  }
  return total;
}

export interface RunManagerOptions {
  jamRuleset?: boolean;
  loadoutId?: PressLoadoutId;
}

export interface RunManager extends DeadpressEngine {
  grantDie(dieId: string): boolean;
  grantClamp(): boolean;
  grantLivingSlug(slugId?: LivingSlugId): LivingSlugInstance | null;
  selectPressLoadout(id: PressLoadoutId): void;
  startNextCycle(mode?: CycleMode): void;
  subscribeJam(events: JamEngineEvents): () => void;
  getJamSnapshot(): JamRunSnapshot;
}

function createReplayRng(runSeed: number): SeededRng {
  return createRng((runSeed ^ 0x6c8e9cf5) >>> 0);
}

export function createRunManager(
  initialSeed = 192401,
  options?: RunManagerOptions,
): RunManager {
  let jamRuleset = options?.jamRuleset ?? (QUOTAS.jamRuleset !== false);
  const persistedClueIds = new Set<string>();
  let crucibleHoverSpoken = false;
  let seditiousAmpWeightGainedThisEdition = 0;
  let activeLoadoutId: PressLoadoutId =
    options?.loadoutId && PRESS_LOADOUT_CATALOG[options.loadoutId]?.unlocked
      ? options.loadoutId
      : 'standard_shift';
  let seed = initialSeed;
  let rng: SeededRng = createRng(seed);
  let replayRng: SeededRng = createReplayRng(seed);
  let pullSeq = 0;
  let dieSeq = 1;
  let digitSeq = 1;
  let splintSeq = 1;
  let bypassUsedThisEdition = false;
  let pullsThisRun = 0;
  let tickerSeq = 1;
  let shopOpen = false;
  let cylinderPressureBonus = 0;
  let cylinderEditionBonus = 0;
  let editionHits: ScoringPatternHit[] = [];
  let lastHeadline: HeadlineReveal | null = null;
  let usedHeadlines = new Set<string>();
  let clampsOwned = STARTING_CLAMPS;
  let lastHoldRefusal: string | null = null;
  let lastQuotaReveal: QuotaRevealEvent | null = null;
  let lastSurplusScrip = 0;
  let lastProofCheckPassed: boolean | null = null;
  let boltPullsThisCycle = 0;
  let timesFulfilled = 0;
  let activeDecree: EngineDecreeDef = DECREE_LIST[0];
  let state: GameState = createInitialState(seed);
  const listeners = new Set<EngineEvents>();
  const jamListeners = new Set<JamEngineEvents>();
  type JamAwareEvents = EngineEvents & JamEngineEvents;

  function emit(): void {
    for (const listener of listeners) listener.onStateChanged?.(state);
  }

  function fingersRemaining(): number {
    return state.hands.effectiveLeftFingers + state.hands.effectiveRightFingers;
  }

  function currentHoldJam(held: number): number {
    const grid = state.lastPull?.grid;
    const extra = held * activeDecree.extraHoldJamPerClamp;
    const full = held >= 5 && grid && grid.every((col) => col.every((cell) => cell === grid[0][0]));
    if (full && grid) {
      return Math.min(
        0.985,
        fullScreenReprintJam(
          scorePressGrid(grid, {
            pullIndex: 1,
            fingersRemaining: fingersRemaining(),
            activeDecree,
          }).rawImpressions,
        ) + extra,
      );
    }
    return Math.min(0.985, holdJamChance(held) + extra);
  }

  function currentClampOffer(): DumbwaiterOffer | null {
    if (clampsOwned >= MAX_CLAMPS || !SHOP.brassClamp) return null;
    return {
      offerId: 'offer_brass_clamp',
      kind: 'cylinder_upgrade',
      name: SHOP.brassClamp.name,
      description: `${SHOP.brassClamp.description} Price scales with the quota.`,
      currency: 'stamps',
      cost: clampPriceForQuota(state?.quota.finalQuota ?? quotaCurve().firstQuota),
      sold: false,
    };
  }

  function rollSlugRestockOffer(): DumbwaiterOffer | null {
    if (state.livingSlugs.length >= 3) return null;
    const owned = new Set(state.livingSlugs.map((s) => s.slugId));
    const unowned = LIVING_SLUG_LIST.filter((s) => !owned.has(s.id));
    if (unowned.length === 0) return null;
    if (replayRng.next() >= 0.5) return null;
    const slugDef = unowned[replayRng.nextInt(unowned.length)];
    return {
      offerId: `offer_slug_${slugDef.id}`,
      kind: 'cylinder_upgrade',
      name: `${slugDef.name} Canister`,
      description: slugDef.effectDescription,
      currency: 'stamps',
      cost: 3,
      sold: false,
    };
  }

  function activeLoadout(): EnginePressLoadoutDef {
    return PRESS_LOADOUT_CATALOG[activeLoadoutId] ?? PRESS_LOADOUT_CATALOG.standard_shift;
  }

  function createInitialState(runSeed: number): GameState {
    const loadout = activeLoadout();
    const firstQuota = rollFirstQuota(rng, quotaCurve());
    activeDecree = rollDecree(replayRng, 1);
    const quota = makeQuota(1, firstQuota, activeDecree);
    lastQuotaReveal = { editionNumber: 1, oldQuota: 0, newQuota: firstQuota, jump: firstQuota };

    let hands = createHandState();
    for (let i = 0; i < loadout.leftFingersLost; i += 1) {
      if (hands.effectiveLeftFingers <= 0) break;
      hands = severFinger(hands, 'left', 1, 1, digitSeq++).hands;
    }
    for (let i = 0; i < loadout.rightFingersLost; i += 1) {
      if (hands.effectiveRightFingers <= 0) break;
      hands = severFinger(hands, 'right', 1, 1, digitSeq++).hands;
    }
    clampsOwned = loadout.startingClamps;
    const baseCycle = emptyCycle(quota);
    const cycle: CycleState = {
      ...baseCycle,
      pressure: Math.max(0, baseCycle.pressure + loadout.pressureDelta),
      redactedBarWeightBonus: Math.max(0, baseCycle.redactedBarWeightBonus + loadout.redactedWeightDelta),
    };
    const clampOffer: DumbwaiterOffer | null =
      clampsOwned >= MAX_CLAMPS
        ? null
        : {
            offerId: 'offer_brass_clamp',
            kind: 'cylinder_upgrade',
            name: SHOP.brassClamp?.name ?? 'Brass Clamp',
            description: SHOP.brassClamp?.description ?? '+1 column clamp',
            currency: 'stamps',
            cost: clampPriceForQuota(quota.finalQuota),
            sold: false,
          };

    return {
      seed: runSeed,
      phase: 'cycle_select',
      jamRuleset,
      lastHeadline: null,
      runId: `run-${runSeed}`,
      editionNumber: 1,
      totalEditions: QUOTAS.totalEditions,
      economy: {
        impressions: QUOTAS.startingImpressions,
        brassStamps: Math.max(0, QUOTAS.startingStamps + loadout.startingStampsDelta),
        editionMult: hands.bloodInkMult + cylinderEditionBonus,
      },
      quota,
      cycle,
      hands,
      glyphCatalog: GLYPH_CATALOG,
      patternCatalog: PATTERN_CATALOG,
      equippedDies: [],
      columnGrafts: [],
      livingSlugs: [],
      activeSlugs: [],
      availableLoadouts: PRESS_LOADOUT_LIST,
      selectedLoadoutId: activeLoadoutId,
      dumbwaiter: rollShopOffers(rng, 0, false, clampOffer),
      dispatchBoard: createDispatchBoard(1, !jamRuleset, replayRng),
      bunkerPuzzle: createPuzzleState(
        [...persistedClueIds],
        !jamRuleset && persistedClueIds.has('clue_brass_plate'),
      ),
      lastPull: null,
      pullHistoryCount: 0,
      tickerLog: [
        makeTickerMessage(
          1,
          'chief_editor',
          'CHIEF EDITOR',
          pickTickerLine(rng, 'editionStart', { edition: 1, quota: quota.finalQuota }),
          'warning',
        ),
      ],
      settings: DEFAULT_SETTINGS,
    } as GameState;
  }

  function pushRawTicker(
    speaker: TickerSpeaker,
    speakerLabel: string,
    text: string,
    tone: TickerMessage['tone'],
  ): void {
    tickerSeq += 1;
    const msg = makeTickerMessage(tickerSeq, speaker, speakerLabel, text, tone);
    state = { ...state, tickerLog: [...state.tickerLog.slice(-15), msg] };
    for (const listener of listeners) listener.onTickerMessage?.(msg);
  }

  function pushReplayTicker(
    speaker: TickerSpeaker,
    speakerLabel: string,
    pool: TickerPool,
    tone: TickerMessage['tone'],
    vars: Record<string, string | number> = {},
  ): void {
    pushRawTicker(speaker, speakerLabel, pickTickerLine(replayRng, pool, vars), tone);
  }

  function emitCensorDecree(decree: EngineDecreeDef): void {
    const contract = toContractDecree(decree);
    pushReplayTicker('chief_editor', 'CENSOR BUREAU', 'censor_decree', 'warning', {
      title: decree.title,
    });
    for (const listener of jamListeners) listener.onCensorDecreeIssued?.(contract);
    for (const listener of listeners) listener.onCensorDecreeIssued?.(contract);
  }

  function pickUnoccupiedCell(): GridCoord | null {
    const occupied = new Set<string>();
    for (const slug of state.livingSlugs) {
      if (slug.cell) occupied.add(`${slug.cell.col},${slug.cell.row}`);
    }
    const open: GridCoord[] = [];
    for (let col = 0; col < PRESS_COLS; col += 1) {
      for (let row = 0; row < PRESS_ROWS; row += 1) {
        if (!occupied.has(`${col},${row}`)) {
          open.push({ col: col as PressCol, row: row as PressRow });
        }
      }
    }
    if (open.length === 0) return null;
    return open[replayRng.nextInt(open.length)];
  }

  function pickSlugSpeech(def: EngineLivingSlugDef, mood: SlugMood): string {
    const lines = def.speechByMood[mood];
    return lines[replayRng.nextInt(lines.length)] ?? lines[0] ?? '';
  }

  function grantLivingSlugInternal(
    slugId: LivingSlugId | undefined,
    notify: boolean,
  ): LivingSlugInstance | null {
    if (state.livingSlugs.length >= 3) return null;
    const owned = new Set(state.livingSlugs.map((s) => s.slugId));
    const targetId = slugId ?? LIVING_SLUG_LIST.find((s) => !owned.has(s.id))?.id;
    if (!targetId) return null;
    const def = LIVING_SLUG_CATALOG[targetId];
    if (!def || owned.has(targetId)) return null;
    const cell = pickUnoccupiedCell();
    if (!cell) return null;
    const speechLine = pickSlugSpeech(def, 'calm');
    const instance: LivingSlugInstance = {
      slugId: def.id,
      def,
      mood: 'calm',
      angered: false,
      graftedEtchings: [],
      revealedClueIds: [],
      cell,
      speechLine,
    };
    const nextSlugs = [...state.livingSlugs, instance];
    state = { ...state, livingSlugs: nextSlugs, activeSlugs: nextSlugs };
    if (notify) {
      pushReplayTicker(instance.slugId, def.name.toUpperCase(), 'slug_mutated', 'neutral', {
        name: def.name,
        mood: 'calm',
      });
      for (const listener of listeners) listener.onSlugMutated?.(instance);
    }
    return instance;
  }

  function applyStartingLoadoutItems(notify: boolean): void {
    const loadout = activeLoadout();
    if (loadout.startingDieId) {
      engine.grantDie(loadout.startingDieId);
    }
    if (loadout.startingSlugId) {
      grantLivingSlugInternal(loadout.startingSlugId, notify);
    }
  }

  function pushTicker(
    speaker: TickerSpeaker,
    speakerLabel: string,
    pool: TickerPool,
    tone: TickerMessage['tone'],
    vars: Record<string, string | number> = {},
  ): void {
    tickerSeq += 1;
    const msg = makeTickerMessage(
      tickerSeq,
      speaker,
      speakerLabel,
      pickTickerLine(rng, pool, vars),
      tone,
    );
    state = { ...state, tickerLog: [...state.tickerLog.slice(-15), msg] };
    for (const listener of listeners) listener.onTickerMessage?.(msg);
  }

  function emitEditor(
    trigger: EditorTrigger,
    tone: 'neutral' | 'warning' | 'danger' | 'whisper' | 'triumph' = 'danger',
  ): void {
    const before = tickerSeq;
    pushTicker('chief_editor', 'CHIEF EDITOR', trigger, tone);
    const text = state.tickerLog[state.tickerLog.length - 1]?.text ?? '';
    void before;
    const line = { trigger: toContractEditorTrigger(trigger), text, tone };
    for (const listener of jamListeners) listener.onEditorLine?.(line);
    for (const listener of listeners) (listener as JamAwareEvents).onEditorLine?.(line);
  }

  function revealHeadline(): void {
    lastHeadline = composeHeadline(rng, state.editionNumber, editionHits, usedHeadlines);
    editionHits = [];
    pushTicker('chief_editor', 'FRONT PAGE', 'jamWin', 'triumph');
    state = {
      ...state,
      tickerLog: [
        ...state.tickerLog.slice(-15),
        makeTickerMessage(tickerSeq + 1, 'chief_editor', 'FRONT PAGE', lastHeadline.headline, 'triumph'),
      ],
    };
    tickerSeq += 1;
    state = { ...state, lastHeadline } as GameState;
    for (const listener of jamListeners) listener.onHeadlineReveal?.(lastHeadline);
    for (const listener of listeners) (listener as JamAwareEvents).onHeadlineReveal?.(lastHeadline);
  }

  function openShop(): void {
    shopOpen = true;
    state = {
      ...state,
      dumbwaiter: {
        ...state.dumbwaiter,
        canPurchase: shopOpen && !state.hands.penalties.dumbwaiterPurchaseDisabled,
      },
    };
    pushTicker('system', 'DUMBWAITER', 'shopOpen', 'neutral');
  }

  function refreshLocks(): void {
    const dies = activeDies(state.equippedDies, state.hands.penalties.activeDieSlotsMax);
    const currentSlugs = state.activeSlugs ?? state.livingSlugs;
    const tourniquet = hasActiveEffect(dies, state.columnGrafts, currentSlugs, 'blood_ink_double');
    const hands = applyBloodInkRate(state.hands, tourniquet ? 0.3 : 0.15);
    const bloodTithe =
      hasActiveEffect(dies, state.columnGrafts, currentSlugs, 'cursed_blood_tithe') &&
      hands.totalFingersLost >= 1
        ? 0.3
        : 0;
    state = {
      ...state,
      equippedDies: activeDies(dies, hands.penalties.activeDieSlotsMax),
      hands,
      economy: {
        ...state.economy,
        editionMult: hands.bloodInkMult + cylinderEditionBonus + bloodTithe,
      },
      dumbwaiter: {
        ...state.dumbwaiter,
        canPurchase: shopOpen && !hands.penalties.dumbwaiterPurchaseDisabled,
      },
    };
  }

  function checkpointTarget(cycleNumber: number, quota: EditionQuota): number {
    if (cycleNumber <= 1) return quota.proofCheckCycle1Target;
    if (cycleNumber === 2) return quota.proofCheckCycle2Target;
    return quota.finalQuota;
  }

  function applyScoreMods(hits: readonly ScoringPatternHit[], redactedCount: number): {
    hits: ScoringPatternHit[];
    total: number;
    effects: TriggeredEffectLog[];
  } {
    const currentSlugs = state.activeSlugs ?? state.livingSlugs;
    const effects: TriggeredEffectLog[] = [];
    let next = hits.map((h) => ({ ...h }));
    let flatBonus = 0;
    let steps = 0;
    const guard = () => {
      steps += 1;
      if (steps > QUOTAS.maxTriggerSteps) {
        throw new Error('DEADPRESS trigger loop guard tripped');
      }
    };

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'halftone_mult') &&
      next.length >= 3
    ) {
      guard();
      next = next.map((h) => ({
        ...h,
        patternMult: h.patternMult * 1.5,
        score: Math.round(h.glyphBaseValue * h.glyphMult * h.patternMult * 1.5 * h.editionMult),
      }));
      effects.push({
        sourceType: 'die',
        sourceId: 'halftone_screen',
        label: 'Halftone Screen',
        deltaDescription: '×1.5 Pattern Mult',
      });
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'first_hit_mult') &&
      next.length > 0
    ) {
      guard();
      const first = next[0];
      next[0] = {
        ...first,
        patternMult: first.patternMult * 1.35,
        score: Math.round(first.score * 1.35),
      };
      effects.push({
        sourceType: 'die',
        sourceId: 'galley_proof_roller',
        label: 'Galley Proof Roller',
        deltaDescription: 'First hit x1.35 Pattern Mult',
      });
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'long_pattern_mult') &&
      next.some((h) => h.cells.length >= 4)
    ) {
      guard();
      next = next.map((h) =>
        h.cells.length >= 4
          ? {
              ...h,
              patternMult: h.patternMult * 1.3,
              score: Math.round(h.score * 1.3),
            }
          : h,
      );
      effects.push({
        sourceType: 'die',
        sourceId: 'rotary_drum',
        label: 'Rotary Drum',
        deltaDescription: '4+ cell patterns x1.3',
      });
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'censor_mult') &&
      redactedCount > 0 &&
      redactedCount < 3
    ) {
      guard();
      const bonus = 1 + 0.5 * redactedCount;
      next = next.map((h) => ({
        ...h,
        editionMult: h.editionMult * bonus,
        score: Math.round(h.score * bonus),
      }));
      effects.push({
        sourceType: 'die',
        sourceId: 'censors_razor',
        label: "Censor's Razor",
        deltaDescription: `Edition Mult ×${bonus.toFixed(2)}`,
      });
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'redaction_triple_mult') &&
      redactedCount === 2 &&
      next.length > 0
    ) {
      guard();
      next = next.map((h) => ({
        ...h,
        patternMult: h.patternMult * 3,
        score: Math.round(h.score * 3),
      }));
      effects.push({
        sourceType: 'die',
        sourceId: 'censors_prism',
        label: "Censor's Prism",
        deltaDescription: 'x3.0 pattern score (2 Redacted)',
      });
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'clean_sheet_flat') &&
      redactedCount === 0 &&
      next.length > 0
    ) {
      guard();
      flatBonus += 6;
      effects.push({
        sourceType: 'die',
        sourceId: 'smugglers_chase',
        label: "Smuggler's Chase",
        deltaDescription: '+6 Impressions (clean sheet)',
      });
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'cursed_blackout_salvage') &&
      redactedCount > 0 &&
      redactedCount < 3 &&
      next.length > 0
    ) {
      guard();
      const siphonBonus = 5 * redactedCount;
      flatBonus += siphonBonus;
      effects.push({
        sourceType: 'die',
        sourceId: 'black_ink_siphon',
        label: 'Black-Ink Siphon',
        deltaDescription: `+${siphonBonus} Impressions (${redactedCount} Redacted)`,
      });
    }

    for (const graft of state.columnGrafts) {
      if (graft.etching.effectKey !== 'retrigger_column' && graft.etching.effectKey !== 'add_pressure_pull_1') {
        // Column grafts retrigger patterns that touch the grafted cylinder.
      }
      guard();
      const extra: ScoringPatternHit[] = [];
      for (const hit of next) {
        if (hit.cells.some((c) => c.col === graft.col)) {
          extra.push({
            ...hit,
            hitId: `${hit.hitId}_col${graft.col}`,
            isRetrigger: true,
            score: hit.score,
          });
        }
      }
      next = [...next, ...extra];
    }

    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'retrigger_last_pattern') &&
      next.length > 0
    ) {
      guard();
      const last = next[next.length - 1];
      next = [...next, { ...last, hitId: `${last.hitId}_dbl`, isRetrigger: true }];
      effects.push({
        sourceType: 'die',
        sourceId: 'double_strike_roller',
        label: 'Double-Strike Roller',
        deltaDescription: 'Last pattern scored twice',
      });
    }

    return { hits: next, total: next.reduce((sum, h) => sum + h.score, 0) + flatBonus, effects };
  }

  function computePullPressure(pullsUsedNext: number, heldCount = 0): number {
    const currentSlugs = state.activeSlugs ?? state.livingSlugs;
    const hotMold = hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'hot_mold_bonus');
    let pressure = state.cycle.pressure + cylinderPressureBonus;
    if (heldCount === 0) {
      pressure += activeDecree.unheldPressureBonus;
    }
    pressure += activeEffectAmount(
      state.equippedDies,
      state.columnGrafts,
      currentSlugs,
      'add_pressure_flat',
      1,
      hotMold,
    );
    if (state.cycle.consecutiveMisses >= 1) {
      pressure += activeEffectAmount(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'pity_early',
        2,
        hotMold,
      );
    }
    pressure += activeEffectAmount(
      state.equippedDies,
      state.columnGrafts,
      currentSlugs,
      'cursed_overpressure',
      2,
      hotMold,
    );
    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'missing_finger_pressure')
    ) {
      pressure += Math.floor(state.hands.totalFingersLost / 2);
    }
    const proofSlug = currentSlugs.find((s) => s.slugId === 'slug_proofreader' && !s.angered);
    if (
      proofSlug &&
      (proofSlug.cell?.row === 1 ||
        state.lastPull?.triggeredEffects.some((e) => e.sourceId === 'slug_proofreader_center'))
    ) {
      pressure += 1;
    }
    if (pullsUsedNext === 1) {
      pressure += activeEffectAmount(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'add_pressure_pull_1',
        2,
        hotMold,
      );
    }
    const interval = 3;
    if (
      hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'add_pressure_interval') &&
      pullsUsedNext % interval === 0
    ) {
      pressure += activeEffectAmount(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'add_pressure_interval',
        4,
        hotMold,
      );
    }
    if (hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'add_pressure_streak')) {
      pressure +=
        state.cycle.consecutiveHits *
        activeEffectAmount(
          state.equippedDies,
          state.columnGrafts,
          currentSlugs,
          'add_pressure_streak',
          1,
          hotMold,
        );
    }
    return pressure;
  }

  function beginCycle(mode: CycleMode): void {
    const cfg = QUOTAS.modes.find((m) => m.mode === mode) ?? QUOTAS.modes[0];
    const cap = state.hands.penalties.maxPullsPerCycleCap;
    const basePulls = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;
    const pullsTotal = basePulls + (state.cycle.pendingBonusPulls ?? 0);
    const cycleNumber = state.cycle.cycleNumber;
    boltPullsThisCycle = 0;
    lastHoldRefusal = null;
    crucibleHoverSpoken = false;
    state = {
      ...state,
      phase: 'press_active',
      dispatchBoard: { ...state.dispatchBoard, visible: false },
      cycle: {
        ...state.cycle,
        selectedMode: mode,
        availableModes: QUOTAS.modes,
        pullsTotal,
        pullsRemaining: pullsTotal,
        pullsUsed: 0,
        pendingBonusPulls: 0,
        consecutiveMisses: 0,
        consecutiveHits: 0,
        pityValvePressure: 0,
        heldColumns: [false, false, false, false, false],
        currentCheckpointTarget: checkpointTarget(cycleNumber, state.quota),
        currentCheckpointPassed: state.cycle.bankedImpressions >= checkpointTarget(cycleNumber, state.quota),
        guillotineArmed: false,
        pendingGuillotineChops: 0,
        roomSwivelUnlocked: false,
      },
    };
  }

  function finishProofCheck(): void {
    const banked = state.cycle.bankedImpressions + state.cycle.unbankedImpressions;
    const target = state.cycle.currentCheckpointTarget;
    const passed = banked >= target;
    const cycleNumber = state.cycle.cycleNumber;
    const proofChecks = state.quota.proofChecks.map((pc) => {
      if (cycleNumber === 4) return pc;
      if (pc.cycleNumber !== cycleNumber) return pc;
      return { ...pc, passed, failed: !passed };
    });

    if (passed) {
      const reward =
        QUOTAS.modes.find((m) => m.mode === state.cycle.selectedMode)?.stampReward ?? 1;
      const editionClear = cycleNumber >= 3;
      const remaining = Math.max(0, banked - target);
      const scrip = editionClear ? surplusScrip(remaining, quotaCurve().surplusScripDivisor) : 0;
      lastSurplusScrip = scrip;
      lastProofCheckPassed = true;
      state = {
        ...state,
        phase: editionClear ? 'cycle_select' : 'between_cycles',
        economy: {
          ...state.economy,
          impressions: remaining,
          brassStamps: state.economy.brassStamps + reward + scrip,
        },
        quota: { ...state.quota, proofChecks },
        cycle: {
          ...state.cycle,
          cycleNumber: editionClear
            ? cycleNumber
            : ((cycleNumber + 1) as 1 | 2 | 3 | 4),
          unbankedImpressions: 0,
          bankedImpressions: remaining,
          currentCheckpointPassed: true,
          roomSwivelUnlocked: true,
          guillotineArmed: false,
          pendingGuillotineChops: 0,
          pullsTotal: QUOTAS.modes.find((m) => m.mode === 'full_press')?.pulls ?? 7,
          pullsRemaining: QUOTAS.modes.find((m) => m.mode === 'full_press')?.pulls ?? 7,
          heldColumns: [false, false, false, false, false],
        },
      };
      pushTicker('chief_editor', 'CHIEF EDITOR', 'proofPass', 'triumph', {
        spent: target,
        target,
      });
      if (banked - target <= Math.max(4, Math.round(target * 0.08))) {
        emitEditor('quota_barely', 'warning');
      }
      openShop();
      if (editionClear) advanceEdition();
      return;
    }

    const penalty =
      cycleNumber >= 3 ? state.quota.cycle3MissPenaltyFingers : 1;
    lastProofCheckPassed = false;
    state = {
      ...state,
      phase: 'guillotine_choice',
      economy: { ...state.economy, impressions: banked },
      quota: { ...state.quota, proofChecks },
      cycle: {
        ...state.cycle,
        unbankedImpressions: 0,
        bankedImpressions: banked,
        currentCheckpointPassed: false,
        pendingGuillotineChops: penalty,
        guillotineArmed: true,
        heldColumns: [false, false, false, false, false],
      },
    };
    pushTicker('chief_editor', 'CHIEF EDITOR', 'proofFail', 'danger', { target });
    const handChoice = {
      pendingChops: penalty,
      leftFingers: state.hands.effectiveLeftFingers,
      rightFingers: state.hands.effectiveRightFingers,
    };
    for (const listener of jamListeners) listener.onHandChoiceRequired?.(handChoice);
    for (const listener of listeners) (listener as JamAwareEvents).onHandChoiceRequired?.(handChoice);
  }

  function advanceEdition(): void {
    const nextEdition = state.editionNumber + 1;
    timesFulfilled += 1;
    crucibleHoverSpoken = false;
    seditiousAmpWeightGainedThisEdition = 0;
    if (nextEdition > state.totalEditions) {
      if (jamRuleset) {
        revealHeadline();
        state = { ...state, phase: 'true_ending' };
        pushTicker('chief_editor', 'CHIEF EDITOR', 'jamWin', 'triumph');
      } else if (state.bunkerPuzzle.finalOverrideArmed) {
        editionHits = [];
        const overrideHeadline: HeadlineReveal = {
          editionNumber: state.editionNumber,
          words: ['OVERRIDE', 'EXECUTED', 'EDITOR', 'SILENCED'],
          headline: 'CHIEF EDITOR DISCONNECTED -- CENSOR BUNKER OVERRIDDEN',
          seedStep: rng.seedStep,
        };
        lastHeadline = overrideHeadline;
        state = {
          ...state,
          phase: 'true_ending',
          lastHeadline: overrideHeadline,
        };
        pushReplayTicker('chief_editor', 'MASTER OVERRIDE', 'true_override_win', 'triumph');
        for (const listener of jamListeners) listener.onHeadlineReveal?.(overrideHeadline);
        for (const listener of listeners) (listener as JamAwareEvents).onHeadlineReveal?.(overrideHeadline);
      } else {
        revealHeadline();
        state = { ...state, phase: 'jam_complete' };
        pushReplayTicker('chief_editor', 'CHIEF EDITOR', 'shift_survived_trapped', 'warning');
      }
      return;
    }
    revealHeadline();
    const reveal = rollNextQuota(rng, state.quota.finalQuota, timesFulfilled, quotaCurve());
    lastQuotaReveal = reveal;
    activeDecree = rollDecree(replayRng, nextEdition, activeDecree.id);
    const quota = makeQuota(nextEdition, reveal.newQuota, activeDecree);
    bypassUsedThisEdition = false;
    shopOpen = true;
    boltPullsThisCycle = 0;
    lastHoldRefusal = null;
    state = {
      ...state,
      phase: 'cycle_select',
      editionNumber: nextEdition,
      quota,
      cycle: {
        ...emptyCycle(quota),
        bankedImpressions: state.economy.impressions,
        redactedBarWeightBonus: state.cycle.redactedBarWeightBonus,
        roomSwivelUnlocked: true,
      },
      dispatchBoard: createDispatchBoard(nextEdition, true, replayRng),
      dumbwaiter: rollShopOffers(
        rng,
        0,
        true,
        clampsOwned >= MAX_CLAMPS
          ? null
          : {
              offerId: 'offer_brass_clamp',
              kind: 'cylinder_upgrade',
              name: SHOP.brassClamp?.name ?? 'Brass Clamp',
              description: SHOP.brassClamp?.description ?? '+1 column clamp',
              currency: 'stamps',
              cost: clampPriceForQuota(quota.finalQuota),
              sold: false,
            },
      ),
    };
    pushTicker('chief_editor', 'CHIEF EDITOR', 'quota_reveal', 'warning', {
      old: reveal.oldQuota,
      quota: reveal.newQuota,
      jump: reveal.jump,
    });
    for (const listener of jamListeners) listener.onQuotaReveal?.(reveal);
    for (const listener of listeners) (listener as JamAwareEvents).onQuotaReveal?.(reveal);
    emitCensorDecree(activeDecree);
    pushTicker('chief_editor', 'CHIEF EDITOR', 'editionStart', 'warning', {
      edition: nextEdition,
      quota: quota.finalQuota,
    });
    pushTicker('system', 'DUMBWAITER', 'shopOpen', 'neutral');
  }

  function afterGuillotine(): void {
    refreshLocks();
    if (state.hands.totallyIncapacitated) {
      state = { ...state, phase: 'game_over', cycle: { ...state.cycle, pendingGuillotineChops: 0 } };
      pushTicker('chief_editor', 'CHIEF EDITOR', 'gameOver', 'danger');
      return;
    }
    if (state.cycle.pendingGuillotineChops > 0) {
      state = { ...state, phase: 'guillotine_choice' };
      return;
    }
    if (state.cycle.cycleNumber >= 3 && !state.cycle.currentCheckpointPassed) {
      if (!state.quota.overtimeAllowed) {
        state = { ...state, phase: 'game_over' };
        pushTicker('chief_editor', 'CHIEF EDITOR', 'gameOver', 'danger');
        return;
      }
      const cap = state.hands.penalties.maxPullsPerCycleCap;
      const pulls = cap !== null ? Math.min(QUOTAS.overtimePulls, cap) : QUOTAS.overtimePulls;
      state = {
        ...state,
        phase: 'press_active',
        cycle: {
          ...state.cycle,
          cycleNumber: 4,
          isOvertime: true,
          pullsTotal: pulls,
          pullsRemaining: pulls,
          pullsUsed: 0,
          currentCheckpointTarget: state.quota.finalQuota,
          guillotineArmed: false,
          heldColumns: [false, false, false, false, false],
        },
      };
      pushTicker('chief_editor', 'CHIEF EDITOR', 'overtime', 'danger');
      return;
    }
    // A missed check must not reopen as between_cycles: the clipboard treats
    // that phase as PROOF CHECK PASSED. cycle_select keeps the miss visible.
    state = {
      ...state,
      phase: lastProofCheckPassed === false ? 'cycle_select' : 'between_cycles',
      cycle: {
        ...state.cycle,
        cycleNumber: (state.cycle.cycleNumber + 1) as 1 | 2 | 3 | 4,
        currentCheckpointPassed: lastProofCheckPassed === true,
        roomSwivelUnlocked: true,
        guillotineArmed: false,
      },
    };
  }

  const engine: RunManager = {
    getState: () => state,

    subscribe: (events) => {
      listeners.add(events);
      events.onStateChanged?.(state);
      return () => {
        listeners.delete(events);
      };
    },

    subscribeJam: (events) => {
      jamListeners.add(events);
      return () => {
        jamListeners.delete(events);
      };
    },

    getJamSnapshot: () => {
      const held = state.cycle.heldColumns.filter(Boolean).length;
      const fingers = fingersRemaining();
      const manicule = GLYPH_CATALOG[MANICULE_GLYPH_ID];
      return {
        jamRuleset,
        awaitingHandChoice: state.phase === 'guillotine_choice',
        lastHeadline,
        leftFingers: state.hands.effectiveLeftFingers,
        rightFingers: state.hands.effectiveRightFingers,
        fingersRemaining: fingers,
        maniculeStrength: maniculeStrength(fingers),
        maniculeValue: maniculeScaledValue(manicule?.baseValue ?? 14, fingers),
        lastHoldRefusal,
        heldColumnCount: held,
        maxHeldColumns: clampsOwned,
        lastQuotaReveal,
        lastSurplusScrip,
        clampsOwned,
        clampsMax: MAX_CLAMPS,
        holdHeatPerClamp: held > 0 ? holdJamChance(held) / held : holdJamChance(1),
        holdJamChance: currentHoldJam(held),
        clampPrice: clampPriceForQuota(state.quota.finalQuota),
        clampReadout: clampReadout(clampsOwned, held, currentHoldJam(held)),
        lastProofCheckPassed,
        activeDecree: toContractDecree(activeDecree),
      };
    },

    selectCycleMode: (mode) => {
      if (
        state.phase === 'game_over' ||
        state.phase === 'true_ending' ||
        state.phase === 'jam_complete' ||
        state.phase === 'guillotine_choice'
      ) {
        return;
      }
      if (state.phase === 'cycle_select' || state.phase === 'between_cycles' || state.phase === 'title') {
        beginCycle(mode);
        const cfg = QUOTAS.modes.find((m) => m.mode === mode) ?? QUOTAS.modes[0];
        pushTicker('system', 'LINOTYPE', 'cycleCommit', 'neutral', {
          cycle: state.cycle.cycleNumber,
          pulls: state.cycle.pullsTotal,
        });
        for (const listener of listeners) listener.onCycleModeSelected?.(mode, cfg);
        emit();
      }
    },

    startNextCycle: (mode = 'full_press') => {
      engine.selectCycleMode(mode);
    },

    pullLever: () => {
      if (state.phase !== 'press_active') return null;
      if (state.hands.totallyIncapacitated) return null;
      if (state.cycle.pullsRemaining <= 0) return null;
      pullsThisRun += 1;
      if (pullsThisRun > QUOTAS.maxPullsPerRun) {
        state = { ...state, phase: 'game_over' };
        emit();
        return null;
      }

      const cfg = QUOTAS.modes.find((m) => m.mode === state.cycle.selectedMode) ?? QUOTAS.modes[0];
      const extraInk =
        state.cycle.selectedMode === 'short_edition'
          ? state.hands.penalties.shortEditionExtraInkPerPull
          : 0;
      const inkCost = cfg.inkCostPerPull + extraInk;
      if (inkCost > 0 && state.economy.impressions < inkCost) return null;

      const currentSlugs = state.activeSlugs ?? state.livingSlugs;
      const hotMold = hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'hot_mold_bonus');
      const canBypass =
        hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'bypass_blackout') &&
        !bypassUsedThisEdition;
      const typeCase = hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'boost_sec_amp');
      const spacerWedge = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'boost_fleuron_dag',
      );
      const pamphlet = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'hazard_wild_dag',
      );
      const secAmpBonus = typeCase ? state.editionNumber : 0;
      const fleuronDagBonus = spacerWedge
        ? activeEffectAmount(
            state.equippedDies,
            state.columnGrafts,
            currentSlugs,
            'boost_fleuron_dag',
            2,
            hotMold,
          )
        : 0;
      const glyphBaseBonus: Record<string, number> = {};
      if (typeCase) {
        glyphBaseBonus.slug_sec = secAmpBonus;
        glyphBaseBonus.slug_amp = secAmpBonus;
      }
      if (spacerWedge) {
        glyphBaseBonus.slug_fleuron = fleuronDagBonus;
        glyphBaseBonus.slug_dag = fleuronDagBonus;
      }
      pullSeq += 1;

      const heldCount = state.cycle.heldColumns.filter(Boolean).length;
      const previous = state.lastPull?.grid;
      const fullHeld =
        heldCount >= 5 &&
        previous &&
        previous.every((col) => col.every((cell) => cell === previous[0][0]));
      const extraHoldJam = heldCount * activeDecree.extraHoldJamPerClamp;
      const reprintJam = Math.min(
        0.985,
        (fullHeld
          ? fullScreenReprintJam(
              scorePressGrid(previous, {
                pullIndex: pullSeq,
                fingersRemaining: fingersRemaining(),
                activeDecree,
              }).rawImpressions,
            )
          : holdJamChance(heldCount)) + extraHoldJam,
      );
      const angeredAmpCount = currentSlugs.filter(
        (s) => s.slugId === 'slug_seditious_amp' && s.angered,
      ).length;
      const cursedOverpressureWeight = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'cursed_overpressure',
      )
        ? 1
        : 0;
      const cursedBloodTitheWeight = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'cursed_blood_tithe',
      )
        ? 1
        : 0;

      const result = resolvePressPull({
        rng,
        pullIndex: pullSeq,
        pressure: computePullPressure(state.cycle.pullsUsed + 1, heldCount),
        consecutiveMisses: state.cycle.consecutiveMisses,
        consecutiveHits: state.cycle.consecutiveHits,
        editionMult: state.economy.editionMult,
        unbankedImpressions: state.cycle.unbankedImpressions,
        blackoutBypassDieId: canBypass ? 'bypass_fuse' : null,
        bonusPullsOnBypass: 3,
        inkCost,
        redactedWeightBonus:
          state.cycle.redactedBarWeightBonus +
          angeredAmpCount +
          cursedOverpressureWeight +
          cursedBloodTitheWeight,
        heldColumns: state.hands.penalties.columnHoldDisabled
          ? [false, false, false, false, false]
          : state.cycle.heldColumns,
        previousGrid: state.lastPull?.grid ?? null,
        leverJamChance: Math.min(0.985, state.hands.penalties.leverJamChance + reprintJam),
        glyphBaseBonus: Object.keys(glyphBaseBonus).length > 0 ? glyphBaseBonus : undefined,
        hazardWildFor: pamphlet ? 'slug_dag' : null,
        fingersRemaining: fingersRemaining(),
        boltPullsGrantedThisCycle: boltPullsThisCycle,
        maxHeldColumns: clampsOwned,
        activeDecree,
        activeSlugs: currentSlugs,
      });

      const heldThisPull = state.cycle.heldColumns.filter(Boolean).length;
      if (result.leverJammed) {
        for (const listener of listeners) {
          listener.onLeverJammed?.(state.hands.penalties.rightHandUnusable ? 'left' : 'right');
          listener.onLeverPulled?.(result);
        }
        const consumeHoldJam = heldThisPull > 0;
        const pullsRemaining = consumeHoldJam
          ? Math.max(0, state.cycle.pullsRemaining - 1)
          : state.cycle.pullsRemaining;
        const spoiled =
          consumeHoldJam
            ? resolvePressPull({
                rng,
                pullIndex: pullSeq,
                pressure: 0,
                consecutiveMisses: state.cycle.consecutiveMisses,
                heldColumns: [false, false, false, false, false],
                previousGrid: null,
                fingersRemaining: fingersRemaining(),
              })
            : result;
        state = {
          ...state,
          lastPull: consumeHoldJam
            ? { ...spoiled, leverJammed: true, totalImpressions: 0, patternHits: [], bonusPullsGranted: 0 }
            : result,
          cycle: {
            ...state.cycle,
            pullsRemaining,
            pullsUsed: consumeHoldJam ? state.cycle.pullsUsed + 1 : state.cycle.pullsUsed,
            heldColumns: [false, false, false, false, false],
          },
        };
        pushTicker('system', 'IMPRESSION LEVER', 'jam', 'warning');
        emitEditor('jam', 'warning');
        if (consumeHoldJam && pullsRemaining <= 0) finishProofCheck();
        emit();
        return result;
      }

      const wipe = result.triggeredBlackout && !result.blackoutBypassedByDieId;
      if (result.triggeredBlackout && result.blackoutBypassedByDieId) {
        bypassUsedThisEdition = true;
      }
      const hasSiphon = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'cursed_blackout_salvage',
      );
      const salvaged = wipe && hasSiphon ? Math.floor(state.cycle.unbankedImpressions * 0.5) : 0;
      const wipeEffects: TriggeredEffectLog[] =
        wipe && hasSiphon
          ? [
              {
                sourceType: 'die',
                sourceId: 'black_ink_siphon',
                label: 'Black-Ink Siphon',
                deltaDescription: `Salvaged ${salvaged} unbanked Impressions on Blackout`,
              },
            ]
          : [];
      const mods = wipe
        ? { hits: result.patternHits, total: 0, effects: wipeEffects }
        : applyScoreMods(result.patternHits, result.redactedCount);
      const gained = wipe ? 0 : mods.total;
      const unbanked = wipe ? salvaged : state.cycle.unbankedImpressions + gained;
      const impressionsBurned = wipe ? state.cycle.unbankedImpressions - salvaged : 0;
      const pity =
        result.consecutiveMisses >= 3 ? 3 + (result.consecutiveMisses - 3) : 0;
      const pullsRemaining = Math.max(0, state.cycle.pullsRemaining - 1 + result.bonusPullsGranted);
      const pullsUsed = state.cycle.pullsUsed + 1;
      const finalResult: PullResult = {
        ...result,
        patternHits: mods.hits,
        totalImpressions: gained,
        impressionsBurned,
        triggeredEffects: wipe ? wipeEffects : [...result.triggeredEffects, ...mods.effects],
      };

      state = {
        ...state,
        economy: {
          ...state.economy,
          impressions: Math.max(0, state.cycle.bankedImpressions + unbanked - inkCost),
        },
        cycle: {
          ...state.cycle,
          pullsRemaining,
          pullsUsed,
          unbankedImpressions: unbanked,
          pityValvePressure: pity,
          consecutiveMisses: result.consecutiveMisses,
          consecutiveHits: result.consecutiveHits,
          heldColumns: [false, false, false, false, false],
          guillotineArmed: pullsRemaining === 1 && state.cycle.bankedImpressions + unbanked < state.cycle.currentCheckpointTarget,
        },
        lastPull: finalResult,
        pullHistoryCount: state.pullHistoryCount + 1,
      };

      for (const listener of listeners) {
        listener.onLeverPulled?.(finalResult);
        finalResult.patternHits.forEach((hit, i) => listener.onPatternScored?.(hit, i));
        if (finalResult.redactedWarning) listener.onRedactedWarning?.(finalResult.redactedCount);
        if (finalResult.triggeredBlackout) {
          listener.onBlackoutTriggered?.(finalResult.impressionsBurned, finalResult.blackoutBypassedByDieId);
        }
      }
      if (finalResult.leverJammed) {
        /* handled above */
      } else if (finalResult.triggeredBlackout) {
        pushTicker(
          'system',
          finalResult.blackoutBypassedByDieId ? 'BYPASS FUSE' : 'CENSOR BLACKOUT',
          finalResult.blackoutBypassedByDieId ? 'blackoutBypass' : 'blackout',
          'danger',
          { burned: finalResult.impressionsBurned },
        );
      } else if (state.cycle.pullsRemaining === 1) {
        pushTicker('chief_editor', 'CHIEF EDITOR', 'proofWarn', 'warning', {
          remaining: 1,
          target: state.cycle.currentCheckpointTarget,
        });
      }
      if (!finalResult.leverJammed && finalResult.column5SlowRoll) emitEditor('near_miss', 'warning');
      if (!finalResult.leverJammed && finalResult.totalImpressions >= 40) emitEditor('big_hit', 'triumph');
      if (!wipe && finalResult.patternHits.some((hit) => hit.glyphId === MANICULE_GLYPH_ID || hit.cells.some((c) => finalResult.grid[c.col][c.row] === MANICULE_GLYPH_ID))) {
        emitEditor('manicule_hit', 'triumph');
      }
      if (!wipe && finalResult.patternHits.some((hit) => hit.glyphId === ASTERISM_GLYPH_ID)) {
        emitEditor('asterism_jackpot', 'triumph');
      }
      if (
        !wipe &&
        boltPullsThisCycle < 2 &&
        finalResult.patternHits.some((hit) =>
          hit.cells.some((c) => finalResult.grid[c.col][c.row] === 'slug_bolt'),
        )
      ) {
        boltPullsThisCycle += 1;
      }
      if (!wipe) editionHits.push(...finalResult.patternHits);

      if (currentSlugs.length > 0) {
        const ampSlug = currentSlugs.find((s) => s.slugId === 'slug_seditious_amp');
        const ampTriggered =
          !wipe &&
          Boolean(ampSlug) &&
          ((ampSlug!.cell !== undefined &&
            finalResult.patternHits.some((h) =>
              h.cells.some((c) => c.col === ampSlug!.cell!.col && c.row === ampSlug!.cell!.row),
            )) ||
            finalResult.triggeredEffects.some(
              (e) => e.sourceId === 'slug_seditious_amp' && e.label.includes('Adjacent x2'),
            ));
        if (ampTriggered && seditiousAmpWeightGainedThisEdition < 4) {
          seditiousAmpWeightGainedThisEdition += 1;
          state = {
            ...state,
            cycle: {
              ...state.cycle,
              redactedBarWeightBonus: state.cycle.redactedBarWeightBonus + 1,
            },
          };
        }

        const mutatedEvents: { slug: LivingSlugInstance; speechLine: string }[] = [];
        let discoveredClueIds = state.bunkerPuzzle.discoveredClueIds;
        let clueAdded = false;
        let angeredChanged = false;
        const nextSlugs = currentSlugs.map((slug) => {
          const def = LIVING_SLUG_CATALOG[slug.slugId];
          const hitOnSlugCell = finalResult.patternHits.some((h) =>
            h.cells.some((c) => slug.cell && c.col === slug.cell.col && c.row === slug.cell.row),
          );
          let nextMood: SlugMood;
          if (wipe || finalResult.triggeredBlackout) {
            nextMood = 'angered';
          } else if (finalResult.redactedWarning) {
            nextMood = 'uneasy';
          } else if (hitOnSlugCell) {
            nextMood = 'mocking';
          } else {
            nextMood = 'calm';
          }
          let revealedClueIds = slug.revealedClueIds;
          if (nextMood === 'mocking' && def?.clueId) {
            if (!discoveredClueIds.includes(def.clueId)) {
              discoveredClueIds = [...discoveredClueIds, def.clueId];
              persistedClueIds.add(def.clueId);
              clueAdded = true;
            }
            if (!revealedClueIds.includes(def.clueId)) {
              revealedClueIds = [...revealedClueIds, def.clueId];
            }
          }
          const speechLine = def ? pickSlugSpeech(def, nextMood) : slug.speechLine;
          const updated: LivingSlugInstance = {
            ...slug,
            mood: nextMood,
            angered: nextMood === 'angered',
            revealedClueIds,
            ...(speechLine !== undefined ? { speechLine } : {}),
          };
          if (updated.angered !== slug.angered) {
            angeredChanged = true;
          }
          if (nextMood !== slug.mood) {
            mutatedEvents.push({ slug: updated, speechLine: speechLine ?? '' });
          }
          return updated;
        });
        state = {
          ...state,
          livingSlugs: nextSlugs,
          activeSlugs: nextSlugs,
          ...(clueAdded
            ? { bunkerPuzzle: { ...state.bunkerPuzzle, discoveredClueIds } }
            : {}),
        };
        if (angeredChanged) {
          refreshLocks();
        }
        for (const ev of mutatedEvents) {
          pushRawTicker(
            ev.slug.slugId,
            ev.slug.def.name.toUpperCase(),
            ev.speechLine,
            moodTone(ev.slug.mood),
          );
          for (const listener of listeners) listener.onSlugMutated?.(ev.slug);
        }

        if (
          pullsRemaining > 0 &&
          pullsRemaining <= 2 &&
          state.cycle.bankedImpressions + unbanked < state.cycle.currentCheckpointTarget
        ) {
          const proofSlug = nextSlugs.find((s) => s.slugId === 'slug_proofreader');
          const proofDef = proofSlug ? LIVING_SLUG_CATALOG[proofSlug.slugId] : undefined;
          if (proofSlug && proofDef && proofDef.onTightCheckLines.length > 0) {
            const line =
              proofDef.onTightCheckLines[replayRng.nextInt(proofDef.onTightCheckLines.length)] ??
              proofDef.onTightCheckLines[0];
            pushRawTicker(proofSlug.slugId, proofDef.name.toUpperCase(), line, 'warning');
          }
        }
      }

      if (pullsRemaining <= 0) {
        const passed = state.cycle.bankedImpressions + state.cycle.unbankedImpressions >= state.cycle.currentCheckpointTarget;
        const check =
          state.quota.proofChecks.find((pc) => pc.cycleNumber === Math.min(3, state.cycle.cycleNumber)) ??
          state.quota.proofChecks[2];
        finishProofCheck();
        for (const listener of listeners) {
          if (passed) listener.onProofCheckPassed?.(check);
          else listener.onProofCheckFailed?.(check, state.cycle.pendingGuillotineChops || 1);
          if (
            state.phase === 'game_over' ||
            state.phase === 'true_ending' ||
            state.phase === 'jam_complete'
          ) {
            listener.onRunEnded?.(state.phase, state);
          }
        }
      }
      emit();
      return finalResult;
    },

    toggleColumnHold: (col: PressCol) => {
      if (state.hands.penalties.columnHoldDisabled) return;
      if (state.phase !== 'press_active') return;
      const next = [...state.cycle.heldColumns] as [boolean, boolean, boolean, boolean, boolean];
      if (!next[col]) {
        const held = next.filter(Boolean).length;
        if (held >= clampsOwned) {
          lastHoldRefusal = holdRefusalReason(clampsOwned);
          pushTicker('system', 'COLUMN CLAMP', 'hold_refused', 'warning');
          for (const listener of jamListeners) listener.onHoldRefused?.(lastHoldRefusal);
          emit();
          return;
        }
      }
      next[col] = !next[col];
      lastHoldRefusal = null;
      state = { ...state, cycle: { ...state.cycle, heldColumns: next } };
      emit();
    },

    chooseGuillotineHand: (hand: HandSide) => {
      if (state.phase !== 'guillotine_choice') return;
      if (state.cycle.pendingGuillotineChops <= 0) return;
      const functional = hand === 'left' ? state.hands.effectiveLeftFingers : state.hands.effectiveRightFingers;
      const chosen: HandSide = functional > 0 ? hand : hand === 'left' ? 'right' : 'left';
      const other = chosen === 'left' ? state.hands.effectiveRightFingers : state.hands.effectiveLeftFingers;
      if ((chosen === 'left' ? state.hands.effectiveLeftFingers : state.hands.effectiveRightFingers) <= 0 && other <= 0) {
        state = { ...state, phase: 'game_over' };
        emit();
        return;
      }
      const cut = severFinger(state.hands, chosen, state.editionNumber, state.cycle.cycleNumber, digitSeq++);
      state = {
        ...state,
        hands: cut.hands,
        cycle: {
          ...state.cycle,
          pendingGuillotineChops: state.cycle.pendingGuillotineChops - 1,
        },
      };
      for (const listener of listeners) {
        listener.onFingerSevered?.(chosen, cut.digit, state.hands);
      }
      pushTicker('system', 'GUILLOTINE CLAMP', 'fingerLoss', 'danger');
      emitEditor('finger_lost', 'danger');
      if (state.livingSlugs.length > 0) {
        const speaker = state.livingSlugs[replayRng.nextInt(state.livingSlugs.length)];
        const speakerDef = LIVING_SLUG_CATALOG[speaker.slugId];
        if (speakerDef && speakerDef.onFingerLostLines.length > 0) {
          const line =
            speakerDef.onFingerLostLines[replayRng.nextInt(speakerDef.onFingerLostLines.length)] ??
            speakerDef.onFingerLostLines[0];
          pushRawTicker(speaker.slugId, speakerDef.name.toUpperCase(), line, 'danger');
        }
      }
      afterGuillotine();
      if (state.hands.penalties.lockedDieSlotsCount > 0) {
        const blankSlug = state.livingSlugs.find((s) => s.slugId === 'slug_blank_lead');
        const blankDef = blankSlug ? LIVING_SLUG_CATALOG[blankSlug.slugId] : undefined;
        if (blankSlug && blankDef && blankDef.onLockedRackLines.length > 0) {
          const line =
            blankDef.onLockedRackLines[replayRng.nextInt(blankDef.onLockedRackLines.length)] ??
            blankDef.onLockedRackLines[0];
          pushRawTicker(blankSlug.slugId, blankDef.name.toUpperCase(), line, 'warning');
        }
      }
      if (
        state.phase === 'game_over' ||
        state.phase === 'true_ending' ||
        state.phase === 'jam_complete'
      ) {
        for (const listener of listeners) listener.onRunEnded?.(state.phase, state);
      }
      emit();
    },

    smeltSeveredDigit: (digitId, targetHand) => {
      if (state.hands.penalties.crucibleGraftingDisabled) return;
      if (state.cycle.crucibleUsedThisEdition) return;
      if (state.phase !== 'between_cycles' && state.phase !== 'cycle_select') return;
      const digit = state.hands.severedDigits.find((d) => d.id === digitId);
      if (!digit || digit.smelted) return;
      if (digit.hand !== targetHand) return;
      const cast = castBrassSplint(state.hands, digitId, splintSeq++);
      const currentSlugs = state.activeSlugs ?? state.livingSlugs;
      const ladle = hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'smelt_stamps')
        ? 3
        : 0;
      const cleanCast = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        currentSlugs,
        'splint_clean_cast',
      );
      const redactedAdded = cleanCast
        ? Math.max(0, cast.splint.redactedWeightAdded - 1)
        : cast.splint.redactedWeightAdded;
      const bonusInk = cleanCast ? 15 : 0;
      const adjustedSplint = { ...cast.splint, redactedWeightAdded: redactedAdded };
      const adjustedHands = cleanCast
        ? {
            ...cast.hands,
            brassSplints: cast.hands.brassSplints.map((sp) =>
              sp.id === cast.splint.id ? adjustedSplint : sp,
            ),
          }
        : cast.hands;
      state = {
        ...state,
        hands: adjustedHands,
        economy: {
          ...state.economy,
          impressions: state.economy.impressions + bonusInk,
          brassStamps: state.economy.brassStamps + ladle,
        },
        cycle: {
          ...state.cycle,
          bankedImpressions: state.cycle.bankedImpressions + bonusInk,
          crucibleUsedThisEdition: true,
          redactedBarWeightBonus: state.cycle.redactedBarWeightBonus + redactedAdded,
        },
      };
      refreshLocks();
      for (const listener of listeners) listener.onBrassSplintCast?.(adjustedSplint, state.hands);
      emit();
    },

    graftDieOntoDie: (sourceInstanceId, targetInstanceId) => {
      if (state.hands.penalties.crucibleGraftingDisabled) return;
      if (state.cycle.crucibleUsedThisEdition) return;
      if (sourceInstanceId === targetInstanceId) return;
      const source = state.equippedDies.find((d) => d.instanceId === sourceInstanceId);
      const target = state.equippedDies.find((d) => d.instanceId === targetInstanceId);
      if (!source || !target) return;
      if (target.etchings.length >= target.maxEtchings) return;
      const etching = cloneEtching(source.etchings[0]);
      const ladle = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        state.activeSlugs ?? state.livingSlugs,
        'smelt_stamps',
      )
        ? 3
        : 0;
      state = {
        ...state,
        equippedDies: state.equippedDies
          .filter((d) => d.instanceId !== sourceInstanceId)
          .map((d) =>
            d.instanceId === targetInstanceId ? { ...d, etchings: [...d.etchings, etching] } : d,
          ),
        economy: { ...state.economy, brassStamps: state.economy.brassStamps + ladle },
        cycle: { ...state.cycle, crucibleUsedThisEdition: true },
      };
      refreshLocks();
      for (const listener of listeners) {
        listener.onCrucibleGrafted?.(etching, target.name);
      }
      emit();
    },

    graftDieOntoColumn: (sourceInstanceId, col) => {
      if (state.hands.penalties.crucibleGraftingDisabled) return;
      if (state.cycle.crucibleUsedThisEdition) return;
      const source = state.equippedDies.find((d) => d.instanceId === sourceInstanceId);
      if (!source) return;
      const etching = cloneEtching(source.etchings[0]);
      const ladle = hasActiveEffect(
        state.equippedDies,
        state.columnGrafts,
        state.activeSlugs ?? state.livingSlugs,
        'smelt_stamps',
      )
        ? 3
        : 0;
      const graft: ColumnGraft = { col, etching, sourceDieName: source.name };
      state = {
        ...state,
        equippedDies: state.equippedDies.filter((d) => d.instanceId !== sourceInstanceId),
        columnGrafts: [...state.columnGrafts.filter((g) => g.col !== col), graft],
        economy: { ...state.economy, brassStamps: state.economy.brassStamps + ladle },
        cycle: { ...state.cycle, crucibleUsedThisEdition: true },
      };
      refreshLocks();
      for (const listener of listeners) listener.onCrucibleGrafted?.(etching, `Column ${col + 1}`);
      emit();
    },

    graftDieOntoSlug: (sourceInstanceId, slugId) => {
      if (state.hands.penalties.crucibleGraftingDisabled) return;
      if (state.cycle.crucibleUsedThisEdition) return;
      const source = state.equippedDies.find((d) => d.instanceId === sourceInstanceId);
      if (!source) return;
      const currentSlugs = state.activeSlugs ?? state.livingSlugs;
      const targetSlug = currentSlugs.find((s) => s.slugId === slugId);
      if (!targetSlug) return;
      if (targetSlug.graftedEtchings.length >= 2) return;
      const def = LIVING_SLUG_CATALOG[targetSlug.slugId];
      if (!def) return;
      const etching = cloneEtching(source.etchings[0]);
      const angerLine =
        def.onGraftedAngerLines[replayRng.nextInt(def.onGraftedAngerLines.length)] ??
        def.onGraftedAngerLines[0] ??
        '';
      const ladle = hasActiveEffect(state.equippedDies, state.columnGrafts, currentSlugs, 'smelt_stamps')
        ? 3
        : 0;
      const updatedSlug: LivingSlugInstance = {
        ...targetSlug,
        graftedEtchings: [...targetSlug.graftedEtchings, etching],
        mood: 'angered',
        angered: true,
        speechLine: angerLine,
      };
      const nextSlugs = currentSlugs.map((s) => (s.slugId === slugId ? updatedSlug : s));
      state = {
        ...state,
        equippedDies: state.equippedDies.filter((d) => d.instanceId !== sourceInstanceId),
        livingSlugs: nextSlugs,
        activeSlugs: nextSlugs,
        economy: { ...state.economy, brassStamps: state.economy.brassStamps + ladle },
        cycle: { ...state.cycle, crucibleUsedThisEdition: true },
      };
      refreshLocks();
      pushReplayTicker('system', 'LEAD CRUCIBLE', 'slug_grafted', 'warning', {
        name: def.name,
      });
      pushRawTicker(updatedSlug.slugId, def.name.toUpperCase(), angerLine, 'danger');
      for (const listener of listeners) {
        listener.onCrucibleGrafted?.(etching, def.name);
        listener.onSlugMutated?.(updatedSlug);
      }
      emit();
    },

    notifyCrucibleHover: () => {
      if (crucibleHoverSpoken) return;
      const currentSlugs = state.activeSlugs ?? state.livingSlugs;
      if (currentSlugs.length === 0) return;
      const idx = replayRng.nextInt(currentSlugs.length);
      const target = currentSlugs[idx];
      const def = LIVING_SLUG_CATALOG[target.slugId];
      if (!def || def.onCrucibleHoverLines.length === 0) return;
      const line =
        def.onCrucibleHoverLines[replayRng.nextInt(def.onCrucibleHoverLines.length)] ??
        def.onCrucibleHoverLines[0];
      crucibleHoverSpoken = true;
      const updated: LivingSlugInstance = { ...target, speechLine: line };
      const nextSlugs = currentSlugs.map((s, i) => (i === idx ? updated : s));
      state = { ...state, livingSlugs: nextSlugs, activeSlugs: nextSlugs };
      pushRawTicker(updated.slugId, def.name.toUpperCase(), line, 'whisper');
      for (const listener of listeners) listener.onSlugMutated?.(updated);
      emit();
    },

    purchaseDumbwaiterOffer: (offerId) => {
      if (!state.dumbwaiter.canPurchase || state.hands.penalties.dumbwaiterPurchaseDisabled) return;
      const extraOffer = state.dumbwaiter.extraPullOffer;
      if (extraOffer && (offerId === 'offer_extra_pulls' || offerId === extraOffer.offerId)) {
        if (extraOffer.sold) return;
        if (state.economy.impressions < extraOffer.cost) return;
        const bonusPulls = SHOP.extraPulls?.bonusPulls ?? 2;
        const soldOffer: DumbwaiterOffer = { ...extraOffer, sold: true };
        state = {
          ...state,
          economy: {
            ...state.economy,
            impressions: Math.max(0, state.economy.impressions - soldOffer.cost),
          },
          cycle: {
            ...state.cycle,
            bankedImpressions: Math.max(0, state.cycle.bankedImpressions - soldOffer.cost),
            pendingBonusPulls: (state.cycle.pendingBonusPulls ?? 0) + bonusPulls,
            pullsTotal: state.cycle.pullsTotal + bonusPulls,
            pullsRemaining: state.cycle.pullsRemaining + bonusPulls,
          },
          dumbwaiter: {
            ...state.dumbwaiter,
            extraPullOffer: soldOffer,
          },
        };
        refreshLocks();
        pushReplayTicker('system', 'DUMBWAITER', 'extra_pulls_buy', 'neutral', { pulls: bonusPulls });
        for (const listener of listeners) listener.onDumbwaiterPurchased?.(soldOffer);
        emit();
        return;
      }
      const offer = state.dumbwaiter.offers.find((o) => o.offerId === offerId || o.dieDef?.id === offerId);
      if (!offer || offer.sold) return;
      if (state.economy.brassStamps < offer.cost) return;

      if (offer.offerId === 'offer_brass_clamp') {
        if (clampsOwned >= MAX_CLAMPS) return;
        clampsOwned += 1;
      } else if (offer.offerId.startsWith('offer_slug_')) {
        const slugId = offer.offerId.slice('offer_slug_'.length);
        if (!grantLivingSlugInternal(slugId, true)) return;
      } else if (offer.kind === 'cylinder_upgrade') {
        const up = SHOP.cylinderUpgrades.find((u) => offer.offerId === `offer_${u.id}`);
        if (!up) return;
        if (up.effectKey === 'add_pressure') cylinderPressureBonus += up.amount;
        if (up.effectKey === 'add_edition_mult') cylinderEditionBonus += up.amount;
      } else {
        const def = offer.dieDef ?? DIE_CATALOG[offerId];
        if (!def) return;
        if (state.equippedDies.length >= state.hands.penalties.activeDieSlotsMax) return;
        if (!engine.grantDie(def.id)) return;
      }

      const soldOffer: DumbwaiterOffer = { ...offer, sold: true };
      state = {
        ...state,
        economy: { ...state.economy, brassStamps: state.economy.brassStamps - soldOffer.cost },
        dumbwaiter: {
          ...state.dumbwaiter,
          offers: state.dumbwaiter.offers.map((o) => (o.offerId === soldOffer.offerId ? soldOffer : o)),
        },
      };
      refreshLocks();
      pushTicker('system', 'DUMBWAITER', 'shopBuy', 'neutral');
      emitEditor('shop_buy', 'neutral');
      for (const listener of listeners) listener.onDumbwaiterPurchased?.(soldOffer);
      emit();
    },

    restockDumbwaiter: () => {
      if (!state.dumbwaiter.canPurchase || state.hands.penalties.dumbwaiterPurchaseDisabled) return;
      const fumble = state.hands.penalties.restockStampFumble;
      const costInk = state.dumbwaiter.restockInkCost;
      if (state.economy.impressions < costInk) return;
      state = {
        ...state,
        economy: {
          ...state.economy,
          impressions: Math.max(0, state.economy.impressions - costInk),
          brassStamps: Math.max(0, state.economy.brassStamps - fumble),
        },
        cycle: {
          ...state.cycle,
          bankedImpressions: Math.max(0, state.cycle.bankedImpressions - costInk),
        },
        dumbwaiter: rollShopOffers(
          rng,
          state.dumbwaiter.restocksUsedThisEdition + 1,
          true,
          currentClampOffer(),
          rollSlugRestockOffer(),
        ),
      };
      for (const listener of listeners) listener.onDumbwaiterRestocked?.(costInk, fumble);
      emit();
    },

    selectDispatchNode: (nodeId) => {
      if (!state.dispatchBoard.visible || state.dispatchBoard.selectedNodeId !== null) return;
      const node = state.dispatchBoard.nodes.find((n) => n.id === nodeId);
      if (!node) return;
      const selected: DispatchNode = { ...node, visited: true, available: false };
      const stampGain = (node.stampBonus ?? 0) + (node.grantsCrucibleVisit ? 1 : 0);
      const nextRedactedBonus = Math.max(
        0,
        state.cycle.redactedBarWeightBonus + (node.redactedWeightDelta ?? 0),
      );
      let nextQuota = state.quota;
      let nextCheckpointTarget = state.cycle.currentCheckpointTarget;
      if (node.quotaModifier !== undefined && node.quotaModifier !== 1) {
        const newFinalQuota = Math.max(40, Math.round(state.quota.finalQuota * node.quotaModifier));
        nextQuota = makeQuota(state.editionNumber, newFinalQuota, activeDecree);
        nextCheckpointTarget = checkpointTarget(state.cycle.cycleNumber, nextQuota);
      }
      state = {
        ...state,
        economy: {
          ...state.economy,
          brassStamps: Math.max(0, state.economy.brassStamps + stampGain),
        },
        quota: nextQuota,
        cycle: {
          ...state.cycle,
          redactedBarWeightBonus: nextRedactedBonus,
          currentCheckpointTarget: nextCheckpointTarget,
          ...(node.grantsCrucibleVisit ? { crucibleUsedThisEdition: false } : {}),
        },
        dispatchBoard: {
          ...state.dispatchBoard,
          selectedNodeId: nodeId,
          nodes: state.dispatchBoard.nodes.map((n) =>
            n.id === nodeId ? selected : { ...n, available: false },
          ),
        },
      };
      if (node.grantsLivingSlugId) {
        grantLivingSlugInternal(node.grantsLivingSlugId, true);
      }
      pushReplayTicker('system', 'DISPATCH BOARD', 'dispatch_route', 'neutral', {
        title: node.title,
      });
      for (const listener of listeners) listener.onDispatchSelected?.(selected);
      emit();
    },

    inspectBrassPlate: () => {
      if (jamRuleset) return;
      persistedClueIds.add('clue_brass_plate');
      const discoveredClueIds = state.bunkerPuzzle.discoveredClueIds.includes('clue_brass_plate')
        ? state.bunkerPuzzle.discoveredClueIds
        : [...state.bunkerPuzzle.discoveredClueIds, 'clue_brass_plate'];
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          brassPlateOpened: true,
          cipherClueText: 'CONDUIT ORDER: MAIN BUS A -> PRESS RELAY B -> OVERRIDE C',
          discoveredClueIds,
        },
      };
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    toggleBreakerFuse: (slotIndex) => {
      if (jamRuleset) return;
      const targetSlot = state.bunkerPuzzle.fuseSlots.find((slot) => slot.slotIndex === slotIndex);
      if (!targetSlot) return;
      const currentOrder = [...(state.bunkerPuzzle.fuseActivationOrder ?? [])];

      if (targetSlot.powered) {
        const fuseSlots = state.bunkerPuzzle.fuseSlots.map((slot) =>
          slot.slotIndex === slotIndex
            ? { ...slot, installedFuseId: null, powered: false }
            : slot,
        );
        const nextOrder = currentOrder.filter((idx) => idx !== slotIndex);
        state = {
          ...state,
          bunkerPuzzle: {
            ...state.bunkerPuzzle,
            fuseSlots,
            fuseActivationOrder: nextOrder,
            requiredFuseOrder: [0, 1, 2],
            lastShortCircuit: false,
          },
        };
        for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
        emit();
        return;
      }

      const expectedSlot = REQUIRED_FUSE_ORDER[currentOrder.length];
      if (slotIndex !== expectedSlot) {
        const fuseSlots = state.bunkerPuzzle.fuseSlots.map((slot) => ({
          ...slot,
          installedFuseId: null,
          powered: false,
        }));
        state = {
          ...state,
          bunkerPuzzle: {
            ...state.bunkerPuzzle,
            fuseSlots,
            fuseActivationOrder: [],
            requiredFuseOrder: [0, 1, 2],
            lastShortCircuit: true,
          },
        };
        pushReplayTicker('system', 'WALL 4 BREAKER', 'breaker_short', 'warning');
        for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
        emit();
        return;
      }

      const fuseSlots = state.bunkerPuzzle.fuseSlots.map((slot) =>
        slot.slotIndex === slotIndex
          ? { ...slot, installedFuseId: `fuse_${slotIndex}`, powered: true }
          : slot,
      );
      const nextOrder = [...currentOrder, slotIndex];
      const solvedNow = nextOrder.length === REQUIRED_FUSE_ORDER.length;
      const breakerSequenceSolved = solvedNow || state.bunkerPuzzle.breakerSequenceSolved;
      const archiveDrawers = solvedNow
        ? state.bunkerPuzzle.archiveDrawers.map((drawer) =>
            drawer.drawerId === 'drawer_2' ? { ...drawer, locked: false } : drawer,
          )
        : state.bunkerPuzzle.archiveDrawers;
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          fuseSlots,
          fuseActivationOrder: nextOrder,
          requiredFuseOrder: [0, 1, 2],
          lastShortCircuit: false,
          breakerSequenceSolved,
          archiveDrawers,
        },
      };
      if (solvedNow) {
        pushReplayTicker('system', 'WALL 4 BREAKER', 'breaker_solved', 'triumph');
      }
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    setBunkerEscapeMode: (escapeMode) => {
      jamRuleset = !escapeMode;
      performReset(seed);
      emitEditor('run_start', 'warning');
      emitCensorDecree(activeDecree);
      emit();
    },

    hydrateMetaClues: (clueIds) => {
      for (const rawId of clueIds) {
        const id = typeof rawId === 'string' ? rawId.trim() : '';
        if (id) persistedClueIds.add(id);
      }
      const merged = Array.from(
        new Set([...state.bunkerPuzzle.discoveredClueIds, ...persistedClueIds]),
      );
      const restoreCipher =
        !jamRuleset &&
        persistedClueIds.has('clue_brass_plate') &&
        state.bunkerPuzzle.cipherClueText === null;
      if (merged.length !== state.bunkerPuzzle.discoveredClueIds.length || restoreCipher) {
        state = {
          ...state,
          bunkerPuzzle: {
            ...state.bunkerPuzzle,
            discoveredClueIds: merged,
            ...(restoreCipher
              ? { cipherClueText: 'CONDUIT ORDER: MAIN BUS A -> PRESS RELAY B -> OVERRIDE C' }
              : {}),
          },
        };
      }
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    openArchiveDrawer: (drawerId) => {
      if (jamRuleset) return;
      let hasMasterOverrideKey = state.bunkerPuzzle.hasMasterOverrideKey;
      const archiveDrawers = state.bunkerPuzzle.archiveDrawers.map((drawer) => {
        if (drawer.drawerId !== drawerId || drawer.locked) return drawer;
        if (drawerId === 'drawer_1') {
          return {
            ...drawer,
            opened: true,
            contentsSummary: 'PROOF LEDGER: CENSOR QUOTAS FALSIFIED SINCE 1921',
          };
        }
        if (drawerId === 'drawer_2') {
          hasMasterOverrideKey = true;
          return {
            ...drawer,
            opened: true,
            contentsSummary: 'MASTER OVERRIDE KEY RECOVERED',
          };
        }
        return { ...drawer, opened: true };
      });
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          archiveDrawers,
          hasMasterOverrideKey,
        },
      };
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    armFinalOverride: () => {
      if (jamRuleset) return;
      if (!state.bunkerPuzzle.hasMasterOverrideKey) return;
      state = {
        ...state,
        bunkerPuzzle: { ...state.bunkerPuzzle, finalOverrideArmed: true },
      };
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    updateSettings: (patch) => {
      state = { ...state, settings: { ...state.settings, ...patch } };
      emit();
    },

    resetRun: (nextSeed) => {
      performReset(nextSeed ?? seed);
      emitEditor('run_start', 'warning');
      emitCensorDecree(activeDecree);
      emit();
    },

    selectPressLoadout: (id) => {
      const loadout = PRESS_LOADOUT_CATALOG[id];
      if (!loadout || !loadout.unlocked) return;
      activeLoadoutId = id;
      performReset(seed);
      pushReplayTicker('system', 'LOADOUT RACK', 'loadout_selected', 'neutral', {
        name: loadout.name,
      });
      emitCensorDecree(activeDecree);
      emit();
    },

    grantClamp: () => {
      if (clampsOwned >= MAX_CLAMPS) return false;
      clampsOwned += 1;
      return true;
    },

    grantLivingSlug: (slugId) => {
      const instance = grantLivingSlugInternal(slugId, true);
      if (instance) emit();
      return instance;
    },

    grantDie: (dieId) => {
      if (!DIE_CATALOG[dieId]) return false;
      if (state.equippedDies.length >= 6) return false;
      const slot = state.equippedDies.length;
      state = {
        ...state,
        equippedDies: [...state.equippedDies, instantiateDie(dieId, slot, dieSeq++)],
      };
      refreshLocks();
      return true;
    },
  };

  function performReset(nextSeed: number): void {
    seed = nextSeed;
    rng = createRng(seed);
    replayRng = createReplayRng(seed);
    pullSeq = 0;
    dieSeq = 1;
    digitSeq = 1;
    splintSeq = 1;
    bypassUsedThisEdition = false;
    pullsThisRun = 0;
    tickerSeq = 1;
    shopOpen = false;
    cylinderPressureBonus = 0;
    cylinderEditionBonus = 0;
    editionHits = [];
    lastHeadline = null;
    usedHeadlines = new Set<string>();
    clampsOwned = STARTING_CLAMPS;
    lastHoldRefusal = null;
    lastQuotaReveal = null;
    lastSurplusScrip = 0;
    lastProofCheckPassed = null;
    boltPullsThisCycle = 0;
    timesFulfilled = 0;
    crucibleHoverSpoken = false;
    seditiousAmpWeightGainedThisEdition = 0;
    state = createInitialState(seed);
    applyStartingLoadoutItems(true);
  }

  applyStartingLoadoutItems(false);

  return engine;
}

export function createDeadpressEngine(
  seed?: number,
  options?: RunManagerOptions,
): DeadpressEngine {
  return createRunManager(seed, options);
}
