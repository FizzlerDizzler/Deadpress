using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectBootstrap
{
    public static class WebGlBuildRunner
    {
        private const string ScenePath = "Assets/Deadpress/Scenes/PrintBunkerSlice.unity";
        private const string UrpAssetPath = "Assets/Deadpress/Settings/DeadpressURP.asset";
        private const string ShaderKeepersFolder = "Assets/Deadpress/Resources/ShaderKeepers";
        private const string WebGlOutputDir = @"C:\Users\nated\.gemini\antigravity-cli\scratch\Deadpress\unity\Builds\WebGL";

        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropAlphaClip = Shader.PropertyToID("_AlphaClip");
        private static readonly int PropCutoff = Shader.PropertyToID("_Cutoff");
        private static readonly int PropBumpMap = Shader.PropertyToID("_BumpMap");
        private static readonly int PropBumpScale = Shader.PropertyToID("_BumpScale");
        private static readonly int PropSurface = Shader.PropertyToID("_Surface");

        public static void EnsureShaderKeepers()
        {
            EnsureFolder(ShaderKeepersFolder);

            Texture2D flatNormal = EnsureFlatNormalTexture(ShaderKeepersFolder + "/KeepFlatNormal.png");

            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (litShader == null)
            {
                throw new InvalidOperationException("Missing shader: Universal Render Pipeline/Lit");
            }
            if (unlitShader == null)
            {
                throw new InvalidOperationException("Missing shader: Universal Render Pipeline/Unlit");
            }

            CreateOrUpdateKeeper(
                ShaderKeepersFolder + "/KeepLitNormal.mat",
                litShader,
                normalMap: flatNormal,
                enableNormalMap: true,
                enableEmission: false,
                enableAlphaClip: false);

            CreateOrUpdateKeeper(
                ShaderKeepersFolder + "/KeepLitEmissive.mat",
                litShader,
                normalMap: flatNormal,
                enableNormalMap: true,
                enableEmission: true,
                enableAlphaClip: false);

            CreateOrUpdateKeeper(
                ShaderKeepersFolder + "/KeepLitAlphaClip.mat",
                litShader,
                normalMap: null,
                enableNormalMap: false,
                enableEmission: false,
                enableAlphaClip: true);

            CreateOrUpdateKeeper(
                ShaderKeepersFolder + "/KeepLitAlphaEmissive.mat",
                litShader,
                normalMap: null,
                enableNormalMap: false,
                enableEmission: true,
                enableAlphaClip: true);

            CreateOrUpdateKeeper(
                ShaderKeepersFolder + "/KeepLitFullPbr.mat",
                litShader,
                normalMap: flatNormal,
                enableNormalMap: true,
                enableEmission: true,
                enableAlphaClip: false,
                enableFullPbr: true);

            CreateOrUpdateKeeper(
                ShaderKeepersFolder + "/KeepUnlit.mat",
                unlitShader,
                normalMap: null,
                enableNormalMap: false,
                enableEmission: false,
                enableAlphaClip: false);

            AssetDatabase.SaveAssets();
            Debug.Log("[WebGlBuildRunner] ShaderKeeper materials ensured under " + ShaderKeepersFolder);
        }

        public static void BuildWebGL()
        {
            try
            {
                EnsureShaderKeepers();
                ApplyUrpAndQualitySettings();
                Deadpress.Editor.DeadpressSceneBuilder.BuildAndSaveScene();
                WebOptimizer.Optimize();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Directory.CreateDirectory(WebGlOutputDir);

                BuildPlayerOptions options = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = WebGlOutputDir,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.CleanBuildCache
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                Debug.Log("[WebGlBuildRunner] WEBGL_BUILD result=" + summary.result
                    + " totalErrors=" + summary.totalErrors
                    + " totalWarnings=" + summary.totalWarnings
                    + " totalSize=" + summary.totalSize
                    + " totalTimeSec=" + summary.totalTime.TotalSeconds.ToString("F1"));

                string buildSubDir = Path.Combine(WebGlOutputDir, "Build");
                if (Directory.Exists(buildSubDir))
                {
                    string[] files = Directory.GetFiles(buildSubDir);
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < files.Length; i++)
                    {
                        FileInfo fi = new FileInfo(files[i]);
                        Debug.Log("[WebGlBuildRunner] BUILD_FILE " + fi.Name + " BYTES=" + fi.Length);
                    }
                }

                string indexPath = Path.Combine(WebGlOutputDir, "index.html");
                bool ok = summary.result == BuildResult.Succeeded
                    && summary.totalErrors == 0
                    && File.Exists(indexPath);

                if (!ok)
                {
                    Debug.LogError("[WebGlBuildRunner] WebGL build FAILED. indexExists=" + File.Exists(indexPath));
                }

                EditorApplication.Exit(ok ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void ApplyUrpAndQualitySettings()
        {
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                throw new InvalidOperationException("Missing URP asset at " + UrpAssetPath);
            }

            SerializedObject serializedUrp = new SerializedObject(urpAsset);
            SerializedProperty modeProp = serializedUrp.FindProperty("m_AdditionalLightsRenderingMode");
            if (modeProp != null)
            {
                modeProp.intValue = (int)LightRenderingMode.PerPixel;
            }
            else
            {
                Debug.LogWarning("[WebGlBuildRunner] Missing m_AdditionalLightsRenderingMode on DeadpressURP.");
            }

            SerializedProperty limitProp = serializedUrp.FindProperty("m_AdditionalLightsPerObjectLimit");
            if (limitProp != null)
            {
                limitProp.intValue = 8;
            }
            else
            {
                Debug.LogWarning("[WebGlBuildRunner] Missing m_AdditionalLightsPerObjectLimit on DeadpressURP.");
            }

            serializedUrp.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);

            string[] qualityNames = QualitySettings.names;
            if (qualityNames != null && qualityNames.Length > 0)
            {
                int prevQuality = QualitySettings.GetQualityLevel();
                for (int i = 0; i < qualityNames.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.vSyncCount = 0;
                    QualitySettings.renderPipeline = urpAsset;
                }
                QualitySettings.SetQualityLevel(prevQuality, true);
            }

            Debug.Log("[WebGlBuildRunner] URP applied: additionalLightsRenderingMode="
                + urpAsset.additionalLightsRenderingMode
                + " maxAdditionalLightsCount=" + urpAsset.maxAdditionalLightsCount
                + " vSyncCount=" + QualitySettings.vSyncCount
                + " targetFrameRate=" + Application.targetFrameRate);
        }

        private static Texture2D EnsureFlatNormalTexture(string assetPath)
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (existing == null)
            {
                string fullPath = Path.GetFullPath(assetPath);
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                Color[] pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = new Color(0.5f, 0.5f, 1.0f, 1.0f);
                }
                tex.SetPixels(pixels);
                tex.Apply(false, false);
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                File.WriteAllBytes(fullPath, png);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null && (importer.textureType != TextureImporterType.NormalMap || importer.filterMode != FilterMode.Point))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void CreateOrUpdateKeeper(
            string assetPath,
            Shader shader,
            Texture2D normalMap,
            bool enableNormalMap,
            bool enableEmission,
            bool enableAlphaClip,
            bool enableFullPbr = false)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(shader);
                mat.name = Path.GetFileNameWithoutExtension(assetPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.shaderKeywords = new string[0];

            if (enableNormalMap)
            {
                if (normalMap != null)
                {
                    mat.SetTexture(PropBumpMap, normalMap);
                }
                mat.SetFloat(PropBumpScale, 1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture(PropBumpMap, null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (enableEmission)
            {
                mat.SetColor(PropEmissionColor, new Color(0.85f, 0.55f, 0.20f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.SetColor(PropEmissionColor, Color.black);
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            if (enableFullPbr)
            {
                Texture2D msSample = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Generated/Textures/PittedIron_MetallicSmoothness.png");
                Texture2D aoSample = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Generated/Textures/PittedIron_AO.png");
                if (msSample != null) mat.SetTexture("_MetallicGlossMap", msSample);
                if (aoSample != null) mat.SetTexture("_OcclusionMap", aoSample);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_OcclusionStrength", 0.72f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.DisableKeyword("_OCCLUSIONMAP");
            }

            if (enableAlphaClip)
            {
                mat.SetFloat(PropSurface, 0f);
                mat.SetFloat(PropAlphaClip, 1f);
                mat.SetFloat(PropCutoff, 0.40f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                mat.SetFloat(PropAlphaClip, 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = -1;
            }

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
