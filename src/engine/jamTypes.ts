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
  | 'shop_buy';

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

export interface JamEngineEvents {
  onHeadlineReveal?: (reveal: HeadlineReveal) => void;
  onEditorLine?: (line: EditorLineEvent) => void;
  onHandChoiceRequired?: (request: HandChoiceRequest) => void;
}

export interface JamRunSnapshot {
  readonly jamRuleset: boolean;
  readonly awaitingHandChoice: boolean;
  readonly lastHeadline: HeadlineReveal | null;
  readonly leftFingers: number;
  readonly rightFingers: number;
}
