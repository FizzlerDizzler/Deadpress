/**
 * DEADPRESS — Shared Engine / UI Contracts
 *
 * Pure TypeScript ONLY: ZERO DOM, Canvas, PixiJS, or Web Audio imports.
 * All communication between `src/engine/` (Grok Build) and
 * `src/ui/`, `src/scenes/`, `src/audio/`, `src/shaders/` (Antigravity)
 * MUST flow through the types defined here.
 */

// ---------------------------------------------------------------------------
// 1. Grid & Coordinates
// ---------------------------------------------------------------------------

/** Number of vertical reel-cylinders on the Brass Linotype Press. */
export const PRESS_COLS = 5 as const;

/** Number of visible stamped rows per reel-cylinder. */
export const PRESS_ROWS = 3 as const;

/** Zero-based column index (0 = left-most Column I, 4 = right-most Column V). */
export type PressCol = 0 | 1 | 2 | 3 | 4;

/** Zero-based row index (0 = top row, 1 = center row, 2 = bottom row). */
export type PressRow = 0 | 1 | 2;

/** Coordinate on the 5×3 proof sheet. */
export interface GridCoord {
  readonly col: PressCol;
  readonly row: PressRow;
}

/** Three vertically stacked Glyph IDs inside a single press column (`row 0..2`). */
export type PressColumnCells = readonly [GlyphId, GlyphId, GlyphId];

/**
 * 5×3 proof sheet indexed as `grid[col][row]`.
 * - Outer index `0..4`: left-to-right columns (I..V).
 * - Inner index `0..2`: top-to-bottom rows.
 */
export type PressGrid = readonly [
  PressColumnCells,
  PressColumnCells,
  PressColumnCells,
  PressColumnCells,
  PressColumnCells,
];

/** Resolved cell metadata for rendering and audit trails. */
export interface PressCell {
  readonly col: PressCol;
  readonly row: PressRow;
  readonly glyphId: GlyphId;
  readonly forcedByPressure: boolean;
  readonly lockedByHold: boolean;
  readonly livingSlugId?: LivingSlugId;
  readonly triggeredTwice?: boolean;
}

// ---------------------------------------------------------------------------
// 2. Glyphs
// ---------------------------------------------------------------------------

/** Canonical starter Glyph IDs matching `src/data/glyphs.json`. */
export type CoreGlyphId =
  | 'slug_dot'
  | 'slug_fleuron'
  | 'slug_sec'
  | 'slug_cog'
  | 'slug_amp'
  | 'slug_dag'
  | 'slug_ddag'
  | 'slug_bolt'
  | 'slug_manicule'
  | 'slug_sunburst'
  | 'slug_asterism'
  | 'slug_eye'
  | 'slug_crown'
  | 'hazard_red';

/** Glyph identifier (open union allows Living Slugs and expansion glyphs). */
export type GlyphId = CoreGlyphId | (string & {});

/** High-level category of a glyph stamped onto the cylinders. */
export type GlyphKind = 'standard' | 'hazard' | 'living_slug';

/** Static definition of a Glyph loaded from `src/data/glyphs.json`. */
export interface GlyphDef {
  readonly id: GlyphId;
  readonly name: string;
  readonly symbol: string;
  readonly baseValue: number;
  readonly baseWeight: number;
  readonly kind: GlyphKind;
  readonly visualMotif: string;
  readonly colorHex?: string;
  readonly isWildFor?: readonly GlyphId[];
}

// ---------------------------------------------------------------------------
// 3. Spatial Patterns & Pull Resolution
// ---------------------------------------------------------------------------

/** Canonical 11 overlapping spatial pattern IDs matching `src/data/patterns.json`. */
export type CorePatternId =
  | 'row_3'
  | 'col_3'
  | 'diag_3'
  | 'row_4'
  | 'corner_4'
  | 'row_5'
  | 'cross_5'
  | 'zig_5'
  | 'x_5'
  | 'frame_10'
  | 'masthead_15';

/** Pattern identifier (open union allows expansion patterns). */
export type PatternId = CorePatternId | (string & {});

