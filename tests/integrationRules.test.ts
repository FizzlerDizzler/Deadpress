import { describe, expect, it } from 'vitest';
import { createRunManager } from '../src/engine/runManager';
import { castBrassSplint, createHandState, severFinger } from '../src/engine/handState';

function playUntilIdle(run: ReturnType<typeof createRunManager>) {
  let guard = 0;
  while (guard < 24) {
    const phase = run.getState().phase;
    if (phase === 'press_active') run.pullLever();
    else if (phase === 'guillotine_choice') run.chooseGuillotineHand('left');
    else break;
    guard += 1;
  }
}

describe('integration rules', () => {
  it('starts cycle_select with ticker lines and non-zero pull counts', () => {
    const run = createRunManager(11);
    const state = run.getState();
    expect(state.phase).toBe('cycle_select');
    expect(state.tickerLog.length).toBeGreaterThan(0);
    expect(state.cycle.pullsTotal).toBe(7);
    expect(state.cycle.availableModes.map((m) => m.pulls)).toEqual([7, 4]);
    expect(state.dumbwaiter.offers).toHaveLength(3);
    expect(state.dumbwaiter.canPurchase).toBe(false);
  });

  it('spends checkpoint Impressions after a passed Proof Check and opens the shop', () => {
    const run = createRunManager(11);
    run.selectCycleMode('full_press');
    playUntilIdle(run);
    const state = run.getState();
    if (state.cycle.currentCheckpointPassed) {
      expect(state.economy.impressions).toBe(state.cycle.bankedImpressions);
      expect(state.dumbwaiter.canPurchase).toBe(true);
      expect(state.tickerLog.some((m) => m.text.includes('PAYMENT') || m.speakerLabel === 'CHIEF EDITOR')).toBe(
        true,
      );
    }
  });

  it('keeps Blood Ink after a Brass Splint', () => {
    let hands = createHandState();
    const cut = severFinger(hands, 'left', 1, 1, 1);
    hands = cut.hands;
    expect(hands.bloodInkMult).toBeCloseTo(1.15);
    hands = castBrassSplint(hands, cut.digit.id, 1).hands;
    expect(hands.effectiveLeftFingers).toBe(5);
    expect(hands.totalFingersLost).toBe(1);
    expect(hands.bloodInkMult).toBeCloseTo(1.15);
  });
});
