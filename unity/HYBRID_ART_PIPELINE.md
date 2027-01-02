# DEADPRESS Hybrid Art Pipeline (Unity 2022.3 LTS + URP 14)

## 3-Line Art Bible

1. Subterranean 1920s cast-iron print bunker bathed in harsh warm tungsten cones falling off into `#080707` void across three swivel-linked stations.
2. Tarnished brass (`#B08D57`), pitted iron (`#262321`), and stained oak (`#2E2118`) anchor tactile mass; aged newsprint (`#E8DEC8`) carries legibility; censor red (`#C1121F`) and blood ink (`#58090F`) reserve shock.
3. The 3D scene and 2.5D print art snap through a shared `640x360` pixel grid, 4x4 Bayer ordered dithering, and 5-bit shadow-weighted quantization, while the Layer-30 perspective world-text camera and Layer-5 orthographic UI overlay camera composite razor-sharp native-resolution typography on top.

## Canonical Palette (`DeadpressPalette.cs`)

| Swatch | Hex | Usage |
| --- | --- | --- |
| `BunkerVoid` | `#080707` | Deep unlit bunker void, vignette target, Bayer shadow stipple floor |
| `CharcoalIron` | `#161618` | Heavy cast-iron chassis, shadows, recessed wall paneling |
| `PittedIron` | `#262321` | Mid-tone iron plates, rivets, housing edges |
| `TarnishedBrass` | `#B08D57` | Reel rims, guillotine frame, edge trims, rivets, die sockets, dials |
| `DarkBrass` | `#5D492C` | Recessed brass grooves, shadow-side metal, worn levers |
| `TungstenAmber` | `#E09F3E` | Primary overhead bulb key lights, crucible glow, warm rims |
| `LampHot` | `#F4C16E` | Bulb filament core, high-priority specular highlights |
| `AgedNewsprint` | `#E8DEC8` | Proof plates, lower proof tray sheet, Decree order slip, primary typography |
| `CensorRed` | `#C1121F` | Redacted bars, guillotine hover danger, heat rim pulse, chop flash |
| `BloodInk` | `#58090F` | Deep ink trough spills, blood-ink splatter decals, secondary danger |
| `StainedOak` | `#2E2118` | Workbench plank tops, hand-rest block, cabinet trim, grip surfaces |

## 3-Station Spatial Bunker

All gameplay decisions live directly on 3D physical hardware across three stations linked by an `Ease.OutCubic` damped swivel camera (`Q`/`A`/`LeftArrow` left, `E`/`D`/`RightArrow` right, or edge arrows). Zero flat 2D CycleSelect, Guillotine, or EditionCleared modals interrupt the scene.

1. **Left Station (`LeftCrucible`, Wall 2 -- Molten Crucible & Die Rack)**
   - Camera: `(-3.60, 1.96, -2.55)` looking at `(-5.20, 0.98, 0.45)`.
   - Dedicated warm crucible key/point lighting revealing the molten lead cauldron, slanted oak **Die Rack** (up to 6 `UnassignedDie` brass slugs using `GetTypeDieFaceplateMaterial`), **5 Brass Drum Grafting Sockets** (`DRUM I..V`), **3 Physical Prosthetic Molds** (`BRASS THIMBLE`, `IRON SPLINT`, `BLOOD NIB`), and **10 Clickable Stump Anvil Targets** (`L1..L5` / `R1..R5`).
2. **Center Station (`CenterPress`, Wall 1 -- Linotype Press & Guillotine Hand-Rest)**
   - Camera: `(0, 1.94, -3.90)` looking at `(0, 1.00, 0.30)`.
   - Cast-iron chassis accented with `TarnishedBrass` silhouette edge trims, corner rivets, and a bright `AgedNewsprint` lower proof catch-sheet.
   - 5 spinning 12-slot brass drums plus **5x3 flat crisp 2D Proof-Sheet Glyph Plates** (`GetProofPlateMaterial(key, hasGraftedDie)`): plates retract while a column spins and snap forward with `Ease.OutBack` stamp punch on detent stop, displaying `TarnishedBrass` corner pips when a Type-Die is active on that cell.
   - Physical **6-Notch (`FULL PRESS`) vs 4-Notch (`SHORT EDITION`) Brass Gear Lever** on the left chassis apron (adjusted for `ShortShiftMandate`); throw-arm lever locks the mode and pulls immediately during `CycleSelect`.
   - Physical **Early Dispatch Plunger** on the front-right apron: depressed when unavailable, pops up with glowing `TungstenAmber`/`LampHot` rim light and `DISPATCH +N ST` nameplate when `CanLockInEarly` is true (`Enter`/`L` or 3D click).
   - **2.5D Shadow-Casting Woodcut Hands**: double-sided alpha-clipped URP Lit cutouts (`ShadowCastingMode.On`, `receiveShadows = true`) swapping live between intact finger, bandaged stub, brass thimble, iron knuckle splint, and blood nib.
   - **Diegetic 3D Guillotine Sequence**: on `GuillotineChoice`, camera locks smoothly to `(-0.78, 1.48, -1.65)` looking at `(-0.32, 0.35, 0.25)`, the `TarnishedBrass` guillotine frame glides onto the center-left oak hand-rest, both hands slide flat underneath with 10 individual `GuillotineFinger` colliders enabled, hover turns the digit `CensorRed` and ratchets the blade upward, and chop triggers blade drop, camera shake, `RedFlash`, stub swap, and a persistent `BloodInkStainDecalMaterial` splatter quad.
