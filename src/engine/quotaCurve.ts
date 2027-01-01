/**
 * Seeded Edition quota curve. Quadratic jumps with a ±32% swing.
 * Pure TypeScript — uses the run RNG only.
 */

import type { SeededRng } from './rng';

export interface QuotaCurveDef {
  firstQuota: number;
  baseJump: number;
  quadraticDivisor: number;
  swing: number;
  surplusScripDivisor: number;
}

export interface QuotaReveal {
  readonly editionNumber: number;
  readonly oldQuota: number;
  readonly newQuota: number;
  readonly jump: number;
}

export const DEFAULT_QUOTA_CURVE: QuotaCurveDef = {
  firstQuota: 318,
  baseJump: 128,
  quadraticDivisor: 4,
  swing: 0.32,
  surplusScripDivisor: 5,
};

export function swingFactor(rng: SeededRng, swing: number): number {
  const clamped = Math.max(0, Math.min(0.4, swing));
  return 1 + (rng.next() * 2 - 1) * clamped;
}

export function rollFirstQuota(rng: SeededRng, curve: QuotaCurveDef = DEFAULT_QUOTA_CURVE): number {
  return Math.max(1, Math.round(curve.firstQuota * swingFactor(rng, curve.swing)));
}

export function rollNextQuota(
  rng: SeededRng,
  previousQuota: number,
  timesFulfilled: number,
  curve: QuotaCurveDef = DEFAULT_QUOTA_CURVE,
): QuotaReveal {
  const n = Math.max(1, timesFulfilled);
  const growth = 1 + (n * n) / Math.max(1, curve.quadraticDivisor);
  const jump = Math.max(1, Math.round(curve.baseJump * growth * swingFactor(rng, curve.swing)));
  const newQuota = previousQuota + jump;
  return {
    editionNumber: n + 1,
    oldQuota: previousQuota,
    newQuota,
    jump,
  };
}

export function surplusScrip(surplus: number, divisor = DEFAULT_QUOTA_CURVE.surplusScripDivisor): number {
  if (surplus <= 0) return 0;
  return Math.floor(surplus / Math.max(1, divisor));
}
