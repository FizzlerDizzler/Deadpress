/**
 * TEMPORARY SPRINT 1 STUB ENGINE ADAPTER
 *
 * Implements `DeadpressEngine` solely so the 4-wall PixiJS shell is playable
 * and visually verifiable BEFORE Grok Build's real `src/engine/` and
 * `src/data/*.json` merge at Sync Checkpoint 1.
 *
 * Rules:
 * - Uses a deterministic Mulberry32 PRNG (never `Math.random()`).
 * - UI/Scene components MUST NOT import constants from this file; they read
 *   everything strictly via `GameState` and `src/contracts/types.ts`.
 */

import {
  PRESS_COLS,
  PRESS_ROWS,
  type AccessibilitySettings,
  type BrassSplint,
  type BunkerPuzzleState,
  type CensorDecree,
  type ColumnGraft,
  type CycleMode,
  type CycleModeConfig,
  type DeadpressEngine,
  type DieInstance,
  type DispatchNode,
  type DumbwaiterOffer,
  type EditionQuota,
  type EngineEvents,
  type FingerIndex,
  type FingerPenalty,
  type FingerStatus,
  type GameState,
  type GlyphDef,
  type GlyphId,
  type GridCoord,
  type HandPenalties,
  type HandSide,
  type HandState,
  type HeadlineReveal,
  type JamEngineEvents,
  type LivingSlugDef,
  type LivingSlugId,
  type LivingSlugInstance,
  type PatternDef,
  type PatternId,
  type PressCell,
  type PressCol,
  type PressColumnCells,
  type PressGrid,
  type PressLoadoutDef,
  type PressLoadoutId,
  type PressRow,
  type ProofCheck,
  type PullResult,
  type ScoringPatternHit,
  type SeveredDigit,
  type SlugMood,
  type TickerMessage,
} from '../contracts';

