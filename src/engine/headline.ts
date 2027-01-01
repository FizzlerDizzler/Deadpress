/**
 * Seeded Edition headline composer. Pure TypeScript.
 */

import headlinesJson from '../data/headlines.json';
import type { ScoringPatternHit } from '../contracts/types';
import type { HeadlineReveal } from './jamTypes';
import type { SeededRng } from './rng';

interface GlyphBank {
  nouns: string[];
  objects: string[];
}

interface PatternBank {
  verbs: string[];
  places: string[];
}

interface HeadlineCatalog {
  templates: string[];
  glyphs: Record<string, GlyphBank>;
  patterns: Record<string, PatternBank>;
  adjectives: string[];
}

const BANK = headlinesJson as HeadlineCatalog;

function pick(rng: SeededRng, items: readonly string[], fallback: string): string {
  if (items.length === 0) return fallback;
  return items[rng.nextInt(items.length)] ?? fallback;
}

function fill(template: string, vars: Record<string, string>): string {
  return template.replace(/\{(\w+)\}/g, (_, key: string) => vars[key] ?? '');
}

export function composeHeadline(
  rng: SeededRng,
  editionNumber: number,
  hits: readonly ScoringPatternHit[],
): HeadlineReveal {
  const usable = hits.filter((h) => h.glyphId !== 'hazard_red');
  const first = usable[0];
  const second = usable[1] ?? usable[0];
  const g1 = BANK.glyphs[first?.glyphId ?? 'slug_crown'] ?? BANK.glyphs.slug_crown;
  const g2 = BANK.glyphs[second?.glyphId ?? 'slug_amp'] ?? BANK.glyphs.slug_amp;
  const p1 = BANK.patterns[first?.patternId ?? 'row_3'] ?? BANK.patterns.row_3;
  const p2 = BANK.patterns[second?.patternId ?? 'row_5'] ?? BANK.patterns.row_5;

  const words = [
    pick(rng, BANK.adjectives, 'URGENT'),
    pick(rng, g1.nouns, 'MAYOR'),
    pick(rng, p1.verbs, 'DENIES'),
    pick(rng, g1.objects, 'RATS'),
    pick(rng, p2.places, 'CITY'),
    pick(rng, p2.verbs, 'CELEBRATES'),
    pick(rng, g2.objects, 'SOUP'),
  ];

  const template = pick(rng, BANK.templates, BANK.templates[0]);
  const headline = fill(template, {
    adj: words[0],
    noun: words[1],
    verb: words[2],
    object: words[3],
    place: words[4],
    verb2: words[5],
    object2: words[6],
  }).toUpperCase();

  return {
    editionNumber,
    words,
    headline,
    seedStep: rng.seedStep,
  };
}
