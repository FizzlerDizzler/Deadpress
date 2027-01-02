import { describe, expect, it } from 'vitest';
import type {
  CensorDecree,
  DispatchNode,
  GlyphId,
  LivingSlugInstance,
  PressGrid,
  SlugMood,
} from '../src/contracts/types';
import { isWall4Enabled } from '../src/contracts/types';
import {
  CORE_LIVING_SLUG_IDS,
  DECREE_CATALOG,
  DECREE_LIST,
  DISPATCH_ROUTE_LIST,
  LIVING_SLUG_CATALOG,
  LIVING_SLUG_LIST,
  PRESS_LOADOUT_CATALOG,
  PRESS_LOADOUT_LIST,
  holdJamChance,
  validateDecreeCatalog,
  validateLivingSlugCatalog,
} from '../src/engine/catalog';
import { resolvePressPull, toPressGrid, type PressDecreeModifiers } from '../src/engine/pressResolver';
import { createRng } from '../src/engine/rng';
import { createRunManager, type RunManager } from '../src/engine/runManager';

function makeColumnsGrid(cols: GlyphId[][]): PressGrid {
  return toPressGrid(cols);
}

function scoreExactGrid(
  grid: PressGrid,
  options: {
    activeDecree?: PressDecreeModifiers | null;
    activeSlugs?: readonly LivingSlugInstance[];
    fingersRemaining?: number;
  } = {},
) {
  return resolvePressPull({
    rng: createRng(101),
    pullIndex: 1,
    pressure: 0,
    consecutiveMisses: 0,
    previousGrid: grid,
    heldColumns: [true, true, true, true, true],
    leverJamChance: 0,
    fingersRemaining: options.fingersRemaining ?? 10,
    activeDecree: options.activeDecree ?? null,
    activeSlugs: options.activeSlugs ?? [],
  });
}

function makeSlugInstance(
  slugId: 'slug_proofreader' | 'slug_seditious_amp' | 'slug_blank_lead',
  col: 0 | 1 | 2 | 3 | 4,
  row: 0 | 1 | 2,
  mood: SlugMood = 'calm',
): LivingSlugInstance {
  const def = LIVING_SLUG_CATALOG[slugId];
  return {
    slugId,
    def,
    mood,
    angered: mood === 'angered',
    graftedEtchings: [],
    revealedClueIds: [],
    cell: { col, row },
    speechLine: def.speechByMood[mood][0],
  };
}

function playCycleToEnd(run: RunManager, mode: 'full_press' | 'short_edition' = 'full_press'): void {
  if (run.getState().phase === 'cycle_select' || run.getState().phase === 'between_cycles') {
    run.selectCycleMode(mode);
  }
  let guard = 0;
  while (run.getState().phase === 'press_active' && guard < 20) {
    run.pullLever();
    guard += 1;
  }
}

function equipBoostDies(run: RunManager): void {
  run.grantDie('double_strike_roller');
  run.grantDie('halftone_screen');
  run.grantDie('lead_type_case');
  run.grantDie('brass_caliper');
  run.grantDie('steam_regulator');
}

function advanceToEdition2(startSeed = 1, maxSeeds = 40): RunManager {
  for (let seed = startSeed; seed < startSeed + maxSeeds; seed += 1) {
    const run = createRunManager(seed);
    equipBoostDies(run);
    for (let cycle = 0; cycle < 6 && run.getState().editionNumber === 1; cycle += 1) {
      if (run.getState().phase === 'game_over') break;
      if (run.getState().phase === 'guillotine_choice') {
        const h = run.getState().hands;
        run.chooseGuillotineHand(h.effectiveLeftFingers >= h.effectiveRightFingers ? 'left' : 'right');
        continue;
      }
      playCycleToEnd(run, 'full_press');
    }
    if (run.getState().editionNumber >= 2) {
      return run;
    }
  }
  throw new Error('Failed to advance any seed to Edition 2');
}

