import { describe, expect, it } from 'vitest';
import diesJson from '../src/data/dies.json';
import quotasJson from '../src/data/quotas.json';
import {
  CORE_DIE_IDS,
  DIE_LIST,
  EXPANSION_DIE_IDS,
  QUOTAS,
  STARTER_DIE_IDS,
  validateDieCatalog,
  validateQuotaCatalog,
  type QuotaCatalogFile,
} from '../src/engine/catalog';
import type { DieDef } from '../src/contracts/types';

describe('dies.json schema', () => {
  it('loads all 12 starter + 12 expansion = 24 Type-Dies across 4 archetypes and rarities', () => {
    expect(STARTER_DIE_IDS).toHaveLength(12);
    expect(EXPANSION_DIE_IDS).toHaveLength(12);
    expect(CORE_DIE_IDS).toHaveLength(24);
    expect(CORE_DIE_IDS).toEqual([...STARTER_DIE_IDS, ...EXPANSION_DIE_IDS]);
    expect(DIE_LIST).toHaveLength(24);
    expect(DIE_LIST.map((d) => d.id)).toEqual([...CORE_DIE_IDS]);

    const archetypes = new Set(DIE_LIST.map((d) => d.archetype));
    expect(archetypes).toEqual(new Set(['pressure', 'ink_scaling', 'crucible_flesh', 'sabotage']));
    expect(DIE_LIST.filter((d) => d.archetype === 'pressure')).toHaveLength(6);
    expect(DIE_LIST.filter((d) => d.archetype === 'ink_scaling')).toHaveLength(6);
    expect(DIE_LIST.filter((d) => d.archetype === 'crucible_flesh')).toHaveLength(6);
    expect(DIE_LIST.filter((d) => d.archetype === 'sabotage')).toHaveLength(6);

    const rarities = new Set(DIE_LIST.map((d) => d.rarity));
    expect(rarities).toEqual(new Set(['common', 'uncommon', 'rare', 'cursed']));
    expect(DIE_LIST.filter((d) => d.rarity === 'cursed').length).toBeGreaterThanOrEqual(3);
  });

  it('validates the JSON module', () => {
    expect(() => validateDieCatalog(diesJson.dies as unknown as DieDef[])).not.toThrow();
  });
});

describe('quotas.json schema', () => {
  it('defines Full Press, Short Edition, and Edition 1-5 quotas', () => {
    expect(() => validateQuotaCatalog(quotasJson as unknown as QuotaCatalogFile)).not.toThrow();
    expect(QUOTAS.modes.find((m) => m.mode === 'full_press')?.pulls).toBe(6);
    expect(QUOTAS.modes.find((m) => m.mode === 'short_edition')?.stampReward).toBe(3);
    expect(QUOTAS.editions).toHaveLength(4);
    expect(QUOTAS.jamRuleset).toBe(true);
  });
});
