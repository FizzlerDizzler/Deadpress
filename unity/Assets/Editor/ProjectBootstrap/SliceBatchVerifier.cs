using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Deadpress.Core;
using Deadpress.Presentation;
using Deadpress.Rendering;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ProjectBootstrap
{
    public static class SliceBatchVerifier
    {
        private const string ScenePath = "Assets/Deadpress/Scenes/PrintBunkerSlice.unity";
        private const string RendererAssetPath = "Assets/Deadpress/Settings/DeadpressRenderer.asset";
        private const string DefaultCaptureDir = @"C:\Users\nated\.gemini\antigravity-cli\brain\33a5836f-06df-48aa-b3f6-3dc414c01958";
        private const string WindowsBuildExePath = @"C:\Users\nated\.gemini\antigravity-cli\scratch\Deadpress\unity\Builds\Windows\Deadpress.exe";

        private const int UiLayer = 5;
        private const int WorldTextLayer = BunkerShellHUD.CrispWorldTextLayer;
        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;
        private const float MinVolumePixelDelta = 0.005f;
        private const float MinHeatPixelDelta = 0.002f;
        private const float HighHeatSample = 0.79f;
        private const float SteadyHeatAnimClock = 0.245f;

        public static void CaptureAndAudit()
        {
            RenderTexture rt = null;
            RenderTexture uiOverrideRt = null;
            RenderTexture worldTextOverrideRt = null;
            Texture2D texOn = null;
            Texture2D texOff = null;
            Texture2D texVolOff = null;
            Texture2D texDitherOff = null;
            Texture2D texHeatCold = null;
            Texture2D texHeatHot = null;
            bool ok = true;

            try
            {
                string captureDir = GetArgValue("-dpCaptureDir");
                if (string.IsNullOrEmpty(captureDir))
                {
                    captureDir = DefaultCaptureDir;
                }
                string capturePrefix = GetArgValue("-dpCapturePrefix");
                if (string.IsNullOrEmpty(capturePrefix))
                {
                    capturePrefix = "v5_";
                }
                Directory.CreateDirectory(captureDir);

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid())
                {
                    Debug.LogError("[SliceBatchVerifier] Failed to open scene: " + ScenePath);
                    EditorApplication.Exit(1);
                    return;
                }

                BunkerSceneDriver driver = UnityEngine.Object.FindObjectOfType<BunkerSceneDriver>();
                if (driver == null)
                {
                    Debug.LogError("[SliceBatchVerifier] Missing BunkerSceneDriver in scene.");
                    EditorApplication.Exit(1);
                    return;
                }

                InvokePrivateMethod(driver, "InitializeIfNeeded");
                if (driver.Hud != null && driver.Hud.SafeArea != null)
                {
                    driver.Hud.SafeArea.ApplySafeRect(new Rect(0f, 0f, Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height)));
                }

                Camera cam = Camera.main;
                if (cam == null)
                {
                    cam = UnityEngine.Object.FindObjectOfType<Camera>();
                }
                if (cam == null)
                {
                    Debug.LogError("[SliceBatchVerifier] Missing Main Camera in scene.");
                    EditorApplication.Exit(1);
                    return;
                }

                Debug.Log("[SliceBatchVerifier] EDITOR_SCREEN=" + Screen.width + "x" + Screen.height
                    + " CAPTURE_SIZE=" + CaptureWidth + "x" + CaptureHeight);

                Volume volume = UnityEngine.Object.FindObjectOfType<Volume>();
                UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();

                // Audit a1: DeadpressRenderer.asset serialized BunkerDitherRendererFeature.postShader
                ok &= AuditRendererFeatureShader();

                // Audit a2: URP asset with HDR enabled
                UniversalRenderPipelineAsset urpAsset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
                if (urpAsset == null)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): GraphicsSettings.defaultRenderPipeline is not UniversalRenderPipelineAsset.");
                    ok = false;
                }
                else if (!urpAsset.supportsHDR)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): URP asset supportsHDR is false.");
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (a): URP=" + urpAsset.name + " supportsHDR=True");
                }

                // Audit a3: Main Camera post-processing enabled & excludes Layer 5 and Layer 30 when effect enabled
                if (camData == null || !camData.renderPostProcessing)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Main Camera UniversalAdditionalCameraData.renderPostProcessing is false or missing.");
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (a): Main Camera renderPostProcessing=True");
                }

                bool effectOn = BunkerDitherRendererFeature.EffectEnabled;
                bool excludesUi = (cam.cullingMask & (1 << UiLayer)) == 0;
                bool excludesWorldText = (cam.cullingMask & (1 << WorldTextLayer)) == 0;
                if (effectOn && (!excludesUi || !excludesWorldText))
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Main Camera cullingMask must exclude Layer 5 and Layer 30 when EffectEnabled=True (mask="
                        + cam.cullingMask + " excludesL5=" + excludesUi + " excludesL30=" + excludesWorldText + ").");
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (a): Main Camera cullingMask=" + cam.cullingMask
                        + " effectEnabled=" + effectOn
                        + " excludesL5=" + excludesUi
                        + " excludesL30=" + excludesWorldText);
                }

                if (driver.Hud == null || driver.Hud.WorldTextCamera == null || driver.Hud.UiOverlayCamera == null)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Missing WorldTextCamera or UiOverlayCamera.");
                    ok = false;
                }
                else
                {
                    Camera wCam = driver.Hud.WorldTextCamera;
                    Camera uCam = driver.Hud.UiOverlayCamera;
                    UniversalAdditionalCameraData wData = wCam.GetComponent<UniversalAdditionalCameraData>();
                    UniversalAdditionalCameraData uData = uCam.GetComponent<UniversalAdditionalCameraData>();
                    bool worldBaseOk = wData != null && wData.renderType == CameraRenderType.Base && wCam.targetTexture != null;
                    bool uiBaseOk = uData != null && uData.renderType == CameraRenderType.Base && uCam.targetTexture != null;
                    bool separateRts = !ReferenceEquals(wCam.targetTexture, uCam.targetTexture);
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (a): WorldTextCamera=" + wCam.name
                        + " rt=" + (wCam.targetTexture != null ? wCam.targetTexture.name : "null")
                        + " renderType=" + (wData != null ? wData.renderType.ToString() : "null")
                        + " UiOverlayCamera=" + uCam.name
                        + " rt=" + (uCam.targetTexture != null ? uCam.targetTexture.name : "null")
                        + " renderType=" + (uData != null ? uData.renderType.ToString() : "null")
                        + " separateRts=" + separateRts);
                    if (!worldBaseOk || !uiBaseOk || !separateRts)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): WorldTextCamera and UiOverlayCamera must be separate CameraRenderType.Base cameras with distinct RenderTextures.");
                        ok = false;
                    }
                }

                // Audit a4: Global Volume + 6 active overrides
                if (volume == null || !volume.isGlobal || volume.sharedProfile == null)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Missing Global Volume or sharedProfile.");
                    ok = false;
                }
                else
                {
                    ok &= CheckOverrideActive<Tonemapping>(volume.sharedProfile, "Tonemapping");
                    ok &= CheckOverrideActive<Bloom>(volume.sharedProfile, "Bloom");
                    ok &= CheckOverrideActive<ColorAdjustments>(volume.sharedProfile, "ColorAdjustments");
                    ok &= CheckOverrideActive<Vignette>(volume.sharedProfile, "Vignette");
                    ok &= CheckOverrideActive<FilmGrain>(volume.sharedProfile, "FilmGrain");
                    ok &= CheckOverrideActive<ChromaticAberration>(volume.sharedProfile, "ChromaticAberration");
                }

                // Audit b: Zero renderers using Default-Material or null material/shader
                Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
                int badMaterialCount = 0;
                HashSet<Material> uniqueMaterials = new HashSet<Material>();
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;
                    Material[] mats = r.sharedMaterials;
                    if (mats == null || mats.Length == 0)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (b): Renderer has no materials: " + r.gameObject.name);
                        badMaterialCount += 1;
                        continue;
                    }
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null)
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (b): Null material on " + r.gameObject.name);
                            badMaterialCount += 1;
                        }
                        else if (mat.shader == null)
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (b): Null shader on " + r.gameObject.name + " / " + mat.name);
                            badMaterialCount += 1;
                        }
                        else if (mat.name.StartsWith("Default-Material", StringComparison.OrdinalIgnoreCase))
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (b): Default-Material on " + r.gameObject.name);
                            badMaterialCount += 1;
                        }
                        else
                        {
                            uniqueMaterials.Add(mat);
                        }
                    }
                }
                if (badMaterialCount > 0)
                {
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (b): Renderers=" + renderers.Length
                        + " UniqueMaterials=" + uniqueMaterials.Count
                        + " BadMaterials=0");
                }

                // Audit c: Spatial overhaul metrics + Sculpted 3D Hands (34 meshes when all 10 digits intact)
                LinotypeTabletopRig rig = driver.Rig;
                if (rig == null)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): Missing LinotypeTabletopRig.");
                    ok = false;
                }
                else
                {
                    int handPlanes = rig.WoodcutHandPlaneCount;
                    int sculptedMeshes = rig.SculptedHandMeshCount;
                    int shadowMeshes = rig.ShadowCastingHandPlaneCount;
                    int proofPlates = rig.ProofPlateCount;
                    int totalColliders = rig.GetInteractableColliderCount();
                    int centerColliders = rig.GetInteractableColliderCount(BunkerStation.CenterPress);
                    int leftColliders = rig.GetInteractableColliderCount(BunkerStation.LeftCrucible);
                    int rightColliders = rig.GetInteractableColliderCount(BunkerStation.RightDumbwaiter);
                    int rearColliders = rig.GetInteractableColliderCount(BunkerStation.RearBreakerPanel);

                    Debug.Log("[SliceBatchVerifier] SPATIAL_METRICS HandParts=" + handPlanes
                        + " SculptedHandMeshCount=" + sculptedMeshes
                        + " ShadowCastingHandMeshes=" + shadowMeshes
                        + " ProofPlates=" + proofPlates
                        + " TotalColliders=" + totalColliders
                        + " Center=" + centerColliders
                        + " Left=" + leftColliders
                        + " Right=" + rightColliders
                        + " Rear=" + rearColliders);

                    if (sculptedMeshes < 32)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): SculptedHandMeshCount=" + sculptedMeshes + " expected >=32.");
                        ok = false;
                    }
                    else
                    {
                        Debug.Log("[SliceBatchVerifier] AUDIT OK (c): SculptedHandMeshCount=" + sculptedMeshes + " (all 10 digits intact).");
                    }

                    if (shadowMeshes < 32)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): ShadowCastingHandMeshes=" + shadowMeshes + " expected >=32.");
                        ok = false;
                    }

                    // Audit c1b: In-House 3D Forge Catalog + Default-Material zero check
                    Deadpress.ArtAudio.ForgeAssetCatalog catalog = Deadpress.ArtAudio.ForgeAssetCatalog.LoadDefault();
                    if (catalog == null)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c1b): ForgeAssetCatalog.asset missing from Resources.");
                        ok = false;
                    }
                    else
                    {
                        Debug.Log("[SliceBatchVerifier] FORGE_AUDIT HasForgeCatalog=True ForgeMaterials=" + catalog.MaterialCount + " ForgePrefabs=" + catalog.PrefabCount);
                        if (catalog.MaterialCount < 16 || catalog.PrefabCount < 52)
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c1b): Expected >=16 materials and >=52 prefabs.");
                            ok = false;
                        }
                    }
                    if (proofPlates != 15)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): ProofPlateCount=" + proofPlates + " expected 15.");
                        ok = false;
                    }
                    if (totalColliders < 52 || centerColliders < 18 || leftColliders < 24 || rightColliders < 10 || rearColliders < 4)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): Interactable collider counts below threshold.");
                        ok = false;
                    }
                    else
                    {
                        Debug.Log("[SliceBatchVerifier] AUDIT OK (c): 4-station interactable counts passed.");
                    }

                    // Audit c2: World-space TextMeshPro typography audit (including inactive)
                    ok &= AuditWorldTextMeshPro(rig);

                    // Audit c3: PressLineHitFxController ObjectPool reuse audit
                    ok &= AuditLineHitFxPooling(driver, rig);
                }

                // Setup render targets (sRGB so linear URP output encodes cleanly to PNG)
                rt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.antiAliasing = 1;
                rt.filterMode = FilterMode.Point;
                rt.Create();

                uiOverrideRt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
                uiOverrideRt.name = "RT_CrispUiOverlay_Capture";
                uiOverrideRt.filterMode = FilterMode.Bilinear;
                uiOverrideRt.useMipMap = false;
                uiOverrideRt.autoGenerateMips = false;
                uiOverrideRt.Create();

                worldTextOverrideRt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
                worldTextOverrideRt.name = "RT_CrispWorldTextOverlay_Capture";
                worldTextOverrideRt.filterMode = FilterMode.Bilinear;
                worldTextOverrideRt.useMipMap = false;
                worldTextOverrideRt.autoGenerateMips = false;
                worldTextOverrideRt.Create();

                cam.targetTexture = rt;
                cam.aspect = CaptureWidth / (float)CaptureHeight;

                // Ensure fresh title screen state (3 Shift Loadouts)
                ResetPostFxStatics();
                BunkerDitherRendererFeature.EffectEnabled = true;
                if (volume != null) volume.enabled = true;
                if (driver.Hud != null) driver.Hud.SyncOverlayCameraMode(true);
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                }

                // Capture 10: Title
                texOn = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 2);
                string pTitle = Path.Combine(captureDir, capturePrefix + "10_title.png");
                File.WriteAllBytes(pTitle, texOn.EncodeToPNG());
                Debug.Log("[SliceBatchVerifier] SAVED " + pTitle + " (" + new FileInfo(pTitle).Length + " bytes)");

                // Audit d: Volume + Dither ON vs OFF pixel delta
                if (volume != null) volume.enabled = false;
                BunkerDitherRendererFeature.EffectEnabled = false;
                if (driver.Hud != null) driver.Hud.SyncOverlayCameraMode(false);
                texOff = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 2);
                float combinedDelta = ComputeMeanAbsRgbDelta(texOn, texOff);

                if (volume != null) volume.enabled = false;
                BunkerDitherRendererFeature.EffectEnabled = true;
                if (driver.Hud != null) driver.Hud.SyncOverlayCameraMode(true);
                texVolOff = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 1);
                float volumeOnlyDelta = ComputeMeanAbsRgbDelta(texOn, texVolOff);

                if (volume != null) volume.enabled = true;
                BunkerDitherRendererFeature.EffectEnabled = false;
                if (driver.Hud != null) driver.Hud.SyncOverlayCameraMode(false);
                texDitherOff = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 1);
                float ditherOnlyDelta = ComputeMeanAbsRgbDelta(texOn, texDitherOff);

                // Restore full post stack
                if (volume != null) volume.enabled = true;
                BunkerDitherRendererFeature.EffectEnabled = true;
                if (driver.Hud != null) driver.Hud.SyncOverlayCameraMode(true);

                Debug.Log("[SliceBatchVerifier] PIXEL_DELTA_COMBINED=" + combinedDelta.ToString("F6")
                    + " PIXEL_DELTA_VOLUME_ONLY=" + volumeOnlyDelta.ToString("F6")
                    + " PIXEL_DELTA_DITHER_ONLY=" + ditherOnlyDelta.ToString("F6"));

                if (combinedDelta <= MinVolumePixelDelta)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (d): Combined ON/OFF delta "
                        + combinedDelta.ToString("F6") + " <= " + MinVolumePixelDelta.ToString("F6"));
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (d): Combined pixel delta=" + combinedDelta.ToString("F6"));
                }

                // Capture 1: CenterPress populated (v4_01_center_press.png)
                ResetPostFxStatics();
                SetupCenterPressShowcaseState(driver);
                driver.SnapToStation(BunkerStation.CenterPress, true);
                driver.ForceSyncVisuals();
                SyncGuillotineLightImmediate(rig);
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                    StepHandsAndGuillotine(rig, 16);
                }
                texHeatCold = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 2);
                string pCenter = Path.Combine(captureDir, capturePrefix + "01_center_press.png");
                File.WriteAllBytes(pCenter, texHeatCold.EncodeToPNG());
                Debug.Log("[SliceBatchVerifier] SAVED " + pCenter + " (" + new FileInfo(pCenter).Length + " bytes)");

                // Audit e: HeatLevel 0.0f vs 0.79f pixel delta (same CenterPress framing)
                BunkerDitherRendererFeature.HeatLevel = HighHeatSample;
                if (rig != null)
                {
                    rig.SetHeatLevel(HighHeatSample);
                    StepRigAtmosphere(rig, HighHeatSample, SteadyHeatAnimClock, 24);
                }
                texHeatHot = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 1);
                float heatDelta = ComputeMeanAbsRgbDelta(texHeatCold, texHeatHot);
                Debug.Log("[SliceBatchVerifier] PIXEL_DELTA_HEAT=" + heatDelta.ToString("F6")
                    + " (0.00 vs " + HighHeatSample.ToString("F2") + ")");

                if (heatDelta <= MinHeatPixelDelta)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (e): HeatLevel delta "
                        + heatDelta.ToString("F6") + " <= " + MinHeatPixelDelta.ToString("F6"));
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (e): HeatLevel delta=" + heatDelta.ToString("F6"));
                }

                // Capture 9: Glyph contact sheet (v4_09_glyph_contact_sheet.png)
                ResetPostFxStatics();
                driver.StartRunImmediate(11u);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                driver.SnapToStation(BunkerStation.CenterPress, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                    StepHandsAndGuillotine(rig, 16);
                    ApplyGlyphContactSheet(rig);
                }
                string pGlyphs = Path.Combine(captureDir, capturePrefix + "09_glyph_contact_sheet.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pGlyphs);

                // Capture 6: Active Tier 2 line hits (v4_06_line_hit_tier2.png)
                ResetPostFxStatics();
                driver.StartRunImmediate(19u);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                driver.SnapToStation(BunkerStation.CenterPress, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0.11f);
                    StepRigAtmosphere(rig, 0.11f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                    StepHandsAndGuillotine(rig, 16);
                    ApplyTier2GridAndTriggerFx(rig);
                }
                string pTier2 = Path.Combine(captureDir, capturePrefix + "06_line_hit_tier2.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pTier2);

                // Capture 7: Active Tier 4 Masthead15 / 8+ eruption + perimeter lens splatter (v4_07_line_hit_tier4_splatter.png)
                ResetPostFxStatics();
                driver.StartRunImmediate(29u);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                driver.SnapToStation(BunkerStation.CenterPress, true);
                driver.ForceSyncVisuals();
                BunkerDitherRendererFeature.HeatLevel = 0.48f;
                if (rig != null)
                {
                    rig.SetHeatLevel(0.48f);
                    StepRigAtmosphere(rig, 0.48f, SteadyHeatAnimClock, 20);
                    StepMechanicalControls(rig, 16);
                    StepHandsAndGuillotine(rig, 16);
                    ApplyTier4GridAndTriggerFx(driver, rig);
                }
                string pTier4 = Path.Combine(captureDir, capturePrefix + "07_line_hit_tier4_splatter.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pTier4);

                // Capture 2: LeftCrucible populated (v4_02_left_crucible.png)
                ResetPostFxStatics();
                SetupPopulatedCrucibleState(driver);
                driver.SnapToStation(BunkerStation.LeftCrucible, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0.20f);
                    StepRigAtmosphere(rig, 0.20f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                    if (rig.LineHitFx != null) rig.LineHitFx.ResetAllFx();
                }
                string pCrucible = Path.Combine(captureDir, capturePrefix + "02_left_crucible.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pCrucible);

                // Capture 3: RightDumbwaiter live state (v4_03_right_dumbwaiter.png)
                ResetPostFxStatics();
                SetupPopulatedDumbwaiterState(driver);
                driver.SnapToStation(BunkerStation.RightDumbwaiter, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                }
                string pDumbwaiter = Path.Combine(captureDir, capturePrefix + "03_right_dumbwaiter.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pDumbwaiter);

                // Capture 5: DispatchBoard 3-lane pneumatic manifold on RightDumbwaiter (v4_05_dispatch_board.png)
                ResetPostFxStatics();
                SetupDispatchBoardState(driver);
                driver.SnapToStation(BunkerStation.RightDumbwaiter, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 48);
                }
                string pDispatch = Path.Combine(captureDir, capturePrefix + "05_dispatch_board.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pDispatch);

                // Capture 4: Station 4 RearBreakerPanel (v4_04_rear_breaker_panel.png)
                ResetPostFxStatics();
                SetupRearBreakerState(driver);
                driver.SnapToStation(BunkerStation.RearBreakerPanel, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0.11f);
                    StepRigAtmosphere(rig, 0.11f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 32);
                }
                string pRear = Path.Combine(captureDir, capturePrefix + "04_rear_breaker_panel.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pRear);

                // Capture 8: GuillotineChoice sculpted hands close-up with stump + all 3 prosthetics (v4_08_guillotine_hands.png)
                ResetPostFxStatics();
                SetupGuillotineShowcaseState(driver, rig);
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 24);
                    SyncGuillotineLightImmediate(rig);
                    StepHandsAndGuillotine(rig, 48);
                }
                string pGuil = Path.Combine(captureDir, capturePrefix + "08_guillotine_hands.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pGuil);

                cam.targetTexture = null;
                RenderTexture.active = null;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;
                BunkerDitherRendererFeature.CrispUiOverlayTexture = null;
                ResetPostFxStatics();

                Debug.Log("[SliceBatchVerifier] AUDIT_RESULT: " + (ok ? "PASS" : "FAIL")
                    + " Renderers=" + renderers.Length
                    + " UniqueMaterials=" + uniqueMaterials.Count
                    + " CombinedDelta=" + combinedDelta.ToString("F6")
                    + " HeatDelta=" + heatDelta.ToString("F6"));

                EditorApplication.Exit(ok ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
            finally
            {
                RenderTexture.active = null;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;
                BunkerDitherRendererFeature.CrispUiOverlayTexture = null;
                ResetPostFxStatics();
                if (texOn != null) UnityEngine.Object.DestroyImmediate(texOn);
                if (texOff != null) UnityEngine.Object.DestroyImmediate(texOff);
                if (texVolOff != null) UnityEngine.Object.DestroyImmediate(texVolOff);
                if (texDitherOff != null) UnityEngine.Object.DestroyImmediate(texDitherOff);
                if (texHeatCold != null) UnityEngine.Object.DestroyImmediate(texHeatCold);
                if (texHeatHot != null) UnityEngine.Object.DestroyImmediate(texHeatHot);
                if (worldTextOverrideRt != null)
                {
                    worldTextOverrideRt.Release();
                    UnityEngine.Object.DestroyImmediate(worldTextOverrideRt);
                }
                if (uiOverrideRt != null)
                {
                    uiOverrideRt.Release();
                    UnityEngine.Object.DestroyImmediate(uiOverrideRt);
                }
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }

        public static void BuildWindowsStandalone()
        {
            try
            {
                string outDir = Path.GetDirectoryName(WindowsBuildExePath);
                if (!string.IsNullOrEmpty(outDir))
                {
                    Directory.CreateDirectory(outDir);
                }

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = WindowsBuildExePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                Debug.Log("[SliceBatchVerifier] WIN_BUILD result=" + summary.result
                    + " totalErrors=" + summary.totalErrors
                    + " totalWarnings=" + summary.totalWarnings
                    + " totalSize=" + summary.totalSize
                    + " totalTimeSec=" + summary.totalTime.TotalSeconds.ToString("F1"));

                if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0 || !File.Exists(WindowsBuildExePath))
                {
                    Debug.LogError("[SliceBatchVerifier] Windows standalone build FAILED.");
                    EditorApplication.Exit(1);
                    return;
                }

                long exeBytes = new FileInfo(WindowsBuildExePath).Length;
                Debug.Log("[SliceBatchVerifier] WIN_BUILD_EXE=" + WindowsBuildExePath + " BYTES=" + exeBytes);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void ResetPostFxStatics()
        {
            BunkerDitherRendererFeature.RedFlash = 0f;
            BunkerDitherRendererFeature.HeatLevel = 0f;
            BunkerDitherRendererFeature.InkSplatterIntensity = 0f;
            BunkerDitherRendererFeature.InkSplatterSeed = 0f;
            BunkerDitherRendererFeature.AmberBurstFlash = 0f;
        }

        private static bool AuditRendererFeatureShader()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(RendererAssetPath);
            if (assets == null || assets.Length == 0)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Could not load assets at " + RendererAssetPath);
                return false;
            }

            BunkerDitherRendererFeature feature = null;
            for (int i = 0; i < assets.Length; i++)
            {
                feature = assets[i] as BunkerDitherRendererFeature;
                if (feature != null) break;
            }

            if (feature == null)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Missing BunkerDitherRendererFeature in " + RendererAssetPath);
                return false;
            }

            SerializedObject so = new SerializedObject(feature);
            SerializedProperty shaderProp = so.FindProperty("postShader");
            Shader serializedShader = shaderProp != null ? shaderProp.objectReferenceValue as Shader : null;

            if (serializedShader == null)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Serialized BunkerDitherRendererFeature.postShader is null.");
                return false;
            }
            if (!string.Equals(serializedShader.name, "Deadpress/BunkerPost", StringComparison.Ordinal))
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Serialized postShader name=" + serializedShader.name + " expected Deadpress/BunkerPost.");
                return false;
            }

            Debug.Log("[SliceBatchVerifier] AUDIT OK (a): DeadpressRenderer BunkerDitherRendererFeature.postShader=" + serializedShader.name);
            return true;
        }

        private static bool CheckOverrideActive<T>(VolumeProfile profile, string label) where T : VolumeComponent
        {
            T comp;
            if (!profile.TryGet<T>(out comp) || comp == null || !comp.active)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): Missing or inactive Volume override " + label);
                return false;
            }
            Debug.Log("[SliceBatchVerifier] AUDIT OK (a): Override " + label + " active=True");
            return true;
        }

        private static bool AuditWorldTextMeshPro(LinotypeTabletopRig rig)
        {
            TextMeshPro[] labels = rig.GetComponentsInChildren<TextMeshPro>(true);
            int total = labels != null ? labels.Length : 0;
            int layer30Ok = 0;
            int autoSizeOff = 0;
            int fontScaleOk = 0;
            float firstScale = -1f;
            bool allSameScale = true;
            bool ok = total > 0;

            if (total == 0)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c2): Zero TextMeshPro labels found under driver.Rig.");
            }
            else
            {
                for (int i = 0; i < total; i++)
                {
                    TextMeshPro tmp = labels[i];
                    if (tmp == null)
                    {
                        ok = false;
                        continue;
                    }

                    if (tmp.gameObject.layer == WorldTextLayer)
                    {
                        layer30Ok += 1;
                    }
                    else
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c2): TextMeshPro '" + tmp.gameObject.name
                            + "' is on Layer " + tmp.gameObject.layer + ", expected " + WorldTextLayer + ".");
                        ok = false;
                    }

                    if (!tmp.enableAutoSizing)
                    {
                        autoSizeOff += 1;
                    }
                    else
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c2): TextMeshPro '" + tmp.gameObject.name
                            + "' has enableAutoSizing=True.");
                        ok = false;
                    }

                    float scale = tmp.font != null ? tmp.font.faceInfo.scale : -1f;
                    if (firstScale < 0f && tmp.font != null)
                    {
                        firstScale = scale;
                    }
                    else if (tmp.font != null && !Mathf.Approximately(firstScale, scale))
                    {
                        allSameScale = false;
                    }

                    if (tmp.font != null && Mathf.Approximately(scale, 1f))
                    {
                        fontScaleOk += 1;
                    }
                    else
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c2): TextMeshPro '" + tmp.gameObject.name
                            + "' has invalid font or scale=" + scale.ToString("F3") + ".");
                        ok = false;
                    }
                }
            }

            string scaleSummary = allSameScale && firstScale >= 0f
                ? firstScale.ToString("F3")
                : ("mixed(" + fontScaleOk + "/" + total + "_ok)");

            Debug.Log("[SliceBatchVerifier] TMP_WORLD_COUNT=" + total
                + " TMP_LAYER30_OK=" + layer30Ok + "/" + total
                + " TMP_AUTOSIZE_OFF=" + autoSizeOff + "/" + total
                + " TMP_FONT_SCALE=" + scaleSummary);

            if (ok)
            {
                Debug.Log("[SliceBatchVerifier] AUDIT OK (c2): All world-space TextMeshPro labels passed Layer 30 / AutoSize / FontScale checks.");
            }
            return ok;
        }

        private static bool AuditLineHitFxPooling(BunkerSceneDriver driver, LinotypeTabletopRig rig)
        {
            PressLineHitFxController fx = rig.LineHitFx;
            if (fx == null)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c3): Missing PressLineHitFxController.");
                return false;
            }

            fx.ResetAllFx();
            int initialCreated = fx.InkPoolTotalCreated;
            int minActiveBeamsDuringTest = int.MaxValue;
            int maxDecalsSeen = 0;

            GridCoord[] rowCells =
            {
                new GridCoord(0, 1), new GridCoord(1, 1), new GridCoord(2, 1), new GridCoord(3, 1), new GridCoord(4, 1)
            };
            Vector3[] rowCenters = new Vector3[rowCells.Length];
            for (int i = 0; i < rowCells.Length; i++)
            {
                rowCenters[i] = rig.GetProofPlateWorldCenter(rowCells[i].Col, rowCells[i].Row);
            }
            PatternHit sampleHit = new PatternHit(
                PatternId.Row5, "row_5", "Full Lead Line", GlyphId.Ampersand,
                rowCells, 6, 3.0f, 1.0f, 1.0f, 18, 0);

            for (int i = 0; i < 10; i++)
            {
                int tier = (i % 2 == 0) ? 2 : 4;
                fx.TriggerPatternHitFx(sampleHit, rowCenters, 0, tier, rig.AddShake, rig.AddLampSwingImpulse);
                driver.ForceTriggerComboFxForTest(tier);
                if (fx.ActiveBeamCount < minActiveBeamsDuringTest) minActiveBeamsDuringTest = fx.ActiveBeamCount;
                if (fx.ActiveDecalCount > maxDecalsSeen) maxDecalsSeen = fx.ActiveDecalCount;
                fx.ResetAllFx();
            }

            int afterCreated = fx.InkPoolTotalCreated;
            bool ok = afterCreated == initialCreated && minActiveBeamsDuringTest > 0 && initialCreated >= 60;
            Debug.Log("[SliceBatchVerifier] FX_POOL_AUDIT initialCreated=" + initialCreated
                + " afterCreated=" + afterCreated
                + " minActiveBeams=" + minActiveBeamsDuringTest
                + " maxDecals=" + maxDecalsSeen
                + " ambientDust=" + fx.AmbientDustParticleCount);

            if (!ok)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c3): Pooling invariant failed (initial="
                    + initialCreated + " after=" + afterCreated + " minActiveBeams=" + minActiveBeamsDuringTest + ").");
            }
            else
            {
                Debug.Log("[SliceBatchVerifier] AUDIT OK (c3): PressLineHitFxController pooled cleanly across 10 blasts (0 extra allocations).");
            }

            ResetPostFxStatics();
            return ok;
        }

        private static void SetupCenterPressShowcaseState(BunkerSceneDriver driver)
        {
            driver.StartRunImmediate(3u);
            driver.Controller.SelectCycleMode(CycleMode.FullPress);

            List<SundryDef> sundries = GetPrivateField<List<SundryDef>>(driver.Controller, "_ownedSundries");
            if (sundries != null)
            {
                sundries.Clear();
                sundries.Add(CampaignCatalog.GetSundry(SundryId.KeroseneFlask));
                sundries.Add(CampaignCatalog.GetSundry(SundryId.BoneBurnisher));
                sundries.Add(CampaignCatalog.GetSundry(SundryId.BenzineRag));
            }

            List<LivingSlugInstance> slugs = GetPrivateField<List<LivingSlugInstance>>(driver.Controller, "_activeSlugs");
            if (slugs != null)
            {
                slugs.Clear();
                LivingSlugDef def = CampaignCatalog.GetLivingSlug(LivingSlugId.Proofreader);
                slugs.Add(new LivingSlugInstance(
                    def.Id, def.Key, def.Name, def.Description, 1, 2, 3, "MARGIN THIN. SET CENTER LEAD."));
            }

            SetPrivateField(driver.Controller, "_lastTickerLine", "PROOFREADER: MARGIN THIN. SET CENTER LEAD.");
        }

        private static void ApplyGlyphContactSheet(LinotypeTabletopRig rig)
        {
            GlyphId[] sheet =
            {
                // Col 0..4, flattened col * Rows + row
                GlyphId.Fleuron,      GlyphId.WireBolt,      GlyphId.Fleuron,
                GlyphId.SectionMark,  GlyphId.Manicule,      GlyphId.SectionMark,
                GlyphId.Ampersand,    GlyphId.Sunburst,      GlyphId.Ampersand,
                GlyphId.Dagger,       GlyphId.Asterism,      GlyphId.Dagger,
                GlyphId.DoubleDagger, GlyphId.RedactedBar,   GlyphId.DoubleDagger
            };
            bool[] dieMask =
            {
                false, false, true,
                false, false, true,
                false, false, true,
                false, false, true,
                false, false, true
            };
            InvokePrivateMethodWithArgs(rig, "ApplyGridImmediateInternal", new object[] { sheet, dieMask });
        }

        private static void ApplyTier2GridAndTriggerFx(LinotypeTabletopRig rig)
        {
            GlyphId[] grid =
            {
                GlyphId.Ampersand, GlyphId.Fleuron,     GlyphId.Ampersand,
                GlyphId.Ampersand, GlyphId.Dagger,      GlyphId.SectionMark,
                GlyphId.Ampersand, GlyphId.WireBolt,    GlyphId.Ampersand,
                GlyphId.Ampersand, GlyphId.Sunburst,    GlyphId.Dagger,
                GlyphId.Ampersand, GlyphId.SectionMark, GlyphId.Fleuron
            };
            bool[] dieMask = new bool[PressConstants.CellCount];
            dieMask[2 * 3 + 0] = true;
            dieMask[4 * 3 + 0] = true;
            InvokePrivateMethodWithArgs(rig, "ApplyGridImmediateInternal", new object[] { grid, dieMask });

            PressLineHitFxController fx = rig.LineHitFx;
            if (fx == null) return;
            fx.ResetAllFx();

            // Hit 1: Row 0, cols 0..3 (Row4)
            TriggerHit(rig, fx, PatternId.Row4, "row_4", "Four-Col Lead", GlyphId.Ampersand,
                new[] { new GridCoord(0, 0), new GridCoord(1, 0), new GridCoord(2, 0), new GridCoord(3, 0) }, 36, 0, 2);
            // Hit 2: Col 0..2 row 0..2 (Diag3)
            TriggerHit(rig, fx, PatternId.Diag3, "diag_3", "Cross-Set", GlyphId.Ampersand,
                new[] { new GridCoord(0, 0), new GridCoord(1, 1), new GridCoord(2, 2) }, 24, 1, 2);
            // Hit 3: Col 2 vertical (Col3)
            TriggerHit(rig, fx, PatternId.Col3, "col_3", "Column Drop", GlyphId.Dagger,
                new[] { new GridCoord(3, 0), new GridCoord(3, 1), new GridCoord(3, 2) }, 22, 2, 2);

            fx.TriggerComboEruption(2, 3, 82, 1924u, rig.AddShake, rig.AddLampSwingImpulse);
            StepLineHitFxVisuals(fx, 0.16f);
        }

        private static void ApplyTier4GridAndTriggerFx(BunkerSceneDriver driver, LinotypeTabletopRig rig)
        {
            GlyphId[] grid = new GlyphId[PressConstants.CellCount];
            for (int i = 0; i < grid.Length; i++) grid[i] = GlyphId.Sunburst;
            bool[] dieMask = new bool[PressConstants.CellCount];
            dieMask[0] = true; dieMask[7] = true; dieMask[14] = true;
            InvokePrivateMethodWithArgs(rig, "ApplyGridImmediateInternal", new object[] { grid, dieMask });

            PressLineHitFxController fx = rig.LineHitFx;
            if (fx == null) return;
            fx.ResetAllFx();

            List<GridCoord> allCells = new List<GridCoord>(15);
            for (int r = 0; r < PressConstants.Rows; r++)
            {
                for (int c = 0; c < PressConstants.Cols; c++)
                {
                    allCells.Add(new GridCoord(c, r));
                }
            }
            TriggerHit(rig, fx, PatternId.Masthead15, "masthead_15", "MASTHEAD 15", GlyphId.Sunburst,
                allCells.ToArray(), 320, 0, 4);
            TriggerHit(rig, fx, PatternId.X5, "x_5", "Cross Press", GlyphId.Sunburst,
                new[] { new GridCoord(1, 0), new GridCoord(3, 0), new GridCoord(2, 1), new GridCoord(1, 2), new GridCoord(3, 2) }, 95, 1, 4);

            driver.ForceTriggerComboFxForTest(4);
            // Reset timeScale immediately after hit-stop triggers inside batchmode
            Time.timeScale = 1f;
            StepLineHitFxVisuals(fx, 0.16f);
        }

        private static void TriggerHit(
            LinotypeTabletopRig rig,
            PressLineHitFxController fx,
            PatternId patternId,
            string key,
            string name,
            GlyphId glyph,
            GridCoord[] coords,
            int score,
            int comboIndex,
            int tier)
        {
            Vector3[] centers = new Vector3[coords.Length];
            for (int i = 0; i < coords.Length; i++)
            {
                centers[i] = rig.GetProofPlateWorldCenter(coords[i].Col, coords[i].Row);
            }
            PatternHit hit = new PatternHit(patternId, key, name, glyph, coords, 8, 2.5f, 1.2f, 1.0f, score, comboIndex);
            fx.TriggerPatternHitFx(hit, centers, comboIndex, tier, rig.AddShake, rig.AddLampSwingImpulse);
        }

        private static void StepLineHitFxVisuals(PressLineHitFxController fx, float dt)
        {
            if (fx == null) return;
            InvokePrivateMethodWithArgs(fx, "UpdateBeams", new object[] { dt * 0.25f });
            InvokePrivateMethodWithArgs(fx, "UpdateNodes", new object[] { dt });
            InvokePrivateMethodWithArgs(fx, "UpdatePopups", new object[] { dt });
            InvokePrivateMethodWithArgs(fx, "UpdateDecals", new object[] { dt });
            ParticleSystem inkPs = GetPrivateField<ParticleSystem>(fx, "_inkParticleSystem");
            if (inkPs != null) inkPs.Simulate(0.09f, false, false);
        }

        private static void SetupPopulatedCrucibleState(BunkerSceneDriver driver)
        {
            driver.StartRunImmediate(42u);
            driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
            SetPrivateField(driver.Controller, "_brassStamps", 9);

            // Add long-named dies to unassigned rack to verify non-splitting plaques
            List<TypeDieDef> unassigned = GetPrivateField<List<TypeDieDef>>(driver.Controller, "_unassignedDies");
            if (unassigned != null)
            {
                unassigned.Clear();
                unassigned.Add(StarterCatalog.GetTypeDie("smugglers_chase"));
                unassigned.Add(StarterCatalog.GetTypeDie("pneumatic_accumulator"));
                unassigned.Add(StarterCatalog.GetTypeDie("gilded_masthead_block"));
            }

            // Graft 1 single-etched die on Column 0 so 2/2 ETCH plaque lights up
            GraftedDieSlot[,] matrix = GetPrivateField<GraftedDieSlot[,]>(driver.Controller, "_graftMatrix");
            if (matrix != null)
            {
                TypeDieDef d = StarterCatalog.GetTypeDie("brass_caliper");
                matrix[0, 0] = new GraftedDieSlot(0, 0, d.Id, d.Name, d.Archetype, d.EffectKind, d.Description);
            }

            // Sever 1 finger so STUMP ANVIL + SPLINT mold lighting are active
            driver.Controller.Hands.SeverDigit(HandSide.Left, 0, 1, 1);

            if (driver.Rig != null)
            {
                driver.Rig.SetSelectedDieAndMold("pneumatic_accumulator", ProstheticKind.IronKnuckleSplint);
            }
            SetPrivateField(driver.Controller, "_lastStatusMessage", "Crucible hot. Select mold or etch slot.");
            InvokePrivateMethod(driver.Controller, "EmitStateChanged");
        }

        private static void SetupPopulatedDumbwaiterState(BunkerSceneDriver driver)
        {
            driver.StartRunImmediate(7u);
            driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
            SetPrivateField(driver.Controller, "_brassStamps", 8);
            SetPrivateField(driver.Controller, "_editionTypeDieDefs", StarterCatalog.RollTypeDieDefsForEdition(7u, 2));
            SetPrivateField(driver.Controller, "_editionSundryDefs", CampaignCatalog.RollSundryDefsForEdition(7u, 2));
            InvokePrivateMethod(driver.Controller, "EmitStateChanged");
        }

        private static void SetupDispatchBoardState(BunkerSceneDriver driver)
        {
            driver.StartRunImmediate(17u);
            DispatchNodeOffer[] offers = CampaignCatalog.RollDispatchOffers(17u, 2, 0, 0);
            SetPrivateField(driver.Controller, "_editionNumber", 2);
            SetPrivateField(driver.Controller, "_cycleNumber", 3);
            SetPrivateField(driver.Controller, "_brassStamps", 5);
            SetPrivateField(driver.Controller, "_dispatchOffers", offers);
            SetPrivateField(driver.Controller, "_dispatchSelectionPending", true);
            SetPrivateField(driver.Controller, "_phase", RunPhase.DispatchBoard);
            SetPrivateField(driver.Controller, "_lastStatusMessage", "Edition 2 cleared! Choose Pneumatic Dispatch route.");
            InvokePrivateMethod(driver.Controller, "EmitStateChanged");
        }

        private static void SetupRearBreakerState(BunkerSceneDriver driver)
        {
            driver.StartRunImmediate(23u);
            driver.Controller.SelectCycleMode(CycleMode.FullPress);
            SetPrivateField(driver.Controller, "_editionNumber", 5);
            SetPrivateField(driver.Controller, "_breakerFusesRecovered", 3);
            driver.Controller.SlotBreakerFuse(0);
            driver.Controller.SlotBreakerFuse(1);
            InvokePrivateMethod(driver.Controller, "EmitStateChanged");
        }

        private static void SetupGuillotineShowcaseState(BunkerSceneDriver driver, LinotypeTabletopRig rig)
        {
            driver.StartRunImmediate(51u);
            driver.Controller.SelectCycleMode(CycleMode.ShortEdition);

            HandGuillotineState hands = driver.Controller.Hands;
            hands.SeverDigit(HandSide.Left, 0, 1, 1); // stays bandaged gauze stump
            hands.SeverDigit(HandSide.Left, 1, 1, 1);
            hands.ApplyProsthetic(HandSide.Left, 1, ProstheticKind.BrassThimble);
            hands.SeverDigit(HandSide.Right, 0, 2, 1);
            hands.ApplyProsthetic(HandSide.Right, 0, ProstheticKind.IronKnuckleSplint);
            hands.SeverDigit(HandSide.Right, 1, 2, 2);
            hands.ApplyProsthetic(HandSide.Right, 1, ProstheticKind.BloodNib);

            SetPrivateField(driver.Controller, "_pendingGuillotineChops", 1);
            SetPrivateField(driver.Controller, "_phase", RunPhase.GuillotineChoice);
            SetPrivateField(driver.Controller, "_lastStatusMessage", "Proof Check missed. Choose 1 intact digit for the guillotine.");
            InvokePrivateMethod(driver.Controller, "EmitStateChanged");

            driver.ForceSyncVisuals();
            if (rig != null)
            {
                SliceSnapshot guilSnap = driver.Controller.GetSnapshot();
                InteractableMarker fingerMarker = FindFingerMarker(rig, HandSide.Left, 2);
                if (fingerMarker != null)
                {
                    string hTitle;
                    string hDetail;
                    bool hAlert;
                    rig.SetHoveredMarker(fingerMarker, guilSnap, out hTitle, out hDetail, out hAlert);
                    if (driver.Hud != null)
                    {
                        driver.Hud.SetHoverTooltip(hTitle, hDetail, hAlert);
                    }
                    Debug.Log("[SliceBatchVerifier] GUILLOTINE_SHOWCASE hover='" + hTitle + "' severed=" + guilSnap.TotalSeveredDigits);
                }
            }
        }

        private static void ForceHudRefresh(BunkerSceneDriver driver)
        {
            Canvas.ForceUpdateCanvases();
            if (driver != null && driver.Hud != null && driver.Hud.CanvasComponent != null)
            {
                TMP_Text[] texts = driver.Hud.CanvasComponent.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null)
                    {
                        texts[i].ForceMeshUpdate(true, true);
                    }
                }
            }
            if (driver != null && driver.Rig != null)
            {
                TextMeshPro[] worldTexts = driver.Rig.GetComponentsInChildren<TextMeshPro>(true);
                for (int i = 0; i < worldTexts.Length; i++)
                {
                    if (worldTexts[i] != null)
                    {
                        worldTexts[i].ForceMeshUpdate(true, true);
                    }
                }
            }
            Canvas.ForceUpdateCanvases();
            if (driver != null)
            {
                driver.RenderCrispUiNow();
            }
        }

        private static void RenderCrispUiToCaptureSize(
            BunkerSceneDriver driver,
            RenderTexture uiOverrideRt,
            RenderTexture worldTextOverrideRt)
        {
            ForceHudRefresh(driver);
            if (driver == null || driver.Hud == null || !BunkerDitherRendererFeature.EffectEnabled)
            {
                return;
            }

            Camera worldTextCam = driver.Hud.WorldTextCamera;
            if (worldTextCam != null && worldTextCam.enabled && worldTextOverrideRt != null)
            {
                RenderTexture prevWorldTarget = worldTextCam.targetTexture;
                if (prevWorldTarget != null && prevWorldTarget.width == CaptureWidth && prevWorldTarget.height == CaptureHeight)
                {
                    BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = prevWorldTarget;
                }
                else
                {
                    driver.Hud.SyncWorldTextCameraPose();
                    float prevWorldAspect = worldTextCam.aspect;
                    worldTextCam.targetTexture = worldTextOverrideRt;
                    worldTextCam.aspect = CaptureWidth / (float)CaptureHeight;
                    BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = worldTextOverrideRt;
                    worldTextCam.Render();
                    worldTextCam.targetTexture = prevWorldTarget;
                    worldTextCam.aspect = prevWorldAspect;
                }
            }
            else
            {
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;
            }

            Camera uiCam = driver.Hud.UiOverlayCamera;
            if (uiCam != null && uiCam.enabled && uiOverrideRt != null)
            {
                RenderTexture prevUiTarget = uiCam.targetTexture;
                if (prevUiTarget != null && prevUiTarget.width == CaptureWidth && prevUiTarget.height == CaptureHeight)
                {
                    BunkerDitherRendererFeature.CrispUiOverlayTexture = prevUiTarget;
                }
                else
                {
                    float prevUiAspect = uiCam.aspect;
                    uiCam.targetTexture = uiOverrideRt;
                    uiCam.aspect = CaptureWidth / (float)CaptureHeight;
                    BunkerDitherRendererFeature.CrispUiOverlayTexture = uiOverrideRt;
                    Canvas.ForceUpdateCanvases();
                    uiCam.Render();
                    uiCam.targetTexture = prevUiTarget;
                    uiCam.aspect = prevUiAspect;
                }
            }
            else
            {
                BunkerDitherRendererFeature.CrispUiOverlayTexture = null;
            }

            BunkerDitherRendererFeature.CrispUiOverlayPremultiplied = true;
        }

        private static void SyncGuillotineLightImmediate(LinotypeTabletopRig rig)
        {
            if (rig == null || rig.GuillotineLight == null)
            {
                return;
            }
            FieldInfo targetField = typeof(LinotypeTabletopRig).GetField(
                "_guillotineTargetIntensity",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (targetField != null)
            {
                float target = (float)targetField.GetValue(rig);
                rig.GuillotineLight.intensity = target;
                SetPrivateField(rig, "_guillotineCurrentIntensity", target);
            }
            FieldInfo rangeField = typeof(LinotypeTabletopRig).GetField(
                "_guillotineTargetRange",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (rangeField != null)
            {
                float rTarget = (float)rangeField.GetValue(rig);
                rig.GuillotineLight.range = rTarget;
                SetPrivateField(rig, "_guillotineCurrentRange", rTarget);
            }
        }

        private static void StepRigAtmosphere(LinotypeTabletopRig rig, float heat, float animClock, int steps)
        {
            if (rig == null) return;
            SetPrivateField(rig, "_animClock", animClock);
            MethodInfo mi = typeof(LinotypeTabletopRig).GetMethod("UpdateHeatAtmosphere", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) return;
            object[] args = { 0.1f };
            for (int i = 0; i < steps; i++)
            {
                SetPrivateField(rig, "_animClock", animClock);
                rig.SetHeatLevel(heat);
                mi.Invoke(rig, args);
            }
        }

        private static void StepMechanicalControls(LinotypeTabletopRig rig, int steps)
        {
            if (rig == null) return;
            MethodInfo mi = typeof(LinotypeTabletopRig).GetMethod("UpdateMechanicalControls", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) return;
            object[] args = { 0.1f };
            for (int i = 0; i < steps; i++)
            {
                mi.Invoke(rig, args);
            }
        }

        private static void StepHandsAndGuillotine(LinotypeTabletopRig rig, int steps)
        {
            if (rig == null) return;
            MethodInfo mi = typeof(LinotypeTabletopRig).GetMethod("UpdateHandsAndGuillotine", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) return;
            object[] args = { 0.1f };
            for (int i = 0; i < steps; i++)
            {
                mi.Invoke(rig, args);
            }
        }

        private static InteractableMarker FindFingerMarker(LinotypeTabletopRig rig, HandSide side, int digitIndex)
        {
            if (rig == null) return null;
            InteractableMarker[] markers = rig.GetComponentsInChildren<InteractableMarker>(true);
            for (int i = 0; i < markers.Length; i++)
            {
                InteractableMarker m = markers[i];
                if (m != null && m.kind == InteractableKind.GuillotineFinger && m.handSide == side && m.digitIndex == digitIndex)
                {
                    return m;
                }
            }
            return null;
        }

        private static void CaptureSingleFrame(
            BunkerSceneDriver driver,
            Camera cam,
            RenderTexture rt,
            RenderTexture uiOverrideRt,
            RenderTexture worldTextOverrideRt,
            string outputPath)
        {
            Texture2D tex = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 2);
            try
            {
                File.WriteAllBytes(outputPath, tex.EncodeToPNG());
                Debug.Log("[SliceBatchVerifier] SAVED " + outputPath + " (" + new FileInfo(outputPath).Length + " bytes)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static Texture2D RenderFrameWithCrispUi(
            BunkerSceneDriver driver,
            Camera cam,
            RenderTexture rt,
            RenderTexture uiOverrideRt,
            RenderTexture worldTextOverrideRt,
            int warmupFrames)
        {
            RenderCrispUiToCaptureSize(driver, uiOverrideRt, worldTextOverrideRt);
            RenderTexture.active = rt;
            for (int i = 0; i < warmupFrames; i++)
            {
                cam.Render();
            }
            RenderCrispUiToCaptureSize(driver, uiOverrideRt, worldTextOverrideRt);
            RenderTexture.active = rt;
            cam.Render();
            Texture2D tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
            tex.Apply(false, false);
            return tex;
        }

        private static float ComputeMeanAbsRgbDelta(Texture2D a, Texture2D b)
        {
            Color[] pa = a.GetPixels();
            Color[] pb = b.GetPixels();
            int count = Mathf.Min(pa.Length, pb.Length);
            if (count <= 0) return 0f;

            double sum = 0.0;
            for (int i = 0; i < count; i++)
            {
                sum += Mathf.Abs(pa[i].r - pb[i].r);
                sum += Mathf.Abs(pa[i].g - pb[i].g);
                sum += Mathf.Abs(pa[i].b - pb[i].b);
            }
            return (float)(sum / (count * 3.0));
        }

        private static void InvokePrivateMethod(object target, string methodName)
        {
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null)
            {
                throw new MissingMethodException(target.GetType().FullName, methodName);
            }
            mi.Invoke(target, null);
        }

        private static void InvokePrivateMethodWithArgs(object target, string methodName, object[] args)
        {
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null)
            {
                throw new MissingMethodException(target.GetType().FullName, methodName);
            }
            mi.Invoke(target, args);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(target, value);
            }
            else
            {
                Debug.LogWarning("[SliceBatchVerifier] SetPrivateField missing: " + target.GetType().Name + "." + fieldName);
            }
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi == null) return null;
            return fi.GetValue(target) as T;
        }

        private static string GetArgValue(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