describe('replayability engine: CensorDecree', () => {
  it('validates the 6-decree catalog', () => {
    expect(DECREE_LIST).toHaveLength(6);
    expect(() => validateDecreeCatalog(DECREE_LIST)).not.toThrow();
    expect(() => validateDecreeCatalog([])).toThrow();
    expect(DECREE_CATALOG.decree_clean_margins.fiveCellPatternMult).toBeCloseTo(1.12, 5);
    expect(DECREE_CATALOG.decree_rationed_lead.glyphBaseDelta.slug_fleuron).toBe(-1);
    expect(DECREE_CATALOG.decree_censor_sweep.cleanSheetMult).toBeCloseTo(1.08, 5);
    expect(DECREE_CATALOG.decree_hot_clamps.extraHoldJamPerClamp).toBeCloseTo(0.03, 5);
    expect(DECREE_CATALOG.decree_martial_press.fourPlusPatternMult).toBeCloseTo(1.04, 5);
  });

  it('rolls activeDecree per edition and mirrors it on quota and jam snapshot', () => {
    const run = createRunManager(192401);
    const ed1Decree = run.getState().quota.activeDecree;
    expect(ed1Decree).toBeDefined();
    expect(run.getJamSnapshot().activeDecree).toEqual(ed1Decree);
    expect(DECREE_CATALOG[ed1Decree!.id].minEdition).toBe(1);

    const run2 = advanceToEdition2(1);
    const ed2Decree = run2.getState().quota.activeDecree;
    expect(ed2Decree).toBeDefined();
    expect(run2.getJamSnapshot().activeDecree).toEqual(ed2Decree);
    expect(DECREE_CATALOG[ed2Decree!.id].minEdition).toBeLessThanOrEqual(2);
  });

  it('emits onCensorDecreeIssued on subscribe and subscribeJam during reset, loadout switch, and advanceEdition', () => {
    const run = createRunManager(192401);
    const seenContract: CensorDecree[] = [];
    const seenJam: CensorDecree[] = [];

    run.subscribe({
      onCensorDecreeIssued: (d) => seenContract.push(d),
    });
    run.subscribeJam({
      onCensorDecreeIssued: (d) => seenJam.push(d),
    });

    // Subscribing itself must not emit a decree event.
    expect(seenContract).toHaveLength(0);
    expect(seenJam).toHaveLength(0);

    run.resetRun(77);
    expect(seenContract).toHaveLength(1);
    expect(seenJam).toHaveLength(1);
    expect(seenContract[0]).toEqual(run.getState().quota.activeDecree);
    expect(seenJam[0]).toEqual(run.getJamSnapshot().activeDecree);

    run.selectPressLoadout('veteran_typesetter');
    expect(seenContract).toHaveLength(2);
    expect(seenJam).toHaveLength(2);

    // Clear Edition 1 on this same subscribed run to verify advanceEdition emission.
    let reachedEd2 = false;
    for (let seed = 1; seed <= 40 && !reachedEd2; seed += 1) {
      run.resetRun(seed);
      equipBoostDies(run);
      const countBefore = seenContract.length;
      for (let cycle = 0; cycle < 6 && run.getState().editionNumber === 1; cycle += 1) {
        if (run.getState().phase === 'game_over') break;
        if (run.getState().phase === 'guillotine_choice') {
          run.chooseGuillotineHand('right');
          continue;
        }
        playCycleToEnd(run, 'full_press');
      }
      if (run.getState().editionNumber >= 2) {
        reachedEd2 = true;
        expect(seenContract.length).toBeGreaterThan(countBefore);
        expect(seenJam.length).toBe(seenContract.length);
        expect(seenContract[seenContract.length - 1].id).toBe(run.getState().quota.activeDecree?.id);
        expect(seenJam[seenJam.length - 1].id).toBe(run.getJamSnapshot().activeDecree?.id);
      }
    }
    expect(reachedEd2).toBe(true);
  });

  it('applies fiveCellPatternMult, fourPlusPatternMult, cleanSheetMult, redactedWarningFlatPenalty, and glyphBaseDelta', () => {
    // Full row 0 of slug_sec (5-cell pattern only on row 0; break all other rows/cols).
    const row5Grid = makeColumnsGrid([
      ['slug_sec', 'slug_amp', 'slug_dag'],
      ['slug_sec', 'slug_dag', 'slug_amp'],
      ['slug_sec', 'slug_fleuron', 'slug_ddag'],
      ['slug_sec', 'slug_ddag', 'slug_fleuron'],
      ['slug_sec', 'slug_bolt', 'slug_sunburst'],
    ]);

    const baseRow5 = scoreExactGrid(row5Grid);
    const fiveCellResult = scoreExactGrid(row5Grid, {
      activeDecree: DECREE_CATALOG.decree_clean_margins,
    });
    expect(baseRow5.patternHits.some((h) => h.patternId === 'row_5')).toBe(true);
    const baseHit5 = baseRow5.patternHits.find((h) => h.patternId === 'row_5')!;
    const decreeHit5 = fiveCellResult.patternHits.find((h) => h.patternId === 'row_5')!;
    expect(decreeHit5.patternMult).toBeCloseTo(baseHit5.patternMult * 1.12, 5);
    expect(fiveCellResult.totalImpressions).toBeGreaterThan(baseRow5.totalImpressions);

    // 4-cell row (row_4) for fourPlusPatternMult.
    const row4Grid = makeColumnsGrid([
      ['slug_sec', 'slug_amp', 'slug_dag'],
      ['slug_sec', 'slug_dag', 'slug_amp'],
      ['slug_sec', 'slug_fleuron', 'slug_ddag'],
      ['slug_sec', 'slug_ddag', 'slug_fleuron'],
      ['slug_sunburst', 'slug_bolt', 'slug_fleuron'],
    ]);
    const baseRow4 = scoreExactGrid(row4Grid);
    const martialRow4 = scoreExactGrid(row4Grid, {
      activeDecree: DECREE_CATALOG.decree_martial_press,
    });
    const baseHit4 = baseRow4.patternHits.find((h) => h.patternId === 'row_4')!;
    const martialHit4 = martialRow4.patternHits.find((h) => h.patternId === 'row_4')!;
    const martialMult = DECREE_CATALOG.decree_martial_press.fourPlusPatternMult;
    expect(martialHit4.patternMult).toBeCloseTo(baseHit4.patternMult * martialMult, 5);

    // Clean sheet multiplier on 0 redacted bars.
    const cleanSweep = scoreExactGrid(row4Grid, {
      activeDecree: DECREE_CATALOG.decree_censor_sweep,
    });
    expect(cleanSweep.redactedCount).toBe(0);
    expect(cleanSweep.totalImpressions).toBe(Math.round(baseRow4.totalImpressions * 1.08));
    expect(
      cleanSweep.triggeredEffects.some((e) => e.sourceId === 'decree_censor_sweep'),
    ).toBe(true);

    // Clean sheet multiplier does NOT apply with redacted bars; redactedWarningFlatPenalty applies on 1-2 redacted bars.
    const warnGrid = makeColumnsGrid([
      ['slug_sec', 'hazard_red', 'slug_dag'],
      ['slug_sec', 'slug_dag', 'slug_amp'],
      ['slug_sec', 'slug_fleuron', 'slug_ddag'],
      ['slug_sec', 'slug_ddag', 'slug_fleuron'],
      ['slug_sunburst', 'slug_bolt', 'slug_fleuron'],
    ]);
    const warnSweep = scoreExactGrid(warnGrid, {
      activeDecree: DECREE_CATALOG.decree_censor_sweep,
    });
    const sweepWarnPenalty = DECREE_CATALOG.decree_censor_sweep.redactedWarningFlatPenalty;
    expect(warnSweep.redactedWarning).toBe(true);
    expect(warnSweep.totalImpressions).toBe(Math.max(0, baseRow4.totalImpressions - sweepWarnPenalty));

    const warnPenalty = scoreExactGrid(warnGrid, {
      activeDecree: DECREE_CATALOG.decree_clean_margins,
    });
    const cleanWarnPenalty = DECREE_CATALOG.decree_clean_margins.redactedWarningFlatPenalty;
    expect(warnPenalty.redactedWarning).toBe(true);
    expect(warnPenalty.totalImpressions).toBe(Math.max(0, baseRow4.totalImpressions - cleanWarnPenalty));
    expect(
      warnPenalty.triggeredEffects.some((e) => e.sourceId === 'decree_clean_margins'),
    ).toBe(true);

    // glyphBaseDelta: slug_sec +1, slug_fleuron -1 floored at 1.
    const rationedSec = scoreExactGrid(row4Grid, {
      activeDecree: DECREE_CATALOG.decree_rationed_lead,
    });
    expect(rationedSec.patternHits.find((h) => h.patternId === 'row_4')!.glyphBaseValue).toBe(
      baseHit4.glyphBaseValue + 1,
    );

    const fleuronRowGrid = makeColumnsGrid([
      ['slug_fleuron', 'slug_amp', 'slug_dag'],
      ['slug_fleuron', 'slug_dag', 'slug_amp'],
      ['slug_fleuron', 'slug_sec', 'slug_ddag'],
      ['slug_sunburst', 'slug_ddag', 'slug_sec'],
      ['slug_bolt', 'slug_sunburst', 'slug_fleuron'],
    ]);
    const fleuronBase = scoreExactGrid(fleuronRowGrid);
    const fleuronRationed = scoreExactGrid(fleuronRowGrid, {
      activeDecree: DECREE_CATALOG.decree_rationed_lead,
    });
    expect(fleuronRationed.patternHits[0].glyphBaseValue).toBe(
      Math.max(1, fleuronBase.patternHits[0].glyphBaseValue - 1),
    );
  });

  it('increases hazard_red frequency with redactedWeightDelta and applies extraHoldJamPerClamp', () => {
    const countHazards = (redactedWeightDelta: number): number => {
      const rng = createRng(4242);
      let count = 0;
      const decree: PressDecreeModifiers = {
        id: 'test_weight',
        title: 'TEST WEIGHT',
        redactedWeightDelta,
      };
      for (let i = 0; i < 60; i += 1) {
        const res = resolvePressPull({
          rng,
          pullIndex: i + 1,
          pressure: 0,
          consecutiveMisses: 0,
          activeDecree: decree,
        });
        count += res.redactedCount;
      }
      return count;
    };
    expect(countHazards(10)).toBeGreaterThan(countHazards(0));

    // Verify extraHoldJamPerClamp on a real Edition 2+ run that rolls decree_hot_clamps.
    let foundHotClamps = false;
    for (let seed = 1; seed <= 80 && !foundHotClamps; seed += 1) {
      const run = createRunManager(seed);
      equipBoostDies(run);
      for (let cycle = 0; cycle < 6 && run.getState().editionNumber === 1; cycle += 1) {
        if (run.getState().phase === 'game_over') break;
        if (run.getState().phase === 'guillotine_choice') {
          run.chooseGuillotineHand('right');
          continue;
        }
        playCycleToEnd(run, 'full_press');
      }
      if (run.getState().quota.activeDecree?.id === 'decree_hot_clamps') {
        foundHotClamps = true;
        run.selectCycleMode('full_press');
        run.toggleColumnHold(0);
        run.toggleColumnHold(1);
        expect(run.getJamSnapshot().heldColumnCount).toBe(2);
        expect(run.getJamSnapshot().holdJamChance).toBeCloseTo(
          holdJamChance(2) + 2 * DECREE_CATALOG.decree_hot_clamps.extraHoldJamPerClamp,
          5,
        );
      }
    }
    expect(foundHotClamps).toBe(true);
  });
});

