/**
 * Jam-sprint shapes.
 * Shared headline, editor, hand-choice, and snapshot fields match
 * Antigravity's feat/ag-jam-sprint contracts. Extra clamp and quota
 * fields stay engine-local until those contracts grow.
 */

import type { CensorDecree } from '../contracts/types';

export type ContractEditorTrigger =
  | 'run_start'
  | 'near_miss'
  | 'jam'
  | 'big_hit'
  | 'finger_lost'
  | 'quota_barely'
  | 'shop_buy';

export type EditorTrigger = ContractEditorTrigger | 'manicule_hit' | 'asterism_jackpot';

export interface HeadlineReveal {
  readonly editionNumber: number;
  readonly words: readonly string[];
  readonly headline: string;
  readonly seedStep: number;
}

export interface EditorLineEvent {
  readonly trigger: ContractEditorTrigger;
  readonly text: string;
  readonly tone: 'neutral' | 'warning' | 'danger' | 'whisper' | 'triumph';
}

export interface HandChoiceRequest {
  readonly pendingChops: number;
  readonly leftFingers: number;
  readonly rightFingers: number;
}

export interface QuotaRevealEvent {
  readonly editionNumber: number;
  readonly oldQuota: number;
  readonly newQuota: number;
  readonly jump: number;
}

/** Contract jam listeners, plus engine-local quota and hold callbacks. */
export interface JamEngineEvents {
  onHeadlineReveal?: (reveal: HeadlineReveal) => void;
  onEditorLine?: (line: EditorLineEvent) => void;
  onHandChoiceRequired?: (request: HandChoiceRequest) => void;
  onHoldRefused?: (reason: string) => void;
  onQuotaReveal?: (reveal: QuotaRevealEvent) => void;
  onCensorDecreeIssued?: (decree: CensorDecree) => void;
}

/** Contract snapshot fields, plus engine-local clamp, heat, and manicule math. */
export interface JamRunSnapshot {
  readonly jamRuleset: boolean;
  readonly awaitingHandChoice: boolean;
  readonly lastHeadline: HeadlineReveal | null;
  readonly leftFingers: number;
  readonly rightFingers: number;
  readonly fingersRemaining: number;
  readonly maniculeStrength: number;
  readonly maniculeValue: number;
  readonly lastHoldRefusal: string | null;
  readonly heldColumnCount: number;
  readonly maxHeldColumns: number;
  readonly lastQuotaReveal: QuotaRevealEvent | null;
  readonly lastSurplusScrip: number;
  readonly clampsOwned: number;
  readonly clampsMax: number;
  readonly holdHeatPerClamp: number;
  readonly holdJamChance: number;
  readonly clampPrice: number;
  readonly clampReadout: string;
  /** Null until the first Proof Check resolves. False after a miss, even once the next clipboard opens. */
  readonly lastProofCheckPassed: boolean | null;
  readonly activeDecree?: CensorDecree;
}

export function toContractEditorTrigger(trigger: EditorTrigger): ContractEditorTrigger {
  if (trigger === 'manicule_hit' || trigger === 'asterism_jackpot') return 'big_hit';
  return trigger;
}
