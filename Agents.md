# AGENTS.md — DEADPRESS Dual-Agent Coordination Contract

## Project Summary
DEADPRESS is a TypeScript + Vite + PixiJS first-person industrial print-bunker roguelite.
Read `DEADPRESS_GDD.md` before writing code. Never reuse casino/fruit slot, cabin, or animal-card motifs.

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

## Playtest link
- Live combined playtest: https://fizzlerdizzler.github.io/Deadpress/
- A push to `feat/**` runs `.github/workflows/playtest.yml`, merges the newest `feat/ag-*` tip with the newest `feat/gb-*` tip, and records that merge on the `playtest` branch.
- The page stamp reads `BUILD MM-DD HH:MM · ag:<sha> + gb:<sha>`. A merge conflict or a failed typecheck, test, or build leaves the last good Pages deploy in place.
- If `main` already contains commits that the agent-tip merge does not, the workflow keeps the current Pages release instead of replacing it with an older combined build.

## Branching & Verification Commands
- Antigravity branch prefix: `feat/ag-*` or `fix/ag-*`
- Grok Build branch prefix: `feat/gb-*` or `fix/gb-*`
- Before opening any PR, run:
  - `npm run typecheck`
  - `npm run test` (Grok Build must also run `npm run test:sim`)
  - `npm run build` (Antigravity must verify rendered output in browser)
