/**
 * Headless Monte Carlo balance runner for DEADPRESS Editions 1–5.
 * Uses the seeded engine only — never Math.random().
 */

import { chooseHandWithMostFingers } from '../src/engine/handState';
import { createRunManager } from '../src/engine/runManager';
import { QUOTAS } from '../src/engine/catalog';

export interface EditionBalanceRow {
  edition: number;
  runsStarted: number;
  runsCleared: number;
  survivalRate: number;
  avgFingersLost: number;
}

export interface BalanceReport {
  runs: number;
  editions: EditionBalanceRow[];
  gameOverRate: number;
  trueEndingRate: number;
  avgFingersLostOverall: number;
  loopGuardTrips: number;
}

function shopIfOpen(run: ReturnType<typeof createRunManager>): void {
  const state = run.getState();
  if (state.phase !== 'between_cycles' && state.phase !== 'cycle_select') return;
  if (!state.dumbwaiter.canPurchase) return;
  const affordable = [...state.dumbwaiter.offers]
    .filter((o) => !o.sold && o.cost <= state.economy.brassStamps)
    .sort((a, b) => {
      const rank = (kind: string) => (kind === 'bypass_fuse' ? 0 : kind === 'type_die' ? 1 : 2);
      return rank(a.kind) - rank(b.kind) || b.cost - a.cost;
    });
  if (affordable[0]) run.purchaseDumbwaiterOffer(affordable[0].offerId);
}

function playRun(seed: number, shopAware: boolean): {
  clearedThrough: number;
  fingersLostByEdition: number[];
  phase: string;
  loopGuard: boolean;
} {
  const run = createRunManager(seed);
  const editionCount = QUOTAS.totalEditions;
  const fingersLostByEdition = Array.from({ length: editionCount }, () => 0);
  let lastEdition = 1;
  let lastLost = 0;
  let pulls = 0;
  let loopGuard = false;

  const snapshotLoss = () => {
    const state = run.getState();
    const edition = Math.min(editionCount, Math.max(1, state.editionNumber));
    const lost = state.hands.totalFingersLost;
    fingersLostByEdition[edition - 1] += Math.max(0, lost - lastLost);
    lastLost = lost;
    lastEdition = edition;
  };

  try {
    while (pulls < QUOTAS.maxPullsPerRun) {
      const state = run.getState();
      if (state.phase === 'game_over' || state.phase === 'true_ending') break;
      if (state.phase === 'cycle_select' || state.phase === 'between_cycles' || state.phase === 'title') {
        if (shopAware) shopIfOpen(run);
        run.selectCycleMode('full_press');
        continue;
      }
      if (state.phase === 'guillotine_choice') {
        run.chooseGuillotineHand(chooseHandWithMostFingers(state.hands));
        snapshotLoss();
        continue;
      }
      if (state.phase === 'press_active') {
        run.pullLever();
        pulls += 1;
        snapshotLoss();
        continue;
      }
      break;
    }
    if (pulls >= QUOTAS.maxPullsPerRun) loopGuard = true;
  } catch (err) {
    loopGuard = true;
    void err;
  }

  const end = run.getState();
  snapshotLoss();
  void lastEdition;
  return {
    clearedThrough: end.phase === 'true_ending' ? editionCount : Math.max(0, end.editionNumber - 1),
    fingersLostByEdition,
    phase: end.phase,
    loopGuard,
  };
}

export function runBalanceSimulation(runs = 10_000, seed0 = 192401, shopAware = false): BalanceReport {
  const editionCount = QUOTAS.totalEditions;
  const started = Array.from({ length: editionCount }, () => 0);
  const cleared = Array.from({ length: editionCount }, () => 0);
  const fingers = Array.from({ length: editionCount }, () => 0);
  let gameOver = 0;
  let trueEnding = 0;
  let fingersOverall = 0;
  let loopGuardTrips = 0;

  for (let i = 0; i < runs; i += 1) {
    const result = playRun(seed0 + i, shopAware);
    if (result.loopGuard) loopGuardTrips += 1;
    if (result.phase === 'game_over') gameOver += 1;
    if (result.phase === 'true_ending') trueEnding += 1;
    for (let e = 1; e <= editionCount; e += 1) {
      if (result.clearedThrough >= e - 1) {
        started[e - 1] += 1;
        fingers[e - 1] += result.fingersLostByEdition[e - 1];
      }
      if (result.clearedThrough >= e) cleared[e - 1] += 1;
    }
    fingersOverall += result.fingersLostByEdition.reduce((a, b) => a + b, 0);
  }

  return {
    runs,
    editions: Array.from({ length: editionCount }, (_, i) => i + 1).map((edition) => ({
      edition,
      runsStarted: started[edition - 1],
      runsCleared: cleared[edition - 1],
      survivalRate: started[edition - 1] === 0 ? 0 : cleared[edition - 1] / started[edition - 1],
      avgFingersLost: started[edition - 1] === 0 ? 0 : fingers[edition - 1] / started[edition - 1],
    })),
    gameOverRate: gameOver / runs,
    trueEndingRate: trueEnding / runs,
    avgFingersLostOverall: fingersOverall / runs,
    loopGuardTrips,
  };
}

export function formatBalanceReport(report: BalanceReport): string {
  const lines = [
    `DEADPRESS balance sim · ${report.runs} runs`,
    ...report.editions.map(
      (row) =>
        `Edition ${row.edition}: survival ${(row.survivalRate * 100).toFixed(1)}% · avg fingers lost ${row.avgFingersLost.toFixed(2)}`,
    ),
    `True ending ${(report.trueEndingRate * 100).toFixed(1)}% · Game over ${(report.gameOverRate * 100).toFixed(1)}% · avg fingers lost ${report.avgFingersLostOverall.toFixed(2)} · loop guards ${report.loopGuardTrips}`,
  ];
  return lines.join('\n');
}
