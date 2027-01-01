/**
 * Seeded Edition headline composer. Pure TypeScript.
 * No exact headline repeats within a run when a used-set is supplied.
 */

import headlinesJson from '../data/headlines.json';
import type { ScoringPatternHit } from '../contracts/types';
import type { HeadlineReveal } from './jamTypes';
import type { SeededRng } from './rng';

interface GlyphBank {
  nouns: string[];
  objects: string[];
  verbs?: string[];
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
const FALLBACK_GLYPH = 'slug_sunburst';

function pick(rng: SeededRng, items: readonly string[], fallback: string): string {
  if (items.length === 0) return fallback;
  return items[rng.nextInt(items.length)] ?? fallback;
}

function fill(template: string, vars: Record<string, string>): string {
  return template.replace(/\{(\w+)\}/g, (_, key: string) => vars[key] ?? '');
}

function clean(word: string): string {
  return word.trim().toUpperCase();
}

function composeOnce(
  rng: SeededRng,
  hits: readonly ScoringPatternHit[],
): { words: string[]; headline: string } {
  const usable = hits.filter((h) => h.glyphId !== 'hazard_red');
  const first = usable[0];
  const second = usable[1] ?? usable[0];
  const g1 = BANK.glyphs[first?.glyphId ?? FALLBACK_GLYPH] ?? BANK.glyphs[FALLBACK_GLYPH];
  const g2 = BANK.glyphs[second?.glyphId ?? 'slug_amp'] ?? BANK.glyphs.slug_amp;
  const p1 = BANK.patterns[first?.patternId ?? 'row_3'] ?? BANK.patterns.row_3;
  const p2 = BANK.patterns[second?.patternId ?? 'row_5'] ?? BANK.patterns.row_5;
  const verbPool = g1.verbs && g1.verbs.length > 0 ? g1.verbs : p1.verbs;

  const words = [
    clean(pick(rng, BANK.adjectives, 'URGENT')),
    clean(pick(rng, g1.nouns, 'MAYOR')),
    clean(pick(rng, verbPool, 'DENIES')),
    clean(pick(rng, g1.objects, 'INK')),
    clean(pick(rng, p2.places, 'CITY')),
    clean(pick(rng, p2.verbs, 'CELEBRATES')),
    clean(pick(rng, g2.objects, 'SOUP')),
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

  return { words, headline };
}

export function composeHeadline(
  rng: SeededRng,
  editionNumber: number,
  hits: readonly ScoringPatternHit[],
  usedHeadlines?: Set<string>,
): HeadlineReveal {
  let composed = composeOnce(rng, hits);
  let guard = 0;
  while (usedHeadlines?.has(composed.headline) && guard < 24) {
    composed = composeOnce(rng, hits);
    guard += 1;
  }
  if (usedHeadlines?.has(composed.headline)) {
    composed = {
      words: composed.words,
      headline: `${composed.headline} — ED. ${editionNumber}`,
    };
  }
  usedHeadlines?.add(composed.headline);

  return {
    editionNumber,
    words: composed.words,
    headline: composed.headline,
    seedStep: rng.seedStep,
  };
}

export function headlineBankSize(): number {
  const glyphWords = Object.values(BANK.glyphs).reduce(
    (sum, bank) => sum + bank.nouns.length + bank.objects.length + (bank.verbs?.length ?? 0),
    0,
  );
  const patternWords = Object.values(BANK.patterns).reduce(
    (sum, bank) => sum + bank.verbs.length + bank.places.length,
    0,
  );
  return BANK.templates.length + BANK.adjectives.length + glyphWords + patternWords;
}