function mulberry32(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state = (state + 0x6d2b79f5) >>> 0;
    let t = Math.imul(state ^ (state >>> 15), 1 | state);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const STUB_GLYPH_CATALOG: Record<string, GlyphDef> = {
  slug_dot: {
    id: 'slug_dot',
    name: 'Lead Period',
    symbol: '•',
    baseValue: 2,
    baseWeight: 22,
    kind: 'standard',
    visualMotif: 'Small stamped dot',
  },
  slug_sec: {
    id: 'slug_sec',
    name: 'Section Mark',
    symbol: '§',
    baseValue: 3,
    baseWeight: 18,
    kind: 'standard',
    visualMotif: 'Ornate double-S',
  },
  slug_cog: {
    id: 'slug_cog',
    name: 'Brass Cog',
    symbol: '⚙',
    baseValue: 4,
    baseWeight: 15,
    kind: 'standard',
    visualMotif: 'Industrial gear',
  },
  slug_amp: {
    id: 'slug_amp',
    name: 'Ampersand',
    symbol: '&',
    baseValue: 6,
    baseWeight: 12,
    kind: 'standard',
    visualMotif: 'Heavy serif &',
  },
  slug_dag: {
    id: 'slug_dag',
    name: 'Obelisk',
    symbol: '†',
    baseValue: 8,
    baseWeight: 10,
    kind: 'standard',
    visualMotif: "Printer's dagger mark",
  },
  slug_eye: {
    id: 'slug_eye',
    name: 'Editorial Eye',
    symbol: '◉',
    baseValue: 12,
    baseWeight: 7,
    kind: 'standard',
    visualMotif: 'Engraved halftone eye',
  },
  slug_crown: {
    id: 'slug_crown',
    name: 'Masthead Seal',
    symbol: '✦',
    baseValue: 20,
    baseWeight: 4,
    kind: 'standard',
    visualMotif: 'Art-Deco sunburst seal',
  },
  hazard_red: {
    id: 'hazard_red',
    name: 'Redacted Bar',
    symbol: '█',
    baseValue: 0,
    baseWeight: 2,
    kind: 'hazard',
    visualMotif: 'Thick black ink smear',
    colorHex: '#C1121F',
  },
};

function buildRowShapes(length: number): GridCoord[][] {
  const shapes: GridCoord[][] = [];
  for (let row = 0; row < PRESS_ROWS; row += 1) {
    for (let start = 0; start <= PRESS_COLS - length; start += 1) {
      const cells: GridCoord[] = [];
      for (let i = 0; i < length; i += 1) {
        cells.push({ col: (start + i) as PressCol, row: row as PressRow });
      }
      shapes.push(cells);
    }
  }
  return shapes;
}

function buildColShapes(): GridCoord[][] {
  const shapes: GridCoord[][] = [];
  for (let col = 0; col < PRESS_COLS; col += 1) {
    shapes.push([
      { col: col as PressCol, row: 0 },
      { col: col as PressCol, row: 1 },
      { col: col as PressCol, row: 2 },
    ]);
  }
  return shapes;
}

function buildDiag3Shapes(): GridCoord[][] {
  const shapes: GridCoord[][] = [];
  for (let start = 0; start <= PRESS_COLS - 3; start += 1) {
    shapes.push([
      { col: start as PressCol, row: 0 },
      { col: (start + 1) as PressCol, row: 1 },
      { col: (start + 2) as PressCol, row: 2 },
    ]);
    shapes.push([
      { col: start as PressCol, row: 2 },
      { col: (start + 1) as PressCol, row: 1 },
      { col: (start + 2) as PressCol, row: 0 },
    ]);
  }
  return shapes;
}

function buildCross5Shapes(): GridCoord[][] {
  const shapes: GridCoord[][] = [];
  for (let c = 1; c <= PRESS_COLS - 2; c += 1) {
    shapes.push([
      { col: c as PressCol, row: 0 },
      { col: (c - 1) as PressCol, row: 1 },
      { col: c as PressCol, row: 1 },
      { col: (c + 1) as PressCol, row: 1 },
      { col: c as PressCol, row: 2 },
    ]);
  }
  return shapes;
}

function buildX5Shapes(): GridCoord[][] {
  const shapes: GridCoord[][] = [];
  for (let c = 1; c <= PRESS_COLS - 2; c += 1) {
    shapes.push([
      { col: (c - 1) as PressCol, row: 0 },
      { col: (c + 1) as PressCol, row: 0 },
      { col: c as PressCol, row: 1 },
      { col: (c - 1) as PressCol, row: 2 },
      { col: (c + 1) as PressCol, row: 2 },
    ]);
  }
  return shapes;
}

const ALL_CELLS: GridCoord[] = [];
for (let c = 0; c < PRESS_COLS; c += 1) {
  for (let r = 0; r < PRESS_ROWS; r += 1) {
    ALL_CELLS.push({ col: c as PressCol, row: r as PressRow });
  }
}

const FRAME_10_CELLS: GridCoord[] = ALL_CELLS.filter(
  (p) => p.row === 0 || p.row === 2 || p.col === 0 || p.col === 4,
);

const STUB_PATTERN_CATALOG: Record<PatternId, PatternDef> = {
  row_3: {
    id: 'row_3',
    name: 'Row of 3',
    description: 'Three horizontally adjacent matching glyphs.',
    multiplier: 1.0,
    cellCount: 3,
    shapes: buildRowShapes(3),
    cascadeOrder: 1,
  },
  col_3: {
    id: 'col_3',
    name: 'Full Column',
    description: 'All three rows of a single cylinder match.',
    multiplier: 1.2,
    cellCount: 3,
    shapes: buildColShapes(),
    cascadeOrder: 2,
  },
  diag_3: {
    id: 'diag_3',
    name: 'Diagonal 3',
    description: 'Three diagonally adjacent matching glyphs.',
    multiplier: 1.5,
    cellCount: 3,
    shapes: buildDiag3Shapes(),
    cascadeOrder: 3,
  },
  row_4: {
    id: 'row_4',
    name: 'Row of 4',
    description: 'Four horizontally adjacent matching glyphs.',
    multiplier: 2.0,
    cellCount: 4,
    shapes: buildRowShapes(4),
    cascadeOrder: 4,
  },
  corner_4: {
    id: 'corner_4',
    name: 'Four Corners',
    description: 'All four outer corners of the 5×3 sheet.',
    multiplier: 2.5,
    cellCount: 4,
    shapes: [
      [
        { col: 0, row: 0 },
        { col: 4, row: 0 },
        { col: 0, row: 2 },
        { col: 4, row: 2 },
      ],
    ],
    cascadeOrder: 5,
  },
  row_5: {
    id: 'row_5',
    name: 'Full Line',
    description: 'All five columns of one horizontal row match.',
    multiplier: 3.5,
    cellCount: 5,
    shapes: buildRowShapes(5),
    cascadeOrder: 6,
  },
  cross_5: {
    id: 'cross_5',
    name: 'Plus Cross',
    description: 'Plus-sign (+) of 5 matching cells.',
    multiplier: 4.0,
    cellCount: 5,
    shapes: buildCross5Shapes(),
    cascadeOrder: 7,
  },
  zig_5: {
    id: 'zig_5',
    name: 'Zig-Zag 5',
    description: 'V or inverted-V across 5 columns.',
    multiplier: 4.5,
    cellCount: 5,
    shapes: [
      [
        { col: 0, row: 0 },
        { col: 1, row: 1 },
        { col: 2, row: 2 },
        { col: 3, row: 1 },
        { col: 4, row: 0 },
      ],
      [
        { col: 0, row: 2 },
        { col: 1, row: 1 },
        { col: 2, row: 0 },
        { col: 3, row: 1 },
        { col: 4, row: 2 },
      ],
    ],
    cascadeOrder: 8,
  },
  x_5: {
    id: 'x_5',
    name: 'X-Cross',
    description: 'Full 5-cell X-cross in a 3×3 block.',
    multiplier: 5.0,
    cellCount: 5,
    shapes: buildX5Shapes(),
    cascadeOrder: 9,
  },
  frame_10: {
    id: 'frame_10',
    name: 'Perimeter Frame',
    description: 'Outer perimeter ring matching.',
    multiplier: 7.0,
    cellCount: 12,
    shapes: [FRAME_10_CELLS],
    cascadeOrder: 10,
  },
  masthead_15: {
    id: 'masthead_15',
    name: 'Full Masthead',
    description: 'All 15 cells of the proof sheet identical.',
    multiplier: 12.0,
    cellCount: 15,
    shapes: [ALL_CELLS],
    cascadeOrder: 11,
  },
};

const STUB_MODES: readonly CycleModeConfig[] = [
  {
    mode: 'full_press',
    label: 'FULL PRESS',
    pulls: 7,
    inkCostPerPull: 0,
    stampReward: 1,
    riskNote: 'Standard 7-pull cycle · 1 Stamp',
  },
  {
    mode: 'short_edition',
    label: 'SHORT EDITION',
    pulls: 4,
    inkCostPerPull: 0,
    stampReward: 3,
    riskNote: 'High-risk 4-pull cycle · 3 Stamps',
  },
];

function computeHandPenalties(effectiveLeft: number, effectiveRight: number): HandPenalties {
  const activePenalties: FingerPenalty[] = [];
  let leverDragFactor = 1;
  let shortEditionExtraInkPerPull = 0;
  let columnHoldDisabled = false;
  let leverJamChance = 0;
  let maxPullsPerCycleCap: number | null = null;
  let rightHandUnusable = false;

  if (effectiveRight <= 4) {
    leverDragFactor = 1.25;
    activePenalties.push({
      id: 'r4',
      hand: 'right',
      thresholdFingers: 4,
      code: 'HEAVY_DRAG',
      label: 'Heavy Lever Drag',
      description: 'Lever pull feels heavier.',
    });
  }
  if (effectiveRight <= 3) {
    shortEditionExtraInkPerPull = 1;
    activePenalties.push({
      id: 'r3',
      hand: 'right',
      thresholdFingers: 3,
      code: 'INK_SURCHARGE',
      label: 'Short Edition +1 Ink',
      description: 'Short Edition costs +1 extra Ink per pull.',
    });
  }
  if (effectiveRight <= 2) {
    columnHoldDisabled = true;
    activePenalties.push({
      id: 'r2',
      hand: 'right',
      thresholdFingers: 2,
      code: 'HOLDS_LOCKED',
      label: 'Column Holds Disabled',
      description: 'Cannot lock cylinders between pulls.',
    });
  }
  if (effectiveRight <= 1) {
    leverJamChance = 0.25;
    maxPullsPerCycleCap = 5;
    activePenalties.push({
      id: 'r1',
      hand: 'right',
      thresholdFingers: 1,
      code: 'LEVER_JAMS',
      label: 'Lever Jams · Cap 5',
      description: 'Lever jams randomly; max 5 pulls/cycle.',
    });
  }
  if (effectiveRight <= 0) {
    rightHandUnusable = true;
    leverDragFactor = 2.0;
    activePenalties.push({
      id: 'r0',
      hand: 'right',
      thresholdFingers: 0,
      code: 'LEFT_GRIP_ONLY',
      label: 'Right Hand Lost',
      description: 'Forced to pull with Left Hand at half speed.',
    });
  }

  const activeDieSlotsMax = Math.max(1, 6 - (5 - effectiveLeft));
  const lockedDieSlotsCount = 6 - activeDieSlotsMax;
  const restockStampFumble = effectiveLeft <= 2 ? 1 : 0;
  const crucibleGraftingDisabled = effectiveLeft <= 1;
  const dumbwaiterPurchaseDisabled = effectiveLeft <= 0;

  if (effectiveLeft <= 4) {
    activePenalties.push({
      id: 'l_slots',
      hand: 'left',
      thresholdFingers: effectiveLeft,
      code: 'DIE_SLOTS_LOCKED',
      label: `${lockedDieSlotsCount} Die Slot${lockedDieSlotsCount === 1 ? '' : 's'} Locked`,
      description: `${activeDieSlotsMax} active workbench slots remaining.`,
    });
  }
  if (restockStampFumble > 0) {
    activePenalties.push({
      id: 'l2',
      hand: 'left',
      thresholdFingers: 2,
      code: 'STAMP_FUMBLE',
      label: 'Restock Fumble -1 Stamp',
      description: 'Shop restocks drop 1 Brass Stamp.',
    });
  }
  if (crucibleGraftingDisabled) {
    activePenalties.push({
      id: 'l1',
      hand: 'left',
      thresholdFingers: 1,
      code: 'CRUCIBLE_LOCKED',
      label: 'Crucible Grafting Disabled',
      description: 'Cannot graft Dies with 1 Left finger.',
    });
  }
  if (dumbwaiterPurchaseDisabled) {
    activePenalties.push({
      id: 'l0',
      hand: 'left',
      thresholdFingers: 0,
      code: 'SHOP_LOCKED',
      label: 'Dumbwaiter Disabled',
      description: 'Cannot operate Dumbwaiter purchases.',
    });
  }

  return {
    leverDragFactor,
    shortEditionExtraInkPerPull,
    columnHoldDisabled,
    leverJamChance,
    maxPullsPerCycleCap,
    rightHandUnusable,
    activeDieSlotsMax,
    lockedDieSlotsCount,
    restockStampFumble,
    crucibleGraftingDisabled,
    dumbwaiterPurchaseDisabled,
    activePenalties,
  };
}

function createInitialQuota(editionNumber: number): EditionQuota {
  const finalQuota = 120 * editionNumber;
  const proofCheckCycle1Ratio = 0.25;
  const proofCheckCycle2Ratio = 0.6;
  const t1 = Math.round(finalQuota * proofCheckCycle1Ratio);
  const t2 = Math.round(finalQuota * proofCheckCycle2Ratio);
  const proofChecks: ProofCheck[] = [
    {
      cycleNumber: 1,
      ratio: proofCheckCycle1Ratio,
      targetImpressions: t1,
      passed: false,
      failed: false,
      fingerPenaltyOnMiss: 1,
    },
    {
      cycleNumber: 2,
      ratio: proofCheckCycle2Ratio,
      targetImpressions: t2,
      passed: false,
      failed: false,
      fingerPenaltyOnMiss: 1,
    },
    {
      cycleNumber: 3,
      ratio: 1.0,
      targetImpressions: finalQuota,
      passed: false,
      failed: false,
      fingerPenaltyOnMiss: 2,
    },
  ];
  return {
    editionNumber,
    editionTitle: `EDITION NO. ${editionNumber} — STUB PROOF`,
    finalQuota,
    proofCheckCycle1Ratio,
    proofCheckCycle2Ratio,
    proofCheckCycle1Target: t1,
    proofCheckCycle2Target: t2,
    proofChecks,
    cycle3MissPenaltyFingers: 2,
    overtimeAllowed: true,
  };
}

function createInitialDies(): DieInstance[] {
  return [
    {
      instanceId: 'die_inst_1',
      dieId: 'brass_caliper',
      name: 'Brass Caliper',
      archetype: 'pressure',
      description: '+2 Pressure on Pull 1.',
      iconKey: 'caliper',
      slotIndex: 0,
      lockedByHandInjury: false,
      etchings: [
        {
          id: 'etch_caliper',
          name: 'First-Pull Clamp',
          description: '+2 Pressure on Pull 1.',
          trigger: 'on_pull_start',
          effectKey: 'add_pressure_pull_1',
          params: { amount: 2 },
          graftableTo: 'both',
        },
      ],
      maxEtchings: 2,
    },
    {
      instanceId: 'die_inst_2',
      dieId: 'steam_regulator',
      name: 'Steam Regulator',
      archetype: 'pressure',
      description: 'Every 3rd pull grants +4 Pressure.',
      iconKey: 'regulator',
      slotIndex: 1,
      lockedByHandInjury: false,
      etchings: [
        {
          id: 'etch_regulator',
          name: 'Vent Valve',
          description: '+4 Pressure every 3rd pull.',
          trigger: 'on_pull_start',
          effectKey: 'add_pressure_interval',
          params: { interval: 3, amount: 4 },
          graftableTo: 'both',
        },
      ],
      maxEtchings: 2,
    },
  ];
}

const STUB_LIVING_SLUGS: Readonly<Record<string, LivingSlugDef>> = {
  slug_proofreader: {
    id: 'slug_proofreader',
    glyphId: 'slug_eye',
    name: 'The Proofreader',
    temperament: 'Cynical, analytical',
    effectDescription: '+1 Pressure when stamped in the center row; warns on tight Proof Checks.',
    angeredEffectDescription: 'Rattles the cylinder rack and demands clean ink before advising.',
    baseWeight: 5,
    baseValue: 10,
  },
  slug_seditious_amp: {
    id: 'slug_seditious_amp',
    glyphId: 'slug_amp',
    name: 'Seditious Ampersand',
    temperament: 'Reckless, loud',
    effectDescription: 'Doubles adjacent Glyph values, adds +2% Redacted weight on score.',
    angeredEffectDescription: 'Smears extra Redacted Bars across neighboring columns.',
    baseWeight: 5,
    baseValue: 8,
  },
  slug_blank_lead: {
    id: 'slug_blank_lead',
    glyphId: 'slug_dot',
    name: 'The Blank Lead',
    temperament: 'Quiet, ominous',
    effectDescription: 'Copies Slot 1 Die Etching; whispers Wall 4 Breaker Panel clues.',
    angeredEffectDescription: 'Mocks missing Left-Hand fingers via the ticker-tape.',
    baseWeight: 4,
    baseValue: 6,
  },
};

function createInitialDumbwaiter(): DumbwaiterOffer[] {
  return [
    {
      offerId: 'offer_1',
      kind: 'type_die',
      name: 'Halftone Screen',
      description: '×1.5 Pattern Mult if 3+ patterns score in one pull.',
      currency: 'stamps',
      cost: 2,
      sold: false,
    },
    {
      offerId: 'offer_2',
      kind: 'bypass_fuse',
      name: 'Bypass Fuse',
      description: 'Absorbs 1 Censor Blackout this Edition.',
      currency: 'stamps',
      cost: 2,
      sold: false,
    },
    {
      offerId: 'offer_3',
      kind: 'extra_pulls',
      name: 'Auxiliary Ink Drum',
      description: '+2 Pulls added to current Press Cycle.',
      currency: 'ink',
      cost: 25,
      sold: false,
    },
  ];
}

function createSealedStubDispatchNodes(): DispatchNode[] {
  return [
    {
      id: 'stub_node_a',
      lane: 0,
      type: 'standard_press',
      title: 'SEALED CHUTE A',
      description: 'Sprint 3 dispatch stub -- awaiting Bureau clearance.',
      rewardSummary: 'Sprint 3 stub',
      nextNodeIds: [],
      visited: false,
      available: false,
    },
    {
      id: 'stub_node_b',
      lane: 1,
      type: 'smelter_crucible',
      title: 'SEALED CHUTE B',
      description: 'Sprint 3 dispatch stub -- manifold bolted shut.',
      rewardSummary: 'Sprint 3 stub',
      nextNodeIds: [],
      visited: false,
      available: false,
    },
    {
      id: 'stub_node_c',
      lane: 2,
      type: 'shady_slug',
      title: 'SEALED CHUTE C',
      description: 'Sprint 3 dispatch stub -- pressure line offline.',
      rewardSummary: 'Sprint 3 stub',
      nextNodeIds: [],
      visited: false,
      available: false,
    },
  ];
}

const STUB_CLAMPS_MAX = 5;
const STUB_INITIAL_CLAMPS = 3;
const STUB_HOLD_HEAT_PER_CLAMP = 0.12;
const STUB_ROMAN_COLS = ['I', 'II', 'III', 'IV', 'V'] as const;

const SAMPLE_DECREES: readonly CensorDecree[] = [
  {
    id: 'decree_ink_ration',
    title: 'INK RATION ORDER',
    ruleSummary: 'Short Edition runs draw +1 Ink surcharge per lever pull.',
    severity: 'advisory',
    penaltyTag: '+1 INK / SHORT PULL',
  },
  {
    id: 'decree_redacted_audit',
    title: 'CENSOR AUDIT NO. 4',
    ruleSummary: 'Redacted Bars carry heightened scrutiny across Columns II-IV.',
    severity: 'strict',
    penaltyTag: '+2% REDACTED WEIGHT',
  },
  {
    id: 'decree_iron_deadline',
    title: 'IRON DEADLINE EDICT',
    ruleSummary: 'Missed Proof Checks invoke immediate Bureau Clamp enforcement.',
    severity: 'lethal',
    penaltyTag: '+1 CLAMP PENALTY',
  },
];

const SAMPLE_SLUG_IDS: readonly LivingSlugId[] = [
  'slug_proofreader',
  'slug_seditious_amp',
  'slug_blank_lead',
];

const SAMPLE_SLUG_MOODS: readonly SlugMood[] = [
  'calm',
  'uneasy',
  'angered',
  'mocking',
];

const SAMPLE_SLUG_CELLS: readonly GridCoord[] = [
  { col: 2, row: 1 },
  { col: 1, row: 0 },
  { col: 3, row: 2 },
  { col: 0, row: 1 },
  { col: 4, row: 2 },
];

const SAMPLE_SLUG_SPEECH: Readonly<Record<SlugMood, string>> = {
  calm: 'Lead holds steady. Keep the center row clean.',
  uneasy: 'Fresh redacted ink smells behind the brass roller.',
  angered: 'Too many black smears! Clean the matrix before I bite.',
  mocking: 'Counting your knuckles again, operator?',
};

const SAMPLE_LOADOUTS: readonly PressLoadoutDef[] = [
  {
    id: 'night_desk',
    name: 'NIGHT DESK SHIFT',
    tagline: 'Balanced crew, oiled cylinders, steady clamps.',
    startingFingers: 5,
    startingClamps: 3,
    modifierSummary: '5 digits per hand, 3 Brass Clamps, baseline quota curve.',
    unlocked: true,
  },
  {
    id: 'foundry_overtime',
    name: 'FOUNDRY OVERTIME',
    tagline: 'Extra Brass Clamp welded to the rack; lighter hand guard.',
    startingFingers: 4,
    startingClamps: 4,
    modifierSummary: '4 digits per hand, 4 Brass Clamps, accelerated Blood Ink ramp.',
    unlocked: true,
  },
  {
    id: 'black_ledger_shift',
    name: 'BLACK LEDGER SHIFT',
    tagline: 'Sealed Bureau clearance -- complete Edition 3 to unbolt.',
    startingFingers: 5,
    startingClamps: 5,
    modifierSummary: '5 digits per hand, 5 Brass Clamps, heightened Censor scrutiny.',
    unlocked: false,
  },
];

function computeStubHoldJamChance(heldCount: number): number {
  if (heldCount <= 0) return 0;
  return Math.min(0.85, Number((heldCount * STUB_HOLD_HEAT_PER_CLAMP).toFixed(2)));
}

function createInitialDispatchNodes(): DispatchNode[] {
  return [
    {
      id: 'node_1_a',
      lane: 0,
      type: 'standard_press',
      title: 'TYPE FOUNDRY',
      description: 'Standard quota escalation with extra Brass Stamp yield.',
      rewardSummary: '+1 Stamp Bonus',
      stampBonus: 1,
      nextNodeIds: [],
      visited: false,
      available: true,
    },
    {
      id: 'node_1_b',
      lane: 1,
      type: 'smelter_crucible',
      title: 'FURNACE SHAFT',
      description: 'Unlocks an auxiliary Lead Crucible smelting visit.',
      rewardSummary: 'Crucible Access',
      grantsCrucibleVisit: true,
      nextNodeIds: [],
      visited: false,
      available: true,
    },
    {
      id: 'node_1_c',
      lane: 2,
      type: 'shady_slug',
      title: 'REDACT CHUTE',
      description: 'Risk higher Redacted Bar weight for a Living Slug lead.',
      rewardSummary: 'Living Slug Signal',
      riskSummary: '+2% Redacted Weight',
      redactedWeightDelta: 2,
      grantsLivingSlugId: 'slug_proofreader',
      nextNodeIds: [],
      visited: false,
      available: true,
    },
  ];
}

function createInitialPuzzle(): BunkerPuzzleState {
  return {
    brassPlateOpened: false,
    cipherClueText: null,
    discoveredClueIds: [],
    fuseSlots: [
      { slotIndex: 0, label: 'MAIN BUS A', installedFuseId: 'fuse_amber', powered: true },
      { slotIndex: 1, label: 'PRESS RELAY B', installedFuseId: null, powered: false },
      { slotIndex: 2, label: 'OVERRIDE C', installedFuseId: null, powered: false },
    ],
    ownedFuseIds: ['fuse_amber', 'fuse_relay'],
    breakerSequenceSolved: false,
    archiveDrawers: [
      {
        drawerId: 'drawer_1',
        label: 'PROOF LEDGER 1924',
        locked: false,
        opened: false,
        contentsSummary: 'Ink note: "Check Relay B before touching Override C."',
      },
      {
        drawerId: 'drawer_2',
        label: 'EDITOR DIRECTIVES',
        locked: true,
        opened: false,
        contentsSummary: 'Locked brass tumbler — requires breaker sequence.',
      },
    ],
    hasMasterOverrideKey: false,
    finalOverrideArmed: false,
  };
}

function createInitialState(seed: number): GameState {
  const quota = createInitialQuota(1);
  const handPenalties = computeHandPenalties(5, 5);
  const hands: HandState = {
    leftFingers: 5,
    rightFingers: 5,
    effectiveLeftFingers: 5,
    effectiveRightFingers: 5,
    leftDigitStatuses: ['intact', 'intact', 'intact', 'intact', 'intact'],
    rightDigitStatuses: ['intact', 'intact', 'intact', 'intact', 'intact'],
    severedDigits: [],
    brassSplints: [],
    totalFingersLost: 0,
    bloodInkMult: 1.0,
    bloodInkPerFinger: 0.15,
    totallyIncapacitated: false,
    penalties: handPenalties,
  };

  return {
    seed,
    phase: 'press_active',
    runId: `stub-${seed}`,
    editionNumber: 1,
    totalEditions: 3,
    economy: {
      impressions: 0,
      brassStamps: 3,
      editionMult: 1.0,
    },
    quota,
    cycle: {
      editionNumber: 1,
      cycleNumber: 1,
      isOvertime: false,
      selectedMode: 'full_press',
      availableModes: STUB_MODES,
      pullsTotal: 7,
      pullsRemaining: 7,
      pullsUsed: 0,
      unbankedImpressions: 0,
      bankedImpressions: 0,
      currentCheckpointTarget: quota.proofCheckCycle1Target,
      currentCheckpointPassed: false,
      guillotineArmed: false,
      pendingGuillotineChops: 0,
      heldColumns: [false, false, false, false, false],
      pressure: 3,
      pityValvePressure: 0,
      consecutiveMisses: 0,
      consecutiveHits: 0,
      redactedBarWeightBonus: 0,
      crucibleUsedThisEdition: false,
      roomSwivelUnlocked: true,
    },
    hands,
    glyphCatalog: STUB_GLYPH_CATALOG,
    patternCatalog: STUB_PATTERN_CATALOG,
    equippedDies: createInitialDies(),
    columnGrafts: [],
    livingSlugs: [],
    dumbwaiter: {
      offers: createInitialDumbwaiter(),
      restockInkCost: 10,
      restocksUsedThisEdition: 0,
      canPurchase: true,
    },
    dispatchBoard: {
      visible: true,
      currentEdition: 1,
      nodes: createInitialDispatchNodes(),
      selectedNodeId: null,
    },
    bunkerPuzzle: createInitialPuzzle(),
    lastPull: null,
    pullHistoryCount: 0,
    tickerLog: [
      {
        id: 'tk_0',
        speaker: 'chief_editor',
        speakerLabel: 'CHIEF EDITOR',
        text: 'EDITION 1 DISPATCHED. MEET THE 25% PROOF CHECK OR FEED THE CLAMP. [STUB SHELL]',
        tone: 'neutral',
        timestamp: 0,
      },
    ],
    settings: {
      crtHalftoneEnabled: true,
      ditherEnabled: true,
      reducedFlashing: false,
      sfxMuted: false,
      masterVolume: 0.65,
    },
    isStubMode: true,
    jamRuleset: true,
    lastHeadline: null,
  };
}

/** Optional temporary Sprint 1/2 stub QA controls (never part of `src/contracts/`). */
export interface StubDebugControls {
  triggerProofCheckMiss(): void;
  forceNearMissNextPull(): void;
  cycleSampleDecree(): void;
  spawnSampleLivingSlug(): void;
  toggleSampleDispatchRoutes(): void;
  toggleSampleLoadouts(): void;
}

/** Create the temporary Sprint 1/2 stub engine alongside optional QA triggers. */
export function createStubEngineWithControls(initialSeed = 192401): {
  engine: DeadpressEngine;
  controls: StubDebugControls;
} {
  let seed = initialSeed;
  let rng = mulberry32(seed);
  let seedStep = 0;
  let tickerSeq = 1;
  let queueNearMiss = false;
  let clampsOwned = STUB_INITIAL_CLAMPS;
  let decreePresetIndex = -1;
  let slugSpawnStep = 0;
  let state: GameState = createInitialState(seed);
  const listeners = new Set<EngineEvents>();
  const jamListeners = new Set<JamEngineEvents>();
  let lastHeadline: HeadlineReveal | null = null;

  const nextRand = (): number => {
    seedStep += 1;
    return rng();
  };

  const emitState = (): void => {
    for (const listener of listeners) {
      listener.onStateChanged?.(state);
    }
  };

  const pushTicker = (
    speaker: TickerMessage['speaker'],
    speakerLabel: string,
    text: string,
    tone: TickerMessage['tone'],
  ): TickerMessage => {
    const msg: TickerMessage = {
      id: `tk_${tickerSeq++}`,
      speaker,
      speakerLabel,
      text,
      tone,
      timestamp: Date.now(),
    };
    state = {
      ...state,
      tickerLog: [...state.tickerLog.slice(-11), msg],
    };
    for (const listener of listeners) {
      listener.onTickerMessage?.(msg);
    }
    return msg;
  };

  const pickWeightedGlyph = (): GlyphId => {
    const defs = Object.values(state.glyphCatalog);
    let total = 0;
    const weights = defs.map((def) => {
      const bonus = def.kind === 'hazard' ? state.cycle.redactedBarWeightBonus : 0;
      const w = Math.max(0, def.baseWeight + bonus);
      total += w;
      return w;
    });
    let roll = nextRand() * total;
    for (let i = 0; i < defs.length; i += 1) {
      roll -= weights[i];
      if (roll <= 0) return defs[i].id;
    }
    return defs[0].id;
  };

  const detectHits = (grid: PressGrid): ScoringPatternHit[] => {
    const hits: ScoringPatternHit[] = [];
    const patterns = Object.values(state.patternCatalog).sort(
      (a, b) => a.cascadeOrder - b.cascadeOrder,
    );
    let idx = 0;
    for (const pattern of patterns) {
      for (const shape of pattern.shapes) {
        const first = grid[shape[0].col][shape[0].row];
        if (first === 'hazard_red') continue;
        const matches = shape.every((coord) => grid[coord.col][coord.row] === first);
        if (!matches) continue;
        const def = state.glyphCatalog[first];
        const score = Math.round(
          def.baseValue * pattern.multiplier * state.economy.editionMult,
        );
        hits.push({
          hitId: `hit_${state.pullHistoryCount + 1}_${idx++}`,
          patternId: pattern.id,
          patternName: pattern.name,
          glyphId: first,
          cells: shape,
          glyphBaseValue: def.baseValue,
          glyphMult: 1,
          patternMult: pattern.multiplier,
          editionMult: state.economy.editionMult,
          score,
        });
      }
    }
    return hits;
  };

  const detectNearMisses = (grid: PressGrid): PatternId[] => {
    const nearMisses: PatternId[] = [];
    // Check row_5: Columns 0..3 share one non-hazard glyph on any row.
    for (let row = 0; row < PRESS_ROWS; row += 1) {
      const r = row as PressRow;
      const g = grid[0][r];
      if (
        g !== 'hazard_red' &&
        grid[1][r] === g &&
        grid[2][r] === g &&
        grid[3][r] === g
      ) {
        nearMisses.push('row_5');
        break;
      }
    }
    // Check masthead_15: All 12 cells in Columns 0..3 match.
    const anchor = grid[0][0];
    if (anchor !== 'hazard_red') {
      let allMatch = true;
      for (let c = 0; c < 4 && allMatch; c += 1) {
        for (let r = 0; r < PRESS_ROWS; r += 1) {
          if (grid[c][r] !== anchor) {
            allMatch = false;
            break;
          }
        }
      }
      if (allMatch) {
        nearMisses.push('masthead_15');
      }
    }
    return nearMisses;
  };

  const advanceCycleState = (prev: GameState): GameState => {
    const cfg =
      prev.cycle.availableModes.find((m) => m.mode === prev.cycle.selectedMode) ??
      prev.cycle.availableModes[0];
    const cap = prev.hands.penalties.maxPullsPerCycleCap;
    const pulls = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;

    const nextCycleNum = (prev.cycle.cycleNumber < 3
      ? prev.cycle.cycleNumber + 1
      : 4) as 1 | 2 | 3 | 4;
    const isOvertime = nextCycleNum === 4;
    const nextTarget =
      nextCycleNum === 1
        ? prev.quota.proofCheckCycle1Target
        : nextCycleNum === 2
          ? prev.quota.proofCheckCycle2Target
          : prev.quota.finalQuota;

    return {
      ...prev,
      phase: 'press_active',
      cycle: {
        ...prev.cycle,
        cycleNumber: nextCycleNum,
        isOvertime,
        pullsTotal: pulls,
        pullsRemaining: pulls,
        pullsUsed: 0,
        currentCheckpointTarget: nextTarget,
        currentCheckpointPassed: prev.cycle.bankedImpressions >= nextTarget,
        guillotineArmed: false,
        pendingGuillotineChops: 0,
      },
    };
  };

  const updateDieLocks = (activeMax: number): DieInstance[] =>
    state.equippedDies.map((die, index) => ({
      ...die,
      lockedByHandInjury: index >= activeMax,
    }));

  const engine: DeadpressEngine = {
    getState: () => state,

    subscribe: (events: EngineEvents) => {
      listeners.add(events);
      events.onStateChanged?.(state);
      return () => {
        listeners.delete(events);
      };
    },

    subscribeJam: (events: JamEngineEvents) => {
      jamListeners.add(events);
      return () => {
        jamListeners.delete(events);
      };
    },

    getJamSnapshot: () => {
      const heldColumnCount = state.cycle.heldColumns.filter(Boolean).length;
      const holdJamChance = computeStubHoldJamChance(heldColumnCount);
      const clampPrice = Math.max(2, Math.round(state.quota.finalQuota / 40));
      const jamPct = Math.round(holdJamChance * 100);
      return {
        jamRuleset: Boolean(state.jamRuleset ?? true),
        awaitingHandChoice: state.phase === 'guillotine_choice',
        lastHeadline,
        leftFingers: state.hands.effectiveLeftFingers,
        rightFingers: state.hands.effectiveRightFingers,
        activeDecree: state.quota.activeDecree,
        heldColumnCount,
        maxHeldColumns: clampsOwned,
        clampsOwned,
        clampsMax: STUB_CLAMPS_MAX,
        holdHeatPerClamp: STUB_HOLD_HEAT_PER_CLAMP,
        holdJamChance,
        clampPrice,
        clampReadout: `CLAMP ${clampsOwned}/${STUB_CLAMPS_MAX} -- +${jamPct}% JAM`,
      };
    },

    selectCycleMode: (mode: CycleMode) => {
      const cfg = state.cycle.availableModes.find((m) => m.mode === mode);
      if (!cfg) return;
      const cap = state.hands.penalties.maxPullsPerCycleCap;
      const pullsTotal = cap !== null ? Math.min(cfg.pulls, cap) : cfg.pulls;
      state = {
        ...state,
        cycle: {
          ...state.cycle,
          selectedMode: mode,
          pullsTotal,
          pullsRemaining: pullsTotal,
          pullsUsed: 0,
        },
      };
      pushTicker('system', 'LINOTYPE', `CYCLE SET: ${cfg.label} (${pullsTotal} PULLS).`, 'neutral');
      for (const listener of listeners) {
        listener.onCycleModeSelected?.(mode, cfg);
      }
      emitState();
    },

    pullLever: () => {
      if (state.phase === 'guillotine_choice' || state.phase === 'game_over') {
        return null;
      }

      if (state.cycle.pullsRemaining <= 0) {
        // Advance to next cycle (C1 -> C2 -> C3 -> Overtime) on next pull.
        state = advanceCycleState(state);
      }

      const jammed =
        state.hands.penalties.leverJamChance > 0 &&
        nextRand() < state.hands.penalties.leverJamChance;
      if (jammed) {
        const msg = pushTicker(
          'system',
          'IMPRESSION LEVER',
          'LEVER JAMMED! CRIPPLED GRIP — PULL AGAIN.',
          'warning',
        );
        const lastGrid: PressGrid =
          state.lastPull?.grid ??
          ([
            ['slug_dot', 'slug_dot', 'slug_dot'],
            ['slug_sec', 'slug_sec', 'slug_sec'],
            ['slug_cog', 'slug_cog', 'slug_cog'],
            ['slug_amp', 'slug_amp', 'slug_amp'],
            ['slug_dag', 'slug_dag', 'slug_dag'],
          ] as const);
        const jamResult: PullResult = {
          pullIndex: state.pullHistoryCount + 1,
          seedStep,
          grid: lastGrid,
          cells: [],
          pressureApplied: 0,
          pityValveBonus: 0,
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
          consecutiveMisses: state.cycle.consecutiveMisses,
          consecutiveHits: state.cycle.consecutiveHits,
          leverJammed: true,
          triggeredEffects: [],
          tickerMessages: [msg],
        };
        for (const listener of listeners) {
          listener.onLeverJammed?.(state.hands.penalties.rightHandUnusable ? 'left' : 'right');
          listener.onLeverPulled?.(jamResult);
        }
        emitState();
        return jamResult;
      }

      const prevGrid = state.lastPull?.grid;
      const cols: GlyphId[][] = [];
      for (let c = 0; c < PRESS_COLS; c += 1) {
        if (state.cycle.heldColumns[c] && prevGrid) {
          cols.push([prevGrid[c][0], prevGrid[c][1], prevGrid[c][2]]);
        } else {
          cols.push([pickWeightedGlyph(), pickWeightedGlyph(), pickWeightedGlyph()]);
        }
      }

      // Apply Pressure so random cells share a target Glyph (matches GDD math).
      const totalPressure = state.cycle.pressure + state.cycle.pityValvePressure;
      const pressureTarget = pickWeightedGlyph();
      const forcedSet = new Set<string>();
      let forcedCount = 0;
      let attempts = 0;
      while (forcedCount < totalPressure && attempts < 30) {
        attempts += 1;
        const c = Math.floor(nextRand() * PRESS_COLS);
        const r = Math.floor(nextRand() * PRESS_ROWS);
        const key = `${c},${r}`;
        if (forcedSet.has(key) || state.cycle.heldColumns[c]) continue;
        cols[c][r] = pressureTarget;
        forcedSet.add(key);
        forcedCount += 1;
      }

      if (queueNearMiss) {
        // Deterministically stage a Columns I–IV row match so Column 5 triggers 65% slow-roll.
        queueNearMiss = false;
        const targetGlyph: GlyphId = 'slug_amp';
        cols[0][1] = targetGlyph;
        cols[1][1] = targetGlyph;
        cols[2][1] = targetGlyph;
        cols[3][1] = targetGlyph;
        cols[4][1] = targetGlyph; // Complete the full row_5 for tally cascade demo!
      }

      const grid: PressGrid = [
        cols[0] as unknown as PressColumnCells,
        cols[1] as unknown as PressColumnCells,
        cols[2] as unknown as PressColumnCells,
        cols[3] as unknown as PressColumnCells,
        cols[4] as unknown as PressColumnCells,
      ];

      const cells: PressCell[] = [];
      let redactedCount = 0;
      for (let c = 0; c < PRESS_COLS; c += 1) {
        for (let r = 0; r < PRESS_ROWS; r += 1) {
          const g = grid[c][r];
          if (g === 'hazard_red') redactedCount += 1;
          cells.push({
            col: c as PressCol,
            row: r as PressRow,
            glyphId: g,
            forcedByPressure: forcedSet.has(`${c},${r}`),
            lockedByHold: state.cycle.heldColumns[c],
          });
        }
      }

      const hits = detectHits(grid);
      const rawTotal = hits.reduce((sum, hit) => sum + hit.score, 0);
      const redactedWarning = redactedCount > 0 && redactedCount < 3;
      const triggeredBlackout = redactedCount >= 3;
      const burned = triggeredBlackout ? state.cycle.unbankedImpressions : 0;

      const consecutiveMisses = hits.length === 0 ? state.cycle.consecutiveMisses + 1 : 0;
      const consecutiveHits = hits.length > 0 ? state.cycle.consecutiveHits + 1 : 0;
      const nextPity =
        consecutiveMisses >= 3 ? Math.min(8, 3 + (consecutiveMisses - 3)) : 0;

      const pullsRemaining = Math.max(0, state.cycle.pullsRemaining - 1);
      const pullsUsed = state.cycle.pullsUsed + 1;
      const gained = triggeredBlackout ? 0 : rawTotal;
      const newBanked = triggeredBlackout
        ? Math.max(0, state.cycle.bankedImpressions)
        : state.cycle.bankedImpressions + gained;
      const checkpointPassed = newBanked >= state.cycle.currentCheckpointTarget;

      const newMessages: TickerMessage[] = [];
      if (triggeredBlackout) {
        newMessages.push(
          pushTicker(
            'system',
            'CENSOR BLACKOUT',
            `${redactedCount} REDACTED BARS! ${burned} UNBANKED IMPRESSIONS BURNED.`,
            'danger',
          ),
        );
      } else if (redactedWarning) {
        newMessages.push(
          pushTicker(
            'system',
            'PRESS WARNING',
            `${redactedCount} REDACTED BAR${redactedCount > 1 ? 'S' : ''} ON SHEET — STRAIN RISING.`,
            'warning',
          ),
        );
      } else if (hits.length > 0) {
        newMessages.push(
          pushTicker(
            'system',
            'PROOF SHEET',
            `STAMPED +${gained} IMPRESSIONS ACROSS ${hits.length} PATTERN${hits.length > 1 ? 'S' : ''}.`,
            'triumph',
          ),
        );
      } else {
        newMessages.push(
          pushTicker(
            'system',
            'LINOTYPE',
            nextPity > 0 ? `DEAD PULL. STEAM RELIEF +${nextPity} PRESSURE.` : 'DEAD PULL — NO PATTERNS.',
            'neutral',
          ),
        );
      }

      const nearMissPatterns = detectNearMisses(grid);
      const column5SlowRoll = nearMissPatterns.length > 0;

      const result: PullResult = {
        pullIndex: state.pullHistoryCount + 1,
        seedStep,
        grid,
        cells,
        pressureApplied: totalPressure,
        pityValveBonus: state.cycle.pityValvePressure,
        pressureTargetGlyphId: totalPressure > 0 ? pressureTarget : null,
        nearMissPatterns,
        column5SlowRoll,
        patternHits: hits,
        totalImpressions: gained,
        redactedCount,
        redactedWarning,
        triggeredBlackout,
        blackoutBypassedByDieId: null,
        impressionsBurned: burned,
        bonusPullsGranted: 0,
        inkCost: 0,
        consecutiveMisses,
        consecutiveHits,
        leverJammed: false,
        triggeredEffects: [],
        tickerMessages: newMessages,
      };

      const checkIndex = state.cycle.cycleNumber - 1;
      const proofChecks = state.quota.proofChecks.map((pc, i) => {
        if (i !== checkIndex) return pc;
        if (checkpointPassed) return { ...pc, passed: true, failed: false };
        if (pullsRemaining === 0 && !checkpointPassed) return { ...pc, failed: true };
        return pc;
      });

      const cycleEndedUnderTarget = pullsRemaining === 0 && !checkpointPassed;
      const nextPhase = cycleEndedUnderTarget ? 'guillotine_choice' : 'press_active';
      const pendingChops = cycleEndedUnderTarget
        ? (state.quota.proofChecks[checkIndex]?.fingerPenaltyOnMiss ?? 1)
        : 0;

      const stampsAwarded =
        pullsRemaining === 0 && checkpointPassed
          ? (state.cycle.availableModes.find((m) => m.mode === state.cycle.selectedMode)
              ?.stampReward ?? 1)
          : 0;

      state = {
        ...state,
        phase: nextPhase,
        economy: {
          ...state.economy,
          impressions: newBanked,
          brassStamps: state.economy.brassStamps + stampsAwarded,
        },
        quota: {
          ...state.quota,
          proofChecks,
        },
        cycle: {
          ...state.cycle,
          pullsRemaining,
          pullsUsed,
          unbankedImpressions: 0,
          bankedImpressions: newBanked,
          currentCheckpointPassed: checkpointPassed,
          guillotineArmed: pullsRemaining === 1 && !checkpointPassed,
          pendingGuillotineChops: pendingChops,
          pityValvePressure: nextPity,
          consecutiveMisses,
          consecutiveHits,
        },
        lastPull: result,
        pullHistoryCount: state.pullHistoryCount + 1,
      };

      for (const listener of listeners) {
        listener.onLeverPulled?.(result);
        hits.forEach((hit, i) => listener.onPatternScored?.(hit, i));
        if (redactedWarning) listener.onRedactedWarning?.(redactedCount);
        if (triggeredBlackout) listener.onBlackoutTriggered?.(burned, null);
        if (cycleEndedUnderTarget) {
          listener.onProofCheckFailed?.(proofChecks[checkIndex], pendingChops);
        } else if (checkpointPassed && pullsRemaining === 0) {
          listener.onProofCheckPassed?.(proofChecks[checkIndex]);
        }
      }

      if (cycleEndedUnderTarget) {
        pushTicker(
          'chief_editor',
          'CHIEF EDITOR',
          'PROOF CHECK MISSED. SELECT LEFT OR RIGHT HAND FOR THE GUILLOTINE CLAMP.',
          'danger',
        );
      } else if (
        state.livingSlugs.some((s) => s.slugId === 'slug_proofreader') &&
        pullsRemaining <= 2 &&
        !checkpointPassed
      ) {
        pushTicker(
          'slug_proofreader',
          'THE PROOFREADER',
          `MARGIN THIN: ${state.cycle.currentCheckpointTarget - newBanked} IMP SHORT WITH ${pullsRemaining} PULL${pullsRemaining === 1 ? '' : 'S'} LEFT.`,
          'whisper',
        );
      }

      emitState();
      return result;
    },

    toggleColumnHold: (col: PressCol) => {
      if (state.hands.penalties.columnHoldDisabled) {
        const reason = 'COLUMN HOLDS DISABLED BY RIGHT-HAND INJURY.';
        for (const listener of listeners) {
          listener.onHoldRefused?.(reason);
        }
        for (const jl of jamListeners) {
          jl.onHoldRefused?.(reason);
        }
        return;
      }
      const next: [boolean, boolean, boolean, boolean, boolean] = [
        ...state.cycle.heldColumns,
      ];
      if (!next[col] && next.filter(Boolean).length >= clampsOwned) {
        const reason = `ALL ${clampsOwned} BRASS CLAMPS DEPLOYED.`;
        for (const listener of listeners) {
          listener.onHoldRefused?.(reason);
        }
        for (const jl of jamListeners) {
          jl.onHoldRefused?.(reason);
        }
        pushTicker('system', 'BRASS CLAMPS', reason, 'warning');
        emitState();
        return;
      }
      next[col] = !next[col];
      state = {
        ...state,
        cycle: {
          ...state.cycle,
          heldColumns: next,
        },
      };
      emitState();
    },

    chooseGuillotineHand: (hand: HandSide) => {
      if (state.cycle.pendingGuillotineChops <= 0) return;
      const isLeft = hand === 'left';
      const remaining = isLeft ? state.hands.leftFingers : state.hands.rightFingers;
      if (remaining <= 0) return;

      const statuses = [...(isLeft ? state.hands.leftDigitStatuses : state.hands.rightDigitStatuses)] as [
        FingerStatus,
        FingerStatus,
        FingerStatus,
        FingerStatus,
        FingerStatus,
      ];
      const severIdx = statuses.findIndex((s) => s === 'intact');
      if (severIdx === -1) return;
      statuses[severIdx] = 'bandaged_stub';

      const digit: SeveredDigit = {
        id: `digit_${hand}_${severIdx}_${state.editionNumber}`,
        hand,
        fingerIndex: severIdx as FingerIndex,
        severedAtEdition: state.editionNumber,
        severedAtCycle: state.cycle.cycleNumber,
        smelted: false,
      };

      const leftFingers = isLeft ? state.hands.leftFingers - 1 : state.hands.leftFingers;
      const rightFingers = !isLeft ? state.hands.rightFingers - 1 : state.hands.rightFingers;
      const effLeft = isLeft
        ? Math.max(0, state.hands.effectiveLeftFingers - 1)
        : state.hands.effectiveLeftFingers;
      const effRight = !isLeft
        ? Math.max(0, state.hands.effectiveRightFingers - 1)
        : state.hands.effectiveRightFingers;
      const totalLost = state.hands.totalFingersLost + 1;
      const bloodInkMult = Number((1 + totalLost * state.hands.bloodInkPerFinger).toFixed(2));
      const penalties = computeHandPenalties(effLeft, effRight);
      const incapacitated = effLeft <= 0 && effRight <= 0;

      const updatedHands: HandState = {
        ...state.hands,
        leftFingers,
        rightFingers,
        effectiveLeftFingers: effLeft,
        effectiveRightFingers: effRight,
        leftDigitStatuses: isLeft ? statuses : state.hands.leftDigitStatuses,
        rightDigitStatuses: !isLeft ? statuses : state.hands.rightDigitStatuses,
        severedDigits: [...state.hands.severedDigits, digit],
        totalFingersLost: totalLost,
        bloodInkMult,
        totallyIncapacitated: incapacitated,
        penalties,
      };

      const nextChops = Math.max(0, state.cycle.pendingGuillotineChops - 1);
      const baseNext: GameState = {
        ...state,
        phase: incapacitated ? 'game_over' : nextChops > 0 ? 'guillotine_choice' : 'press_active',
        economy: {
          ...state.economy,
          editionMult: bloodInkMult,
        },
        hands: updatedHands,
        equippedDies: updateDieLocks(penalties.activeDieSlotsMax),
        cycle: {
          ...state.cycle,
          pendingGuillotineChops: nextChops,
          guillotineArmed: false,
        },
        dumbwaiter: {
          ...state.dumbwaiter,
          canPurchase: !penalties.dumbwaiterPurchaseDisabled,
        },
      };
      state =
        !incapacitated && nextChops === 0 && baseNext.cycle.pullsRemaining === 0
          ? advanceCycleState(baseNext)
          : baseNext;

      pushTicker(
        'system',
        'GUILLOTINE CLAMP',
        incapacitated
          ? 'OPERATOR UNFIT — DISPATCHING REPLACEMENT.'
          : `SEVERED ${hand.toUpperCase()} DIGIT. BLOOD INK ×${bloodInkMult.toFixed(2)}.`,
        'danger',
      );
      if (!incapacitated && state.livingSlugs.length > 0) {
        const speaker = state.livingSlugs[0];
        pushTicker(
          speaker.slugId,
          speaker.def.name.toUpperCase(),
          hand === 'left'
            ? 'Your workbench hand shrinks. Melt the extra Die before you drop it.'
            : 'Shorter lever grip, louder ink. The Editor loves the crimson runoff.',
          'whisper',
        );
      }
      for (const listener of listeners) {
        listener.onFingerSevered?.(hand, digit, updatedHands);
        if (incapacitated) listener.onRunEnded?.('game_over', state);
      }
      emitState();
    },

    smeltSeveredDigit: (digitId: string, targetHand: HandSide) => {
      const digit = state.hands.severedDigits.find((d) => d.id === digitId && !d.smelted);
      if (!digit) return;
      const isLeft = targetHand === 'left';
      const statuses = [...(isLeft ? state.hands.leftDigitStatuses : state.hands.rightDigitStatuses)] as [
        FingerStatus,
        FingerStatus,
        FingerStatus,
        FingerStatus,
        FingerStatus,
      ];
      const stubIdx = statuses.findIndex((s) => s === 'bandaged_stub');
      if (stubIdx === -1) return;
      statuses[stubIdx] = 'brass_splint';

      const splint: BrassSplint = {
        id: `splint_${targetHand}_${stubIdx}`,
        hand: targetHand,
        fingerIndex: stubIdx as FingerIndex,
        redactedWeightAdded: 3,
      };
      const effLeft = isLeft
        ? Math.min(5, state.hands.effectiveLeftFingers + 1)
        : state.hands.effectiveLeftFingers;
      const effRight = !isLeft
        ? Math.min(5, state.hands.effectiveRightFingers + 1)
        : state.hands.effectiveRightFingers;
      const penalties = computeHandPenalties(effLeft, effRight);

      const updatedHands: HandState = {
        ...state.hands,
        effectiveLeftFingers: effLeft,
        effectiveRightFingers: effRight,
        leftDigitStatuses: isLeft ? statuses : state.hands.leftDigitStatuses,
        rightDigitStatuses: !isLeft ? statuses : state.hands.rightDigitStatuses,
        severedDigits: state.hands.severedDigits.map((d) =>
          d.id === digitId ? { ...d, smelted: true } : d,
        ),
        brassSplints: [...state.hands.brassSplints, splint],
        penalties,
      };

      state = {
        ...state,
        hands: updatedHands,
        equippedDies: updateDieLocks(penalties.activeDieSlotsMax),
        cycle: {
          ...state.cycle,
          redactedBarWeightBonus: state.cycle.redactedBarWeightBonus + 3,
        },
        dumbwaiter: {
          ...state.dumbwaiter,
          canPurchase: !penalties.dumbwaiterPurchaseDisabled,
        },
      };
      pushTicker(
        'system',
        'LEAD CRUCIBLE',
        `BRASS SPLINT CAST (${targetHand.toUpperCase()}). +3% REDACTED WEIGHT.`,
        'warning',
      );
      for (const listener of listeners) {
        listener.onBrassSplintCast?.(splint, updatedHands);
      }
      emitState();
    },

    graftDieOntoDie: (sourceInstanceId: string, targetInstanceId: string) => {
      if (state.hands.penalties.crucibleGraftingDisabled) {
        pushTicker('system', 'LEAD CRUCIBLE', 'GRAFTING LOCKED BY LEFT-HAND INJURY.', 'danger');
        emitState();
        return;
      }
      if (state.cycle.crucibleUsedThisEdition) {
        pushTicker('system', 'LEAD CRUCIBLE', 'CRUCIBLE ALREADY SPENT THIS EDITION.', 'warning');
        emitState();
        return;
      }
      if (sourceInstanceId === targetInstanceId) return;
      const src = state.equippedDies.find((d) => d.instanceId === sourceInstanceId);
      const tgt = state.equippedDies.find((d) => d.instanceId === targetInstanceId);
      if (!src || !tgt || tgt.lockedByHandInjury || tgt.etchings.length >= tgt.maxEtchings) return;
      const etching = src.etchings[0];
      if (!etching) return;

      const remaining = state.equippedDies
        .filter((d) => d.instanceId !== sourceInstanceId)
        .map((d, idx) =>
          d.instanceId === targetInstanceId
            ? {
                ...d,
                slotIndex: idx,
                etchings: [...d.etchings, etching],
                description: `${d.description} + [${etching.name}] ${etching.description}`,
              }
            : { ...d, slotIndex: idx },
        );

      state = {
        ...state,
        equippedDies: remaining,
        cycle: { ...state.cycle, crucibleUsedThisEdition: true },
      };
      pushTicker(
        'system',
        'LEAD CRUCIBLE',
        `MELTED ${src.name.toUpperCase()} → GRAFTED [${etching.name.toUpperCase()}] ONTO ${tgt.name.toUpperCase()}.`,
        'triumph',
      );
      for (const listener of listeners) {
        listener.onCrucibleGrafted?.(etching, tgt.name);
      }
      emitState();
    },

    graftDieOntoColumn: (sourceInstanceId: string, col: PressCol) => {
      if (state.hands.penalties.crucibleGraftingDisabled) {
        pushTicker('system', 'LEAD CRUCIBLE', 'GRAFTING LOCKED BY LEFT-HAND INJURY.', 'danger');
        emitState();
        return;
      }
      if (state.cycle.crucibleUsedThisEdition) {
        pushTicker('system', 'LEAD CRUCIBLE', 'CRUCIBLE ALREADY SPENT THIS EDITION.', 'warning');
        emitState();
        return;
      }
      const src = state.equippedDies.find((d) => d.instanceId === sourceInstanceId);
      if (!src) return;
      const etching = src.etchings[0];
      if (!etching) return;

      const newGraft: ColumnGraft = { col, etching, sourceDieName: src.name };
      const remaining = state.equippedDies
        .filter((d) => d.instanceId !== sourceInstanceId)
        .map((d, idx) => ({ ...d, slotIndex: idx }));

      state = {
        ...state,
        equippedDies: remaining,
        columnGrafts: [...state.columnGrafts, newGraft],
        cycle: { ...state.cycle, crucibleUsedThisEdition: true },
      };
      pushTicker(
        'system',
        'LEAD CRUCIBLE',
        `POURED ${src.name.toUpperCase()} → COLUMN ${col + 1} GRAFTED (${etching.name.toUpperCase()}).`,
        'triumph',
      );
      for (const listener of listeners) {
        listener.onCrucibleGrafted?.(etching, `Column ${col + 1}`);
      }
      emitState();
    },

    purchaseDumbwaiterOffer: (offerId: string) => {
      if (state.hands.penalties.dumbwaiterPurchaseDisabled) return;
      const offer = state.dumbwaiter.offers.find((o) => o.offerId === offerId && !o.sold);
      if (!offer) return;
      const balance =
        offer.currency === 'stamps' ? state.economy.brassStamps : state.economy.impressions;
      if (balance < offer.cost) {
        pushTicker('system', 'DUMBWAITER', `INSUFFICIENT ${offer.currency.toUpperCase()}.`, 'warning');
        emitState();
        return;
      }

      state = {
        ...state,
        economy: {
          ...state.economy,
          brassStamps:
            offer.currency === 'stamps'
              ? state.economy.brassStamps - offer.cost
              : state.economy.brassStamps,
          impressions:
            offer.currency === 'ink'
              ? state.economy.impressions - offer.cost
              : state.economy.impressions,
        },
        dumbwaiter: {
          ...state.dumbwaiter,
          offers: state.dumbwaiter.offers.map((o) =>
            o.offerId === offerId ? { ...o, sold: true } : o,
          ),
        },
        cycle:
          offer.kind === 'extra_pulls'
            ? {
                ...state.cycle,
                pullsRemaining: state.cycle.pullsRemaining + 2,
                pullsTotal: state.cycle.pullsTotal + 2,
              }
            : state.cycle,
      };
      pushTicker('system', 'DUMBWAITER', `ACQUIRED ${offer.name.toUpperCase()}.`, 'triumph');
      for (const listener of listeners) {
        listener.onDumbwaiterPurchased?.(offer);
      }
      emitState();
    },

    restockDumbwaiter: () => {
      const cost = state.dumbwaiter.restockInkCost;
      if (state.economy.impressions < cost) {
        pushTicker('system', 'DUMBWAITER', `NEED ${cost} IMPRESSIONS TO RESTOCK.`, 'warning');
        emitState();
        return;
      }
      const fumble = Math.min(state.economy.brassStamps, state.hands.penalties.restockStampFumble);
      state = {
        ...state,
        economy: {
          ...state.economy,
          impressions: state.economy.impressions - cost,
          brassStamps: state.economy.brassStamps - fumble,
        },
        dumbwaiter: {
          ...state.dumbwaiter,
          offers: createInitialDumbwaiter(),
          restocksUsedThisEdition: state.dumbwaiter.restocksUsedThisEdition + 1,
        },
      };
      pushTicker('system', 'DUMBWAITER', 'SHAFT RESTOCKED.', 'neutral');
      for (const listener of listeners) {
        listener.onDumbwaiterRestocked?.(cost, fumble);
      }
      emitState();
    },

    selectDispatchNode: (nodeId: string) => {
      const node = state.dispatchBoard.nodes.find((n) => n.id === nodeId);
      if (!node || !node.available) return;

      let nextSlugs: readonly LivingSlugInstance[] = state.livingSlugs;
      let nextActiveSlugs: readonly LivingSlugInstance[] | undefined = state.activeSlugs;
      let grantedSlugDef: LivingSlugDef | null = null;
      if (node.grantsLivingSlugId) {
        const slugId: LivingSlugId = node.grantsLivingSlugId;
        const alreadyOwned = state.livingSlugs.some((s) => s.slugId === slugId);
        const def = STUB_LIVING_SLUGS[slugId];
        if (!alreadyOwned && def) {
          grantedSlugDef = def;
          const addedSlug: LivingSlugInstance = {
            slugId,
            def,
            mood: 'uneasy',
            angered: false,
            graftedEtchings: [],
            revealedClueIds: [],
          };
          nextSlugs = [...state.livingSlugs, addedSlug];
          if (state.activeSlugs) {
            nextActiveSlugs = state.activeSlugs.some((s) => s.slugId === slugId)
              ? state.activeSlugs
              : [...state.activeSlugs, addedSlug];
          }
        }
      }

      state = {
        ...state,
        economy: {
          ...state.economy,
          brassStamps: state.economy.brassStamps + (node.stampBonus ?? 0),
        },
        livingSlugs: nextSlugs,
        activeSlugs: nextActiveSlugs,
        cycle: {
          ...state.cycle,
          redactedBarWeightBonus:
            state.cycle.redactedBarWeightBonus + (node.redactedWeightDelta ?? 0),
          crucibleUsedThisEdition: node.grantsCrucibleVisit
            ? false
            : state.cycle.crucibleUsedThisEdition,
        },
        dispatchBoard: {
          ...state.dispatchBoard,
          selectedNodeId: nodeId,
          nodes: state.dispatchBoard.nodes.map((n) => ({
            ...n,
            visited: n.id === nodeId ? true : n.visited,
          })),
        },
      };
      pushTicker('chief_editor', 'DISPATCH BOARD', `ROUTE LOCKED: ${node.title}.`, 'neutral');
      if (grantedSlugDef) {
        pushTicker(
          grantedSlugDef.id,
          grantedSlugDef.name.toUpperCase(),
          'You pulled me out of the chute. Keep an eye on the 25% Proof Check.',
          'whisper',
        );
      } else if (node.grantsCrucibleVisit) {
        pushTicker('system', 'LEAD CRUCIBLE', 'FURNACE RE-STOKED — EXTRA SMELT AVAILABLE.', 'triumph');
      }
      for (const listener of listeners) {
        listener.onDispatchSelected?.(node);
      }
      emitState();
    },

    inspectBrassPlate: () => {
      const nextOpened = !state.bunkerPuzzle.brassPlateOpened;
      const clue = 'STAMPED INSIDE: [A → B → C] · 1924 OVERRIDE RELAY';
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          brassPlateOpened: nextOpened,
          cipherClueText: nextOpened ? clue : state.bunkerPuzzle.cipherClueText,
          discoveredClueIds:
            nextOpened && !state.bunkerPuzzle.discoveredClueIds.includes('clue_plate')
              ? [...state.bunkerPuzzle.discoveredClueIds, 'clue_plate']
              : state.bunkerPuzzle.discoveredClueIds,
        },
      };
      pushTicker(
        'system',
        'WORKBENCH PLATE',
        nextOpened ? clue : 'BRASS PLATE BOLTED SHUT.',
        'whisper',
      );
      for (const listener of listeners) {
        listener.onBreakerChanged?.(state.bunkerPuzzle);
      }
      emitState();
    },

    toggleBreakerFuse: (slotIndex: number) => {
      const slots = state.bunkerPuzzle.fuseSlots.map((slot) => {
        if (slot.slotIndex !== slotIndex) return slot;
        const powered = !slot.powered;
        return {
          ...slot,
          powered,
          installedFuseId: powered
            ? (slot.installedFuseId ?? state.bunkerPuzzle.ownedFuseIds[0] ?? 'fuse_relay')
            : slot.installedFuseId,
        };
      });
      const solved = slots.every((s) => s.powered);
      const drawers = state.bunkerPuzzle.archiveDrawers.map((d) =>
        d.drawerId === 'drawer_2' && solved
          ? {
              ...d,
              locked: false,
              contentsSummary:
                'DOSSIER: MASTER OVERRIDE KEY recovered and fitted to the Override Keyhole.',
            }
          : d,
      );
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          fuseSlots: slots,
          breakerSequenceSolved: solved,
          archiveDrawers: drawers,
        },
      };
      pushTicker(
        'system',
        'BREAKER PANEL',
        solved
          ? 'CONDUIT ENERGIZED — ARCHIVE DRAWER 2 UNLOCKED.'
          : `FUSE SLOT ${slotIndex + 1} TOGGLED.`,
        solved ? 'triumph' : 'neutral',
      );
      for (const listener of listeners) {
        listener.onBreakerChanged?.(state.bunkerPuzzle);
      }
      emitState();
    },

    openArchiveDrawer: (drawerId: string) => {
      const drawer = state.bunkerPuzzle.archiveDrawers.find((d) => d.drawerId === drawerId);
      if (!drawer) return;
      if (drawer.locked) {
        pushTicker('system', 'ARCHIVE CABINET', `${drawer.label} IS LOCKED.`, 'warning');
        emitState();
        return;
      }
      const nextDrawers = state.bunkerPuzzle.archiveDrawers.map((d) =>
        d.drawerId === drawerId ? { ...d, opened: !d.opened } : d,
      );
      const grantsKey = drawerId === 'drawer_2' && !drawer.opened;
      state = {
        ...state,
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          archiveDrawers: nextDrawers,
          hasMasterOverrideKey: state.bunkerPuzzle.hasMasterOverrideKey || grantsKey,
        },
      };
      pushTicker(
        'system',
        'ARCHIVE CABINET',
        grantsKey
          ? 'FOUND MASTER OVERRIDE KEY.'
          : (drawer.contentsSummary ?? `${drawer.label} INSPECTED.`),
        grantsKey ? 'triumph' : 'whisper',
      );
      for (const listener of listeners) {
        listener.onBreakerChanged?.(state.bunkerPuzzle);
      }
      emitState();
    },

    armFinalOverride: () => {
      if (!state.bunkerPuzzle.hasMasterOverrideKey) return;
      state = {
        ...state,
        phase: 'true_ending',
        bunkerPuzzle: {
          ...state.bunkerPuzzle,
          finalOverrideArmed: true,
        },
      };
      pushTicker(
        'chief_editor',
        'MASTER OVERRIDE',
        'FORBIDDEN FINAL EDITION STAGED. PRESS SHUTDOWN ARMED. [STUB]',
        'triumph',
      );
      for (const listener of listeners) {
        listener.onBreakerChanged?.(state.bunkerPuzzle);
        listener.onRunEnded?.('true_ending', state);
      }
      emitState();
    },

    updateSettings: (patch: Partial<AccessibilitySettings>) => {
      state = {
        ...state,
        settings: {
          ...state.settings,
          ...patch,
        },
      };
      emitState();
    },

    selectPressLoadout: (id: PressLoadoutId) => {
      const loadout = state.availableLoadouts?.find((l) => l.id === id);
      if (!loadout) {
        pushTicker('system', 'LOADOUT RACK', `UNKNOWN SHIFT LOADOUT: ${id.toUpperCase()}.`, 'warning');
        emitState();
        return;
      }
      if (!loadout.unlocked) {
        pushTicker('system', 'LOADOUT RACK', `LOADOUT LOCKED: ${loadout.name}.`, 'warning');
        emitState();
        return;
      }

      if (state.pullHistoryCount === 0) {
        clampsOwned = Math.max(0, Math.min(STUB_CLAMPS_MAX, Math.floor(loadout.startingClamps)));
        const fingersPerHand = Math.max(1, Math.min(5, Math.floor(loadout.startingFingers)));
        const statuses = [0, 1, 2, 3, 4].map((idx) =>
          idx < fingersPerHand ? 'intact' : 'bandaged_stub',
        ) as [FingerStatus, FingerStatus, FingerStatus, FingerStatus, FingerStatus];
        const totalLost = (5 - fingersPerHand) * 2;
        const bloodInkMult = Number(
          (1 + totalLost * state.hands.bloodInkPerFinger).toFixed(2),
        );
        const penalties = computeHandPenalties(fingersPerHand, fingersPerHand);
        const trimmedHeld: [boolean, boolean, boolean, boolean, boolean] = [
          ...state.cycle.heldColumns,
        ];
        let activeHeld = 0;
        for (let i = 0; i < trimmedHeld.length; i += 1) {
          if (trimmedHeld[i]) {
            if (activeHeld < clampsOwned && !penalties.columnHoldDisabled) {
              activeHeld += 1;
            } else {
              trimmedHeld[i] = false;
            }
          }
        }
        state = {
          ...state,
          selectedLoadoutId: loadout.id,
          economy: {
            ...state.economy,
            editionMult: bloodInkMult,
          },
          cycle: {
            ...state.cycle,
            heldColumns: trimmedHeld,
          },
          hands: {
            ...state.hands,
            leftFingers: fingersPerHand,
            rightFingers: fingersPerHand,
            effectiveLeftFingers: fingersPerHand,
            effectiveRightFingers: fingersPerHand,
            leftDigitStatuses: statuses,
            rightDigitStatuses: [...statuses] as [
              FingerStatus,
              FingerStatus,
              FingerStatus,
              FingerStatus,
              FingerStatus,
            ],
            totalFingersLost: totalLost,
            bloodInkMult,
            totallyIncapacitated: false,
            penalties,
          },
          equippedDies: updateDieLocks(penalties.activeDieSlotsMax),
          dumbwaiter: {
            ...state.dumbwaiter,
            canPurchase: !penalties.dumbwaiterPurchaseDisabled,
          },
        };
        pushTicker(
          'system',
          'LOADOUT RACK',
          `EQUIPPED ${loadout.name} -- ${clampsOwned} CLAMPS, ${fingersPerHand} DIGITS/HAND.`,
          'triumph',
        );
      } else {
        state = {
          ...state,
          selectedLoadoutId: loadout.id,
        };
        pushTicker(
          'system',
          'LOADOUT RACK',
          `SELECTED ${loadout.name} -- APPLIES ON NEXT SHIFT RESET.`,
          'neutral',
        );
      }
      emitState();
    },

    resetRun: (newSeed?: number) => {
      seed = newSeed ?? seed + 1;
      rng = mulberry32(seed);
      seedStep = 0;
      queueNearMiss = false;
      clampsOwned = STUB_INITIAL_CLAMPS;
      decreePresetIndex = -1;
      slugSpawnStep = 0;
      lastHeadline = null;
      const preservedSettings = state.settings;
      state = {
        ...createInitialState(seed),
        settings: preservedSettings,
      };
      emitState();
    },
  };

  const controls: StubDebugControls = {
    triggerProofCheckMiss: () => {
      if (state.phase === 'game_over') return;
      const checkIndex = Math.min(2, state.cycle.cycleNumber - 1);
      const pendingChops = state.quota.proofChecks[checkIndex]?.fingerPenaltyOnMiss ?? 1;
      state = {
        ...state,
        phase: 'guillotine_choice',
        cycle: {
          ...state.cycle,
          pullsRemaining: 0,
          currentCheckpointPassed: false,
          guillotineArmed: true,
          pendingGuillotineChops: pendingChops,
        },
      };
      pushTicker(
        'chief_editor',
        'CHIEF EDITOR',
        'PROOF CHECK MISSED [STUB QA]. SELECT LEFT OR RIGHT HAND FOR THE CLAMP.',
        'danger',
      );
      for (const listener of listeners) {
        listener.onProofCheckFailed?.(state.quota.proofChecks[checkIndex], pendingChops);
        listener.onHandChoiceRequired?.({
          pendingChops,
          leftFingers: state.hands.effectiveLeftFingers,
          rightFingers: state.hands.effectiveRightFingers,
        });
      }
      for (const jl of jamListeners) {
        jl.onHandChoiceRequired?.({
          pendingChops,
          leftFingers: state.hands.effectiveLeftFingers,
          rightFingers: state.hands.effectiveRightFingers,
        });
      }
      emitState();
    },
    forceNearMissNextPull: () => {
      queueNearMiss = true;
      pushTicker(
        'system',
        'STUB QA',
        'COLUMN 5 SLOW-ROLL (65%) QUEUED -- PRESS SPACE OR PULL LEVER.',
        'warning',
      );
      emitState();
    },
    cycleSampleDecree: () => {
      decreePresetIndex = (decreePresetIndex + 1) % (SAMPLE_DECREES.length + 1);
      if (decreePresetIndex >= SAMPLE_DECREES.length) {
        state = {
          ...state,
          quota: {
            ...state.quota,
            activeDecree: undefined,
          },
        };
        pushTicker(
          'chief_editor',
          'CENSOR BUREAU',
          'ACTIVE DECREE LIFTED -- STANDARD RULES RESUMED.',
          'neutral',
        );
        emitState();
        return;
      }

      const decree = SAMPLE_DECREES[decreePresetIndex];
      state = {
        ...state,
        quota: {
          ...state.quota,
          activeDecree: decree,
        },
      };
      pushTicker(
        'chief_editor',
        'CENSOR BUREAU',
        `DECREE ISSUED [${decree.severity.toUpperCase()}]: ${decree.title} -- ${decree.ruleSummary}`,
        decree.severity === 'advisory' ? 'warning' : 'danger',
      );
      for (const listener of listeners) {
        listener.onCensorDecreeIssued?.(decree);
      }
      for (const jl of jamListeners) {
        jl.onCensorDecreeIssued?.(decree);
      }
      emitState();
    },
    spawnSampleLivingSlug: () => {
      const slugId = SAMPLE_SLUG_IDS[slugSpawnStep % SAMPLE_SLUG_IDS.length];
      const mood = SAMPLE_SLUG_MOODS[slugSpawnStep % SAMPLE_SLUG_MOODS.length];
      const cell = SAMPLE_SLUG_CELLS[slugSpawnStep % SAMPLE_SLUG_CELLS.length];
      slugSpawnStep += 1;

      const def = STUB_LIVING_SLUGS[slugId];
      if (!def) return;
      const slug: LivingSlugInstance = {
        slugId,
        def,
        mood,
        angered: mood === 'angered',
        graftedEtchings: [],
        revealedClueIds: [],
        cell,
        speechLine: SAMPLE_SLUG_SPEECH[mood],
      };

      const upsert = (list: readonly LivingSlugInstance[]): LivingSlugInstance[] =>
        list.some((s) => s.slugId === slugId)
          ? list.map((s) => (s.slugId === slugId ? slug : s))
          : [...list, slug];

      state = {
        ...state,
        livingSlugs: upsert(state.livingSlugs),
        activeSlugs: upsert(state.activeSlugs ?? state.livingSlugs),
      };
      pushTicker(
        slug.slugId,
        slug.def.name.toUpperCase(),
        `[${mood.toUpperCase()}] COL ${STUB_ROMAN_COLS[cell.col]} ROW ${cell.row + 1} -- ${slug.speechLine}`,
        mood === 'angered'
          ? 'danger'
          : mood === 'uneasy'
            ? 'warning'
            : mood === 'mocking'
              ? 'whisper'
              : 'neutral',
      );
      for (const listener of listeners) {
        listener.onSlugMutated?.(slug);
      }
      emitState();
    },
    toggleSampleDispatchRoutes: () => {
      const currentlySealed =
        !state.dispatchBoard.visible ||
        state.dispatchBoard.nodes.length === 0 ||
        state.dispatchBoard.nodes.every((n) =>
          /sprint\s*3|stub/i.test(`${n.description} ${n.rewardSummary}`),
        );
      if (currentlySealed) {
        state = {
          ...state,
          dispatchBoard: {
            ...state.dispatchBoard,
            visible: true,
            selectedNodeId: null,
            nodes: createInitialDispatchNodes(),
          },
        };
        pushTicker(
          'chief_editor',
          'DISPATCH BOARD',
          'ROUTE MANIFOLD UNSHUTTERED -- 3 DISPATCH LANES OPEN.',
          'triumph',
        );
      } else {
        state = {
          ...state,
          dispatchBoard: {
            ...state.dispatchBoard,
            visible: true,
            selectedNodeId: null,
            nodes: createSealedStubDispatchNodes(),
          },
        };
        pushTicker(
          'chief_editor',
          'DISPATCH BOARD',
          'ROUTE MANIFOLD SEALED -- SPRINT 3 DISPATCH STUB ACTIVE.',
          'warning',
        );
      }
      emitState();
    },
    toggleSampleLoadouts: () => {
      const hasLoadouts = Boolean(state.availableLoadouts && state.availableLoadouts.length > 0);
      if (hasLoadouts) {
        state = {
          ...state,
          availableLoadouts: undefined,
          selectedLoadoutId: undefined,
        };
        pushTicker(
          'system',
          'LOADOUT RACK',
          'WALL 4 LOADOUT RACK CLEARED -- STANDBY MODE.',
          'neutral',
        );
      } else {
        const firstUnlocked = SAMPLE_LOADOUTS.find((l) => l.unlocked)?.id;
        state = {
          ...state,
          availableLoadouts: SAMPLE_LOADOUTS,
          selectedLoadoutId: firstUnlocked,
        };
        pushTicker(
          'system',
          'LOADOUT RACK',
          'WALL 4 LOADOUT RACK UNLOCKED -- 3 SHIFT PROFILES STAGED (2 UNLOCKED).',
          'triumph',
        );
      }
      emitState();
    },
  };

  return { engine, controls };
}

/** Backwards-compatible Sprint 1 stub factory. */
export function createStubEngine(initialSeed = 192401): DeadpressEngine {
  return createStubEngineWithControls(initialSeed).engine;
}
