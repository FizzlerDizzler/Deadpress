import { describe, expect, it } from 'vitest';
import { composeHeadline } from '../src/engine/headline';
import { createRng } from '../src/engine/rng';
import { createRunManager } from '../src/engine/runManager';
import type { ScoringPatternHit } from '../src/contracts/types';

const HIT: ScoringPatternHit = {
  hitId: 'h1',
  patternId: 'row_5',
  patternName: 'Full Line',
  glyphId: 'slug_sunburst',
  cells: [],
  glyphBaseValue: 18,
  glyphMult: 1,
  patternMult: 3.5,
  editionMult: 1,
  score: 70,
};

describe('jam sprint', () => {
  it('composes a seeded headline from edition hits', () => {
    const a = composeHeadline(createRng(9), 1, [HIT]);
    const b = composeHeadline(createRng(9), 1, [HIT]);
    expect(a.headline).toBe(b.headline);
    expect(a.words.length).toBeGreaterThan(3);
    expect(a.headline.length).toBeGreaterThan(8);
    expect(a.headline).toBe(a.headline.toUpperCase());
  });

  it('waits for a left/right hand choice and tracks fingers per hand', () => {
    const run = createRunManager(3);
    let requested = 0;
    run.subscribeJam({
      onHandChoiceRequired: () => {
        requested += 1;
      },
    });
    run.selectCycleMode('short_edition');
    let guard = 0;
    while (run.getState().phase === 'press_active' && guard < 12) {
      run.pullLever();
      guard += 1;
    }
    if (run.getState().phase !== 'guillotine_choice') {
      for (let seed = 1; seed < 30 && run.getState().phase !== 'guillotine_choice'; seed += 1) {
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
    expect(run.getJamSnapshot().awaitingHandChoice).toBe(true);
    expect(requested).toBeGreaterThan(0);
    const leftBefore = run.getJamSnapshot().leftFingers;
    run.chooseGuillotineHand('left');
    expect(run.getJamSnapshot().leftFingers).toBe(leftBefore - 1);
    expect(run.getJamSnapshot().awaitingHandChoice).toBe(false);
  });

  it('seals breaker and dispatch actions under the jam ruleset', () => {
    const run = createRunManager(1);
    expect(run.getJamSnapshot().jamRuleset).toBe(true);
    run.toggleBreakerFuse(0);
    run.selectDispatchNode(run.getState().dispatchBoard.nodes[0]?.id ?? 'node_1_0');
    expect(run.getState().bunkerPuzzle.fuseSlots.every((s) => !s.powered)).toBe(true);
    expect(run.getState().dispatchBoard.selectedNodeId).toBeNull();
  });
});