/** Static definition of an overlapping spatial scoring pattern. */
export interface PatternDef {
  readonly id: PatternId;
  readonly name: string;
  readonly description: string;
  readonly multiplier: number;
  readonly cellCount: number;
  /** All concrete coordinate shapes on the 5×3 grid that match this pattern. */
  readonly shapes: readonly (readonly GridCoord[])[];
  /** Sorting order used during the tally cascade (smaller = tallied earlier). */
  readonly cascadeOrder: number;
}

/** Single scored pattern hit produced by resolving a Pull. */
export interface ScoringPatternHit {
  readonly hitId: string;
  readonly patternId: PatternId;
  readonly patternName: string;
  readonly glyphId: GlyphId;
  readonly cells: readonly GridCoord[];
  readonly glyphBaseValue: number;
  readonly glyphMult: number;
  readonly patternMult: number;
  readonly editionMult: number;
  readonly score: number;
  readonly isRetrigger?: boolean;
  readonly sourceDieIds?: readonly DieId[];
}

/** Traceable effect entry emitted during pull resolution (for HUD/debug/juice). */
export interface TriggeredEffectLog {
  readonly sourceType: 'die' | 'etching' | 'column_graft' | 'living_slug' | 'hand_penalty';
  readonly sourceId: string;
  readonly label: string;
  readonly deltaDescription: string;
}

/** Complete deterministic result of pulling the Impression Lever once. */
export interface PullResult {
  readonly pullIndex: number;
  readonly seedStep: number;
  readonly grid: PressGrid;
  readonly cells: readonly PressCell[];
  readonly pressureApplied: number;
  readonly pityValveBonus: number;
  readonly pressureTargetGlyphId: GlyphId | null;
  /** Patterns that are 1 cell shy after Columns 1–4 stop (drives Column 5 slow-roll). */
  readonly nearMissPatterns: readonly PatternId[];
  /** True when Column 5 should drop to 65% reel speed for tension. */
  readonly column5SlowRoll: boolean;
  readonly patternHits: readonly ScoringPatternHit[];
  readonly totalImpressions: number;
  readonly redactedCount: number;
  /** True when 1–2 Redacted Bars landed (warning telegraph, no wipe). */
  readonly redactedWarning: boolean;
  /** True when 3+ Redacted Bars triggered a Censor Blackout. */
  readonly triggeredBlackout: boolean;
  readonly blackoutBypassedByDieId: DieId | null;
  readonly impressionsBurned: number;
  readonly bonusPullsGranted: number;
  readonly inkCost: number;
  readonly consecutiveMisses: number;
  readonly consecutiveHits: number;
  /** True if a crippled Right Hand jammed the lever and forced a re-pull. */
  readonly leverJammed: boolean;
  readonly triggeredEffects: readonly TriggeredEffectLog[];
  readonly tickerMessages: readonly TickerMessage[];
}

// ---------------------------------------------------------------------------
// 4. Type-Dies, Etchings & Crucible Grafting
// ---------------------------------------------------------------------------

/** Identifier for a Type-Die definition. */
export type DieId = string;

/** Build archetype for Type-Dies. */
export type DieArchetype = 'pressure' | 'ink_scaling' | 'crucible_flesh' | 'sabotage';

/** Rarity tier for Type-Dies. */
export type DieRarity = 'common' | 'uncommon' | 'rare' | 'cursed';

/** Lifecycle hooks when an Etching rule can evaluate. */
export type EtchingTrigger =
  | 'on_pull_start'
  | 'on_cell_stamp'
  | 'on_pattern_score'
  | 'on_pull_end'
  | 'on_blackout'
  | 'on_crucible_smelt'
  | 'on_finger_lost'
  | 'passive_stat';

/** Where an Etching may be grafted in the Lead Crucible. */
export type EtchingTarget = 'die' | 'column' | 'both' | 'slug';

/** Portable rule extracted from a sacrificed Type-Die and grafted onto a Die or Column. */
export interface EtchingDef {
  readonly id: string;
  readonly name: string;
  readonly description: string;
  readonly trigger: EtchingTrigger;
  readonly effectKey: string;
  readonly params: Readonly<Record<string, number | string | boolean>>;
  readonly graftableTo: EtchingTarget;
  /** Multiplier applied when Hot Mold or similar Crucible bonus is active. */
  readonly hotMoldMultiplier?: number;
}

