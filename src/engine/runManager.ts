/**
 * Edition / cycle / economy / guillotine / crucible run manager.
 * Implements DeadpressEngine against shared contracts.
 */

import {
  type AccessibilitySettings,
  type BunkerPuzzleState,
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
  type HandSide,
  type PressCol,
  type ProofCheck,
  type PullResult,
  type ScoringPatternHit,
  type TriggeredEffectLog,
} from '../contracts/types';
import {
  ASTERISM_GLYPH_ID,
  DIE_CATALOG,
  DIE_LIST,
  GLYPH_CATALOG,
  MANICULE_GLYPH_ID,
  MAX_CLAMPS,
  PATTERN_CATALOG,
  fullScreenReprintJam,
  QUOTAS,
  SHOP,
  STARTING_CLAMPS,
  clampPriceForQuota,
  clampReadout,
  getDie,
  holdJamChance,
  holdRefusalReason,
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

function createPuzzleState(): BunkerPuzzleState {
  return {
    brassPlateOpened: false,
    cipherClueText: null,
    discoveredClueIds: [],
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
  };
}

function createDispatchBoard(edition: number): DispatchBoardState {
  const nodes: DispatchNode[] = [0, 1, 2].map((lane) => ({
    id: `node_${edition}_${lane}`,
    lane: lane as 0 | 1 | 2,
    type: 'standard_press',
    title: `ROUTE ${lane + 1}`,
    description: 'Sprint 3 dispatch stub — selectable so UI events can fire.',
    rewardSummary: 'Pending Sprint 3',
    nextNodeIds: [],
    visited: false,
    available: true,
  }));
  return { visible: false, currentEdition: edition, nodes, selectedNodeId: null };
}

function rollShopOffers(
  rng: SeededRng,
  restocksUsed: number,
  canPurchase: boolean,
  clampOffer?: DumbwaiterOffer | null,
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
  return {
    offers: picked,
    restockInkCost: SHOP.restockInkCost,
    restocksUsedThisEdition: restocksUsed,
    canPurchase,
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

function makeQuota(editionNumber: number, finalQuota: number): EditionQuota {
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

function hasEffect(dies: readonly DieInstance[], grafts: readonly ColumnGraft[], key: string): boolean {
  if (dies.some((d) => d.etchings.some((e) => e.effectKey === key))) return true;
  return grafts.some((g) => g.etching.effectKey === key);
}

function effectAmount(
  dies: readonly DieInstance[],
  grafts: readonly ColumnGraft[],
  key: string,
  fallback: number,
  hotMold: boolean,
): number {
  let total = 0;
  const visit = (etching: EtchingDef, grafted: boolean) => {
    if (etching.effectKey !== key) return;
    const raw = Number(etching.params.amount ?? fallback);
    total += grafted && hotMold ? raw * 1.25 : raw;
  };
  for (const die of dies) {
    die.etchings.forEach((e, i) => visit(e, i > 0));
  }
  for (const graft of grafts) visit(graft.etching, true);
  return total;
}

export interface RunManager extends DeadpressEngine {
  grantDie(dieId: string): boolean;
  grantClamp(): boolean;
  startNextCycle(mode?: CycleMode): void;
  subscribeJam(events: JamEngineEvents): () => void;
  getJamSnapshot(): JamRunSnapshot;
}

export function createRunManager(initialSeed = 192401): RunManager {
  let seed = initialSeed;
  let rng: SeededRng = createRng(seed);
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
  let state: GameState = createInitialState(seed);
  const listeners = new Set<EngineEvents>();
  const jamListeners = new Set<JamEngineEvents>();
  type JamAwareEvents = EngineEvents & JamEngineEvents;
  const jamRuleset = QUOTAS.jamRuleset !== false;

  function emit(): void {
    for (const listener of listeners) listener.onStateChanged?.(state);
  }

  function fingersRemaining(): number {
    return state.hands.effectiveLeftFingers + state.hands.effectiveRightFingers;
  }

  function currentHoldJam(held: number): number {
    const grid = state.lastPull?.grid;
    const full = held >= 5 && grid && grid.every((col) => col.every((cell) => cell === grid[0][0]));
    if (full && grid) {
      return fullScreenReprintJam(
        scorePressGrid(grid, { pullIndex: 1, fingersRemaining: fingersRemaining() }).rawImpressions,
      );
    }
    return holdJamChance(held);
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

  function createInitialState(runSeed: number): GameState {
    const firstQuota = rollFirstQuota(rng, quotaCurve());
    const quota = makeQuota(1, firstQuota);
    lastQuotaReveal = { editionNumber: 1, oldQuota: 0, newQuota: firstQuota, jump: firstQuota };
    return {
      seed: runSeed,
      phase: 'cycle_select',
      jamRuleset: true,
      lastHeadline: null,
      runId: `run-${runSeed}`,
      editionNumber: 1,
      totalEditions: QUOTAS.totalEditions,
      economy: {
        impressions: QUOTAS.startingImpressions,
        brassStamps: QUOTAS.startingStamps,
        editionMult: 1,
      },
      quota,
      cycle: emptyCycle(quota),
      hands: createHandState(),
      glyphCatalog: GLYPH_CATALOG,
      patternCatalog: PATTERN_CATALOG,
      equippedDies: [],
      columnGrafts: [],
      livingSlugs: [],
      dumbwaiter: rollShopOffers(rng, 0, false, {
        offerId: 'offer_brass_clamp',
        kind: 'cylinder_upgrade',
        name: SHOP.brassClamp?.name ?? 'Brass Clamp',
        description: SHOP.brassClamp?.description ?? '+1 column clamp',
        currency: 'stamps',
        cost: clampPriceForQuota(quota.finalQuota),
        sold: false,
      }),
      dispatchBoard: createDispatchBoard(1),
      bunkerPuzzle: createPuzzleState(),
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
    const tourniquet = hasEffect(unlockedDies(dies), state.columnGrafts, 'blood_ink_double');
    const hands = applyBloodInkRate(state.hands, tourniquet ? 0.3 : 0.15);
    state = {
      ...state,
      equippedDies: activeDies(dies, hands.penalties.activeDieSlotsMax),
      hands,
      economy: {
        ...state.economy,
        editionMult: hands.bloodInkMult + cylinderEditionBonus,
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
    const dies = unlockedDies(state.equippedDies);
    const effects: TriggeredEffectLog[] = [];
    let next = hits.map((h) => ({ ...h }));
    let steps = 0;
    const guard = () => {
      steps += 1;
      if (steps > QUOTAS.maxTriggerSteps) {
        throw new Error('DEADPRESS trigger loop guard tripped');
      }
    };

    if (hasEffect(dies, state.columnGrafts, 'halftone_mult') && next.length >= 3) {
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

    if (hasEffect(dies, state.columnGrafts, 'censor_mult') && redactedCount > 0 && redactedCount < 3) {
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

    if (hasEffect(dies, state.columnGrafts, 'retrigger_last_pattern') && next.length > 0) {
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

    return { hits: next, total: next.reduce((sum, h) => sum + h.score, 0), effects };
  }

  function computePullPressure(pullsUsedNext: number): number {
    const dies = unlockedDies(state.equippedDies);
    const hotMold = hasEffect(dies, state.columnGrafts, 'hot_mold_bonus');
    let pressure = state.cycle.pressure + cylinderPressureBonus;
    if (pullsUsedNext === 1) {
      pressure += effectAmount(dies, state.columnGrafts, 'add_pressure_pull_1', 2, hotMold);
    }
    const interval = 3;
    if (hasEffect(dies, state.columnGrafts, 'add_pressure_interval') && pullsUsedNext % interval === 0) {
      pressure += effectAmount(dies, state.columnGrafts, 'add_pressure_interval', 4, hotMold);
    }
    if (hasEffect(dies, state.columnGrafts, 'add_pressure_streak')) {
      pressure += state.cycle.consecutiveHits * effectAmount(dies, state.columnGrafts, 'add_pressure_streak', 1, hotMold);
    }
    return pressure;
  }

  function beginCycle(mode: CycleMode): void {
    const cfg = QUOTAS.modes.find((m) => m.mode === mode) ?? QUOTAS.modes[0];
    const cap = state.hands.penalties.maxPullsPerCycleCap;
    const pullsTotal = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;
    const cycleNumber = state.cycle.cycleNumber;
    boltPullsThisCycle = 0;
    lastHoldRefusal = null;
    state = {
      ...state,
      phase: 'press_active',
      cycle: {
        ...state.cycle,
        selectedMode: mode,
        availableModes: QUOTAS.modes,
        pullsTotal,
        pullsRemaining: pullsTotal,
        pullsUsed: 0,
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
    revealHeadline();
    timesFulfilled += 1;
    if (nextEdition > state.totalEditions) {
      if (jamRuleset) {
        state = { ...state, phase: 'true_ending' };
        pushTicker('chief_editor', 'CHIEF EDITOR', 'jamWin', 'triumph');
      } else {
        state = { ...state, phase: 'true_ending' };
      }
      return;
    }
    const reveal = rollNextQuota(rng, state.quota.finalQuota, timesFulfilled, quotaCurve());
    lastQuotaReveal = reveal;
    const quota = makeQuota(nextEdition, reveal.newQuota);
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
      dispatchBoard: createDispatchBoard(nextEdition),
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
      };
    },

    selectCycleMode: (mode) => {
      if (state.phase === 'game_over' || state.phase === 'true_ending' || state.phase === 'guillotine_choice') {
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

      const dies = unlockedDies(state.equippedDies);
      const canBypass =
        hasEffect(dies, state.columnGrafts, 'bypass_blackout') && !bypassUsedThisEdition;
      const typeCase = hasEffect(dies, state.columnGrafts, 'boost_sec_amp');
      const pamphlet = hasEffect(dies, state.columnGrafts, 'hazard_wild_dag');
      const bonus = typeCase ? state.editionNumber : 0;
      pullSeq += 1;

      const heldCount = state.cycle.heldColumns.filter(Boolean).length;
      const previous = state.lastPull?.grid;
      const fullHeld =
        heldCount >= 5 &&
        previous &&
        previous.every((col) => col.every((cell) => cell === previous[0][0]));
      const reprintJam = fullHeld
        ? fullScreenReprintJam(scorePressGrid(previous, { pullIndex: pullSeq, fingersRemaining: fingersRemaining() }).rawImpressions)
        : holdJamChance(heldCount);

      const result = resolvePressPull({
        rng,
        pullIndex: pullSeq,
        pressure: computePullPressure(state.cycle.pullsUsed + 1),
        consecutiveMisses: state.cycle.consecutiveMisses,
        consecutiveHits: state.cycle.consecutiveHits,
        editionMult: state.economy.editionMult,
        unbankedImpressions: state.cycle.unbankedImpressions,
        blackoutBypassDieId: canBypass ? 'bypass_fuse' : null,
        bonusPullsOnBypass: 3,
        inkCost,
        redactedWeightBonus: state.cycle.redactedBarWeightBonus,
        heldColumns: state.hands.penalties.columnHoldDisabled
          ? [false, false, false, false, false]
          : state.cycle.heldColumns,
        previousGrid: state.lastPull?.grid ?? null,
        leverJamChance: Math.min(0.985, state.hands.penalties.leverJamChance + reprintJam),
        glyphBaseBonus: typeCase ? { slug_sec: bonus, slug_amp: bonus } : undefined,
        hazardWildFor: pamphlet ? 'slug_dag' : null,
        fingersRemaining: fingersRemaining(),
        boltPullsGrantedThisCycle: boltPullsThisCycle,
        maxHeldColumns: clampsOwned,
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
      const mods = wipe
        ? { hits: result.patternHits, total: 0, effects: [] as TriggeredEffectLog[] }
        : applyScoreMods(result.patternHits, result.redactedCount);
      const gained = wipe ? 0 : mods.total;
      const unbanked = wipe ? 0 : state.cycle.unbankedImpressions + gained;
      const pity =
        result.consecutiveMisses >= 3 ? 3 + (result.consecutiveMisses - 3) : 0;
      const pullsRemaining = Math.max(0, state.cycle.pullsRemaining - 1 + result.bonusPullsGranted);
      const pullsUsed = state.cycle.pullsUsed + 1;
      const finalResult: PullResult = {
        ...result,
        patternHits: mods.hits,
        totalImpressions: gained,
        impressionsBurned: wipe ? state.cycle.unbankedImpressions : 0,
        triggeredEffects: mods.effects,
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

      if (pullsRemaining <= 0) {
        const passed = state.cycle.bankedImpressions + state.cycle.unbankedImpressions >= state.cycle.currentCheckpointTarget;
        const check =
          state.quota.proofChecks.find((pc) => pc.cycleNumber === Math.min(3, state.cycle.cycleNumber)) ??
          state.quota.proofChecks[2];
        finishProofCheck();
        for (const listener of listeners) {
          if (passed) listener.onProofCheckPassed?.(check);
          else listener.onProofCheckFailed?.(check, state.cycle.pendingGuillotineChops || 1);
          if (state.phase === 'game_over' || state.phase === 'true_ending') {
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
      afterGuillotine();
      if (state.phase === 'game_over' || state.phase === 'true_ending') {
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
      if (digit.hand !== targetHand) {
        // Splints restore the severed digit's own hand; targetHand is accepted for the contract.
      }
      const cast = castBrassSplint(state.hands, digitId, splintSeq++);
      const ladle = hasEffect(unlockedDies(state.equippedDies), state.columnGrafts, 'smelt_stamps') ? 3 : 0;
      state = {
        ...state,
        hands: cast.hands,
        economy: { ...state.economy, brassStamps: state.economy.brassStamps + ladle },
        cycle: {
          ...state.cycle,
          crucibleUsedThisEdition: true,
          redactedBarWeightBonus: state.cycle.redactedBarWeightBonus + cast.splint.redactedWeightAdded,
        },
      };
      refreshLocks();
      for (const listener of listeners) listener.onBrassSplintCast?.(cast.splint, state.hands);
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
      const ladle = hasEffect(unlockedDies(state.equippedDies), state.columnGrafts, 'smelt_stamps') ? 3 : 0;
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
      const ladle = hasEffect(unlockedDies(state.equippedDies), state.columnGrafts, 'smelt_stamps') ? 3 : 0;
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

    purchaseDumbwaiterOffer: (offerId) => {
      if (!state.dumbwaiter.canPurchase || state.hands.penalties.dumbwaiterPurchaseDisabled) return;
      const offer = state.dumbwaiter.offers.find((o) => o.offerId === offerId || o.dieDef?.id === offerId);
      if (!offer || offer.sold) return;
      if (state.economy.brassStamps < offer.cost) return;

      if (offer.offerId === 'offer_brass_clamp') {
        if (clampsOwned >= MAX_CLAMPS) return;
        clampsOwned += 1;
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
        ),
      };
      for (const listener of listeners) listener.onDumbwaiterRestocked?.(costInk, fumble);
      emit();
    },

    selectDispatchNode: (nodeId) => {
      if (jamRuleset) return;
      const node = state.dispatchBoard.nodes.find((n) => n.id === nodeId);
      if (!node) return;
      const selected: DispatchNode = { ...node, visited: true, available: false };
      state = {
        ...state,
        dispatchBoard: {
          ...state.dispatchBoard,
          selectedNodeId: nodeId,
          nodes: state.dispatchBoard.nodes.map((n) => (n.id === nodeId ? selected : n)),
        },
      };
      for (const listener of listeners) listener.onDispatchSelected?.(selected);
      emit();
    },

    inspectBrassPlate: () => {
      if (jamRuleset) return;
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          brassPlateOpened: true,
          cipherClueText: state.bunkerPuzzle.cipherClueText ?? 'Sprint 3 cipher stub.',
        },
      };
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    toggleBreakerFuse: (slotIndex) => {
      if (jamRuleset) return;
      const fuseSlots = state.bunkerPuzzle.fuseSlots.map((slot) =>
        slot.slotIndex === slotIndex
          ? {
              ...slot,
              installedFuseId: slot.installedFuseId ? null : `fuse_${slotIndex}`,
              powered: !slot.powered,
            }
          : slot,
      );
      state = { ...state, bunkerPuzzle: { ...state.bunkerPuzzle, fuseSlots } };
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    openArchiveDrawer: (drawerId) => {
      if (jamRuleset) return;
      const archiveDrawers = state.bunkerPuzzle.archiveDrawers.map((drawer) =>
        drawer.drawerId === drawerId && !drawer.locked ? { ...drawer, opened: true } : drawer,
      );
      state = { ...state, bunkerPuzzle: { ...state.bunkerPuzzle, archiveDrawers } };
      for (const listener of listeners) listener.onBreakerChanged?.(state.bunkerPuzzle);
      emit();
    },

    armFinalOverride: () => {
      if (jamRuleset) return;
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
      seed = nextSeed ?? seed;
      rng = createRng(seed);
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
      state = createInitialState(seed);
      emitEditor('run_start', 'warning');
      emit();
    },

    grantClamp: () => {
      if (clampsOwned >= MAX_CLAMPS) return false;
      clampsOwned += 1;
      return true;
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

  return engine;
}

export function createDeadpressEngine(seed?: number): DeadpressEngine {
  return createRunManager(seed);
}
