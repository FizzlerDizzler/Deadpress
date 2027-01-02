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
        private const string DefaultCaptureDir = @"C:\Users\nated\.gemini\antigravity-cli\brain\dcd65063-8252-45ae-bb05-23b983965936";
        private const string WindowsBuildExePath = @"C:\Users\nated\.gemini\antigravity-cli\scratch\Deadpress\unity\Builds\Windows\Deadpress.exe";

        private const int UiLayer = 5;
        private const int WorldTextLayer = BunkerShellHUD.CrispWorldTextLayer;
        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;
        private const float MinVolumePixelDelta = 0.005f;
        private const float MinHeatPixelDelta = 0.002f;
        private const float HighHeatSample = 0.86f;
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
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (a): WorldTextCamera and UiOverlayCamera must be separate CameraRenderType.Base cameras with distinct RenderTextures (worldBaseOk="
                            + worldBaseOk + " uiBaseOk=" + uiBaseOk + " separateRts=" + separateRts + ").");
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

                // Audit c: Spatial overhaul metrics
                LinotypeTabletopRig rig = driver.Rig;
                if (rig == null)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): Missing LinotypeTabletopRig.");
                    ok = false;
                }
                else
                {
                    int handPlanes = rig.WoodcutHandPlaneCount;
                    int shadowPlanes = rig.ShadowCastingHandPlaneCount;
                    int proofPlates = rig.ProofPlateCount;
                    int totalColliders = rig.GetInteractableColliderCount();
                    int centerColliders = rig.GetInteractableColliderCount(BunkerStation.CenterPress);
                    int leftColliders = rig.GetInteractableColliderCount(BunkerStation.LeftCrucible);
                    int rightColliders = rig.GetInteractableColliderCount(BunkerStation.RightDumbwaiter);

                    Debug.Log("[SliceBatchVerifier] SPATIAL_METRICS HandPlanes=" + handPlanes
                        + " ShadowCastingHandPlanes=" + shadowPlanes
                        + " ProofPlates=" + proofPlates
                        + " TotalColliders=" + totalColliders
                        + " Center=" + centerColliders
                        + " Left=" + leftColliders
                        + " Right=" + rightColliders);

                    if (handPlanes != 12)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): WoodcutHandPlaneCount=" + handPlanes + " expected 12.");
                        ok = false;
                    }
                    if (shadowPlanes != 12)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): ShadowCastingHandPlaneCount=" + shadowPlanes + " expected 12.");
                        ok = false;
                    }
                    if (proofPlates != 15)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): ProofPlateCount=" + proofPlates + " expected 15.");
                        ok = false;
                    }
                    if (totalColliders < 52 || centerColliders < 18 || leftColliders < 24 || rightColliders < 10)
                    {
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): Interactable collider counts below threshold.");
                        ok = false;
                    }
                    else
                    {
                        Debug.Log("[SliceBatchVerifier] AUDIT OK (c): Spatial overhaul counts passed.");
                    }

                    // Audit c2: World-space TextMeshPro typography audit (including inactive)
                    ok &= AuditWorldTextMeshPro(rig);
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

                // Ensure fresh title screen state
                BunkerDitherRendererFeature.RedFlash = 0f;
                BunkerDitherRendererFeature.HeatLevel = 0f;
                BunkerDitherRendererFeature.EffectEnabled = true;
                if (volume != null) volume.enabled = true;
                if (driver.Hud != null) driver.Hud.SyncOverlayCameraMode(true);
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                }

                // Capture 1: Title (text_06_title.png)
                texOn = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 2);
                string pTitle = Path.Combine(captureDir, "text_06_title.png");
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

                // Capture 2: Active CenterPress (text_01_center_press.png)
                BunkerDitherRendererFeature.RedFlash = 0f;
                BunkerDitherRendererFeature.HeatLevel = 0f;
                driver.StartRunImmediate(3u);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                driver.SnapToStation(BunkerStation.CenterPress, true);
                driver.ForceSyncVisuals();
                SyncGuillotineLightImmediate(rig);
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                }

                texHeatCold = RenderFrameWithCrispUi(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, 2);
                string pCenter = Path.Combine(captureDir, "text_01_center_press.png");
                File.WriteAllBytes(pCenter, texHeatCold.EncodeToPNG());
                Debug.Log("[SliceBatchVerifier] SAVED " + pCenter + " (" + new FileInfo(pCenter).Length + " bytes)");

                // Audit e: HeatLevel 0.0f vs 0.86f pixel delta (same CenterPress framing)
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

                // Reset heat back to 0 for Crucible and Dumbwaiter
                BunkerDitherRendererFeature.HeatLevel = 0f;
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 24);
                }

                // Capture 3: LeftCrucible populated live state (text_02_left_crucible.png)
                bool crucibleReady = SetupPopulatedCrucibleState(driver);
                if (!crucibleReady)
                {
                    Debug.LogError("[SliceBatchVerifier] Failed to reach populated LeftCrucible state.");
                    ok = false;
                }
                driver.SnapToStation(BunkerStation.LeftCrucible, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0.20f);
                    StepRigAtmosphere(rig, 0.20f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                }
                BunkerDitherRendererFeature.HeatLevel = 0f;
                string pCrucible = Path.Combine(captureDir, "text_02_left_crucible.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pCrucible);

                // Capture 4: RightDumbwaiter live state (text_03_right_dumbwaiter.png)
                bool dumbwaiterReady = SetupPopulatedDumbwaiterState(driver);
                if (!dumbwaiterReady)
                {
                    Debug.LogError("[SliceBatchVerifier] Failed to reach populated RightDumbwaiter state.");
                    ok = false;
                }
                driver.SnapToStation(BunkerStation.RightDumbwaiter, true);
                driver.ForceSyncVisuals();
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 16);
                    StepMechanicalControls(rig, 16);
                }
                string pDumbwaiter = Path.Combine(captureDir, "text_03_right_dumbwaiter.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pDumbwaiter);

                // Capture 5: Early Dispatch Plunger + High Heat 0.86f (text_04_early_dispatch_heat.png)
                bool earlyReady = SetupEarlyDispatchState(driver);
                if (!earlyReady)
                {
                    Debug.LogError("[SliceBatchVerifier] Failed to reach CanLockInEarly state.");
                    ok = false;
                }
                driver.SnapToStation(BunkerStation.CenterPress, true);
                driver.ForceSyncVisuals();
                BunkerDitherRendererFeature.HeatLevel = HighHeatSample;
                if (rig != null)
                {
                    rig.SetHeatLevel(HighHeatSample);
                    StepRigAtmosphere(rig, HighHeatSample, SteadyHeatAnimClock, 32);
                    StepMechanicalControls(rig, 32);
                    LogEarlyDispatchDiagnostics(rig, driver.Controller.GetSnapshot());
                }
                string pEarly = Path.Combine(captureDir, "text_04_early_dispatch_heat.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pEarly);

                // Capture 6: Diegetic Guillotine Choice hovering Left finger 0 (text_05_diegetic_guillotine.png)
                BunkerDitherRendererFeature.RedFlash = 0f;
                BunkerDitherRendererFeature.HeatLevel = 0f;
                uint missSeed;
                CycleMode missMode;
                FindGuillotineMissSeed(out missSeed, out missMode);
                driver.StartRunImmediate(missSeed);
                driver.Controller.SelectCycleMode(missMode);
                int safety = 0;
                while ((driver.Controller.Phase == RunPhase.ReadyToPull || driver.Controller.Phase == RunPhase.Overtime)
                    && safety < 16)
                {
                    safety += 1;
                    PullResult r = driver.Controller.PullPress();
                    if (r == null) break;
                    driver.Controller.CompletePullAnimation();
                }
                driver.ForceSyncVisuals();
                SyncGuillotineLightImmediate(rig);
                if (rig != null)
                {
                    rig.SetHeatLevel(0f);
                    StepRigAtmosphere(rig, 0f, SteadyHeatAnimClock, 24);
                }

                if (driver.Controller.Phase != RunPhase.GuillotineChoice)
                {
                    Debug.LogError("[SliceBatchVerifier] Failed to reach GuillotineChoice (phase=" + driver.Controller.Phase + ").");
                    ok = false;
                }
                else
                {
                    SliceSnapshot guilSnap = driver.Controller.GetSnapshot();
                    InteractableMarker fingerMarker = FindFingerMarker(rig, HandSide.Left, 0);
                    if (fingerMarker != null && rig != null)
                    {
                        string hTitle;
                        string hDetail;
                        bool hAlert;
                        rig.SetHoveredMarker(fingerMarker, guilSnap, out hTitle, out hDetail, out hAlert);
                        if (driver.Hud != null)
                        {
                            driver.Hud.SetHoverTooltip(hTitle, hDetail, hAlert);
                        }
                        StepHandsAndGuillotine(rig, 24);
                        Debug.Log("[SliceBatchVerifier] GUILLOTINE_HOVER title='" + hTitle + "' detail='" + hDetail + "' alert=" + hAlert);
                    }
                    else
                    {
                        Debug.LogError("[SliceBatchVerifier] Could not find Left finger 0 InteractableMarker.");
                        ok = false;
                    }

                    Debug.Log("[SliceBatchVerifier] GUILLOTINE_SEED=" + missSeed
                        + " MODE=" + missMode
                        + " CHOPS=" + guilSnap.PendingGuillotineChops
                        + " LIGHT_INTENSITY=" + (rig != null && rig.GuillotineLight != null
                            ? rig.GuillotineLight.intensity.ToString("F2") : "null"));
                }

                string pGuil = Path.Combine(captureDir, "text_05_diegetic_guillotine.png");
                CaptureSingleFrame(driver, cam, rt, uiOverrideRt, worldTextOverrideRt, pGuil);

                cam.targetTexture = null;
                RenderTexture.active = null;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;
                BunkerDitherRendererFeature.CrispUiOverlayTexture = null;
                BunkerDitherRendererFeature.HeatLevel = 0f;
                BunkerDitherRendererFeature.RedFlash = 0f;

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

        private static void LogEarlyDispatchDiagnostics(LinotypeTabletopRig rig, SliceSnapshot snap)
        {
            Transform plunger = GetPrivateField<Transform>(rig, "_dispatchPlungerCap");
            Light dispLight = GetPrivateField<Light>(rig, "_dispatchRimLight");
            Light redLight = GetPrivateField<Light>(rig, "_underChassisRedLight");
            Debug.Log("[SliceBatchVerifier] EARLY_HEAT_STATE canLockIn=" + snap.CanLockInEarly
                + " pullsRem=" + snap.PullsRemaining
                + " imp=" + snap.TotalCurrentImpressions + "/" + snap.CurrentCheckpointTarget
                + " plungerY=" + (plunger != null ? plunger.localPosition.y.ToString("F3") : "null")
                + " dispatchRim=" + (dispLight != null ? dispLight.intensity.ToString("F2") : "null")
                + " underRed=" + (redLight != null ? redLight.intensity.ToString("F2") : "null"));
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

        private static bool SetupPopulatedCrucibleState(BunkerSceneDriver driver)
        {
            // Path A: Clear Cycle 1 (ShortEdition -> +3 ST + early bonus), buy a Type-Die, miss Cycle 2 & sever Left 0.
            for (uint seed = 1u; seed <= 400u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                int pulls1 = PlayCycleToResolution(sim, true);
                if (sim.Phase != RunPhase.CycleSelect || sim.CycleNumber != 2) continue;

                string dieId = FindFirstAffordableDieId(sim.GetSnapshot());
                if (string.IsNullOrEmpty(dieId)) continue;
                if (!sim.BuyTypeDie(dieId)) continue;
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, false);
                if (sim.Phase != RunPhase.GuillotineChoice) continue;

                // Replay deterministically on live driver
                driver.StartRunImmediate(seed);
                driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                PlayCycleToResolution(driver.Controller, true);
                driver.Controller.BuyTypeDie(dieId);
                driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                PlayCycleToResolution(driver.Controller, false);
                driver.Controller.ChooseGuillotineSever(HandSide.Left, 0);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                SliceSnapshot snap = driver.Controller.GetSnapshot();
                if (driver.Rig != null && snap.UnassignedDies != null && snap.UnassignedDies.Count > 0)
                {
                    driver.Rig.SetSelectedDieAndMold(snap.UnassignedDies[0].Id, ProstheticKind.BrassThimble);
                }
                Debug.Log("[SliceBatchVerifier] CRUCIBLE_STATE path=A seed=" + seed
                    + " pulls1=" + pulls1
                    + " stamps=" + snap.BrassStamps
                    + " unassigned=" + snap.UnassignedDies.Count
                    + " stubs=" + snap.UnSplintedStubCount
                    + " severed=" + snap.TotalSeveredDigits);
                return true;
            }

            // Path B: Miss Cycle 1 & sever Left 0, then clear Cycle 2 with ShortEdition (+3 ST + early bonus) and buy Type-Die.
            for (uint seed = 1u; seed <= 400u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, false);
                if (sim.Phase != RunPhase.GuillotineChoice) continue;
                sim.ChooseGuillotineSever(HandSide.Left, 0);
                if (sim.Phase != RunPhase.CycleSelect) continue;
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, true);
                if (sim.Phase != RunPhase.CycleSelect) continue;
                string dieId = FindFirstAffordableDieId(sim.GetSnapshot());
                if (string.IsNullOrEmpty(dieId)) continue;
                if (!sim.BuyTypeDie(dieId)) continue;

                driver.StartRunImmediate(seed);
                driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                PlayCycleToResolution(driver.Controller, false);
                driver.Controller.ChooseGuillotineSever(HandSide.Left, 0);
                driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                PlayCycleToResolution(driver.Controller, true);
                driver.Controller.BuyTypeDie(dieId);
                SliceSnapshot snap = driver.Controller.GetSnapshot();
                if (driver.Rig != null && snap.UnassignedDies != null && snap.UnassignedDies.Count > 0)
                {
                    driver.Rig.SetSelectedDieAndMold(snap.UnassignedDies[0].Id, ProstheticKind.BrassThimble);
                }
                Debug.Log("[SliceBatchVerifier] CRUCIBLE_STATE path=B seed=" + seed
                    + " stamps=" + snap.BrassStamps
                    + " unassigned=" + snap.UnassignedDies.Count
                    + " stubs=" + snap.UnSplintedStubCount
                    + " severed=" + snap.TotalSeveredDigits);
                return true;
            }

            // Path C: Clear Cycle 1 FullPress, buy die, miss Cycle 2 ShortEdition
            for (uint seed = 1u; seed <= 500u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                if (!sim.SelectCycleMode(CycleMode.FullPress)) continue;
                PlayCycleToResolution(sim, true);
                if (sim.Phase != RunPhase.CycleSelect || sim.CycleNumber != 2) continue;
                string dieId = FindFirstAffordableDieId(sim.GetSnapshot());
                if (string.IsNullOrEmpty(dieId)) continue;
                if (!sim.BuyTypeDie(dieId)) continue;
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, false);
                if (sim.Phase != RunPhase.GuillotineChoice) continue;

                driver.StartRunImmediate(seed);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                PlayCycleToResolution(driver.Controller, true);
                driver.Controller.BuyTypeDie(dieId);
                driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                PlayCycleToResolution(driver.Controller, false);
                driver.Controller.ChooseGuillotineSever(HandSide.Left, 0);
                SliceSnapshot snap = driver.Controller.GetSnapshot();
                if (driver.Rig != null && snap.UnassignedDies != null && snap.UnassignedDies.Count > 0)
                {
                    driver.Rig.SetSelectedDieAndMold(snap.UnassignedDies[0].Id, ProstheticKind.BrassThimble);
                }
                Debug.Log("[SliceBatchVerifier] CRUCIBLE_STATE path=C seed=" + seed
                    + " stamps=" + snap.BrassStamps
                    + " unassigned=" + snap.UnassignedDies.Count
                    + " stubs=" + snap.UnSplintedStubCount
                    + " severed=" + snap.TotalSeveredDigits);
                return true;
            }

            return false;
        }

        private static bool SetupPopulatedDumbwaiterState(BunkerSceneDriver driver)
        {
            // Prefer EditionCleared with >= 3 Brass Stamps so NEXT EDITION bell glows too
            for (uint seed = 1u; seed <= 400u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, true);
                if (sim.Phase != RunPhase.CycleSelect) continue;
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, true);
                if (sim.Phase != RunPhase.CycleSelect) continue;
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, true);
                if (sim.Phase == RunPhase.EditionCleared && sim.GetSnapshot().BrassStamps >= 3)
                {
                    driver.StartRunImmediate(seed);
                    driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                    PlayCycleToResolution(driver.Controller, true);
                    driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                    PlayCycleToResolution(driver.Controller, true);
                    driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                    PlayCycleToResolution(driver.Controller, true);
                    SliceSnapshot snap = driver.Controller.GetSnapshot();
                    Debug.Log("[SliceBatchVerifier] DUMBWAITER_STATE phase=" + snap.Phase
                        + " seed=" + seed + " stamps=" + snap.BrassStamps
                        + " decree=" + (snap.ActiveDecree != null ? snap.ActiveDecree.Title : "null"));
                    return true;
                }
            }

            // Fallback: Cycle 1 cleared with >= 3 Brass Stamps
            for (uint seed = 1u; seed <= 400u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                if (!sim.SelectCycleMode(CycleMode.ShortEdition)) continue;
                PlayCycleToResolution(sim, true);
                if (sim.Phase == RunPhase.CycleSelect && sim.GetSnapshot().BrassStamps >= 3)
                {
                    driver.StartRunImmediate(seed);
                    driver.Controller.SelectCycleMode(CycleMode.ShortEdition);
                    PlayCycleToResolution(driver.Controller, true);
                    SliceSnapshot snap = driver.Controller.GetSnapshot();
                    Debug.Log("[SliceBatchVerifier] DUMBWAITER_STATE phase=" + snap.Phase
                        + " seed=" + seed + " stamps=" + snap.BrassStamps
                        + " decree=" + (snap.ActiveDecree != null ? snap.ActiveDecree.Title : "null"));
                    return true;
                }
            }

            return false;
        }

        private static bool SetupEarlyDispatchState(BunkerSceneDriver driver)
        {
            for (uint seed = 1u; seed <= 400u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                if (!sim.SelectCycleMode(CycleMode.FullPress)) continue;
                int pulls = 0;
                while ((sim.Phase == RunPhase.ReadyToPull || sim.Phase == RunPhase.Overtime) && pulls < 12)
                {
                    PullResult r = sim.PullPress();
                    if (r == null) break;
                    sim.CompletePullAnimation();
                    pulls += 1;
                    if (sim.CanLockInEarly)
                    {
                        driver.StartRunImmediate(seed);
                        driver.Controller.SelectCycleMode(CycleMode.FullPress);
                        for (int i = 0; i < pulls; i++)
                        {
                            driver.Controller.PullPress();
                            driver.Controller.CompletePullAnimation();
                        }
                        Debug.Log("[SliceBatchVerifier] EARLY_DISPATCH_SEED=" + seed
                            + " PULLS=" + pulls
                            + " REMAINING=" + driver.Controller.GetSnapshot().PullsRemaining);
                        return driver.Controller.CanLockInEarly;
                    }
                }
            }
            return false;
        }

        private static int PlayCycleToResolution(VerticalSliceRunController ctrl, bool useEarlyDispatch)
        {
            int pulls = 0;
            while ((ctrl.Phase == RunPhase.ReadyToPull || ctrl.Phase == RunPhase.Overtime) && pulls < 16)
            {
                if (useEarlyDispatch && ctrl.CanLockInEarly)
                {
                    ctrl.LockInDispatchEarly();
                    return pulls;
                }
                PullResult r = ctrl.PullPress();
                if (r == null) break;
                ctrl.CompletePullAnimation();
                pulls += 1;
            }
            return pulls;
        }

        private static string FindFirstAffordableDieId(SliceSnapshot snap)
        {
            if (snap == null || snap.TypeDieOffers == null) return null;
            for (int i = 0; i < snap.TypeDieOffers.Count; i++)
            {
                TypeDieOffer o = snap.TypeDieOffers[i];
                if (!o.Purchased && o.CanAfford)
                {
                    return o.Id;
                }
            }
            return null;
        }

        private static void FindGuillotineMissSeed(out uint seedOut, out CycleMode modeOut)
        {
            CycleMode[] modes = { CycleMode.FullPress, CycleMode.ShortEdition };
            for (int m = 0; m < modes.Length; m++)
            {
                for (uint seed = 1u; seed <= 200u; seed++)
                {
                    VerticalSliceRunController sim = new VerticalSliceRunController();
                    sim.StartNewRun(seed);
                    sim.SelectCycleMode(modes[m]);
                    int safety = 0;
                    while ((sim.Phase == RunPhase.ReadyToPull || sim.Phase == RunPhase.Overtime) && safety < 16)
                    {
                        safety += 1;
                        PullResult r = sim.PullPress();
                        if (r == null) break;
                        sim.CompletePullAnimation();
                    }
                    if (sim.Phase == RunPhase.GuillotineChoice)
                    {
                        seedOut = seed;
                        modeOut = modes[m];
                        return;
                    }
                }
            }

            seedOut = 1u;
            modeOut = CycleMode.ShortEdition;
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

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(target, value);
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