/** Static definition of a Type-Die relic loaded from `src/data/dies.json`. */
export interface DieDef {
  readonly id: DieId;
  readonly name: string;
  readonly archetype: DieArchetype;
  readonly rarity: DieRarity;
  readonly stampCost: number;
  readonly description: string;
  readonly flavorText?: string;
  readonly iconKey: string;
  readonly coreEtching: EtchingDef;
}

/** Equipped runtime Type-Die occupying one of the 6 workbench rack slots. */
export interface DieInstance {
  readonly instanceId: string;
  readonly dieId: DieId;
  readonly name: string;
  readonly archetype: DieArchetype;
  readonly description: string;
  readonly iconKey: string;
  readonly slotIndex: number;
  readonly lockedByHandInjury: boolean;
  readonly etchings: readonly EtchingDef[];
  readonly maxEtchings: number;
  readonly permanentCounters?: Readonly<Record<string, number>>;
}

/** An Etching grafted directly onto one of the 5 vertical Press columns. */
export interface ColumnGraft {
  readonly col: PressCol;
  readonly etching: EtchingDef;
  readonly sourceDieName: string;
}

// ---------------------------------------------------------------------------
// 5. Living Slugs & Ticker-Tape
// ---------------------------------------------------------------------------

/** Canonical starter Living Slug IDs matching `src/data/slugs.json`. */
export type CoreLivingSlugId =
  | 'slug_proofreader'
  | 'slug_seditious_amp'
  | 'slug_blank_lead';

/** Living Slug identifier (open union allows expansion slugs). */
export type LivingSlugId = CoreLivingSlugId | (string & {});

/** Reactive emotional posture of a Living Slug. */
export type SlugMood = 'calm' | 'uneasy' | 'angered' | 'mocking';

/** Static definition of a sentient brass type-block loaded from `src/data/slugs.json`. */
export interface LivingSlugDef {
  readonly id: LivingSlugId;
  readonly glyphId: GlyphId;
  readonly name: string;
  readonly temperament: string;
  readonly effectDescription: string;
  readonly angeredEffectDescription: string;
  readonly baseWeight: number;
  readonly baseValue: number;
}

/** Runtime state of an acquired Living Slug slotted in the Press. */
export interface LivingSlugInstance {
  readonly slugId: LivingSlugId;
  readonly def: LivingSlugDef;
  readonly mood: SlugMood;
  readonly angered: boolean;
  readonly graftedEtchings: readonly EtchingDef[];
  readonly revealedClueIds: readonly string[];
  /** Optional 5x3 Press matrix cell currently occupied by this Living Slug. */
  readonly cell?: GridCoord;
  /** Optional latest diegetic speech line emitted by this Living Slug. */
  readonly speechLine?: string;
}

/** Speaker tag printed on the overhead brass Ticker-Tape. */
export type TickerSpeaker = 'chief_editor' | 'system' | LivingSlugId;

/** Single Ticker-Tape readout message. */
export interface TickerMessage {
  readonly id: string;
  readonly speaker: TickerSpeaker;
  readonly speakerLabel: string;
  readonly text: string;
  readonly tone: 'neutral' | 'warning' | 'danger' | 'whisper' | 'triumph';
  readonly timestamp: number;
}

// ---------------------------------------------------------------------------
// 6. 10-Finger Guillotine System
// ---------------------------------------------------------------------------

/** Which operator hand is targeted by the Guillotine Clamp. */
export type HandSide = 'left' | 'right';

/** Individual digit index on a single hand (0..4). */
export type FingerIndex = 0 | 1 | 2 | 3 | 4;

/** Visual and functional condition of a single finger slot. */
export type FingerStatus = 'intact' | 'bandaged_stub' | 'brass_splint';

/** Physical severed finger artifact resting in the Crucible tray. */
export interface SeveredDigit {
  readonly id: string;
  readonly hand: HandSide;
  readonly fingerIndex: FingerIndex;
  readonly severedAtEdition: number;
  readonly severedAtCycle: number;
  readonly smelted: boolean;
}

/** Crude brass prosthetic cast from a smelted Severed Digit. */
export interface BrassSplint {
  readonly id: string;
  readonly hand: HandSide;
  readonly fingerIndex: FingerIndex;
  /** Permanent Redacted Bar weight penalty added to the Glyph pool. */
  readonly redactedWeightAdded: number;
}

