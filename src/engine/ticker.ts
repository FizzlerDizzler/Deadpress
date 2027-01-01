/**
 * Data-driven ticker lines. Pure TypeScript.
 */

import type { TickerMessage, TickerSpeaker } from '../contracts/types';
import { TICKER, type TickerCatalog } from './catalog';
import type { SeededRng } from './rng';

export type TickerPool = keyof TickerCatalog;

export function fillTickerTemplate(
  template: string,
  vars: Record<string, string | number>,
): string {
  return template.replace(/\{(\w+)\}/g, (_, key: string) => String(vars[key] ?? ''));
}

export function pickTickerLine(
  rng: SeededRng,
  pool: TickerPool,
  vars: Record<string, string | number> = {},
): string {
  const lines = TICKER[pool];
  const line = lines[rng.nextInt(lines.length)] ?? lines[0] ?? '';
  return fillTickerTemplate(line, vars);
}

export function makeTickerMessage(
  seq: number,
  speaker: TickerSpeaker,
  speakerLabel: string,
  text: string,
  tone: TickerMessage['tone'],
): TickerMessage {
  return {
    id: `tk_${seq}`,
    speaker,
    speakerLabel,
    text,
    tone,
    timestamp: seq,
  };
}
