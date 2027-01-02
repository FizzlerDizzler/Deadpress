import { describe, expect, it } from 'vitest';
import type {
  DumbwaiterOffer,
  EtchingDef,
  LivingSlugInstance,
  PressGrid,
  PullResult,
  SlugMood,
  TickerMessage,
} from '../src/contracts/types';
import {
  EXPANSION_DIE_IDS,
  LIVING_SLUG_CATALOG,
  SHOP,
  TICKER,
} from '../src/engine/catalog';
import type { HeadlineReveal } from '../src/engine/jamTypes';
import { resolvePressPull, toPressGrid } from '../src/engine/pressResolver';
import { createRng } from '../src/engine/rng';
import { createRunManager, type RunManager } from '../src/engine/runManager';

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

function scoreExactGrid(
  grid: PressGrid,
  activeSlugs: readonly LivingSlugInstance[] = [],
): PullResult {
  return resolvePressPull({
    rng: createRng(101),
    pullIndex: 1,
    pressure: 0,
    consecutiveMisses: 0,
    previousGrid: grid,
    heldColumns: [true, true, true, true, true],
    leverJamChance: 0,
    fingersRemaining: 10,
    activeSlugs,
  });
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

function findPullPair(
  predicate: (base: PullResult, run: RunManager) => boolean,
  dieIds: readonly string[],
  maxSeeds = 250,
  maxPulls = 6,
): { seed: number; pullIndex: number; base: PullResult; withDie: PullResult } {
  for (let seed = 1; seed <= maxSeeds; seed += 1) {
    const baseRun = createRunManager(seed);
    baseRun.selectCycleMode('full_press');
    for (let p = 0; p < maxPulls && baseRun.getState().phase === 'press_active'; p += 1) {
      const base = baseRun.pullLever();
      if (!base || base.leverJammed) break;
      if (predicate(base, baseRun)) {
        const modRun = createRunManager(seed);
        for (const dieId of dieIds) {
          modRun.grantDie(dieId);
        }
        modRun.selectCycleMode('full_press');
        let mod: PullResult | null = null;
        for (let k = 0; k <= p && modRun.getState().phase === 'press_active'; k += 1) {
          mod = modRun.pullLever();
        }
        if (mod) {
          return { seed, pullIndex: p, base, withDie: mod };
        }
      }
    }
  }
  throw new Error(`No seed matched pull predicate for dies [${dieIds.join(', ')}]`);
}

function openShopAtBetweenCycles(startSeed = 1, maxSeeds = 60): RunManager {
  for (let seed = startSeed; seed < startSeed + maxSeeds; seed += 1) {
    const run = createRunManager(seed);
    run.grantDie('double_strike_roller');
    run.grantDie('halftone_screen');
    run.grantDie('rotary_drum');
    run.grantDie('boiler_governor');
    run.grantDie('lead_type_case');
    run.grantDie('overpressure_manifold');
    playCycleToEnd(run, 'full_press');
    if (run.getState().phase === 'between_cycles' && run.getState().dumbwaiter.canPurchase) {
      return run;
    }
  }
  throw new Error('Failed to reach between_cycles shop with >= 22 Impressions');
}

function forceGuillotineChoice(startSeed = 1, maxSeeds = 40): RunManager {
  for (let seed = startSeed; seed < startSeed + maxSeeds; seed += 1) {
    const run = createRunManager(seed);
    run.selectCycleMode('short_edition');
    playCycleToEnd(run, 'short_edition');
    if (run.getState().phase === 'guillotine_choice') {
      return run;
    }
  }
  throw new Error('Failed to trigger guillotine_choice');
}

function playEscapeRunToEdition4End(armOverride: boolean): {
  phase: string;
  headline: HeadlineReveal | null;
  endedPhase: string | null;
  tickers: string[];
} {
  for (let seed = 1; seed <= 80; seed += 1) {
    const run = createRunManager(seed);
    run.setBunkerEscapeMode?.(true);
    let endedPhase: string | null = null;
    let headline: HeadlineReveal | null = null;
    const tickers: string[] = [];
    run.subscribe({
      onRunEnded: (phase) => {
        endedPhase = phase;
      },
      onTickerMessage: (msg) => {
        tickers.push(msg.text);
      },
    });
    run.subscribeJam({
      onHeadlineReveal: (h) => {
        headline = h;
      },
    });

    run.grantDie('double_strike_roller');
    run.grantDie('halftone_screen');
    run.grantDie('rotary_drum');
    run.grantDie('censors_prism');
    run.grantDie('overpressure_manifold');
    run.grantDie('lead_type_case');

    if (armOverride) {
      run.inspectBrassPlate();
      run.toggleBreakerFuse(0);
      run.toggleBreakerFuse(1);
      run.toggleBreakerFuse(2);
      run.openArchiveDrawer('drawer_2');
      run.armFinalOverride();
    }

    let guard = 0;
    while (guard < 250) {
      guard += 1;
      const st = run.getState();
      if (st.phase === 'game_over' || st.phase === 'true_ending' || st.phase === 'jam_complete') {
        break;
      }
      if (st.phase === 'guillotine_choice') {
        run.chooseGuillotineHand(
          st.hands.effectiveRightFingers >= st.hands.effectiveLeftFingers ? 'right' : 'left',
        );
        continue;
      }
      if (st.phase === 'cycle_select' || st.phase === 'between_cycles') {
        run.selectCycleMode('full_press');
      }
      if (run.getState().phase === 'press_active') {
        run.pullLever();
      }
    }

    const finalPhase = run.getState().phase;
    if (finalPhase === 'true_ending' || finalPhase === 'jam_complete') {
      return { phase: finalPhase, headline, endedPhase, tickers };
    }
  }
  throw new Error(`Failed to clear Edition 4 in escape mode (armOverride=${String(armOverride)})`);
}

describe('GDD completion: all 12 expansion Type-Die effectKeys', () => {
  it('covers all 12 expansion die IDs', () => {
    expect(EXPANSION_DIE_IDS).toHaveLength(12);
  });

  it('add_pressure_flat (boiler_governor): adds +1 Pressure on every pull', () => {
    const base = createRunManager(192401);
    const mod = createRunManager(192401);
    mod.grantDie('boiler_governor');
    base.selectCycleMode('full_press');
    mod.selectCycleMode('full_press');
    const b1 = base.pullLever()!;
    const m1 = mod.pullLever()!;
    expect(m1.pressureApplied).toBe(b1.pressureApplied + 1);
  });

  it('pity_early (relief_spring): adds +2 Pressure immediately after a dead pull', () => {
    let found = false;
    for (let seed = 1; seed <= 120 && !found; seed += 1) {
      const base = createRunManager(seed);
      base.selectCycleMode('full_press');
      const b1 = base.pullLever()!;
      if (b1.consecutiveMisses === 1 && !b1.triggeredBlackout) {
        const b2 = base.pullLever()!;
        const mod = createRunManager(seed);
        mod.grantDie('relief_spring');
        mod.selectCycleMode('full_press');
        const m1 = mod.pullLever()!;
        const m2 = mod.pullLever()!;
        expect(m1.pressureApplied).toBe(b1.pressureApplied);
        expect(m2.pressureApplied).toBe(b2.pressureApplied + 2);
        found = true;
      }
    }
    expect(found).toBe(true);
  });

  it('cursed_overpressure (overpressure_manifold): adds +2 Pressure and +1 Redacted Bar weight', () => {
    const base = createRunManager(192401);
    const mod = createRunManager(192401);
    mod.grantDie('overpressure_manifold');
    base.selectCycleMode('full_press');
    mod.selectCycleMode('full_press');
    const b1 = base.pullLever()!;
    const m1 = mod.pullLever()!;
    expect(m1.pressureApplied).toBe(b1.pressureApplied + 2);

    // Compare against 2x boiler_governor so both runs apply identical +2 Pressure and RNG pressure draws.
    let redactedControl = 0;
    let redactedCursed = 0;
    for (let seed = 1; seed <= 150; seed += 1) {
      const ctrl = createRunManager(seed);
      ctrl.grantDie('boiler_governor');
      ctrl.grantDie('boiler_governor');
      ctrl.selectCycleMode('full_press');
      const cursed = createRunManager(seed);
      cursed.grantDie('overpressure_manifold');
      cursed.selectCycleMode('full_press');
      for (let p = 0; p < 6 && ctrl.getState().phase === 'press_active'; p += 1) {
        const cr = ctrl.pullLever();
        const mr = cursed.pullLever();
        if (cr) redactedControl += cr.redactedCount;
        if (mr) redactedCursed += mr.redactedCount;
      }
    }
    expect(redactedCursed).toBeGreaterThan(redactedControl);
  });

  it('boost_fleuron_dag (brass_spacer_wedge): adds +2 base value to Fleuron and Obelisk glyphs', () => {
    const fleuronPair = findPullPair(
      (res) =>
        !res.triggeredBlackout &&
        res.patternHits.some((h) => h.glyphId === 'slug_fleuron'),
      ['brass_spacer_wedge'],
    );
    const bFleuron = fleuronPair.base.patternHits.find((h) => h.glyphId === 'slug_fleuron')!;
    const mFleuron = fleuronPair.withDie.patternHits.find((h) => h.glyphId === 'slug_fleuron')!;
    expect(mFleuron.glyphBaseValue).toBe(bFleuron.glyphBaseValue + 2);

    const dagPair = findPullPair(
      (res) =>
        !res.triggeredBlackout &&
        res.patternHits.some((h) => h.glyphId === 'slug_dag'),
      ['brass_spacer_wedge'],
    );
    const bDag = dagPair.base.patternHits.find((h) => h.glyphId === 'slug_dag')!;
    const mDag = dagPair.withDie.patternHits.find((h) => h.glyphId === 'slug_dag')!;
    expect(mDag.glyphBaseValue).toBe(bDag.glyphBaseValue + 2);
  });

  it('first_hit_mult (galley_proof_roller): applies x1.35 to the first hit only', () => {
    const pair = findPullPair(
      (res) => !res.triggeredBlackout && res.patternHits.length >= 2,
      ['galley_proof_roller'],
    );
    expect(pair.withDie.patternHits[0].patternMult).toBeCloseTo(
      pair.base.patternHits[0].patternMult * 1.35,
      5,
    );
    expect(pair.withDie.patternHits[0].score).toBe(Math.round(pair.base.patternHits[0].score * 1.35));
    expect(pair.withDie.patternHits[1].score).toBe(pair.base.patternHits[1].score);
    expect(
      pair.withDie.triggeredEffects.some((e) => e.sourceId === 'galley_proof_roller'),
    ).toBe(true);
  });

  it('long_pattern_mult (rotary_drum): applies x1.3 on 4+ cell patterns only', () => {
    const pair = findPullPair(
      (res) =>
        !res.triggeredBlackout &&
        res.patternHits.some((h) => h.cells.length >= 4),
      ['rotary_drum'],
    );
    const bLong = pair.base.patternHits.find((h) => h.cells.length >= 4)!;
    const mLong = pair.withDie.patternHits.find((h) => h.cells.length >= 4)!;
    expect(mLong.patternMult).toBeCloseTo(bLong.patternMult * 1.3, 5);
    expect(mLong.score).toBe(Math.round(bLong.score * 1.3));
    const bShort = pair.base.patternHits.find((h) => h.cells.length === 3);
    const mShort = pair.withDie.patternHits.find((h) => h.cells.length === 3);
    if (bShort && mShort) {
      expect(mShort.score).toBe(bShort.score);
    }
    expect(pair.withDie.triggeredEffects.some((e) => e.sourceId === 'rotary_drum')).toBe(true);
  });

  it('splint_clean_cast (guillotine_shunt): reduces splint redacted weight by 1 and grants +15 Impressions', () => {
    const base = createRunManager(192401, { loadoutId: 'veteran_typesetter' });
    const baseDigit = base.getState().hands.severedDigits.find((d) => d.hand === 'left')!;
    const baseInkBefore = base.getState().economy.impressions;
    const baseWeightBefore = base.getState().cycle.redactedBarWeightBonus;
    base.smeltSeveredDigit(baseDigit.id, 'left');
    expect(base.getState().hands.brassSplints[0].redactedWeightAdded).toBe(3);
    expect(base.getState().cycle.redactedBarWeightBonus).toBe(baseWeightBefore + 3);
    expect(base.getState().economy.impressions).toBe(baseInkBefore);

    const mod = createRunManager(192401, { loadoutId: 'veteran_typesetter' });
    mod.grantDie('guillotine_shunt');
    const modDigit = mod.getState().hands.severedDigits.find((d) => d.hand === 'left')!;
    const modInkBefore = mod.getState().economy.impressions;
    const modWeightBefore = mod.getState().cycle.redactedBarWeightBonus;
    mod.smeltSeveredDigit(modDigit.id, 'left');
    expect(mod.getState().hands.brassSplints[0].redactedWeightAdded).toBe(2);
    expect(mod.getState().cycle.redactedBarWeightBonus).toBe(modWeightBefore + 2);
    expect(mod.getState().economy.impressions).toBe(modInkBefore + 15);
    expect(mod.getState().cycle.bankedImpressions).toBe(modInkBefore + 15);
  });

  it('missing_finger_pressure (iron_knuckle_block): grants +1 Pressure per 2 missing fingers', () => {
    const intactBase = createRunManager(192401, { loadoutId: 'standard_shift' });
    const intactMod = createRunManager(192401, { loadoutId: 'standard_shift' });
    intactMod.grantDie('iron_knuckle_block');
    intactBase.selectCycleMode('full_press');
    intactMod.selectCycleMode('full_press');
    expect(intactMod.pullLever()!.pressureApplied).toBe(intactBase.pullLever()!.pressureApplied);

    const oneLostBase = createRunManager(192401, { loadoutId: 'iron_clamp_rig' });
    const oneLostMod = createRunManager(192401, { loadoutId: 'iron_clamp_rig' });
    oneLostMod.grantDie('iron_knuckle_block');
    oneLostBase.selectCycleMode('full_press');
    oneLostMod.selectCycleMode('full_press');
    expect(oneLostMod.pullLever()!.pressureApplied).toBe(oneLostBase.pullLever()!.pressureApplied);

    const twoLostBase = createRunManager(192401, { loadoutId: 'veteran_typesetter' });
    const twoLostMod = createRunManager(192401, { loadoutId: 'veteran_typesetter' });
    twoLostMod.grantDie('iron_knuckle_block');
    twoLostBase.selectCycleMode('full_press');
    twoLostMod.selectCycleMode('full_press');
    expect(twoLostMod.pullLever()!.pressureApplied).toBe(twoLostBase.pullLever()!.pressureApplied + 1);
  });

  it('cursed_blood_tithe (martyrs_typeblock): grants +0.30 Edition Mult when >= 1 finger lost and +1 Redacted weight', () => {
    const intact = createRunManager(192401, { loadoutId: 'standard_shift' });
    const intactMultBefore = intact.getState().economy.editionMult;
    intact.grantDie('martyrs_typeblock');
    expect(intact.getState().economy.editionMult).toBeCloseTo(intactMultBefore, 5);

    const hurt = createRunManager(192401, { loadoutId: 'iron_clamp_rig' });
    const hurtMultBefore = hurt.getState().economy.editionMult;
    expect(hurt.getState().hands.totalFingersLost).toBe(1);
    hurt.grantDie('martyrs_typeblock');
    expect(hurt.getState().economy.editionMult).toBeCloseTo(hurtMultBefore + 0.3, 5);

    let baseRedacted = 0;
    let cursedRedacted = 0;
    for (let seed = 1; seed <= 150; seed += 1) {
      const b = createRunManager(seed, { loadoutId: 'standard_shift' });
      const m = createRunManager(seed, { loadoutId: 'standard_shift' });
      m.grantDie('martyrs_typeblock');
      b.selectCycleMode('full_press');
      m.selectCycleMode('full_press');
      for (let p = 0; p < 6 && b.getState().phase === 'press_active'; p += 1) {
        const br = b.pullLever();
        const mr = m.pullLever();
        if (br) baseRedacted += br.redactedCount;
        if (mr) cursedRedacted += mr.redactedCount;
      }
    }
    expect(cursedRedacted).toBeGreaterThan(baseRedacted);
  });

  it('redaction_triple_mult (censors_prism): exact x3.0 pattern score multiplier only when redactedCount === 2', () => {
    const pair = findPullPair(
      (res) => res.redactedCount === 2 && res.patternHits.length >= 1,
      ['censors_prism'],
    );
    expect(pair.withDie.patternHits.length).toBe(pair.base.patternHits.length);
    for (let i = 0; i < pair.base.patternHits.length; i += 1) {
      expect(pair.withDie.patternHits[i].patternMult).toBeCloseTo(
        pair.base.patternHits[i].patternMult * 3,
        5,
      );
      expect(pair.withDie.patternHits[i].score).toBe(Math.round(pair.base.patternHits[i].score * 3));
    }
    expect(pair.withDie.triggeredEffects.some((e) => e.sourceId === 'censors_prism')).toBe(true);

    const oneBar = findPullPair(
      (res) => res.redactedCount === 1 && res.patternHits.length >= 1,
      ['censors_prism'],
    );
    expect(oneBar.withDie.totalImpressions).toBe(oneBar.base.totalImpressions);
    expect(oneBar.withDie.triggeredEffects.some((e) => e.sourceId === 'censors_prism')).toBe(false);
  });

  it('clean_sheet_flat (smugglers_chase): adds +6 Impressions on 0 Redacted scoring pulls only', () => {
    const cleanPair = findPullPair(
      (res) => res.redactedCount === 0 && res.patternHits.length > 0,
      ['smugglers_chase'],
    );
    expect(cleanPair.withDie.totalImpressions).toBe(cleanPair.base.totalImpressions + 6);
    expect(cleanPair.withDie.triggeredEffects.some((e) => e.sourceId === 'smugglers_chase')).toBe(
      true,
    );

    const dirtyPair = findPullPair(
      (res) => res.redactedCount === 1 && res.patternHits.length > 0,
      ['smugglers_chase'],
    );
    expect(dirtyPair.withDie.totalImpressions).toBe(dirtyPair.base.totalImpressions);
    expect(dirtyPair.withDie.triggeredEffects.some((e) => e.sourceId === 'smugglers_chase')).toBe(
      false,
    );
  });

  it('cursed_blackout_salvage (black_ink_siphon): adds +5/bar (<3) and salvages 50% of unbanked Impressions on Blackout', () => {
    const bonusPair = findPullPair(
      (res) => res.redactedCount > 0 && res.redactedCount < 3 && res.patternHits.length > 0,
      ['black_ink_siphon'],
    );
    expect(bonusPair.withDie.totalImpressions).toBe(
      bonusPair.base.totalImpressions + 5 * bonusPair.base.redactedCount,
    );
    expect(bonusPair.withDie.triggeredEffects.some((e) => e.sourceId === 'black_ink_siphon')).toBe(
      true,
    );

    let salvagedVerified = false;
    for (let seed = 1; seed <= 300 && !salvagedVerified; seed += 1) {
      const baseRun = createRunManager(seed);
      const siphonRun = createRunManager(seed);
      siphonRun.grantDie('black_ink_siphon');
      baseRun.selectCycleMode('full_press');
      siphonRun.selectCycleMode('full_press');
      for (let p = 0; p < 6 && baseRun.getState().phase === 'press_active'; p += 1) {
        const baseUnbankedBefore = baseRun.getState().cycle.unbankedImpressions;
        const siphonUnbankedBefore = siphonRun.getState().cycle.unbankedImpressions;
        const bRes = baseRun.pullLever();
        const sRes = siphonRun.pullLever();
        if (bRes?.triggeredBlackout && sRes?.triggeredBlackout && siphonUnbankedBefore > 0) {
          const expectedSalvage = Math.floor(siphonUnbankedBefore * 0.5);
          expect(baseRun.getState().cycle.unbankedImpressions).toBe(0);
          expect(bRes.impressionsBurned).toBe(baseUnbankedBefore);
          expect(sRes.totalImpressions).toBe(0);
          expect(siphonRun.getState().cycle.unbankedImpressions).toBe(expectedSalvage);
          expect(sRes.impressionsBurned).toBe(siphonUnbankedBefore - expectedSalvage);
          expect(sRes.triggeredEffects.some((e) => e.sourceId === 'black_ink_siphon')).toBe(true);
          salvagedVerified = true;
          break;
        }
      }
    }
    expect(salvagedVerified).toBe(true);
  });
});

describe('GDD completion: graftDieOntoSlug', () => {
  it('consumes die, angers slug, awards slag_ladle stamps, fires events, caps at 2, and stays active after locked slots', () => {
    const run = createRunManager(192401, { loadoutId: 'veteran_typesetter' });
    run.setBunkerEscapeMode?.(true);
    const graftedEtchings: EtchingDef[] = [];
    const graftedTargets: string[] = [];
    const mutated: LivingSlugInstance[] = [];
    const tickers: TickerMessage[] = [];
    run.subscribe({
      onCrucibleGrafted: (etching, target) => {
        graftedEtchings.push(etching);
        graftedTargets.push(target);
      },
      onSlugMutated: (slug) => mutated.push(slug),
      onTickerMessage: (msg) => tickers.push(msg),
    });

    const slug = run.grantLivingSlug('slug_proofreader')!;
    expect(slug).not.toBeNull();
    run.grantDie('slag_ladle');
    run.grantDie('martyrs_typeblock');
    const sourceDie = run.getState().equippedDies.find((d) => d.dieId === 'martyrs_typeblock')!;
    const stampsBefore = run.getState().economy.brassStamps;
    const def = LIVING_SLUG_CATALOG.slug_proofreader;

    run.graftDieOntoSlug?.(sourceDie.instanceId, 'slug_proofreader');

    const afterFirst = run.getState();
    const updatedSlug = afterFirst.livingSlugs.find((s) => s.slugId === 'slug_proofreader')!;
    expect(afterFirst.equippedDies.some((d) => d.instanceId === sourceDie.instanceId)).toBe(false);
    expect(updatedSlug.graftedEtchings).toHaveLength(1);
    expect(updatedSlug.graftedEtchings[0].effectKey).toBe('cursed_blood_tithe');
    expect(updatedSlug.angered).toBe(true);
    expect(updatedSlug.mood).toBe('angered');
    expect(def.onGraftedAngerLines).toContain(updatedSlug.speechLine);
    expect(afterFirst.economy.brassStamps).toBe(stampsBefore + 3);
    expect(afterFirst.cycle.crucibleUsedThisEdition).toBe(true);
    expect(graftedEtchings).toHaveLength(1);
    expect(graftedTargets[0]).toBe(def.name);
    expect(mutated.some((s) => s.slugId === 'slug_proofreader' && s.angered)).toBe(true);
    expect(tickers.some((t) => TICKER.slug_grafted.some((line) => t.text === line.replace('{name}', def.name)))).toBe(true);
    expect(tickers.some((t) => def.onGraftedAngerLines.includes(t.text))).toBe(true);

    // Grafted etching remains active even with Left-Hand injury locking Die slots (veteran_typesetter locks 2 slots).
    expect(afterFirst.hands.penalties.lockedDieSlotsCount).toBeGreaterThanOrEqual(2);
    expect(afterFirst.economy.editionMult).toBeCloseTo(afterFirst.hands.bloodInkMult + 0.3, 5);

    // Verify 2-graft cap across editions / crucible reset (route_smelter_foundry has minEdition: 2).
    let capVerified = false;
    for (let seed = 1; seed <= 80 && !capVerified; seed += 1) {
      const r = createRunManager(seed);
      r.setBunkerEscapeMode?.(true);
      r.grantLivingSlug('slug_seditious_amp');
      r.grantDie('double_strike_roller');
      r.grantDie('halftone_screen');
      r.grantDie('rotary_drum');
      r.grantDie('boiler_governor');
      r.grantDie('relief_spring');
      r.grantDie('smugglers_chase');

      const g1 = r.getState().equippedDies.find((d) => d.dieId === 'boiler_governor')!;
      r.graftDieOntoSlug?.(g1.instanceId, 'slug_seditious_amp');
      expect(
        r.getState().livingSlugs.find((s) => s.slugId === 'slug_seditious_amp')!.graftedEtchings,
      ).toHaveLength(1);
      expect(r.getState().cycle.crucibleUsedThisEdition).toBe(true);

      let guard = 0;
      while (r.getState().editionNumber < 2 && guard < 40) {
        guard += 1;
        const st = r.getState();
        if (st.phase === 'game_over') break;
        if (st.phase === 'guillotine_choice') {
          r.chooseGuillotineHand('right');
          continue;
        }
        playCycleToEnd(r, 'full_press');
      }
      if (r.getState().editionNumber < 2) continue;

      const g2 = r.getState().equippedDies.find((d) => d.dieId === 'relief_spring')!;
      r.graftDieOntoSlug?.(g2.instanceId, 'slug_seditious_amp');
      expect(
        r.getState().livingSlugs.find((s) => s.slugId === 'slug_seditious_amp')!.graftedEtchings,
      ).toHaveLength(2);
      expect(r.getState().cycle.crucibleUsedThisEdition).toBe(true);

      const crucibleNode = r.getState().dispatchBoard.nodes.find((n) => n.grantsCrucibleVisit);
      if (crucibleNode) {
        r.selectDispatchNode(crucibleNode.id);
      } else {
        guard = 0;
        while (r.getState().editionNumber < 3 && guard < 40) {
          guard += 1;
          const st = r.getState();
          if (st.phase === 'game_over') break;
          if (st.phase === 'guillotine_choice') {
            r.chooseGuillotineHand('right');
            continue;
          }
          playCycleToEnd(r, 'full_press');
        }
        if (r.getState().editionNumber < 3) continue;
      }

      expect(r.getState().cycle.crucibleUsedThisEdition).toBe(false);
      const g3 = r.getState().equippedDies.find((d) => d.dieId === 'smugglers_chase')!;
      expect(g3).toBeDefined();
      r.graftDieOntoSlug?.(g3.instanceId, 'slug_seditious_amp');
      const finalSlug = r.getState().livingSlugs.find((s) => s.slugId === 'slug_seditious_amp')!;
      expect(finalSlug.graftedEtchings).toHaveLength(2);
      expect(r.getState().equippedDies.some((d) => d.instanceId === g3.instanceId)).toBe(true);
      capVerified = true;
    }
    expect(capVerified).toBe(true);
  });
});

describe('GDD completion: Ink-priced extra_pulls dumbwaiter offer', () => {
  it('keeps 3 Brass Stamp offers, rejects when under 22 Ink, buys for 22 Ink, and applies +2 bonus pulls in beginCycle', () => {
    const run = openShopAtBetweenCycles(1, 60);
    // Ensure we also test under-22 rejection cleanly on a fresh run with shop closed and on an open shop with insufficient Ink.
    const fresh = createRunManager(1);
    expect(fresh.getState().dumbwaiter.offers).toHaveLength(3);
    expect(fresh.getState().dumbwaiter.extraPullOffer).toMatchObject({
      kind: 'extra_pulls',
      currency: 'ink',
      cost: 22,
      sold: false,
    });
    fresh.purchaseDumbwaiterOffer('offer_extra_pulls');
    expect(fresh.getState().dumbwaiter.extraPullOffer!.sold).toBe(false);

    // Find a shop state with < 22 Impressions to test Ink gate.
    for (let seed = 1; seed <= 80; seed += 1) {
      const r = createRunManager(seed);
      playCycleToEnd(r, 'full_press');
      if (
        r.getState().phase === 'between_cycles' &&
        r.getState().dumbwaiter.canPurchase &&
        r.getState().economy.impressions < 22
      ) {
        r.purchaseDumbwaiterOffer('offer_extra_pulls');
        expect(r.getState().dumbwaiter.extraPullOffer!.sold).toBe(false);
        break;
      }
    }

    // Buy on an open shop with >= 22 Impressions.
    let shopRun = run;
    if (shopRun.getState().economy.impressions < 22) {
      for (let seed = 2; seed <= 120; seed += 1) {
        const candidate = openShopAtBetweenCycles(seed, 1);
        if (candidate.getState().economy.impressions >= 22) {
          shopRun = candidate;
          break;
        }
      }
    }
    expect(shopRun.getState().economy.impressions).toBeGreaterThanOrEqual(22);
    expect(shopRun.getState().dumbwaiter.offers).toHaveLength(3);
    expect(shopRun.getState().dumbwaiter.extraPullOffer).toMatchObject({
      kind: 'extra_pulls',
      currency: 'ink',
      cost: 22,
      sold: false,
    });

    const purchased: DumbwaiterOffer[] = [];
    const tickers: TickerMessage[] = [];
    shopRun.subscribe({
      onDumbwaiterPurchased: (offer) => purchased.push(offer),
      onTickerMessage: (msg) => tickers.push(msg),
    });

    const inkBefore = shopRun.getState().economy.impressions;
    const bankedBefore = shopRun.getState().cycle.bankedImpressions;
    shopRun.purchaseDumbwaiterOffer('offer_extra_pulls');

    const afterBuy = shopRun.getState();
    expect(afterBuy.dumbwaiter.offers).toHaveLength(3);
    expect(afterBuy.dumbwaiter.extraPullOffer!.sold).toBe(true);
    expect(afterBuy.economy.impressions).toBe(inkBefore - 22);
    expect(afterBuy.cycle.bankedImpressions).toBe(bankedBefore - 22);
    expect(afterBuy.cycle.pendingBonusPulls).toBe(2);
    expect(purchased).toHaveLength(1);
    expect(purchased[0].kind).toBe('extra_pulls');
    expect(purchased[0].currency).toBe('ink');
    expect(
      tickers.some((t) =>
        TICKER.extra_pulls_buy.some((line) => t.text === line.replace('{pulls}', '2')),
      ),
    ).toBe(true);

    // Repeat purchase is ignored.
    shopRun.purchaseDumbwaiterOffer('offer_extra_pulls');
    expect(shopRun.getState().economy.impressions).toBe(inkBefore - 22);

    // beginCycle consumes pendingBonusPulls (+2 on 6-pull Full Press => 8 pulls).
    shopRun.selectCycleMode('full_press');
    expect(shopRun.getState().cycle.pullsTotal).toBe(8);
    expect(shopRun.getState().cycle.pullsRemaining).toBe(8);
    expect(shopRun.getState().cycle.pendingBonusPulls).toBe(0);

    // Restock keeps exactly 3 Brass Stamp offers.
    expect(SHOP.offerCount).toBe(3);
  });
});

describe('GDD completion: per-slug rules and reactive non-pull chatter', () => {
  it('slug_proofreader: grants +1 Pressure on center row (row === 1) and emits onTightCheckLines when 1-2 pulls left short', () => {
    let centerSeed: number | null = null;
    for (let seed = 1; seed <= 80; seed += 1) {
      const r = createRunManager(seed);
      const slug = r.grantLivingSlug('slug_proofreader');
      if (slug?.cell?.row === 1) {
        centerSeed = seed;
        break;
      }
    }
    expect(centerSeed).not.toBeNull();
    const base = createRunManager(centerSeed!);
    const withProof = createRunManager(centerSeed!);
    withProof.grantLivingSlug('slug_proofreader');
    base.selectCycleMode('full_press');
    withProof.selectCycleMode('full_press');
    expect(withProof.pullLever()!.pressureApplied).toBe(base.pullLever()!.pressureApplied + 1);

    // Direct resolver check logs slug_proofreader_center on row 1.
    const centerGrid = toPressGrid([
      ['slug_sec', 'slug_sec', 'slug_amp'],
      ['slug_sec', 'slug_sec', 'slug_dag'],
      ['slug_sec', 'slug_sec', 'slug_ddag'],
      ['slug_fleuron', 'slug_amp', 'slug_bolt'],
      ['slug_dag', 'slug_ddag', 'slug_sunburst'],
    ]);
    const proofRes = scoreExactGrid(centerGrid, [makeSlugInstance('slug_proofreader', 0, 1, 'calm')]);
    expect(proofRes.triggeredEffects.some((e) => e.sourceId === 'slug_proofreader_center')).toBe(
      true,
    );

    // Tight check warning line emitted when 1-2 pulls remain short of checkpoint.
    const proofDef = LIVING_SLUG_CATALOG.slug_proofreader;
    let sawTightCheck = false;
    for (let seed = 1; seed <= 40 && !sawTightCheck; seed += 1) {
      const r = createRunManager(seed);
      const msgs: string[] = [];
      r.subscribe({ onTickerMessage: (m) => msgs.push(m.text) });
      r.grantLivingSlug('slug_proofreader');
      r.selectCycleMode('short_edition');
      playCycleToEnd(r, 'short_edition');
      if (msgs.some((t) => proofDef.onTightCheckLines.includes(t))) {
        sawTightCheck = true;
      }
    }
    expect(sawTightCheck).toBe(true);
  });

  it('slug_seditious_amp: 2x adjacent hit when slug_amp seats on cell, +6 only otherwise, and caps redactedBarWeightBonus at +4/edition', () => {
    // Row 0 has slug_sec (adjacent to slug cell (1,1)); (1,1) is slug_amp.
    const ampOnCellGrid = toPressGrid([
      ['slug_sec', 'slug_fleuron', 'slug_dag'],
      ['slug_sec', 'slug_amp', 'slug_ddag'],
      ['slug_sec', 'slug_dag', 'slug_fleuron'],
      ['slug_bolt', 'slug_ddag', 'slug_sunburst'],
      ['slug_fleuron', 'slug_bolt', 'slug_dag'],
    ]);
    const baseAmp = scoreExactGrid(ampOnCellGrid);
    const slugAmp = scoreExactGrid(ampOnCellGrid, [makeSlugInstance('slug_seditious_amp', 1, 1, 'calm')]);
    expect(slugAmp.totalImpressions).toBe(baseAmp.totalImpressions * 2);
    expect(
      slugAmp.triggeredEffects.some(
        (e) => e.sourceId === 'slug_seditious_amp' && e.label.includes('Adjacent x2'),
      ),
    ).toBe(true);

    // Non-slug_amp on slug cell: keeps +6 only, no adjacent 2x.
    const nonAmpGrid = toPressGrid([
      ['slug_sec', 'slug_fleuron', 'slug_dag'],
      ['slug_sec', 'slug_fleuron', 'slug_ddag'],
      ['slug_sec', 'slug_dag', 'slug_fleuron'],
      ['slug_bolt', 'slug_ddag', 'slug_sunburst'],
      ['slug_fleuron', 'slug_bolt', 'slug_dag'],
    ]);
    const baseNonAmp = scoreExactGrid(nonAmpGrid);
    const slugNonAmp = scoreExactGrid(nonAmpGrid, [makeSlugInstance('slug_seditious_amp', 1, 0, 'calm')]);
    expect(slugNonAmp.totalImpressions).toBe(baseNonAmp.totalImpressions + 6);
    expect(
      slugNonAmp.triggeredEffects.some((e) => e.label.includes('Adjacent x2')),
    ).toBe(false);

    // Verify permanent +1 redactedBarWeightBonus cap at +4 per Edition in runManager.
    const run = createRunManager(192401);
    run.grantLivingSlug('slug_seditious_amp');
    run.grantDie('double_strike_roller');
    run.grantDie('halftone_screen');
    run.grantDie('boiler_governor');
    run.grantDie('overpressure_manifold');
    let maxBonusInEdition1 = 0;
    let sawIncrement = false;
    for (let c = 0; c < 6 && run.getState().editionNumber === 1; c += 1) {
      if (run.getState().phase === 'guillotine_choice') {
        run.chooseGuillotineHand('right');
        continue;
      }
      if (run.getState().phase === 'game_over') break;
      run.selectCycleMode('full_press');
      for (let p = 0; p < 10 && run.getState().phase === 'press_active'; p += 1) {
        const before = run.getState().cycle.redactedBarWeightBonus;
        run.pullLever();
        const after = run.getState().cycle.redactedBarWeightBonus;
        if (run.getState().editionNumber === 1) {
          if (after > before) sawIncrement = true;
          maxBonusInEdition1 = Math.max(maxBonusInEdition1, after);
        }
      }
    }
    expect(sawIncrement).toBe(true);
    expect(maxBonusInEdition1).toBeLessThanOrEqual(4);
  });

  it('slug_blank_lead: copies Slot 1 Die etching when calm, stops when angered, and emits onLockedRackLines on locked rack', () => {
    const run = createRunManager(192401);
    run.grantDie('boiler_governor'); // Slot 1: +1 Pressure
    run.grantLivingSlug('slug_blank_lead');
    const control = createRunManager(192401);
    control.grantDie('boiler_governor');

    run.selectCycleMode('full_press');
    control.selectCycleMode('full_press');
    // Calm Blank Lead copies Slot 1 boiler_governor (+1 extra Pressure).
    expect(run.pullLever()!.pressureApplied).toBe(control.pullLever()!.pressureApplied + 1);

    // Angering Blank Lead via graft stops Slot 1 copying.
    const angryRun = createRunManager(192401);
    angryRun.grantDie('boiler_governor'); // Slot 1
    angryRun.grantDie('smugglers_chase'); // consumed to anger Blank Lead
    angryRun.grantLivingSlug('slug_blank_lead');
    const sacrificial = angryRun.getState().equippedDies.find((d) => d.dieId === 'smugglers_chase')!;
    angryRun.graftDieOntoSlug?.(sacrificial.instanceId, 'slug_blank_lead');
    expect(
      angryRun.getState().livingSlugs.find((s) => s.slugId === 'slug_blank_lead')!.angered,
    ).toBe(true);
    const angryControl = createRunManager(192401);
    angryControl.grantDie('boiler_governor');
    angryRun.selectCycleMode('full_press');
    angryControl.selectCycleMode('full_press');
    expect(angryRun.pullLever()!.pressureApplied).toBe(angryControl.pullLever()!.pressureApplied);

    // Guillotine Left-Hand chop triggers onFingerLostLines and onLockedRackLines.
    const chopRun = forceGuillotineChoice(1, 40);
    chopRun.grantLivingSlug('slug_blank_lead');
    const blankDef = LIVING_SLUG_CATALOG.slug_blank_lead;
    const msgs: string[] = [];
    chopRun.subscribe({ onTickerMessage: (m) => msgs.push(m.text) });
    chopRun.chooseGuillotineHand('left');
    expect(chopRun.getState().hands.penalties.lockedDieSlotsCount).toBeGreaterThan(0);
    expect(msgs.some((t) => blankDef.onFingerLostLines.includes(t))).toBe(true);
    expect(msgs.some((t) => blankDef.onLockedRackLines.includes(t))).toBe(true);
  });

  it('notifyCrucibleHover emits onCrucibleHoverLines and throttles repeats in the same cycle', () => {
    const run = createRunManager(192401);
    run.grantLivingSlug('slug_proofreader');
    const proofDef = LIVING_SLUG_CATALOG.slug_proofreader;
    const msgs: string[] = [];
    let slugMutations = 0;
    run.subscribe({
      onTickerMessage: (m) => msgs.push(m.text),
      onSlugMutated: () => {
        slugMutations += 1;
      },
    });

    run.notifyCrucibleHover?.();
    expect(slugMutations).toBe(1);
    expect(msgs.filter((t) => proofDef.onCrucibleHoverLines.includes(t))).toHaveLength(1);

    // Repeat call in the same cycle is throttled.
    run.notifyCrucibleHover?.();
    expect(slugMutations).toBe(1);
    expect(msgs.filter((t) => proofDef.onCrucibleHoverLines.includes(t))).toHaveLength(1);

    // Beginning a cycle resets the throttle.
    run.selectCycleMode('full_press');
    run.notifyCrucibleHover?.();
    expect(slugMutations).toBe(2);
    expect(msgs.filter((t) => proofDef.onCrucibleHoverLines.includes(t))).toHaveLength(2);
  });
});

describe('GDD completion: Full Bunker Escape Mode, [0, 1, 2] fuse order, clue persistence, and true ending gate', () => {
  it('unseals Wall 4, enforces [0, 1, 2] fuse order, unlocks drawer_2, and persists clues across resets', () => {
    const run = createRunManager(192401);
    expect(run.getJamSnapshot().jamRuleset).toBe(true);
    const tickers: string[] = [];
    run.subscribe({ onTickerMessage: (m) => tickers.push(m.text) });

    run.setBunkerEscapeMode?.(true);
    expect(run.getJamSnapshot().jamRuleset).toBe(false);
    expect(run.getState().jamRuleset).toBe(false);
    expect(run.getState().dispatchBoard.visible).toBe(true);

    run.inspectBrassPlate();
    expect(run.getState().bunkerPuzzle.cipherClueText).toContain(
      'MAIN BUS A -> PRESS RELAY B -> OVERRIDE C',
    );
    expect(run.getState().bunkerPuzzle.discoveredClueIds).toContain('clue_brass_plate');

    // Wrong first fuse: slot 2 triggers short-circuit reset.
    run.toggleBreakerFuse(2);
    let puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.lastShortCircuit).toBe(true);
    expect(puzzle.fuseActivationOrder).toEqual([]);
    expect(puzzle.fuseSlots.every((s) => !s.powered)).toBe(true);
    expect(tickers.some((t) => TICKER.breaker_short.includes(t))).toBe(true);

    // Wrong sequence: 0 then 2 triggers short-circuit reset.
    run.toggleBreakerFuse(0);
    expect(run.getState().bunkerPuzzle.fuseSlots[0].powered).toBe(true);
    run.toggleBreakerFuse(2);
    puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.lastShortCircuit).toBe(true);
    expect(puzzle.fuseActivationOrder).toEqual([]);
    expect(puzzle.fuseSlots.every((s) => !s.powered)).toBe(true);

    // Correct sequence: 0 -> 1 -> 2 solves breaker and unlocks drawer_2.
    run.toggleBreakerFuse(0);
    run.toggleBreakerFuse(1);
    expect(run.getState().bunkerPuzzle.breakerSequenceSolved).toBe(false);
    run.toggleBreakerFuse(2);
    puzzle = run.getState().bunkerPuzzle;
    expect(puzzle.breakerSequenceSolved).toBe(true);
    expect(puzzle.lastShortCircuit).toBe(false);
    expect(puzzle.archiveDrawers.find((d) => d.drawerId === 'drawer_2')!.locked).toBe(false);
    expect(tickers.some((t) => TICKER.breaker_solved.includes(t))).toBe(true);

    run.openArchiveDrawer('drawer_2');
    expect(run.getState().bunkerPuzzle.hasMasterOverrideKey).toBe(true);
    run.armFinalOverride();
    expect(run.getState().bunkerPuzzle.finalOverrideArmed).toBe(true);
    expect(run.getState().phase).toBe('cycle_select');

    // Cross-run clue persistence via hydrateMetaClues, resetRun, and setBunkerEscapeMode.
    run.hydrateMetaClues?.(['clue_archive_note', 'clue_brass_plate']);
    expect(run.getState().bunkerPuzzle.discoveredClueIds).toEqual(
      expect.arrayContaining(['clue_brass_plate', 'clue_archive_note']),
    );
    expect(
      run.getState().bunkerPuzzle.discoveredClueIds.filter((id) => id === 'clue_brass_plate'),
    ).toHaveLength(1);

    run.resetRun(999);
    expect(run.getState().bunkerPuzzle.discoveredClueIds).toEqual(
      expect.arrayContaining(['clue_brass_plate', 'clue_archive_note']),
    );
    expect(run.getState().bunkerPuzzle.cipherClueText).toContain(
      'MAIN BUS A -> PRESS RELAY B -> OVERRIDE C',
    );

    run.setBunkerEscapeMode?.(false);
    expect(run.getJamSnapshot().jamRuleset).toBe(true);
    expect(run.getState().bunkerPuzzle.discoveredClueIds).toEqual(
      expect.arrayContaining(['clue_brass_plate', 'clue_archive_note']),
    );
    run.setBunkerEscapeMode?.(true);
    expect(run.getState().bunkerPuzzle.discoveredClueIds).toEqual(
      expect.arrayContaining(['clue_brass_plate', 'clue_archive_note']),
    );
    expect(run.getState().bunkerPuzzle.cipherClueText).toContain(
      'MAIN BUS A -> PRESS RELAY B -> OVERRIDE C',
    );
  });

  it('gates Edition 4 clear between jam_complete (no override) and true_ending (finalOverrideArmed)', () => {
    const trapped = playEscapeRunToEdition4End(false);
    expect(trapped.phase).toBe('jam_complete');
    expect(trapped.endedPhase).toBe('jam_complete');
    expect(trapped.tickers.some((t) => TICKER.shift_survived_trapped.includes(t))).toBe(true);

    const trueWin = playEscapeRunToEdition4End(true);
    expect(trueWin.phase).toBe('true_ending');
    expect(trueWin.endedPhase).toBe('true_ending');
    expect(trueWin.headline?.headline).toBe(
      'CHIEF EDITOR DISCONNECTED -- CENSOR BUNKER OVERRIDDEN',
    );
    expect(trueWin.tickers.some((t) => TICKER.true_override_win.includes(t))).toBe(true);
  });
});