/** Human-readable active penalty rule derived from missing fingers. */
export interface FingerPenalty {
  readonly id: string;
  readonly hand: HandSide;
  readonly thresholdFingers: number;
  readonly code: string;
  readonly label: string;
  readonly description: string;
}

/** Computed mechanical penalties applied to Press, Rack, Shop, and Crucible. */
export interface HandPenalties {
  readonly leverDragFactor: number;
  readonly shortEditionExtraInkPerPull: number;
  readonly columnHoldDisabled: boolean;
  readonly leverJamChance: number;
  readonly maxPullsPerCycleCap: number | null;
  readonly rightHandUnusable: boolean;
  readonly activeDieSlotsMax: number;
  readonly lockedDieSlotsCount: number;
  readonly restockStampFumble: number;
  readonly crucibleGraftingDisabled: boolean;
  readonly dumbwaiterPurchaseDisabled: boolean;
  readonly activePenalties: readonly FingerPenalty[];
}

/** Complete physical state of the operator's Left (Workbench) & Right (Lever) hands. */
export interface HandState {
  /** Remaining intact biological fingers on the Left Hand (0..5). */
  readonly leftFingers: number;
  /** Remaining intact biological fingers on the Right Hand (0..5). */
  readonly rightFingers: number;
  /** Functional Left Hand fingers including Brass Splints (0..5). */
  readonly effectiveLeftFingers: number;
  /** Functional Right Hand fingers including Brass Splints (0..5). */
  readonly effectiveRightFingers: number;
  readonly leftDigitStatuses: readonly [
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
  ];
  readonly rightDigitStatuses: readonly [
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
  ];
  readonly severedDigits: readonly SeveredDigit[];
  readonly brassSplints: readonly BrassSplint[];
  readonly totalFingersLost: number;
  /** Current Blood-Ink Edition Multiplier contribution (e.g., 1.0 + 0.15 * lost). */
  readonly bloodInkMult: number;
  /** Per-lost-finger Blood-Ink increment (e.g., 0.15 base, 0.30 with Tourniquet Clamp). */
  readonly bloodInkPerFinger: number;
  /** True when neither hand has usable fingers left to grip the lever. */
  readonly totallyIncapacitated: boolean;
  readonly penalties: HandPenalties;
}

// ---------------------------------------------------------------------------
// 7. Cycles, Edition Quotas & Mid-Cycle Proof Checks
// ---------------------------------------------------------------------------

/** Two-currency risk mode chosen before starting a Press Cycle. */
export type CycleMode = 'full_press' | 'short_edition';

/** Engine-supplied parameters for a cycle mode button (never hardcoded in UI). */
export interface CycleModeConfig {
  readonly mode: CycleMode;
  readonly label: string;
  readonly pulls: number;
  readonly inkCostPerPull: number;
  readonly stampReward: number;
  readonly riskNote: string;
}

/** Single checkpoint inside an Edition Quota. */
export interface ProofCheck {
  readonly cycleNumber: 1 | 2 | 3;
  /** Fraction of `finalQuota` (e.g., 0.25 at Cycle 1, 0.60 at Cycle 2, 1.0 at Cycle 3). */
  readonly ratio: number;
  readonly targetImpressions: number;
  readonly passed: boolean;
  readonly failed: boolean;
  readonly fingerPenaltyOnMiss: number;
}

/** Quota and Mid-Cycle Proof Check targets for the current Edition. */
export interface EditionQuota {
  readonly editionNumber: number;
  readonly editionTitle: string;
  readonly finalQuota: number;
  /** Cycle 1 Mid-Cycle Proof Check fraction (canonical default: 0.25). */
  readonly proofCheckCycle1Ratio: number;
  /** Cycle 2 Mid-Cycle Proof Check fraction (canonical default: 0.60). */
  readonly proofCheckCycle2Ratio: number;
  readonly proofCheckCycle1Target: number;
  readonly proofCheckCycle2Target: number;
  readonly proofChecks: readonly ProofCheck[];
  readonly cycle3MissPenaltyFingers: number;
  readonly overtimeAllowed: boolean;
  /** Optional Edition-wide Censor Bureau boss modifier. */
  readonly activeDecree?: CensorDecree;
}