describe('replayability engine: Living Slugs', () => {
  it('validates the 3 core living slugs', () => {
    expect(LIVING_SLUG_LIST).toHaveLength(CORE_LIVING_SLUG_IDS.length);
    expect(() => validateLivingSlugCatalog(LIVING_SLUG_LIST)).not.toThrow();
    for (const id of CORE_LIVING_SLUG_IDS) {
      expect(LIVING_SLUG_CATALOG[id]).toBeDefined();
      expect(LIVING_SLUG_CATALOG[id].clueId.length).toBeGreaterThan(0);
    }
  });

  it('binds granted slugs to unique 5x3 cells, syncs activeSlugs, enforces cap 3, and emits onSlugMutated', () => {
    const run = createRunManager(192401);
    const mutated: LivingSlugInstance[] = [];
    run.subscribe({
      onSlugMutated: (slug) => mutated.push(slug),
    });

    const s1 = run.grantLivingSlug('slug_proofreader');
    const s2 = run.grantLivingSlug('slug_seditious_amp');
    const s3 = run.grantLivingSlug('slug_blank_lead');
    expect(s1).not.toBeNull();
    expect(s2).not.toBeNull();
    expect(s3).not.toBeNull();
    expect(run.grantLivingSlug('slug_proofreader')).toBeNull();
    expect(run.grantLivingSlug()).toBeNull();

    const state = run.getState();
    expect(state.livingSlugs).toHaveLength(3);
    expect(state.activeSlugs).toEqual(state.livingSlugs);
    expect(mutated).toHaveLength(3);

    const coords = new Set<string>();
    for (const slug of state.livingSlugs) {
      expect(slug.cell).toBeDefined();
      expect(slug.cell!.col).toBeGreaterThanOrEqual(0);
      expect(slug.cell!.col).toBeLessThanOrEqual(4);
      expect(slug.cell!.row).toBeGreaterThanOrEqual(0);
      expect(slug.cell!.row).toBeLessThanOrEqual(2);
      expect(slug.mood).toBe('calm');
      expect(slug.speechLine && slug.speechLine.length > 0).toBe(true);
      const key = `${slug.cell!.col},${slug.cell!.row}`;
      expect(coords.has(key)).toBe(false);
      coords.add(key);
    }
  });

  it('tags PressCell.livingSlugId, stamps manicule for calm slug_blank_lead, and applies score bonuses/penalties', () => {
    const grid = makeColumnsGrid([
      ['slug_sec', 'slug_amp', 'slug_dag'],
      ['slug_sec', 'slug_dag', 'slug_amp'],
      ['slug_sec', 'slug_fleuron', 'slug_ddag'],
      ['slug_sunburst', 'slug_ddag', 'slug_fleuron'],
      ['slug_bolt', 'slug_sunburst', 'slug_fleuron'],
    ]);
    const base = scoreExactGrid(grid);

    // Proofreader calm: 1.25x on containing hit.
    const proofCalm = makeSlugInstance('slug_proofreader', 0, 0, 'calm');
    const resProofCalm = scoreExactGrid(grid, { activeSlugs: [proofCalm] });
    expect(resProofCalm.cells.find((c) => c.col === 0 && c.row === 0)?.livingSlugId).toBe(
      'slug_proofreader',
    );
    expect(resProofCalm.cells.find((c) => c.col === 1 && c.row === 0)?.livingSlugId).toBeUndefined();
    expect(resProofCalm.totalImpressions).toBe(Math.round(base.totalImpressions * 1.25));

    // Proofreader angered: 0.8x on containing hit.
    const proofAngered = makeSlugInstance('slug_proofreader', 0, 0, 'angered');
    const resProofAngered = scoreExactGrid(grid, { activeSlugs: [proofAngered] });
    expect(resProofAngered.totalImpressions).toBe(Math.round(base.totalImpressions * 0.8));

    // Seditious Ampersand calm: +6 IMP on hit; angered: +0.
    const ampCalm = makeSlugInstance('slug_seditious_amp', 1, 0, 'calm');
    const resAmpCalm = scoreExactGrid(grid, { activeSlugs: [ampCalm] });
    expect(resAmpCalm.totalImpressions).toBe(base.totalImpressions + 6);
    const ampAngered = makeSlugInstance('slug_seditious_amp', 1, 0, 'angered');
    const resAmpAngered = scoreExactGrid(grid, { activeSlugs: [ampAngered] });
    expect(resAmpAngered.totalImpressions).toBe(base.totalImpressions);

    // Blank Lead calm: +4 IMP on hit when held; angered: +0.
    const blankCalm = makeSlugInstance('slug_blank_lead', 2, 0, 'calm');
    const resBlankCalm = scoreExactGrid(grid, { activeSlugs: [blankCalm] });
    expect(resBlankCalm.totalImpressions).toBe(base.totalImpressions + 4);
    const blankAngered = makeSlugInstance('slug_blank_lead', 2, 0, 'angered');
    const resBlankAngered = scoreExactGrid(grid, { activeSlugs: [blankAngered] });
    expect(resBlankAngered.totalImpressions).toBe(base.totalImpressions);

    // Blank Lead stamps slug_manicule onto a non-held cell when calm.
    const stamped = resolvePressPull({
      rng: createRng(55),
      pullIndex: 1,
      pressure: 0,
      consecutiveMisses: 0,
      heldColumns: [false, false, false, false, false],
      leverJamChance: 0,
      activeSlugs: [blankCalm],
    });
    expect(stamped.grid[2][0]).toBe('slug_manicule');
  });

  it('transitions slug mood, updates speechLine, discovers clueId on mocking, and fires onSlugMutated', () => {
    const seenMoods = new Set<SlugMood>();
    const discoveredClues = new Set<string>();
    let mutationEvents = 0;

    for (let seed = 1; seed <= 40 && seenMoods.size < 4; seed += 1) {
      const run = createRunManager(seed, { loadoutId: 'underground_press' });
      run.subscribe({
        onSlugMutated: (slug) => {
          mutationEvents += 1;
          seenMoods.add(slug.mood);
          if (slug.speechLine) expect(slug.speechLine.length).toBeGreaterThan(0);
        },
      });
      run.grantLivingSlug('slug_proofreader');
      run.grantLivingSlug('slug_blank_lead');
      run.selectCycleMode('full_press');
      for (let p = 0; p < 7 && run.getState().phase === 'press_active'; p += 1) {
        run.pullLever();
        for (const s of run.getState().livingSlugs) {
          seenMoods.add(s.mood);
        }
        for (const clue of run.getState().bunkerPuzzle.discoveredClueIds) {
          discoveredClues.add(clue);
        }
      }
    }

    expect(mutationEvents).toBeGreaterThan(0);
    expect(seenMoods.has('mocking')).toBe(true);
    expect(seenMoods.has('uneasy')).toBe(true);
    expect(seenMoods.has('calm')).toBe(true);
    expect(seenMoods.has('angered')).toBe(true);
    expect(discoveredClues.size).toBeGreaterThan(0);
  });
});

