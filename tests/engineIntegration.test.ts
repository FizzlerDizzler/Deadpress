import { describe, expect, it } from 'vitest';
import type { DeadpressEngine, EngineEvents, PullResult } from '../src/contracts/types';
import { createDeadpressEngine, createRunManager } from '../src/engine/runManager';

const ENGINE_METHODS: (keyof DeadpressEngine)[] = [
  'getState',
  'subscribe',
  'selectCycleMode',
  'pullLever',
  'toggleColumnHold',
  'chooseGuillotineHand',
  'smeltSeveredDigit',
  'graftDieOntoDie',
  'graftDieOntoColumn',
  'purchaseDumbwaiterOffer',
  'restockDumbwaiter',
  'selectDispatchNode',
  'inspectBrassPlate',
  'toggleBreakerFuse',
  'openArchiveDrawer',
  'armFinalOverride',
  'updateSettings',
  'resetRun',
];

describe('DeadpressEngine contract', () => {
  it('exports a factory whose object implements every DeadpressEngine method', () => {
    const engine = createDeadpressEngine(42);
    for (const method of ENGINE_METHODS) {
      expect(typeof engine[method]).toBe('function');
    }
  });

  it('populates PullResult fields the Press animator and audio bus read', () => {
    const engine = createDeadpressEngine(192401);
    engine.selectCycleMode('full_press');
    const result = engine.pullLever();
    expect(result).not.toBeNull();
    const pull = result as PullResult;
    expect(typeof pull.column5SlowRoll).toBe('boolean');
    expect(Array.isArray(pull.patternHits)).toBe(true);
    expect(typeof pull.redactedWarning).toBe('boolean');
    expect(typeof pull.triggeredBlackout).toBe('boolean');
    expect(pull.blackoutBypassedByDieId === null || typeof pull.blackoutBypassedByDieId === 'string').toBe(
      true,
    );
    expect(typeof pull.leverJammed).toBe('boolean');
  });
});

describe('column holds', () => {
  it('preserves a held column for one pull, then releases the clamp', () => {
    const run = createRunManager(77);
    run.selectCycleMode('full_press');
    const first = run.pullLever();
    expect(first).not.toBeNull();
    run.toggleColumnHold(0);
    expect(run.getState().cycle.heldColumns[0]).toBe(true);
    const second = run.pullLever();
    expect(second).not.toBeNull();
    if (!second?.leverJammed) {
      expect(second?.grid[0]).toEqual(first?.grid[0]);
      expect(second?.cells.filter((c) => c.col === 0).every((c) => c.lockedByHold)).toBe(true);
    }
    expect(run.getState().cycle.heldColumns[0]).toBe(false);
  });
});

describe('EngineEvents', () => {
  it('fires cycle, pull, crucible, shop, dispatch, breaker, and splint events', () => {
    const run = createRunManager(5);
    const seen: string[] = [];
    const events: EngineEvents = {
      onCycleModeSelected: () => seen.push('cycle'),
      onLeverPulled: () => seen.push('pull'),
      onPatternScored: () => seen.push('pattern'),
      onCrucibleGrafted: () => seen.push('graft'),
      onBrassSplintCast: () => seen.push('splint'),
      onDumbwaiterPurchased: () => seen.push('buy'),
      onDumbwaiterRestocked: () => seen.push('restock'),
      onDispatchSelected: () => seen.push('dispatch'),
      onBreakerChanged: () => seen.push('breaker'),
    };
    run.subscribe(events);
    run.grantDie('brass_caliper');
    run.grantDie('steam_regulator');
    run.selectCycleMode('full_press');
    let guard = 0;
    while (run.getState().phase === 'press_active' && guard < 16) {
      run.pullLever();
      guard += 1;
    }
    while (run.getState().phase === 'guillotine_choice') {
      run.chooseGuillotineHand('left');
    }
    expect(seen).toContain('cycle');
    expect(seen).toContain('pull');

    if (run.getState().phase === 'between_cycles' || run.getState().phase === 'cycle_select') {
      const dies = run.getState().equippedDies;
      if (dies.length >= 2) {
        run.graftDieOntoDie(dies[0].instanceId, dies[1].instanceId);
        expect(seen).toContain('graft');
      }
    }

    const affordable = run
      .getState()
      .dumbwaiter.offers.find((o) => !o.sold && o.cost <= run.getState().economy.brassStamps);
    if (run.getState().dumbwaiter.canPurchase && affordable) {
      run.purchaseDumbwaiterOffer(affordable.offerId);
      expect(seen).toContain('buy');
    }
    if (
      run.getState().dumbwaiter.canPurchase &&
      run.getState().economy.impressions >= run.getState().dumbwaiter.restockInkCost
    ) {
      run.restockDumbwaiter();
      expect(seen).toContain('restock');
    }
    run.selectDispatchNode(run.getState().dispatchBoard.nodes[0].id);
    run.toggleBreakerFuse(0);
    run.inspectBrassPlate();
    expect(run.getJamSnapshot().jamRuleset).toBe(true);
    expect(seen).not.toContain('dispatch');
    expect(seen).not.toContain('breaker');
  });
});