/** Active Press Cycle state. */
export interface CycleState {
  readonly editionNumber: number;
  readonly cycleNumber: 1 | 2 | 3 | 4;
  readonly isOvertime: boolean;
  readonly selectedMode: CycleMode;
  readonly availableModes: readonly CycleModeConfig[];
  readonly pullsTotal: number;
  readonly pullsRemaining: number;
  readonly pullsUsed: number;
  readonly unbankedImpressions: number;
  readonly bankedImpressions: number;
  readonly currentCheckpointTarget: number;
  readonly currentCheckpointPassed: boolean;
  readonly guillotineArmed: boolean;
  /** Number of fingers awaiting player Left/Right hand choice in the Guillotine Clamp. */
  readonly pendingGuillotineChops: number;
  readonly heldColumns: readonly [boolean, boolean, boolean, boolean, boolean];
  readonly pressure: number;
  readonly pityValvePressure: number;
  readonly consecutiveMisses: number;
  readonly consecutiveHits: number;
  readonly redactedBarWeightBonus: number;
  readonly crucibleUsedThisEdition: boolean;
  readonly roomSwivelUnlocked: boolean;
  readonly pendingBonusPulls?: number;
}

// ---------------------------------------------------------------------------
// 8. Pneumatic Wall — Dumbwaiter Shop & Dispatch Board
// ---------------------------------------------------------------------------

/** Category of item dropped down the Pneumatic Dumbwaiter shaft. */
export type ShopItemKind = 'type_die' | 'cylinder_upgrade' | 'bypass_fuse' | 'extra_pulls';

/** Single purchasable offer in the Dumbwaiter shop. */
export interface DumbwaiterOffer {
  readonly offerId: string;
  readonly kind: ShopItemKind;
  readonly name: string;
  readonly description: string;
  readonly currency: 'stamps' | 'ink';
  readonly cost: number;
  readonly dieDef?: DieDef;
  readonly sold: boolean;
}

/** Current Dumbwaiter shop inventory and restock state. */
export interface DumbwaiterState {
  readonly offers: readonly DumbwaiterOffer[];
  readonly restockInkCost: number;
  readonly restocksUsedThisEdition: number;
  readonly canPurchase: boolean;
  readonly extraPullOffer?: DumbwaiterOffer | null;
}

/** Archetype of a branching brass-tube route node between Editions. */
export type DispatchNodeType =
  | 'standard_press'
  | 'smelter_crucible'
  | 'shady_slug'
  | 'editor_directive'
  | 'supply_cache'
  | 'overtime_gauntlet'
  | 'final_override';

/** Branching node displayed on the Pneumatic Dispatch Board (Wall 3). */
export interface DispatchNode {
  readonly id: string;
  readonly lane: 0 | 1 | 2;
  readonly type: DispatchNodeType;
  readonly title: string;
  readonly description: string;
  readonly rewardSummary: string;
  readonly riskSummary?: string;
  readonly stampBonus?: number;
  readonly redactedWeightDelta?: number;
  readonly grantsCrucibleVisit?: boolean;
  readonly grantsLivingSlugId?: LivingSlugId;
  readonly quotaModifier?: number;
  readonly nextNodeIds: readonly string[];
  readonly visited: boolean;
  readonly available: boolean;
}

/** Runtime state of the Wall 3 Pneumatic Dispatch Board. */
export interface DispatchBoardState {
  readonly visible: boolean;
  readonly currentEdition: number;
  readonly nodes: readonly DispatchNode[];
  readonly selectedNodeId: string | null;
}

// ---------------------------------------------------------------------------
// 9. 4-Wall Bunker & Meta-Puzzle State
// ---------------------------------------------------------------------------

/** Identifier for each of the four swivel stations in the Print Bunker. */
export type BunkerWall = 'press' | 'crucible' | 'pneumatic' | 'breaker';

/**
 * Spatial clockwise order around the player's swivel chair:
 * - Front: Wall 1 (`press`)
 * - Right (`D`): Wall 3 (`pneumatic`)
 * - Rear: Wall 4 (`breaker`)
 * - Left (`A`): Wall 2 (`crucible`)
 */
export const BUNKER_WALL_CLOCKWISE: readonly [
  BunkerWall,
  BunkerWall,
  BunkerWall,
  BunkerWall,
] = ['press', 'pneumatic', 'breaker', 'crucible'] as const;

