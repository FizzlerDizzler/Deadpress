/// <reference types="vite/client" />
import type { AccessibilitySettings, DeadpressEngine } from '../contracts';
import type { StubControlsHook } from './HudOverlay';
import { createStubEngineWithControls } from './stubEngine';

const SETTINGS_STORAGE_KEY = 'deadpress.settings.v1';
export const META_CLUES_STORAGE_KEY = 'deadpress.metaClues.v1';

interface EngineModuleExports {
  createDeadpressEngine?: (seed?: number) => DeadpressEngine;
}

const engineModules = import.meta.glob<EngineModuleExports>('../engine/index.ts');

export interface LoadedEngineBundle {
  readonly engine: DeadpressEngine;
  readonly stubControls?: StubControlsHook;
  readonly usingRealEngine: boolean;
}

/**
 * Automatically boots Grok Build's real `src/engine/index.ts` once merged,
 * falling back cleanly to the temporary stub adapter when absent.
 */
export async function loadDeadpressEngine(seed?: number): Promise<LoadedEngineBundle> {
  const loader = engineModules['../engine/index.ts'];
  if (loader) {
    try {
      const mod = await loader();
      if (typeof mod.createDeadpressEngine === 'function') {
        return {
          engine: mod.createDeadpressEngine(seed),
          usingRealEngine: true,
        };
      }
    } catch {
      /* fall back cleanly to stub if engine module fails to load */
    }
  }
  const { engine, controls } = createStubEngineWithControls(seed);
  return {
    engine,
    stubControls: controls,
    usingRealEngine: false,
  };
}

/** Loads persisted accessibility/audio preferences and respects `prefers-reduced-motion`. */
export function loadPersistedSettings(): Partial<AccessibilitySettings> {
  const patch: { -readonly [K in keyof AccessibilitySettings]?: AccessibilitySettings[K] } = {};
  if (typeof window === 'undefined') return patch;

  try {
    const raw = window.localStorage.getItem(SETTINGS_STORAGE_KEY);
    if (raw) {
      const parsed = JSON.parse(raw) as Partial<AccessibilitySettings>;
      if (typeof parsed.crtHalftoneEnabled === 'boolean') {
        patch.crtHalftoneEnabled = parsed.crtHalftoneEnabled;
      }
      if (typeof parsed.ditherEnabled === 'boolean') {
        patch.ditherEnabled = parsed.ditherEnabled;
      }
      if (typeof parsed.reducedFlashing === 'boolean') {
        patch.reducedFlashing = parsed.reducedFlashing;
      }
      if (typeof parsed.sfxMuted === 'boolean') {
        patch.sfxMuted = parsed.sfxMuted;
      }
      if (typeof parsed.masterVolume === 'number' && Number.isFinite(parsed.masterVolume)) {
        patch.masterVolume = Math.max(0, Math.min(1, parsed.masterVolume));
      }
      return patch;
    }
  } catch {
    /* ignore storage access errors */
  }

  try {
    if (window.matchMedia?.('(prefers-reduced-motion: reduce)').matches) {
      patch.reducedFlashing = true;
    }
  } catch {
    /* ignore matchMedia unavailability */
  }
  return patch;
}

/** Persists accessibility & audio preferences to `localStorage`. */
export function savePersistedSettings(settings: AccessibilitySettings): void {
  if (typeof window === 'undefined') return;
  try {
    window.localStorage.setItem(SETTINGS_STORAGE_KEY, JSON.stringify(settings));
  } catch {
    /* ignore storage quota or privacy-mode errors */
  }
}

/** Loads persisted meta-puzzle clue IDs from `localStorage`. */
export function loadPersistedMetaClues(): string[] {
  if (typeof window === 'undefined') return [];
  try {
    const raw = window.localStorage.getItem(META_CLUES_STORAGE_KEY);
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    return Array.from(
      new Set(
        parsed.filter((item): item is string => typeof item === 'string' && item.length > 0),
      ),
    );
  } catch {
    return [];
  }
}

/** Persists discovered meta-puzzle clue IDs to `localStorage`. */
export function savePersistedMetaClues(clueIds: readonly string[]): void {
  if (typeof window === 'undefined') return;
  try {
    const unique = Array.from(
      new Set(clueIds.filter((id): id is string => typeof id === 'string' && id.length > 0)),
    );
    window.localStorage.setItem(META_CLUES_STORAGE_KEY, JSON.stringify(unique));
  } catch {
    /* ignore storage quota or privacy-mode errors */
  }
}
