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
        private const string DefaultCaptureDir = @"C:\Users\nated\.gemini\antigravity-cli\brain\bc4d69d1-0990-4452-a4fb-3185ca201dff";
        private const string WindowsBuildExePath = @"C:\Users\nated\.gemini\antigravity-cli\scratch\Deadpress\unity\Builds\Windows\Deadpress.exe";

        private const int CaptureWidth = 1280;
        private const int CaptureHeight = 720;
        private const float MinVolumePixelDelta = 0.005f;

        public static void CaptureAndAudit()
        {
            RenderTexture rt = null;
            Texture2D texOn = null;
            Texture2D texOff = null;
            Texture2D texVolOff = null;
            Texture2D texDitherOff = null;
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

                Volume volume = UnityEngine.Object.FindObjectOfType<Volume>();
                UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();

                // Audit a: URP asset with HDR enabled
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

                // Audit b: Main Camera post-processing enabled
                if (camData == null || !camData.renderPostProcessing)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (b): Main Camera UniversalAdditionalCameraData.renderPostProcessing is false or missing.");
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (b): Main Camera renderPostProcessing=True");
                }

                // Audit c: Global Volume + 6 active overrides
                if (volume == null || !volume.isGlobal || volume.sharedProfile == null)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): Missing Global Volume or sharedProfile.");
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

                // Audit d: Zero renderers using Default-Material or null material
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
                        Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (d): Renderer has no materials: " + r.gameObject.name);
                        badMaterialCount += 1;
                        continue;
                    }
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material mat = mats[m];
                        if (mat == null)
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (d): Null material on " + r.gameObject.name);
                            badMaterialCount += 1;
                        }
                        else if (mat.shader == null)
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (d): Null shader on " + r.gameObject.name + " / " + mat.name);
                            badMaterialCount += 1;
                        }
                        else if (mat.name.StartsWith("Default-Material", StringComparison.OrdinalIgnoreCase))
                        {
                            Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (d): Default-Material on " + r.gameObject.name);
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
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (d): Renderers=" + renderers.Length
                        + " UniqueMaterials=" + uniqueMaterials.Count
                        + " BadMaterials=0");
                }

                // Setup render target (sRGB so linear URP output encodes cleanly to PNG)
                rt = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.antiAliasing = 1;
                rt.filterMode = FilterMode.Point;
                rt.Create();

                cam.targetTexture = rt;
                cam.aspect = CaptureWidth / (float)CaptureHeight;

                // Ensure fresh title screen state for Frame 1 + Volume ON/OFF delta check
                BunkerDitherRendererFeature.RedFlash = 0f;
                BunkerDitherRendererFeature.EffectEnabled = true;
                if (volume != null) volume.enabled = true;
                ForceHudRefresh(driver);

                // Warm up shader compilation + pipeline state
                RenderWarmup(cam, rt, 2);

                // Frame 1: Title
                texOn = RenderToTexture2D(cam, rt, 2);
                string p1 = Path.Combine(captureDir, "unity_01_title.png");
                File.WriteAllBytes(p1, texOn.EncodeToPNG());
                Debug.Log("[SliceBatchVerifier] SAVED " + p1 + " (" + new FileInfo(p1).Length + " bytes)");

                // Audit e: Volume + Dither ON vs OFF pixel delta
                if (volume != null) volume.enabled = false;
                BunkerDitherRendererFeature.EffectEnabled = false;
                texOff = RenderToTexture2D(cam, rt, 2);
                float combinedDelta = ComputeMeanAbsRgbDelta(texOn, texOff);

                if (volume != null) volume.enabled = false;
                BunkerDitherRendererFeature.EffectEnabled = true;
                texVolOff = RenderToTexture2D(cam, rt, 1);
                float volumeOnlyDelta = ComputeMeanAbsRgbDelta(texOn, texVolOff);

                if (volume != null) volume.enabled = true;
                BunkerDitherRendererFeature.EffectEnabled = false;
                texDitherOff = RenderToTexture2D(cam, rt, 1);
                float ditherOnlyDelta = ComputeMeanAbsRgbDelta(texOn, texDitherOff);

                // Restore full post stack
                if (volume != null) volume.enabled = true;
                BunkerDitherRendererFeature.EffectEnabled = true;

                Debug.Log("[SliceBatchVerifier] PIXEL_DELTA_COMBINED=" + combinedDelta.ToString("F6")
                    + " PIXEL_DELTA_VOLUME_ONLY=" + volumeOnlyDelta.ToString("F6")
                    + " PIXEL_DELTA_DITHER_ONLY=" + ditherOnlyDelta.ToString("F6"));

                if (combinedDelta <= MinVolumePixelDelta)
                {
                    Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (e): Combined ON/OFF delta "
                        + combinedDelta.ToString("F6") + " <= " + MinVolumePixelDelta.ToString("F6"));
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] AUDIT OK (e): Combined pixel delta=" + combinedDelta.ToString("F6"));
                }

                // Frame 2: Active (seed 3, FullPress)
                BunkerDitherRendererFeature.RedFlash = 0f;
                driver.StartRunImmediate(3u);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                driver.ForceSyncVisuals();
                SyncGuillotineLightImmediate(driver.Rig);
                ForceHudRefresh(driver);

                string p2 = Path.Combine(captureDir, "unity_02_active.png");
                CaptureSingleFrame(cam, rt, p2);

                // Frame 3: Busy Tally (find deterministic winning seed where Pull 1 hits patterns without blackout/jam)
                uint winSeed = FindWinningFirstPullSeed();
                BunkerDitherRendererFeature.RedFlash = 0f;
                driver.StartRunImmediate(winSeed);
                driver.Controller.SelectCycleMode(CycleMode.FullPress);
                PullResult winPull = driver.Controller.PullPress();
                driver.Controller.CompletePullAnimation();
                driver.ForceSyncVisuals();
                SyncGuillotineLightImmediate(driver.Rig);
                HighlightPullPatterns(driver.Rig, winPull);
                ForceHudRefresh(driver);

                Debug.Log("[SliceBatchVerifier] TALLY_SEED=" + winSeed
                    + " HITS=" + (winPull != null && winPull.PatternHits != null ? winPull.PatternHits.Count : 0)
                    + " SCORE=" + (winPull != null ? winPull.ImpressionsEarned : 0));

                string p3 = Path.Combine(captureDir, "unity_03_busy_tally.png");
                CaptureSingleFrame(cam, rt, p3);

                // Frame 4: Guillotine Choice (deterministically miss Cycle 1 Proof Check)
                uint missSeed;
                CycleMode missMode;
                FindGuillotineMissSeed(out missSeed, out missMode);
                BunkerDitherRendererFeature.RedFlash = 0f;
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
                SyncGuillotineLightImmediate(driver.Rig);
                ForceHudRefresh(driver);

                if (driver.Controller.Phase != RunPhase.GuillotineChoice)
                {
                    Debug.LogError("[SliceBatchVerifier] Failed to reach GuillotineChoice (phase=" + driver.Controller.Phase + ").");
                    ok = false;
                }
                else
                {
                    Debug.Log("[SliceBatchVerifier] GUILLOTINE_SEED=" + missSeed
                        + " MODE=" + missMode
                        + " CHOPS=" + driver.Controller.GetSnapshot().PendingGuillotineChops
                        + " LIGHT_INTENSITY=" + (driver.Rig != null && driver.Rig.GuillotineLight != null
                            ? driver.Rig.GuillotineLight.intensity.ToString("F2") : "null"));
                }

                string p4 = Path.Combine(captureDir, "unity_04_guillotine_choice.png");
                CaptureSingleFrame(cam, rt, p4);

                cam.targetTexture = null;
                RenderTexture.active = null;

                Debug.Log("[SliceBatchVerifier] AUDIT_RESULT: " + (ok ? "PASS" : "FAIL")
                    + " Renderers=" + renderers.Length
                    + " UniqueMaterials=" + uniqueMaterials.Count
                    + " CombinedDelta=" + combinedDelta.ToString("F6"));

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
                if (texOn != null) UnityEngine.Object.DestroyImmediate(texOn);
                if (texOff != null) UnityEngine.Object.DestroyImmediate(texOff);
                if (texVolOff != null) UnityEngine.Object.DestroyImmediate(texVolOff);
                if (texDitherOff != null) UnityEngine.Object.DestroyImmediate(texDitherOff);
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

        private static bool CheckOverrideActive<T>(VolumeProfile profile, string label) where T : VolumeComponent
        {
            T comp;
            if (!profile.TryGet<T>(out comp) || comp == null || !comp.active)
            {
                Debug.LogError("[SliceBatchVerifier] AUDIT FAIL (c): Missing or inactive Volume override " + label);
                return false;
            }
            Debug.Log("[SliceBatchVerifier] AUDIT OK (c): Override " + label + " active=True");
            return true;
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
            Canvas.ForceUpdateCanvases();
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

        private static void HighlightPullPatterns(LinotypeTabletopRig rig, PullResult pull)
        {
            if (rig == null || pull == null || pull.PatternHits == null || pull.PatternHits.Count == 0)
            {
                return;
            }
            MethodInfo showMethod = typeof(LinotypeTabletopRig).GetMethod(
                "ShowPatternHitFrames",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (showMethod == null)
            {
                return;
            }
            for (int i = 0; i < pull.PatternHits.Count; i++)
            {
                showMethod.Invoke(rig, new object[] { pull.PatternHits[i], false });
            }
        }

        private static uint FindWinningFirstPullSeed()
        {
            uint bestSeed = 1u;
            int bestHits = -1;
            int bestScore = -1;

            for (uint seed = 1u; seed <= 120u; seed++)
            {
                VerticalSliceRunController sim = new VerticalSliceRunController();
                sim.StartNewRun(seed);
                sim.SelectCycleMode(CycleMode.FullPress);
                PullResult res = sim.PullPress();
                if (res == null || res.LeverJammed || res.TriggeredBlackout)
                {
                    continue;
                }
                int hits = res.PatternHits != null ? res.PatternHits.Count : 0;
                if (hits >= 2 && (hits > bestHits || (hits == bestHits && res.ImpressionsEarned > bestScore)))
                {
                    bestSeed = seed;
                    bestHits = hits;
                    bestScore = res.ImpressionsEarned;
                }
                else if (bestHits < 1 && hits >= 1)
                {
                    bestSeed = seed;
                    bestHits = hits;
                    bestScore = res.ImpressionsEarned;
                }
            }
            return bestSeed;
        }

        private static void FindGuillotineMissSeed(out uint seedOut, out CycleMode modeOut)
        {
            // Check seed 1 with FullPress first, then search FullPress/ShortEdition for deterministic Cycle 1 miss.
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

        private static void CaptureSingleFrame(Camera cam, RenderTexture rt, string outputPath)
        {
            Texture2D tex = RenderToTexture2D(cam, rt, 2);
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

        private static void RenderWarmup(Camera cam, RenderTexture rt, int frames)
        {
            RenderTexture.active = rt;
            for (int i = 0; i < frames; i++)
            {
                cam.Render();
            }
        }

        private static Texture2D RenderToTexture2D(Camera cam, RenderTexture rt, int warmupFrames)
        {
            RenderWarmup(cam, rt, warmupFrames);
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