describe('replayability engine: Pneumatic Dispatch Routes', () => {
  it('hides dispatch board on Edition 1 under jamRuleset: true and rejects selectDispatchNode', () => {
    const run = createRunManager(192401);
    const board = run.getState().dispatchBoard;
    expect(board.visible).toBe(false);
    expect(board.nodes).toHaveLength(3);
    for (const node of board.nodes) {
      const text = `${node.title} ${node.description} ${node.rewardSummary} ${node.riskSummary ?? ''}`;
      expect(text.toLowerCase()).not.toContain('sprint 3');
      expect(text.toLowerCase()).not.toContain('stub');
    }
    const stampsBefore = run.getState().economy.brassStamps;
    run.selectDispatchNode(board.nodes[0].id);
    expect(run.getState().dispatchBoard.selectedNodeId).toBeNull();
    expect(run.getState().economy.brassStamps).toBe(stampsBefore);
  });

  it('contains zero Sprint 3 or stub text across DISPATCH_ROUTE_LIST and exposes 3 real lanes on Edition 2 or jamRuleset: false', () => {
    for (const route of DISPATCH_ROUTE_LIST) {
      const text = `${route.title} ${route.description} ${route.rewardSummary} ${route.riskSummary ?? ''}`;
      expect(text.toLowerCase()).not.toContain('sprint 3');
      expect(text.toLowerCase()).not.toContain('stub');
    }

    const fullRun = createRunManager(192401, { jamRuleset: false });
    expect(fullRun.getState().dispatchBoard.visible).toBe(true);
    expect(fullRun.getState().dispatchBoard.nodes.map((n) => n.lane)).toEqual([0, 1, 2]);

    const ed2Run = advanceToEdition2(1);
    expect(ed2Run.getState().dispatchBoard.visible).toBe(true);
    expect(ed2Run.getState().dispatchBoard.nodes).toHaveLength(3);
    expect(ed2Run.getState().dispatchBoard.nodes.map((n) => n.lane)).toEqual([0, 1, 2]);
  });

  it('applies stamps, redacted delta, crucible visit, slug grant, and quotaModifier multiplier and emits onDispatchSelected', () => {
    const tested = {
      stamps: false,
      redacted: false,
      crucible: false,
      slug: false,
      quotaMod: false,
    };

    for (let seed = 1; seed <= 80; seed += 1) {
      if (Object.values(tested).every(Boolean)) break;
      const run = createRunManager(seed);
      equipBoostDies(run);
      for (let cycle = 0; cycle < 6 && run.getState().editionNumber === 1; cycle += 1) {
        if (run.getState().phase === 'game_over') break;
        if (run.getState().phase === 'guillotine_choice') {
          run.chooseGuillotineHand('right');
          continue;
        }
        playCycleToEnd(run, 'full_press');
      }
      if (run.getState().editionNumber < 2) continue;

      const board = run.getState().dispatchBoard;
      const target = board.nodes.find((n) => {
        if (!tested.crucible && n.grantsCrucibleVisit) return true;
        if (!tested.slug && n.grantsLivingSlugId) return true;
        if (!tested.quotaMod && n.quotaModifier !== undefined && n.quotaModifier !== 1) return true;
        if (!tested.stamps && (n.stampBonus ?? 0) > 0) return true;
        if (!tested.redacted && (n.redactedWeightDelta ?? 0) !== 0) return true;
        return false;
      });
      if (!target) continue;

      const selectedEvents: DispatchNode[] = [];
      run.subscribe({
        onDispatchSelected: (node) => {
          selectedEvents.push(node);
        },
      });
      const before = run.getState();
      const expectedStamps =
        before.economy.brassStamps + (target.stampBonus ?? 0) + (target.grantsCrucibleVisit ? 1 : 0);
      const expectedRedacted = Math.max(
        0,
        before.cycle.redactedBarWeightBonus + (target.redactedWeightDelta ?? 0),
      );
      const expectedQuota =
        target.quotaModifier !== undefined && target.quotaModifier !== 1
          ? Math.max(40, Math.round(before.quota.finalQuota * target.quotaModifier))
          : before.quota.finalQuota;

      run.selectDispatchNode(target.id);
      const after = run.getState();
      expect(selectedEvents).toHaveLength(1);
      expect(selectedEvents[0].id).toBe(target.id);
      expect(after.dispatchBoard.selectedNodeId).toBe(target.id);
      expect(after.economy.brassStamps).toBe(expectedStamps);
      expect(after.cycle.redactedBarWeightBonus).toBe(expectedRedacted);
      expect(after.quota.finalQuota).toBe(expectedQuota);

      if (target.grantsCrucibleVisit) {
        expect(after.cycle.crucibleUsedThisEdition).toBe(false);
        tested.crucible = true;
      }
      if (target.grantsLivingSlugId) {
        expect(after.activeSlugs?.some((s) => s.slugId === target.grantsLivingSlugId)).toBe(true);
        tested.slug = true;
      }
      if (target.quotaModifier !== undefined && target.quotaModifier !== 1) tested.quotaMod = true;
      if ((target.stampBonus ?? 0) > 0) tested.stamps = true;
      if ((target.redactedWeightDelta ?? 0) !== 0) tested.redacted = true;

      // Single-pick guard: selecting another node has no effect.
      const other = after.dispatchBoard.nodes.find((n) => n.id !== target.id)!;
      run.selectDispatchNode(other.id);
      expect(run.getState().dispatchBoard.selectedNodeId).toBe(target.id);
    }

    expect(tested).toEqual({
      stamps: true,
      redacted: true,
      crucible: true,
      slug: true,
      quotaMod: true,
    });
  });
});

