/**
 * Headless Monte Carlo balance runner for DEADPRESS Editions 1–4.
 * Uses the seeded engine only — never Math.random().
 */

import { chooseHandWithMostFingers } from '../src/engine/handState';
import { createRunManager } from '../src/engine/runManager';
import { GLYPH_LIST, QUOTAS, clampPriceForQuota, fullScreenReprintJam } from '../src/engine/catalog';
import { scorePressGrid } from '../src/engine/pressResolver';
import type { PressCol, PressGrid } from '../src/contracts/types';

export interface EditionBalanceRow {
  edition: number;
  runsStarted: number;
  runsCleared: number;
  survivalRate: number;
  avgFingersLost: number;
}

export interface QuotaSpread {
  edition: number;
  min: number;
  median: number;
  max: number;
  clampPriceMedian: number;
}

export interface HoldEvRow {
  holds: 0 | 2 | 5;
  pulls: number;
  avgImpressions: number;
  quotaProgress: number;
  fullScreenRate: number;
}

export interface BalanceReport {
  runs: number;
  editions: EditionBalanceRow[];
  gameOverRate: number;
  trueEndingRate: number;
  avgFingersLostOverall: number;
  loopGuardTrips: number;
  avgPulls: number;
  symbolFrequency: Record<string, number>;
  fullScreenRate: number;
  quotaSpread: QuotaSpread[];
  holdEv: HoldEvRow[];
}

type HoldPolicy = 0 | 2 | 5;

function median(values: number[]): number {
  if (values.length === 0) return 0;
  const sorted = [...values].sort((a, b) => a - b);
  const mid = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 0 ? (sorted[mid - 1] + sorted[mid]) / 2 : sorted[mid];
}

function shopIfOpen(run: ReturnType<typeof createRunManager>): void {
  const state = run.getState();
  if (state.phase !== 'between_cycles' && state.phase !== 'cycle_select') return;
  if (!state.dumbwaiter.canPurchase) return;
  const affordable = [...state.dumbwaiter.offers]
    .filter((o) => !o.sold && o.cost <= state.economy.brassStamps)
    .sort((a, b) => {
      const rank = (offer: { offerId: string; kind: string }) => {
        if (offer.offerId === 'offer_brass_clamp') return 0;
        if (offer.kind === 'bypass_fuse') return 1;
        if (offer.kind === 'type_die') return 2;
        return 3;
      };
      return rank(a) - rank(b) || b.cost - a.cost;
    });
  if (affordable[0]) run.purchaseDumbwaiterOffer(affordable[0].offerId);
}

function columnUniform(grid: PressGrid, col: number): string | null {
  const a = grid[col][0];
  if (grid[col][1] === a && grid[col][2] === a && a !== 'hazard_red') return a;
  return null;
}

function applyHoldPolicy(run: ReturnType<typeof createRunManager>, policy: HoldPolicy): void {
  if (policy <= 0) return;
  const state = run.getState();
  const grid = state.lastPull?.grid;
  if (!grid || state.phase !== 'press_active') return;
  const owned = Math.min(policy, run.getJamSnapshot().clampsOwned);
  const ranked = [0, 1, 2, 3, 4]
    .map((col) => ({ col, glyph: columnUniform(grid, col) }))
    .filter((row) => row.glyph)
    .sort((a, b) => (GLYPH_LIST.find((g) => g.id === b.glyph)?.baseValue ?? 0) - (GLYPH_LIST.find((g) => g.id === a.glyph)?.baseValue ?? 0));
  for (const row of ranked.slice(0, owned)) {
    if (!run.getState().cycle.heldColumns[row.col]) {
      run.toggleColumnHold(row.col as PressCol);
    }
  }
}

function isFullScreen(grid: PressGrid): boolean {
  const first = grid[0][0];
  for (let col = 0; col < 5; col += 1) {
    for (let row = 0; row < 3; row += 1) {
      if (grid[col][row] !== first) return false;
    }
  }
  return true;
}