/** Fuse slot inside the Wall 4 Breaker Panel. */
export interface BreakerFuseSlot {
  readonly slotIndex: number;
  readonly label: string;
  readonly installedFuseId: string | null;
  readonly powered: boolean;
}

/** Drawer inside the Wall 4 Archive Cabinet. */
export interface ArchiveDrawerState {
  readonly drawerId: string;
  readonly label: string;
  readonly locked: boolean;
  readonly opened: boolean;
  readonly contentsSummary?: string;
}

/** Persistent meta-puzzle state across the 4 bunker walls. */
export interface BunkerPuzzleState {
  readonly brassPlateOpened: boolean;
  readonly cipherClueText: string | null;
  readonly discoveredClueIds: readonly string[];
  readonly fuseSlots: readonly BreakerFuseSlot[];
  readonly ownedFuseIds: readonly string[];
  readonly breakerSequenceSolved: boolean;
  readonly archiveDrawers: readonly ArchiveDrawerState[];
  readonly hasMasterOverrideKey: boolean;
  readonly finalOverrideArmed: boolean;
  readonly fuseActivationOrder?: readonly number[];
  readonly requiredFuseOrder?: readonly number[];
  readonly lastShortCircuit?: boolean;
}

// ---------------------------------------------------------------------------
// 10. Top-Level GameState, Settings, EngineEvents & Engine Interface
// ---------------------------------------------------------------------------

/** Macro phase of a DEADPRESS run. */
export type GamePhase =
  | 'title'
  | 'cycle_select'
  | 'press_active'
  | 'pull_resolving'
  | 'guillotine_choice'
  | 'between_cycles'
  | 'dispatch_select'
  | 'game_over'
  | 'true_ending'
  | 'jam_complete';

/** Two-currency economy counters. */
export interface EconomyState {
  readonly impressions: number;
  readonly brassStamps: number;
  readonly editionMult: number;
}

/** Player-controlled visual, accessibility, and audio preferences. */
export interface AccessibilitySettings {
  readonly crtHalftoneEnabled: boolean;
  readonly ditherEnabled: boolean;
  readonly reducedFlashing: boolean;
  readonly sfxMuted: boolean;
  readonly masterVolume: number;
}

/** Single authoritative state snapshot consumed by all UI and PixiJS scenes. */
export interface GameState {
  readonly seed: number;
  readonly phase: GamePhase;
  readonly runId: string;
  readonly editionNumber: number;
  readonly totalEditions: number;
  readonly economy: EconomyState;
  readonly quota: EditionQuota;
  readonly cycle: CycleState;
  readonly hands: HandState;
  /** Data-driven Glyph lookup catalog sourced from engine/data. */
  readonly glyphCatalog: Readonly<Record<string, GlyphDef>>;
  /** Data-driven Pattern lookup catalog sourced from engine/data. */
  readonly patternCatalog: Readonly<Record<PatternId, PatternDef>>;
  readonly equippedDies: readonly DieInstance[];
  readonly columnGrafts: readonly ColumnGraft[];
  readonly livingSlugs: readonly LivingSlugInstance[];
  readonly dumbwaiter: DumbwaiterState;
  readonly dispatchBoard: DispatchBoardState;
  readonly bunkerPuzzle: BunkerPuzzleState;
  readonly lastPull: PullResult | null;
  readonly pullHistoryCount: number;
  readonly tickerLog: readonly TickerMessage[];
  readonly settings: AccessibilitySettings;
  /** Optional marker set by temporary Sprint 1 UI stub adapters. */
  readonly isStubMode?: boolean;
  /** Optional flag indicating AI Game Jam streamlined ruleset (meta-puzzle sealed). */
  readonly jamRuleset?: boolean;
  /** Optional latest Edition front-page propaganda headline revealed. */
  readonly lastHeadline?: HeadlineReveal | null;
  /** Optional Living Slugs actively bound to matrix cells or emitting live UI state. */
  readonly activeSlugs?: readonly LivingSlugInstance[];
  /** Optional selectable starting Press / Shift Loadouts shown on Wall 4. */
  readonly availableLoadouts?: readonly PressLoadoutDef[];
  /** Optional currently selected starting Press / Shift Loadout ID. */
  readonly selectedLoadoutId?: PressLoadoutId;
}

