/**
 * 10-Finger Guillotine state, penalties, Blood-Ink, and Brass Splints.
 * Pure TypeScript — no DOM / Pixi / Web Audio.
 */

import type {
  BrassSplint,
  FingerIndex,
  FingerPenalty,
  FingerStatus,
  HandPenalties,
  HandSide,
  HandState,
  SeveredDigit,
} from '../contracts/types';

const FULL_HAND: readonly [FingerStatus, FingerStatus, FingerStatus, FingerStatus, FingerStatus] = [
  'intact',
  'intact',
  'intact',
  'intact',
  'intact',
];

export const BASE_BLOOD_INK_PER_FINGER = 0.15;
export const SPLINT_REDACTED_WEIGHT = 3;

function countStatus(
  statuses: readonly FingerStatus[],
  status: FingerStatus,
): number {
  return statuses.filter((s) => s === status).length;
}

function functionalCount(statuses: readonly FingerStatus[]): number {
  return statuses.filter((s) => s === 'intact' || s === 'brass_splint').length;
}

export function computeHandPenalties(
  effectiveLeft: number,
  effectiveRight: number,
): HandPenalties {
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
    leverDragFactor = 2;
    activePenalties.push({
      id: 'r0',
      hand: 'right',
      thresholdFingers: 0,
      code: 'LEFT_GRIP_ONLY',
      label: 'Right Hand Lost',
      description: 'Forced to pull with Left Hand at half speed.',
    });
  }

  const missingLeft = Math.max(0, 5 - effectiveLeft);
  const activeDieSlotsMax = Math.max(1, 6 - missingLeft);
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

export function rebuildHandState(
  leftDigitStatuses: HandState['leftDigitStatuses'],
  rightDigitStatuses: HandState['rightDigitStatuses'],
  severedDigits: readonly SeveredDigit[],
  brassSplints: readonly BrassSplint[],
  bloodInkPerFinger = BASE_BLOOD_INK_PER_FINGER,
): HandState {
  const leftFingers = countStatus(leftDigitStatuses, 'intact');
  const rightFingers = countStatus(rightDigitStatuses, 'intact');
  const effectiveLeftFingers = functionalCount(leftDigitStatuses);
  const effectiveRightFingers = functionalCount(rightDigitStatuses);
  const totalFingersLost = 10 - leftFingers - rightFingers;
  return {
    leftFingers,
    rightFingers,
    effectiveLeftFingers,
    effectiveRightFingers,
    leftDigitStatuses,
    rightDigitStatuses,
    severedDigits,
    brassSplints,
    totalFingersLost,
    bloodInkPerFinger,
    bloodInkMult: 1 + bloodInkPerFinger * totalFingersLost,
    totallyIncapacitated: effectiveLeftFingers <= 0 && effectiveRightFingers <= 0,
    penalties: computeHandPenalties(effectiveLeftFingers, effectiveRightFingers),
  };
}

export function createHandState(bloodInkPerFinger = BASE_BLOOD_INK_PER_FINGER): HandState {
  return rebuildHandState(FULL_HAND, FULL_HAND, [], [], bloodInkPerFinger);
}

function nextSeverIndex(statuses: readonly FingerStatus[]): FingerIndex | null {
  for (let i = 4; i >= 0; i -= 1) {
    if (statuses[i] === 'intact' || statuses[i] === 'brass_splint') {
      return i as FingerIndex;
    }
  }
  return null;
}

export function severFinger(
  hands: HandState,
  hand: HandSide,
  edition: number,
  cycle: number,
  digitSeq: number,
): { hands: HandState; digit: SeveredDigit } {
  const statuses = [...(hand === 'left' ? hands.leftDigitStatuses : hands.rightDigitStatuses)] as [
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
  ];
  const fingerIndex = nextSeverIndex(statuses);
  if (fingerIndex === null) {
    throw new Error(`No functional fingers remain on the ${hand} hand`);
  }
  statuses[fingerIndex] = 'bandaged_stub';
  const digit: SeveredDigit = {
    id: `digit_${digitSeq}`,
    hand,
    fingerIndex,
    severedAtEdition: edition,
    severedAtCycle: cycle,
    smelted: false,
  };
  const left = hand === 'left' ? statuses : hands.leftDigitStatuses;
  const right = hand === 'right' ? statuses : hands.rightDigitStatuses;
  return {
    hands: rebuildHandState(
      left,
      right,
      [...hands.severedDigits, digit],
      hands.brassSplints,
      hands.bloodInkPerFinger,
    ),
    digit,
  };
}

export function applyBloodInkRate(hands: HandState, bloodInkPerFinger: number): HandState {
  return rebuildHandState(
    hands.leftDigitStatuses,
    hands.rightDigitStatuses,
    hands.severedDigits,
    hands.brassSplints,
    bloodInkPerFinger,
  );
}

export function castBrassSplint(
  hands: HandState,
  digitId: string,
  splintSeq: number,
): { hands: HandState; splint: BrassSplint } {
  const digit = hands.severedDigits.find((d) => d.id === digitId);
  if (!digit) throw new Error(`Unknown severed digit ${digitId}`);
  if (digit.smelted) throw new Error(`Digit ${digitId} already smelted`);

  const statuses = [...(digit.hand === 'left' ? hands.leftDigitStatuses : hands.rightDigitStatuses)] as [
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
    FingerStatus,
  ];
  statuses[digit.fingerIndex] = 'brass_splint';
  const splint: BrassSplint = {
    id: `splint_${splintSeq}`,
    hand: digit.hand,
    fingerIndex: digit.fingerIndex,
    redactedWeightAdded: SPLINT_REDACTED_WEIGHT,
  };
  const left = digit.hand === 'left' ? statuses : hands.leftDigitStatuses;
  const right = digit.hand === 'right' ? statuses : hands.rightDigitStatuses;
  return {
    hands: rebuildHandState(
      left,
      right,
      hands.severedDigits.map((d) => (d.id === digitId ? { ...d, smelted: true } : d)),
      [...hands.brassSplints, splint],
      hands.bloodInkPerFinger,
    ),
    splint,
  };
}

export function chooseHandWithMostFingers(hands: HandState): HandSide {
  if (hands.effectiveRightFingers <= 0) return 'left';
  if (hands.effectiveLeftFingers <= 0) return 'right';
  return hands.effectiveRightFingers >= hands.effectiveLeftFingers ? 'right' : 'left';
}