function playRun(
  seed: number,
  shopAware: boolean,
  holdPolicy: HoldPolicy,
  grantClamps: number,
): {
  clearedThrough: number;
  fingersLostByEdition: number[];
  phase: string;
  loopGuard: boolean;
  pulls: number;
  quotas: number[];
  cells: Record<string, number>;
  cellCount: number;
  fullScreens: number;
  impressions: number;
} {
  const run = createRunManager(seed);
  while (run.getJamSnapshot().clampsOwned < grantClamps) {
    if (!run.grantClamp()) break;
  }
  const editionCount = QUOTAS.totalEditions;
  const fingersLostByEdition = Array.from({ length: editionCount }, () => 0);
  let lastLost = 0;
  let pulls = 0;
  let loopGuard = false;
  const quotas: number[] = [run.getState().quota.finalQuota];
  const cells: Record<string, number> = Object.fromEntries(GLYPH_LIST.map((g) => [g.id, 0]));
  let cellCount = 0;
  let fullScreens = 0;
  let impressions = 0;

  const snapshotLoss = () => {
    const state = run.getState();
    const edition = Math.min(editionCount, Math.max(1, state.editionNumber));
    const lost = state.hands.totalFingersLost;
    fingersLostByEdition[edition - 1] += Math.max(0, lost - lastLost);
    lastLost = lost;
  };

  try {
    while (pulls < QUOTAS.maxPullsPerRun) {
      const state = run.getState();
      if (state.phase === 'game_over' || state.phase === 'true_ending') break;
      if (state.phase === 'cycle_select' || state.phase === 'between_cycles' || state.phase === 'title') {
        if (shopAware) shopIfOpen(run);
        if (quotas[quotas.length - 1] !== run.getState().quota.finalQuota) {
          quotas.push(run.getState().quota.finalQuota);
        }
        run.selectCycleMode('full_press');
        continue;
      }
      if (state.phase === 'guillotine_choice') {
        run.chooseGuillotineHand(chooseHandWithMostFingers(state.hands));
        snapshotLoss();
        continue;
      }
      if (state.phase === 'press_active') {
        if (state.lastPull) applyHoldPolicy(run, holdPolicy);
        const result = run.pullLever();
        pulls += 1;
        if (result && !result.leverJammed) {
          impressions += result.totalImpressions;
          if (isFullScreen(result.grid)) fullScreens += 1;
          for (let col = 0; col < 5; col += 1) {
            for (let row = 0; row < 3; row += 1) {
              cells[result.grid[col][row]] = (cells[result.grid[col][row]] ?? 0) + 1;
              cellCount += 1;
            }
          }
        }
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

  void grantClamps;
  const end = run.getState();
  snapshotLoss();
  return {
    clearedThrough: end.phase === 'true_ending' ? editionCount : Math.max(0, end.editionNumber - 1),
    fingersLostByEdition,
    phase: end.phase,
    loopGuard,
    pulls,
    quotas,
    cells,
    cellCount,
    fullScreens,
    impressions,
  };
}

export function measureHoldEv(runs = 400, seed0 = 4242): HoldEvRow[] {
  const policies: HoldPolicy[] = [0, 2, 5];
  return policies.map((holds) => {
    let pulls = 0;
    let impressions = 0;
    let full = 0;
    let quotaSum = 0;
    for (let i = 0; i < runs; i += 1) {
      const result = playRun(seed0 + i, false, holds, holds);
      pulls += result.pulls;
      impressions += result.impressions;
      full += result.fullScreens;
      quotaSum += result.quotas[0] ?? 0;
    }
    const avgQuota = quotaSum / runs;
    return {
      holds,
      pulls,
      avgImpressions: pulls === 0 ? 0 : impressions / pulls,
      quotaProgress: avgQuota === 0 ? 0 : impressions / runs / avgQuota,
      fullScreenRate: pulls === 0 ? 0 : full / pulls,
    };
  });
}

export function measureForcedFullScreenEv(samples = 2000): { raw: number; evAtFiveHolds: number } {
  const grid: PressGrid = [
    ['slug_sunburst', 'slug_sunburst', 'slug_sunburst'],
    ['slug_sunburst', 'slug_sunburst', 'slug_sunburst'],
    ['slug_sunburst', 'slug_sunburst', 'slug_sunburst'],
    ['slug_sunburst', 'slug_sunburst', 'slug_sunburst'],
    ['slug_sunburst', 'slug_sunburst', 'slug_sunburst'],
  ];
  const raw = scorePressGrid(grid, { pullIndex: 1 }).rawImpressions;
  void samples;
  return { raw, evAtFiveHolds: raw * (1 - fullScreenReprintJam(raw)) };
}

export function runBalanceSimulation(
  runs = 10_000,
  seed0 = 192401,
  shopAware = false,
  holdPolicy: HoldPolicy = shopAware ? 2 : 0,
): BalanceReport {
  const editionCount = QUOTAS.totalEditions;
  const started = Array.from({ length: editionCount }, () => 0);
  const cleared = Array.from({ length: editionCount }, () => 0);
  const fingers = Array.from({ length: editionCount }, () => 0);
  let gameOver = 0;
  let trueEnding = 0;
  let fingersOverall = 0;
  let loopGuardTrips = 0;
  let pullsTotal = 0;
  let fullScreens = 0;
  let cellCount = 0;
  const cells: Record<string, number> = Object.fromEntries(GLYPH_LIST.map((g) => [g.id, 0]));
  const quotaLists: number[][] = Array.from({ length: editionCount }, () => []);

  for (let i = 0; i < runs; i += 1) {
    const result = playRun(seed0 + i, shopAware, holdPolicy, holdPolicy);
    if (result.loopGuard) loopGuardTrips += 1;
    if (result.phase === 'game_over') gameOver += 1;
    if (result.phase === 'true_ending') trueEnding += 1;
    pullsTotal += result.pulls;
    fullScreens += result.fullScreens;
    cellCount += result.cellCount;
    for (const [id, n] of Object.entries(result.cells)) cells[id] = (cells[id] ?? 0) + n;
    result.quotas.forEach((quota, idx) => {
      if (idx < editionCount) quotaLists[idx].push(quota);
    });
    for (let e = 1; e <= editionCount; e += 1) {
      if (result.clearedThrough >= e - 1) {
        started[e - 1] += 1;
        fingers[e - 1] += result.fingersLostByEdition[e - 1];
      }
      if (result.clearedThrough >= e) cleared[e - 1] += 1;
    }
    fingersOverall += result.fingersLostByEdition.reduce((a, b) => a + b, 0);
  }

  const symbolFrequency: Record<string, number> = {};
  for (const glyph of GLYPH_LIST) {
    symbolFrequency[glyph.id] = cellCount === 0 ? 0 : cells[glyph.id] / cellCount;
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
    avgPulls: pullsTotal / runs,
    symbolFrequency,
    fullScreenRate: pullsTotal === 0 ? 0 : fullScreens / pullsTotal,
    quotaSpread: quotaLists.map((list, idx) => ({
      edition: idx + 1,
      min: list.length ? Math.min(...list) : 0,
      median: median(list),
      max: list.length ? Math.max(...list) : 0,
      clampPriceMedian: clampPriceForQuota(median(list) || 0),
    })),
    holdEv: [],
  };
}

export function formatBalanceReport(report: BalanceReport): string {
  const freq = Object.entries(report.symbolFrequency)
    .map(([id, rate]) => `${id} ${(rate * 100).toFixed(1)}%`)
    .join(', ');
  const quotas = report.quotaSpread
    .map(
      (row) =>
        `E${row.edition} quota ${row.min}/${row.median}/${row.max} · clamp ${row.clampPriceMedian}`,
    )
    .join(' | ');
  const lines = [
    `DEADPRESS balance sim · ${report.runs} runs`,
    ...report.editions.map(
      (row) =>
        `Edition ${row.edition}: survival ${(row.survivalRate * 100).toFixed(1)}% · avg fingers lost ${row.avgFingersLost.toFixed(2)}`,
    ),
    `True ending ${(report.trueEndingRate * 100).toFixed(1)}% · Game over ${(report.gameOverRate * 100).toFixed(1)}% · avg fingers lost ${report.avgFingersLostOverall.toFixed(2)} · loop guards ${report.loopGuardTrips}`,
    `Avg pulls ${report.avgPulls.toFixed(1)} · full-screen rate ${(report.fullScreenRate * 100).toFixed(4)}%`,
    `Symbol frequency: ${freq}`,
    `Quota min/median/max: ${quotas}`,
  ];
  return lines.join('\n');
}