/** Optional callbacks notified by the engine so UI, animations, and Web Audio react cleanly. */
export interface EngineEvents {
  onStateChanged?: (state: GameState) => void;
  onCycleModeSelected?: (mode: CycleMode, config: CycleModeConfig) => void;
  onLeverPulled?: (result: PullResult) => void;
  onLeverJammed?: (hand: HandSide) => void;
  onPatternScored?: (hit: ScoringPatternHit, cascadeIndex: number) => void;
  onRedactedWarning?: (redactedCount: number) => void;
  onBlackoutTriggered?: (impressionsBurned: number, bypassedByDieId: DieId | null) => void;
  onProofCheckPassed?: (check: ProofCheck) => void;
  onProofCheckFailed?: (check: ProofCheck, fingersToSever: number) => void;
  onFingerSevered?: (hand: HandSide, digit: SeveredDigit, hands: HandState) => void;
  onCrucibleGrafted?: (etching: EtchingDef, targetLabel: string) => void;
  onBrassSplintCast?: (splint: BrassSplint, hands: HandState) => void;
  onDumbwaiterPurchased?: (offer: DumbwaiterOffer) => void;
  onDumbwaiterRestocked?: (costInk: number, stampFumble: number) => void;
  onDispatchSelected?: (node: DispatchNode) => void;
  onBreakerChanged?: (puzzle: BunkerPuzzleState) => void;
  onTickerMessage?: (message: TickerMessage) => void;
  onHeadlineReveal?: (reveal: HeadlineReveal) => void;
  onEditorLine?: (line: EditorLineEvent) => void;
  onHandChoiceRequired?: (request: HandChoiceRequest) => void;
  onHoldRefused?: (reason: string) => void;
  onQuotaReveal?: (reveal: QuotaRevealEvent) => void;
  onCensorDecreeIssued?: (decree: CensorDecree) => void;
  onSlugMutated?: (slug: LivingSlugInstance) => void;
  onRunEnded?: (outcome: 'game_over' | 'true_ending' | 'jam_complete', finalState: GameState) => void;
}

/** Common command contract implemented by both the Sprint 1 stub and Grok's real engine. */
export interface DeadpressEngine {
  getState(): GameState;
  subscribe(events: EngineEvents): () => void;
  subscribeJam?(events: JamEngineEvents): () => void;
  getJamSnapshot?(): JamRunSnapshot;
  selectCycleMode(mode: CycleMode): void;
  pullLever(): PullResult | null;
  toggleColumnHold(col: PressCol): void;
  chooseGuillotineHand(hand: HandSide): void;
  smeltSeveredDigit(digitId: string, targetHand: HandSide): void;
  graftDieOntoDie(sourceInstanceId: string, targetInstanceId: string): void;
  graftDieOntoColumn(sourceInstanceId: string, col: PressCol): void;
  purchaseDumbwaiterOffer(offerId: string): void;
  restockDumbwaiter(): void;
  selectDispatchNode(nodeId: string): void;
  inspectBrassPlate(): void;
  toggleBreakerFuse(slotIndex: number): void;
  openArchiveDrawer(drawerId: string): void;
  armFinalOverride(): void;
  updateSettings(patch: Partial<AccessibilitySettings>): void;
  resetRun(seed?: number): void;
  selectPressLoadout?(id: PressLoadoutId): void;
  graftDieOntoSlug?: (sourceInstanceId: string, slugId: LivingSlugId) => void;
  setBunkerEscapeMode?: (escapeMode: boolean) => void;
  hydrateMetaClues?: (clueIds: readonly string[]) => void;
  notifyCrucibleHover?: () => void;
}

// ---------------------------------------------------------------------------
// 11. Jam Sprint — Headlines, Reactive Editor & Hand Choice Contracts
// ---------------------------------------------------------------------------

/** Reactive event trigger tags emitted by the unseen Chief Editor. */
export type EditorTrigger =
  | 'run_start'
  | 'near_miss'
  | 'jam'
  | 'big_hit'
  | 'finger_lost'
  | 'quota_barely'
  | 'shop_buy'
  | 'manicule_hit'
  | 'asterism_jackpot';

