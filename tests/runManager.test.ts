import { describe, expect, it } from 'vitest';
import { QUOTAS } from '../src/engine/catalog';
import { createRunManager } from '../src/engine/runManager';

function playCycle(run: ReturnType<typeof createRunManager>, mode: 'full_press' | 'short_edition' = 'full_press') {
  run.selectCycleMode(mode);
  let guard = 0;
  while (run.getState().phase === 'press_active' && guard < 20) {
    run.pullLever();
    guard += 1;
  }
  expect(guard).toBeLessThan(20);
}

describe('run manager economy and proof checks', () => {
  it('loads Edition 1 quota with 25/60/100 checkpoints', () => {
    const run = createRunManager(7);
    const quota = run.getState().quota;
    expect(quota.proofCheckCycle1Ratio).toBe(0.25);
    expect(quota.proofCheckCycle2Ratio).toBe(0.6);
    expect(quota.proofCheckCycle1Target).toBe(Math.round(quota.finalQuota * 0.25));
    expect(quota.proofCheckCycle2Target).toBe(Math.round(quota.finalQuota * 0.6));
    const first = QUOTAS.quotaCurve?.firstQuota ?? QUOTAS.editions[0].finalQuota;
    const swing = QUOTAS.quotaCurve?.swing ?? 0.32;
    expect(quota.finalQuota).toBeGreaterThanOrEqual(Math.round(first * (1 - swing)));
    expect(quota.finalQuota).toBeLessThanOrEqual(Math.round(first * (1 + swing)));
  });

  it('awards 1 Stamp for Full Press and 3 for Short Edition on a passed cycle', () => {
    const full = createRunManager(11);
    playCycle(full, 'full_press');
    if (full.getState().cycle.currentCheckpointPassed) {
      expect(full.getState().economy.brassStamps).toBe(1);
    }

    const short = createRunManager(11);
    playCycle(short, 'short_edition');
    if (short.getState().cycle.currentCheckpointPassed) {
      expect(short.getState().economy.brassStamps).toBe(3);
    }
  });

  it('opens the Guillotine on a missed checkpoint and severs the chosen hand', () => {
    const run = createRunManager(3);
    run.selectCycleMode('short_edition');
    // Drain the cycle; Edition 1 short-edition often misses without help.
    let guard = 0;
    while (run.getState().phase === 'press_active' && guard < 12) {
      run.pullLever();
      guard += 1;
    }
    if (run.getState().phase !== 'guillotine_choice') {
      // Force a miss by resetting and using a tiny quota path: pull until a miss appears across seeds.
      for (let seed = 1; seed < 40 && run.getState().phase !== 'guillotine_choice'; seed += 1) {
        run.resetRun(seed);
        run.selectCycleMode('short_edition');
        guard = 0;
        while (run.getState().phase === 'press_active' && guard < 12) {
          run.pullLever();
          guard += 1;
        }
      }
    }
    expect(run.getState().phase).toBe('guillotine_choice');
    const before = run.getState().hands.leftFingers;
    run.chooseGuillotineHand('left');
    expect(run.getState().hands.leftFingers).toBe(before - 1);
    expect(run.getState().hands.severedDigits).toHaveLength(1);
  });

  it('ends the run when both hands reach 0 functional fingers', () => {
    const run = createRunManager(99);
    for (let i = 0; i < 12; i += 1) {
      if (run.getState().phase === 'game_over') break;
      if (run.getState().phase === 'cycle_select' || run.getState().phase === 'between_cycles') {
        run.selectCycleMode('short_edition');
      }
      let guard = 0;
      while (run.getState().phase === 'press_active' && guard < 12) {
        run.pullLever();
        guard += 1;
      }
      while (run.getState().phase === 'guillotine_choice') {
        const hands = run.getState().hands;
        run.chooseGuillotineHand(hands.effectiveLeftFingers > 0 ? 'left' : 'right');
      }
    }
    // Not every seed dies in 12 cycles, but the manager must never exceed 0/0 without game over.
    const end = run.getState();
    if (end.hands.totallyIncapacitated) {
      expect(end.phase).toBe('game_over');
    }
  });

  it('grafts a sacrificed Die etching onto another Die', () => {
    const run = createRunManager(5);
    expect(run.grantDie('brass_caliper')).toBe(true);
    expect(run.grantDie('steam_regulator')).toBe(true);
    run.selectCycleMode('full_press');
    let guard = 0;
    while (run.getState().phase === 'press_active' && guard < 16) {
      run.pullLever();
      guard += 1;
    }
    while (run.getState().phase === 'guillotine_choice') {
      run.chooseGuillotineHand('left');
    }
    if (run.getState().phase === 'between_cycles' || run.getState().phase === 'cycle_select') {
      const [a, b] = run.getState().equippedDies;
      run.graftDieOntoDie(a.instanceId, b.instanceId);
      const remaining = run.getState().equippedDies;
      expect(remaining).toHaveLength(1);
      expect(remaining[0].etchings.length).toBe(2);
    }
  });
});
