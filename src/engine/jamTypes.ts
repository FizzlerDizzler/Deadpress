/**
 * Local jam-sprint shapes. Not in src/contracts/ — proposed for Antigravity.
 */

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

export interface HeadlineReveal {
  readonly editionNumber: number;
  readonly words: readonly string[];
  readonly headline: string;
  readonly seedStep: number;
}

export interface EditorLineEvent {
  readonly trigger: EditorTrigger;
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

export interface JamEngineEvents {
  onHeadlineReveal?: (reveal: HeadlineReveal) => void;
  onEditorLine?: (line: EditorLineEvent) => void;
  onHandChoiceRequired?: (request: HandChoiceRequest) => void;
  onHoldRefused?: (reason: string) => void;
  onQuotaReveal?: (reveal: QuotaRevealEvent) => void;
}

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
}