/** Absurd 1920s front-page propaganda headline composed from an Edition's hits. */
export interface HeadlineReveal {
  readonly editionNumber: number;
  readonly words: readonly string[];
  readonly headline: string;
  readonly seedStep: number;
}

/** Reactive ticker reaction emitted by the Chief Editor for live events. */
export interface EditorLineEvent {
  readonly trigger: EditorTrigger;
  readonly text: string;
  readonly tone: 'neutral' | 'warning' | 'danger' | 'whisper' | 'triumph';
}

/** Explicit pause payload waiting for the operator to choose Left or Right hand. */
export interface HandChoiceRequest {
  readonly pendingChops: number;
  readonly leftFingers: number;
  readonly rightFingers: number;
}

/** Escalating Edition quota reveal emitted when an Edition clears. */
export interface QuotaRevealEvent {
  readonly editionNumber: number;
  readonly oldQuota: number;
  readonly newQuota: number;
  readonly jump: number;
}

/** Jam-sprint listener bundle matching Grok Build's `subscribeJam()` surface. */
export interface JamEngineEvents {
  onHeadlineReveal?: (reveal: HeadlineReveal) => void;
  onEditorLine?: (line: EditorLineEvent) => void;
  onHandChoiceRequired?: (request: HandChoiceRequest) => void;
  onHoldRefused?: (reason: string) => void;
  onQuotaReveal?: (reveal: QuotaRevealEvent) => void;
  onCensorDecreeIssued?: (decree: CensorDecree) => void;
}

/** Snapshot returned by `getJamSnapshot()` during the AI Game Jam build. */
export interface JamRunSnapshot {
  readonly jamRuleset: boolean;
  readonly awaitingHandChoice: boolean;
  readonly lastHeadline: HeadlineReveal | null;
  readonly leftFingers: number;
  readonly rightFingers: number;
  readonly lastProofCheckPassed?: boolean | null;
  readonly fingersRemaining?: number;
  readonly maniculeStrength?: number;
  readonly maniculeValue?: number;
  readonly lastHoldRefusal?: string | null;
  readonly heldColumnCount?: number;
  readonly maxHeldColumns?: number;
  readonly lastQuotaReveal?: QuotaRevealEvent | null;
  readonly lastSurplusScrip?: number;
  readonly clampsOwned?: number;
  readonly clampsMax?: number;
  readonly holdHeatPerClamp?: number;
  readonly holdJamChance?: number;
  readonly clampPrice?: number;
  readonly clampReadout?: string;
  readonly activeDecree?: CensorDecree;
}

// ---------------------------------------------------------------------------
// 12. Replayability Pass -- Censor Decrees, Loadouts & Wall 4 Reachability
// ---------------------------------------------------------------------------

/** Identifier for an Edition-wide Chief Editor / Censor boss modifier. */
export type CensorDecreeId = string;

/** Severity tier of an Edition-wide Censor Decree. */
export type CensorDecreeSeverity = 'advisory' | 'strict' | 'lethal';

/** Edition-wide boss modifier issued by the Censor Bureau. */
export interface CensorDecree {
  readonly id: CensorDecreeId;
  readonly title: string;
  readonly ruleSummary: string;
  readonly severity: CensorDecreeSeverity;
  readonly penaltyTag?: string;
}

/** Identifier for a starting Press / Shift Loadout profile. */
export type PressLoadoutId = string;

/** Selectable starting Press / Shift Loadout profile displayed on Wall 4. */
export interface PressLoadoutDef {
  readonly id: PressLoadoutId;
  readonly name: string;
  readonly tagline: string;
  readonly startingFingers: number;
  readonly startingClamps: number;
  readonly modifierSummary: string;
  readonly unlocked: boolean;
}

/** True when Wall 4 (Breaker / Loadout Rack) is reachable in navigation. */
export function isWall4Enabled(
  state: GameState,
  engine?: Pick<DeadpressEngine, 'getJamSnapshot' | 'selectPressLoadout'>,
): boolean {
  const isJam = Boolean(engine?.getJamSnapshot?.().jamRuleset ?? state.jamRuleset);
  const hasLoadouts = Boolean(
    (state.availableLoadouts && state.availableLoadouts.length > 0) ||
      typeof engine?.selectPressLoadout === 'function',
  );
  return !isJam || hasLoadouts;
}
