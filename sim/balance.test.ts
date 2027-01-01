import { describe, expect, it } from 'vitest';
import { formatBalanceReport, runBalanceSimulation } from './balance';
import { QUOTAS } from '../src/engine/catalog';

describe('balance simulation', () => {
  it('runs 10,000 headless games with loop guards and Edition 1-5 stats', () => {
    const noShop = runBalanceSimulation(10_000, 192401, false);
    const shop = runBalanceSimulation(10_000, 192401, true);
    console.log('NO SHOP\n' + formatBalanceReport(noShop));
    console.log('SHOP BOT\n' + formatBalanceReport(shop));
    const report = shop;
    expect(report.runs).toBe(10_000);
    expect(report.loopGuardTrips).toBe(0);
    expect(report.editions).toHaveLength(QUOTAS.totalEditions);
    expect(report.editions[0].runsStarted).toBe(10_000);
    for (const row of report.editions) {
      expect(row.survivalRate).toBeGreaterThanOrEqual(0);
      expect(row.survivalRate).toBeLessThanOrEqual(1);
      expect(row.avgFingersLost).toBeGreaterThanOrEqual(0);
    }
    expect(report.trueEndingRate + report.gameOverRate).toBeGreaterThan(0.99);
    expect(shop.trueEndingRate).toBeGreaterThanOrEqual(0.45);
    expect(shop.trueEndingRate).toBeLessThanOrEqual(0.55);
    expect(noShop.trueEndingRate).toBeLessThan(0.15);
    expect(shop.symbolFrequency.slug_fleuron).toBeLessThanOrEqual(0.25);
    expect(shop.fullScreenRate).toBeLessThan(1 / 5000);
  }, 180_000);
});
