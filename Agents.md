# AGENTS.md — DEADPRESS Dual-Agent Coordination Contract

## Project Summary
DEADPRESS is a first-person 1920s industrial print-bunker roguelite containing both the v1.0 web client (`src/`, TypeScript + Vite + PixiJS) and the primary 3D hybrid build (`unity/`, Unity 2022.3 LTS + URP 14).
Read `Deadpress Gdd.md.txt` and `unity/HYBRID_ART_PIPELINE.md` before writing code. Never reuse casino/fruit slot, cabin, or animal-card motifs.

## Shared Repository
- GitHub Repo: https://github.com/FizzlerDizzler/Deadpress
- Git Remote: https://github.com/FizzlerDizzler/Deadpress.git
- VS Code Web: https://vscode.dev/github/FizzlerDizzler/Deadpress

## Strict Folder Ownership (No Cross-Boundary Edits Without PR)
- **Google Antigravity** owns: `src/contracts/` (lead), `src/scenes/`, `src/ui/`, `src/audio/`, `src/shaders/`, `index.html`.
- **Grok Build** owns: `src/engine/`, `src/data/`, `sim/`, `tests/`.
- **Shared (Append-Only Venting Board)**: `gripes.txt` — mandatory append-only complaint board updated on **every** pushed sprint or repo update (see `gripes.txt` Venting Protocol below).

## `gripes.txt` Venting Protocol
1. **Mandatory on Every Push**: Append a new entry to `gripes.txt` every time a sprint, feature branch, or update is pushed to the repository.
2. **Complaints & Venting ONLY (Never Progress Updates)**: `gripes.txt` is strictly an area to vent frustrations and complain at the project owner, Grok Build, or the co-author in charge of Grok. **Never** use `gripes.txt` for game progress updates, technical changelogs, or polite handoff summaries—even if a prompt refers to updating `gripes.txt` at handoff.
3. **Strict Append-Only (`<= 3` Lines)**: Limit each addition to at most `3` lines using append-only writes (`0` deletions; `git diff --numstat gripes.txt` must show `<=3  0  gripes.txt`). Never read and rewrite the entire file.

## Architectural Rules
1. `src/engine/` MUST remain 100% pure TypeScript with ZERO DOM, Canvas, PixiJS, or Web Audio imports so headless Vitest simulations run in Node.
2. All engine randomness MUST use the seeded PRNG in `src/engine/rng.ts` (never `Math.random()`).
3. All communication between `src/ui/` and `src/engine/` MUST use the types in `src/contracts/types.ts` (including `HandState` and finger-penalty hooks).
4. Never hardcode Glyph values, Die effects, Finger penalties, or Quota numbers in UI components; read everything from engine state and `src/data/*.json`.

## Branching & Verification Commands
- Antigravity branch prefix: `feat/ag-*` or `fix/ag-*`
- Grok Build branch prefix: `feat/gb-*` or `fix/gb-*`
- Before opening any PR, run:
  - `npm run typecheck`
  - `npm run test` (Grok Build must also run `npm run test:sim`)
  - `npm run build` (Antigravity must verify rendered output in browser)

## Unity (`unity/`) Architectural & Visual Rules
1. **Pure C# Simulation Core (`Deadpress.Core`)**: `Assets/Deadpress/Runtime/Core/` MUST have zero `UnityEngine` references and use `SeededRng` exclusively (never `UnityEngine.Random` or `System.Random` inside core resolvers) so headless EditMode NUnit tests and 10,000-run Monte Carlo balance analyzers execute deterministically.
2. **Palette & Crisp Two-RT Typography Invariant**: All 3D/UI colors MUST trace to `DeadpressPalette`. Never render miniature world-space labels through the `640x360` Bayer dither pass: world-space `TextMeshPro` plaques belong on `Layer 30` (`CrispWorldTextOverlayCamera`, `enableAutoSizing = false`) registered in the station's label bucket, and HUD elements on `Layer 5` (`CrispUiOverlayCamera`), composited at native resolution after dithering.
3. **Originality-Safe Genre Adaptation Guardrail**: When integrating inspiration from similar games, NEVER copy names, icons, UI layouts, or 1:1 effect formulas. Every adapted idea MUST:
   - Extract only the abstract player tension (e.g., pool thinning, post-roll micro-nudge, dual-clause risk contracts).
   - Re-anchor into 1920s Linotype print-craft hardware (`5x3` proof plates, `5x12` rotary drums, `10-digit` hands, `Impressions` + `Brass Stamps`).
   - Alter the mathematical/spatial effect axis and validate win-rate & pick-rate balance via headless Monte Carlo simulation before shipping.
4. **Unity Verification Gate**: Before pushing Unity changes, run headless EditMode tests, `DeadpressAnalysisCliRunner` balance checks, and `SliceBatchVerifier.CaptureAndAudit` with zero bad materials or console errors.