describe('replayability engine: Starting Press Loadouts', () => {
  it('enables Wall 4 and exposes 4 unlocked loadouts', () => {
    const run = createRunManager(192401);
    const state = run.getState();
    expect(isWall4Enabled(state, run)).toBe(true);
    expect(state.availableLoadouts).toHaveLength(4);
    expect(PRESS_LOADOUT_LIST).toHaveLength(4);
    expect(state.availableLoadouts!.every((l) => l.unlocked)).toBe(true);
    expect(PRESS_LOADOUT_CATALOG.standard_shift).toBeDefined();
  });

  it('switches to veteran_typesetter, underground_press, and iron_clamp_rig with exact stats', () => {
    const run = createRunManager(192401);
    const baseStamps = run.getState().economy.brassStamps;

    run.selectPressLoadout('veteran_typesetter');
    let state = run.getState();
    expect(state.selectedLoadoutId).toBe('veteran_typesetter');
    expect(state.hands.effectiveLeftFingers).toBe(3);
    expect(state.hands.effectiveRightFingers).toBe(5);
    expect(state.hands.effectiveLeftFingers + state.hands.effectiveRightFingers).toBe(8);
    expect(state.hands.bloodInkMult).toBeCloseTo(1.3, 5);
    expect(run.getJamSnapshot().clampsOwned).toBe(3);
    expect(state.economy.brassStamps).toBe(baseStamps + 2);

    run.selectPressLoadout('underground_press');
    state = run.getState();
    expect(state.selectedLoadoutId).toBe('underground_press');
    expect(state.activeSlugs).toHaveLength(1);
    expect(state.activeSlugs![0].slugId).toBe('slug_seditious_amp');
    const cell = state.activeSlugs![0].cell!;
    expect(cell.col).toBeGreaterThanOrEqual(0);
    expect(cell.col).toBeLessThanOrEqual(4);
    expect(cell.row).toBeGreaterThanOrEqual(0);
    expect(cell.row).toBeLessThanOrEqual(2);

    run.selectPressLoadout('iron_clamp_rig');
    state = run.getState();
    expect(state.selectedLoadoutId).toBe('iron_clamp_rig');
    expect(state.hands.effectiveLeftFingers).toBe(5);
    expect(state.hands.effectiveRightFingers).toBe(4);
    expect(state.hands.effectiveLeftFingers + state.hands.effectiveRightFingers).toBe(9);
    expect(run.getJamSnapshot().clampsOwned).toBe(4);
  });
});