3. **Right Station (`RightDumbwaiter`, Wall 3 -- Pneumatic Dumbwaiter & Decree Board)**
   - Camera: `(3.60, 1.96, -2.55)` looking at `(5.20, 1.02, 0.45)`.
   - Dedicated warm requisition spotlight revealing the tilted pinned `AgedNewsprint` **Censor Decree Order Slip** (`DecreeOrderSlipMaterial` + live Decree title, penalty tag, and summary), brass pneumatic tube chute, **5 Brass Stamp Canisters/Valves** (`PressureRing`, `InkRail`, `BrassClamp`, `ExtraPulls`, `BypassFuse`), **3 Rolled Type-Die Brass Slugs** (`GetTypeDieFaceplateMaterial`), and the **Next Edition Dispatch Bell/Lever**.

## 2D vs. 3D Split

### Stays 2D (Crisp Print Craft)
- **Proof-sheet glyph plates (`64x64`, standard & grafted)**: crisp flat inked plates snapping into the reading window once each 3D cylinder locks.
- **2.5D Woodcut cutout hands**: double-sided alpha-clipped lit planes casting real shadows onto the oak desk and hand-rest block.
- **Decree order slip, Type-Die faceplates, and blood-ink decals**: high-contrast print art rendered in-world with dark `CharcoalIron`/`TarnishedBrass` backing plaques (`Layer 0`) and locked-size bold `TextMeshPro` tags (`Layer 30`, `enableAutoSizing = false`).
- **Native-Res World-Text & Slim HUD (`BunkerShellHUD`)**:
  - `CrispWorldTextOverlayCamera` (`Layer 30`, perspective, `depth = -11`) tracks `Main Camera` pose/FOV/clip/aspect in `LateUpdate()` and `RenderCrispUiNow()`, rendering ONLY the active station's world-space `TextMeshPro` labels when `ditherEnabled && _screen == ShellScreen.Playing` (disabled on `Title`, `Paused`, `Ended`, and `GuillotineChoice` so zero cross-station or modal bleed occurs).
  - `CrispUiOverlayCamera` (`Layer 5`, orthographic, `depth = -10`) draws the slim perimeter HUD into the shared `_uiOverlayRT` using `CameraClearFlags.Depth` when `_worldTextCamera` is active and `CameraClearFlags.SolidColor` (transparent clear) otherwise.
  - Shared runtime TMP SDF material presets (`_worldPlaqueTmpMat`: `ID_FaceDilate = 0.08`, `ID_OutlineWidth = 0.14`, `ID_OutlineColor = BunkerVoid`, `OUTLINE_ON`; `_worldPaperInkTmpMat`: `ID_FaceDilate = 0.09`, `ID_OutlineWidth = 0.0`, no outline) batch cleanly via `fontSharedMaterial` without modifying stock font assets.

### Becomes 3D (Tactile Physical Mass & Dynamic Shadow)
- **3-Station Wrap-Around Print Bunker shell**: expanded iron walls, structural ribs, brass conduits, pneumatic chutes, and oak workbenches lit by per-station chiaroscuro spots.
- **Linotype Press cabinet, 5 vertical 12-slot cylinders, gear lever, clamps, throw arm, and early dispatch plunger**: articulated pivots casting dynamic shadows across the tray.
- **Sliding Guillotine Hand-Rest frame, angled steel blade, Molten Lead Crucible, Die Rack, Prosthetic Molds, Stump Anvil, and Pneumatic Stamp Canisters**.

## Heat-Driven Tungsten Lighting & Unified Post-Stack

1. **Heat-Driven Atmosphere (`effectiveHeat01 = clamp01(CurrentJamChance)`, `0` on `Title`)**:
   - Drives `BunkerDitherRendererFeature.HeatLevel` and `ProceduralBunkerAudio.SetConduitHeatHum(effectiveHeat01)`.
   - `0.00..0.18`: calm steady `#E09F3E` tungsten cone.
   - `0.34..0.55`: damped overhead lamp-shade swing on pulls + heightened molten crucible ember glow.
   - `0.55..0.86`: filament flicker (`#F4C16E` dips) + pulsing under-chassis `CensorRed (#C1121F)` rim light.
2. **Global Volume (`DeadpressGlobalVolume.asset`) & Linear HDR URP (`DeadpressURP.asset`)**:
   - ACES tonemapping, subtle bloom on filaments/molten lead/alarms, tight contrast, soft shadows.
3. **Pixel Snap, Bayer Dither & Crisp Overlay Composite (`BunkerDitherRendererFeature` + `Deadpress/BunkerPost`)**:
   - Runs at `RenderPassEvent.AfterRenderingPostProcessing` on `Main Camera` (`Layer 5` and `Layer 30` excluded).
   - Quantizes the 3D scene to `640x360` with 4x4 Bayer ordered dithering, 5-bit shadow-weighted quantization, subtle scanlines, grain, vignette, heat-driven `BloodInk`/`CensorRed` outer tension, and `RedFlash` chop shocks.
   - Composites `_uiOverlayRT` (rendered by Layer-30 `CrispWorldTextOverlayCamera` + Layer-5 `CrispUiOverlayCamera` with `CrispUiOverlayPremultiplied = true`) at native resolution after all dither/scanline/grain stages.
   - Un-premultiplies `TMP_SDF` and `UI/Default` alpha edges before blending `uiFinal = lerp(uiGamma, uiQuantized, 0.45)` so 1px diagonal/curved SDF strokes remain smooth while staying anchored to the palette and `_RedFlash` tint.
   - Toggling `BunkerDitherRendererFeature.EffectEnabled` off for A/B checks disables both overlay cameras and restores `Layer 5` and `Layer 30` rendering on `Main Camera` so world labels and HUD remain visible and interactive.
