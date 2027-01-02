# DEADPRESS

A subterranean 1920s industrial print-bunker roguelite. Locked beneath the city streets with a cast-iron Linotype press, molten lead, and a quota due before the pneumatic tube goes quiet, you set type, clamp brass columns, risk your own knuckles against the heat gauge, and print whatever keeps the shift alive.

## Playable Builds

- **Live Web Build (GitHub Pages):** https://fizzlerdizzler.github.io/Deadpress/
- **Standalone HTML5 / itch.io ZIP:**
  - Prebuilt archive on GitHub Releases (`v1.0.0`): https://github.com/FizzlerDizzler/Deadpress/releases/tag/v1.0.0
  - Build it locally from source with `npm run package:itch`, producing `release/deadpress-itch-html5.zip` (sourcemaps excluded, `index.html` at archive root).

## Local Quickstart

Requires Node.js (Node 22 recommended; matches CI) and npm.

```sh
npm install          # Install dependencies
npm run dev          # Start the Vite dev server on port 5173
npm run build        # Build production assets into dist/
npm run preview      # Serve the production build locally
npm run typecheck    # Run strict TypeScript typechecking
npm run test         # Run unit and integration tests via Vitest
npm run test:sim     # Run headless balance simulations
npm run package:itch # Build dist/ and package release/deadpress-itch-html5.zip
```

## Controls and the 4-Wall Print Bunker

Every shift plays out from the operator's chair inside a sealed four-wall bunker:

| Input | Action |
| --- | --- |
| `Space` or Casting Lever (Wall 1) | Pull the 5x3 Brass Linotype Press |
| `A` / `D`, `1`–`4`, or edge arrows | Swivel between Walls 1–4 |
| `HOLD I`–`V` keys | Clamp individual columns between pulls (heat and jam risk scale with every active clamp) |
| `T` | Toggle the overhead Ticker-Tape dialogue and Living Slug roster |

### Bunker Walls

1. **Wall 1 — Linotype Press:** The 5x3 brass matrix, casting lever, clamp locks, ink pressure, and active quota readout.
2. **Wall 2 — Lead Crucible & Workbench:** Melt down resources, graft living slugs, acquire type-dies, and rework your print setup between runs.
3. **Wall 3 — Pneumatic Dumbwaiter & Dispatch Board:** File printed copy, claim dispatch routes, and answer incoming orders from upstairs.
4. **Wall 4 — Shift Loadout Rack / Breaker Panel & Archive:** Choose shift loadouts, inspect archived clues, switch modes, and work the breaker panel.

### Modes

- **Jam Shift (Default):** Standard shift progression focused on meeting escalating quotas while surviving jams, decrees, and rising press heat.
- **Full Bunker Escape Mode:** Toggleable on Wall 4 or inside the Settings drawer. Adds the cipher-ordered breaker puzzle and cross-run clues for operators determined to cut power and surface.

## Architecture and Repository Layout

DEADPRESS keeps simulation rules completely decoupled from rendering and audio so the entire ruleset runs headlessly in Node:

- `src/contracts/` — Shared TypeScript interfaces between the engine, scenes, and UI (`types.ts`, `index.ts`).
- `src/engine/` — Pure TypeScript game logic with zero DOM, Canvas, PixiJS, or Web Audio dependencies, driven by a seeded PRNG (`rng.ts`).
- `src/data/` — Declarative JSON definitions for glyphs, type-dies, decrees, living slugs, headlines, dispatch routes, loadouts, patterns, quotas, shop inventory, and ticker lines.
- `src/scenes/` — PixiJS first-person wall scenes (`Wall1PressScene`–`Wall4BreakerScene`), press animations, and operator hands.
- `src/ui/` — HUD overlay, broadsheet headlines, ticker-tape dialogue, engine loader, and styling.
- `src/audio/` — Web Audio bus, procedural synth primitives, and bundled bunker soundtrack tracks (`bunker_press.mp3`, `clamp_tension.mp3`, `shop_crucible.mp3`).
- `src/shaders/` — Print-bunker post-processing filters and overlays.
- `sim/` — Headless Vitest balance simulation suite (`npm run test:sim`).
- `tests/` — Schema, purity, integration, and ruleset test suites (`npm run test`).
- `scripts/package-itch.mjs` — Dependency-free Node packager that builds `release/deadpress-itch-html5.zip`.
- `.github/workflows/deploy-pages.yml` — Automated typecheck, test, build, sourcemap strip, and GitHub Pages deployment on pushes to `main`.