describe('replayability engine: smeltSeveredDigit hand guard', () => {
  it('rejects mismatched targetHand and succeeds when targetHand matches while preserving Blood-Ink mult', () => {
    const run = createRunManager(192401, { loadoutId: 'veteran_typesetter' });
    const leftDigit = run.getState().hands.severedDigits.find((d) => d.hand === 'left')!;
    const multBefore = run.getState().hands.bloodInkMult;
    expect(leftDigit).toBeDefined();
    expect(leftDigit.smelted).toBe(false);

    run.smeltSeveredDigit(leftDigit.id, 'right');
    expect(run.getState().hands.severedDigits.find((d) => d.id === leftDigit.id)!.smelted).toBe(false);
    expect(run.getState().hands.brassSplints).toHaveLength(0);
    expect(run.getState().cycle.crucibleUsedThisEdition).toBe(false);

    run.smeltSeveredDigit(leftDigit.id, 'left');
    expect(run.getState().hands.severedDigits.find((d) => d.id === leftDigit.id)!.smelted).toBe(true);
    expect(run.getState().hands.brassSplints).toHaveLength(1);
    expect(run.getState().hands.bloodInkMult).toBeCloseTo(multBefore, 5);

    const rightRun = createRunManager(192401, { loadoutId: 'iron_clamp_rig' });
    const rightDigit = rightRun.getState().hands.severedDigits.find((d) => d.hand === 'right')!;
    const rightMultBefore = rightRun.getState().hands.bloodInkMult;
    expect(rightDigit).toBeDefined();

    rightRun.smeltSeveredDigit(rightDigit.id, 'left');
    expect(rightRun.getState().hands.severedDigits.find((d) => d.id === rightDigit.id)!.smelted).toBe(false);
    expect(rightRun.getState().hands.brassSplints).toHaveLength(0);

    rightRun.smeltSeveredDigit(rightDigit.id, 'right');
    expect(rightRun.getState().hands.severedDigits.find((d) => d.id === rightDigit.id)!.smelted).toBe(true);
    expect(rightRun.getState().hands.brassSplints).toHaveLength(1);
    expect(rightRun.getState().hands.bloodInkMult).toBeCloseTo(rightMultBefore, 5);
  });
});

