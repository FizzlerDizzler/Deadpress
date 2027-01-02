# DEADPRESS Hybrid Art Pipeline (Unity 2022.3 LTS + URP 14)

## 3-Line Art Bible

1. Subterranean 1920s cast-iron print bunker bathed in one harsh overhead tungsten cone falling off into `#080707` void.
2. Tarnished brass (`#B08D57`), pitted iron (`#262321`), and stained oak (`#2E2118`) anchor tactile mass; aged newsprint (`#E8DEC8`) carries legibility; censor red (`#C1121F`) and blood ink (`#58090F`) reserve shock.
3. Every frame snaps through a shared `640x360` pixel grid, 4x4 Bayer ordered dithering, and 5-bit shadow-weighted quantization so 3D hardware and 2D print art fuse into one cohesive plate.

## Canonical Palette (`DeadpressPalette.cs`)

| Swatch | Hex | Usage |
| --- | --- | --- |
| `BunkerVoid` | `#080707` | Deep unlit bunker void, vignette target, Bayer shadow stipple floor |
| `CharcoalIron` | `#161618` | Heavy cast-iron chassis, shadows, recessed wall paneling |
| `PittedIron` | `#262321` | Mid-tone iron plates, rivets, housing edges |
| `TarnishedBrass` | `#B08D57` | Reel rims, guillotine frame, pipe fittings, dial bezels |
| `DarkBrass` | `#5D492C` | Recessed brass grooves, shadow-side metal, worn levers |
| `TungstenAmber` | `#E09F3E` | Primary overhead bulb key light, crucible glow, warm rims |
| `LampHot` | `#F4C16E` | Bulb filament core, high-priority specular highlights |
| `AgedNewsprint` | `#E8DEC8` | Proof sheets, ticker-tape strips, primary readable typography |
| `CensorRed` | `#C1121F` | Redacted bars, guillotine danger cues, chop flash |
| `BloodInk` | `#58090F` | Deep ink trough spills, severed-digit accents, secondary danger |
| `StainedOak` | `#2E2118` | Workbench plank top, cabinet trim, grip surfaces |

## 2D vs. 3D Split

### Stays 2D (Crisp Print Craft)
- **Proof-sheet glyphs and redacted bars**: High-contrast inked artwork mapped onto reel cylinder faces or crisp pixel-locked UI cards so 5x3 pattern reads remain instant at `640x360`.
- **Ticker-tape copy, Edition quotas, and Die labels**: TextMeshPro and crisp 2D plates anchored in world/screen-space camera canvases.
- **Pneumatic Dispatch route diagrams and ink decals**: Flat print schematics, stains, and stamped icons rendered in newsprint and blood ink.
- **Hand silhouette accents / severed digit tray icons** (optional hybrid overlay): 2D cutouts or sprites where frame-accurate readability matters.

### Becomes 3D (Tactile Physical Mass & Dynamic Shadow)
- **The 4-Wall Print Bunker shell**: Claustrophobic concrete/iron enclosure, pipes, overhead tungsten shade, and swivel camera pivot at room center.
- **Linotype Press cabinet & 5 vertical reel-cylinders**: Physical spinning drums casting real soft shadows across the proof tray and hand-rest.
- **Cast-iron Impression Lever & Guillotine Hand-Rest clamp**: Articulated pivots with physical inertia, recoil, and shadow sweeps across the oak bench.
- **Lead Crucible, Die Rack, Pneumatic Tubes, and Breaker Panel**: Spatial stations anchored to Walls 2-4 lit locally by amber/red practical lights.

## How the Post-Stack Unifies 2D and 3D

1. **Linear Color + HDR Lighting (`DeadpressURP.asset`)**:
   - `supportsHDR = true`, `msaaSampleCount = 1`, `renderScale = 1.0`, `shadowDistance = 14m`, soft shadows enabled.
   - Single strong tungsten key spotlight plus subtle fill/rim practicals carve depth across both 3D geometry and 2D world-space sprites/proof sheets.
2. **Global Volume (`DeadpressGlobalVolume.asset`)**:
   - `ACES` tonemapping preserves bright tungsten filaments without clipping aged newsprint.
   - `Bloom` (`threshold 0.92`, `intensity 0.42`, `scatter 0.68`) halos only hot bulbs, crucible melt, and censor-red alarms.
   - `ColorAdjustments` (`postExposure +0.08`, `contrast +24`, `saturation -10`) tightens the print-plate chiaroscuro.
   - `Vignette` (`intensity 0.46`, `smoothness 0.34`, color `#080707`), `FilmGrain` (`Medium3`, `intensity 0.34`, `response 0.8`), and subtle `ChromaticAberration` (`intensity 0.05`) add analog plate texture.
3. **Unified Pixel Snap & Bayer Dither (`BunkerDitherRendererFeature` + `Deadpress/BunkerPost`)**:
   - Runs at `RenderPassEvent.AfterRenderingPostProcessing` via URP 14 `cameraColorTargetHandle` and temporary RT blit (no RenderGraph APIs).
   - Quantizes UVs to `_VirtualRes` (`640x360` default) so 3D edges, shadows, bloom halos, and 2D sprites share one identical pixel lattice.
   - Applies a 4x4 Bayer ordered dither matrix coupled with shadow-weighted 5-bit quantization so tungsten gradients stipple cleanly into `#080707`.
   - Layers horizontal halftone/scanline modulation (`_ScanlineStrength`), an elliptical edge vignette (`_VignetteStrength`), high-frequency film grain (`_GrainStrength`), and `_RedFlash` (`0..1`) driven by `BunkerDitherRendererFeature.RedFlash` for Guillotine chop shocks.
   - Exposes `BunkerDitherRendererFeature.EffectEnabled` for clean A/B Volume/post comparison checks, and assigns `postShader` directly on the renderer feature asset so player builds never strip `Deadpress/BunkerPost`.
