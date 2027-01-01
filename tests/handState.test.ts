import { describe, expect, it } from 'vitest';
import {
  applyBloodInkRate,
  castBrassSplint,
  computeHandPenalties,
  createHandState,
  severFinger,
} from '../src/engine/handState';

describe('hand penalties', () => {
  it('starts with 10 intact fingers and no penalties', () => {
    const hands = createHandState();
    expect(hands.leftFingers).toBe(5);
    expect(hands.rightFingers).toBe(5);
    expect(hands.totallyIncapacitated).toBe(false);
    expect(hands.bloodInkMult).toBe(1);
    expect(hands.penalties.activeDieSlotsMax).toBe(6);
  });

  it('applies the GDD right-hand degradation table', () => {
    expect(computeHandPenalties(5, 4).leverDragFactor).toBe(1.25);
    expect(computeHandPenalties(5, 3).shortEditionExtraInkPerPull).toBe(1);
    expect(computeHandPenalties(5, 2).columnHoldDisabled).toBe(true);
    expect(computeHandPenalties(5, 1).leverJamChance).toBe(0.25);
    expect(computeHandPenalties(5, 1).maxPullsPerCycleCap).toBe(5);
    expect(computeHandPenalties(5, 0).rightHandUnusable).toBe(true);
  });

  it('applies the GDD left-hand degradation table', () => {
    expect(computeHandPenalties(4, 5).activeDieSlotsMax).toBe(5);
    expect(computeHandPenalties(3, 5).activeDieSlotsMax).toBe(4);
    expect(computeHandPenalties(2, 5).restockStampFumble).toBe(1);
    expect(computeHandPenalties(1, 5).crucibleGraftingDisabled).toBe(true);
    expect(computeHandPenalties(0, 5).dumbwaiterPurchaseDisabled).toBe(true);
    expect(computeHandPenalties(0, 5).activeDieSlotsMax).toBe(1);
  });

  it('adds +15% Blood-Ink per missing finger, or +30% with Tourniquet', () => {
    let hands = createHandState();
    hands = severFinger(hands, 'right', 1, 1, 1).hands;
    hands = severFinger(hands, 'left', 1, 1, 2).hands;
    expect(hands.totalFingersLost).toBe(2);
    expect(hands.bloodInkMult).toBeCloseTo(1.3);
    hands = applyBloodInkRate(hands, 0.3);
    expect(hands.bloodInkMult).toBeCloseTo(1.6);
  });

  it('restores functional grip with a Brass Splint', () => {
    let hands = createHandState();
    const cut = severFinger(hands, 'left', 1, 1, 1);
    hands = cut.hands;
    expect(hands.effectiveLeftFingers).toBe(4);
    const cast = castBrassSplint(hands, cut.digit.id, 1);
    expect(cast.hands.effectiveLeftFingers).toBe(5);
    expect(cast.hands.leftFingers).toBe(4);
    expect(cast.splint.redactedWeightAdded).toBe(3);
  });

  it('flags Game Over only when both hands have 0 functional fingers', () => {
    let hands = createHandState();
    for (let i = 0; i < 5; i += 1) hands = severFinger(hands, 'left', 1, 1, i + 1).hands;
    expect(hands.totallyIncapacitated).toBe(false);
    for (let i = 0; i < 5; i += 1) hands = severFinger(hands, 'right', 1, 1, i + 6).hands;
    expect(hands.totallyIncapacitated).toBe(true);
  });
});