describe('replayability engine: Wall 4 full-bunker meta-puzzle', () => {
  it('completes brass plate, breaker fuses, archive drawers, and final override when jamRuleset is false', () => {
    const run = createRunManager(192401, { jamRuleset: false });
    expect(isWall4Enabled(run.getState(), run)).toBe(true);

    run.inspectBrassPlate();
    let puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.brassPlateOpened).toBe(true);
    expect(puzzle.cipherClueText).toBeTruthy();
    expect(puzzle.cipherClueText!.toLowerCase()).not.toContain('stub');
    expect(puzzle.discoveredClueIds).toContain('clue_brass_plate');

    // Repeat inspect must deduplicate clue ID.
    run.inspectBrassPlate();
    expect(
      run.getState().bunkerPuzzle.discoveredClueIds.filter((id) => id === 'clue_brass_plate'),
    ).toHaveLength(1);

    // Final override cannot be armed before obtaining Master Override Key.
    run.armFinalOverride();
    expect(run.getState().bunkerPuzzle.finalOverrideArmed).toBe(false);

    // drawer_2 is locked until breaker fuses are powered.
    run.openArchiveDrawer('drawer_2');
    expect(run.getState().bunkerPuzzle.hasMasterOverrideKey).toBe(false);

    run.toggleBreakerFuse(0);
    run.toggleBreakerFuse(1);
    expect(run.getState().bunkerPuzzle.breakerSequenceSolved).toBe(false);
    run.toggleBreakerFuse(2);
    puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.breakerSequenceSolved).toBe(true);
    expect(puzzle.archiveDrawers.find((d) => d.drawerId === 'drawer_2')!.locked).toBe(false);

    run.openArchiveDrawer('drawer_1');
    run.openArchiveDrawer('drawer_2');
    puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.archiveDrawers.find((d) => d.drawerId === 'drawer_1')!.opened).toBe(true);
    expect(puzzle.archiveDrawers.find((d) => d.drawerId === 'drawer_1')!.contentsSummary).toBeTruthy();
    expect(puzzle.archiveDrawers.find((d) => d.drawerId === 'drawer_2')!.opened).toBe(true);
    expect(puzzle.archiveDrawers.find((d) => d.drawerId === 'drawer_2')!.contentsSummary).toBeTruthy();
    expect(puzzle.hasMasterOverrideKey).toBe(true);

    run.armFinalOverride();
    expect(run.getState().bunkerPuzzle.finalOverrideArmed).toBe(true);
  });

  it('guards Wall 4 meta-puzzle actions under default jamRuleset: true', () => {
    const run = createRunManager(192401);
    run.inspectBrassPlate();
    run.toggleBreakerFuse(0);
    run.toggleBreakerFuse(1);
    run.toggleBreakerFuse(2);
    run.openArchiveDrawer('drawer_1');
    run.openArchiveDrawer('drawer_2');
    run.armFinalOverride();
    const puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.brassPlateOpened).toBe(false);
    expect(puzzle.breakerSequenceSolved).toBe(false);
    expect(puzzle.hasMasterOverrideKey).toBe(false);
    expect(puzzle.finalOverrideArmed).toBe(false);
  });
});
