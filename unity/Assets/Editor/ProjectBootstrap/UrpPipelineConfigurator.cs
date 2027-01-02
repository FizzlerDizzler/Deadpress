using System;
using System.IO;
using Deadpress.Rendering;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectBootstrap
{
    public static class UrpPipelineConfigurator
    {
        private const string SettingsFolder = "Assets/Deadpress/Settings";
        private const string RendererAssetPath = SettingsFolder + "/DeadpressRenderer.asset";
        private const string UrpAssetPath = SettingsFolder + "/DeadpressURP.asset";
        private const string VolumeAssetPath = SettingsFolder + "/DeadpressGlobalVolume.asset";
        private const string BunkerPostShaderPath = "Assets/Deadpress/Shaders/DeadpressBunkerPost.shader";
        private const string TmpResourcesMarker = "Assets/TextMesh Pro/Resources";
        private const double TmpImportTimeoutSeconds = 90.0;

        private static bool _tmpImportFinished;
        private static bool _tmpImportFailed;
        private static string _tmpImportError;
        private static double _tmpImportStartTime;

        public static void Configure()
        {
            try
            {
                if (!Directory.Exists(TmpResourcesMarker) && TryFindTmpPackage(out string tmpPackagePath))
                {
                    _tmpImportFinished = false;
                    _tmpImportFailed = false;
                    _tmpImportError = null;
                    _tmpImportStartTime = EditorApplication.timeSinceStartup;

                    AssetDatabase.importPackageCompleted += OnTmpImportCompleted;
                    AssetDatabase.importPackageFailed += OnTmpImportFailed;
                    AssetDatabase.importPackageCancelled += OnTmpImportCancelled;
                    EditorApplication.update += PollTmpImport;

                    Debug.Log("[UrpPipelineConfigurator] Importing TMP Essential Resources from: " + tmpPackagePath);
                    AssetDatabase.ImportPackage(tmpPackagePath, false);
                    return;
                }

                FinalizeConfiguration();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void OnTmpImportCompleted(string packageName)
        {
            Debug.Log("[UrpPipelineConfigurator] TMP package import completed: " + packageName);
            _tmpImportFinished = true;
        }

        private static void OnTmpImportFailed(string packageName, string errorMessage)
        {
            _tmpImportFailed = true;
            _tmpImportError = $"{packageName}: {errorMessage}";
            _tmpImportFinished = true;
        }

        private static void OnTmpImportCancelled(string packageName)
        {
            _tmpImportFailed = true;
            _tmpImportError = $"{packageName}: cancelled";
            _tmpImportFinished = true;
        }

        private static void PollTmpImport()
        {
            if (!_tmpImportFinished && !Directory.Exists(TmpResourcesMarker))
            {
                if (EditorApplication.timeSinceStartup - _tmpImportStartTime > TmpImportTimeoutSeconds)
                {
                    UnsubscribeTmpImport();
                    Debug.LogError("[UrpPipelineConfigurator] Timed out waiting for TMP Essential Resources import.");
                    EditorApplication.Exit(1);
                }
                return;
            }

            UnsubscribeTmpImport();

            if (_tmpImportFailed)
            {
                Debug.LogError("[UrpPipelineConfigurator] TMP Essential Resources import failed: " + _tmpImportError);
                EditorApplication.Exit(1);
                return;
            }

            try
            {
                AssetDatabase.Refresh();
                FinalizeConfiguration();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void UnsubscribeTmpImport()
        {
            EditorApplication.update -= PollTmpImport;
            AssetDatabase.importPackageCompleted -= OnTmpImportCompleted;
            AssetDatabase.importPackageFailed -= OnTmpImportFailed;
            AssetDatabase.importPackageCancelled -= OnTmpImportCancelled;
        }

        private static void FinalizeConfiguration()
        {
            ConfigureProjectSettings();
            EnsureFolder(SettingsFolder);

            UniversalRendererData rendererData = CreateOrLoadRendererData();
            CreateOrLoadUrpAsset(rendererData);
            CreateOrReplaceGlobalVolume();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Shader postShader = AssetDatabase.LoadAssetAtPath<Shader>(BunkerPostShaderPath);
            if (postShader != null && ShaderUtil.ShaderHasError(postShader))
            {
                int msgCount = ShaderUtil.GetShaderMessageCount(postShader);
                var messages = ShaderUtil.GetShaderMessages(postShader);
                for (int i = 0; i < msgCount; i++)
                {
                    Debug.LogError($"[UrpPipelineConfigurator] Shader error in {BunkerPostShaderPath}: {messages[i].message} (line {messages[i].line})");
                }
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[UrpPipelineConfigurator] Shader check passed for " + BunkerPostShaderPath + " (0 errors).");
            Debug.Log("[UrpPipelineConfigurator] TMP Resources present: " + Directory.Exists(TmpResourcesMarker));
            Debug.Log("[UrpPipelineConfigurator] URP 14 pipeline, dither feature, and Global Volume configured.");
            EditorApplication.Exit(0);
        }

        private static bool TryFindTmpPackage(out string candidate)
        {
            candidate = null;
            var pkgInfo = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.textmeshpro");
            if (pkgInfo != null && !string.IsNullOrEmpty(pkgInfo.resolvedPath))
            {
                string resolvedCandidate = Path.Combine(
                    pkgInfo.resolvedPath,
                    "Package Resources",
                    "TMP Essential Resources.unitypackage");
                if (File.Exists(resolvedCandidate))
                {
                    candidate = resolvedCandidate;
                    return true;
                }
            }

            string relativeCandidate = Path.GetFullPath(
                "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage");
            if (File.Exists(relativeCandidate))
            {
                candidate = relativeCandidate;
                return true;
            }

            Debug.LogWarning("[UrpPipelineConfigurator] TMP Essential Resources package not found; skipping import.");
            return false;
        }

        private static void ConfigureProjectSettings()
        {
            PlayerSettings.companyName = "DEADPRESS";
            PlayerSettings.productName = "DEADPRESS";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            EditorSettings.serializationMode = SerializationMode.ForceText;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            UnityEngine.Object[] playerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (playerAssets != null && playerAssets.Length > 0)
            {
                var serializedPlayer = new SerializedObject(playerAssets[0]);
                SerializedProperty activeInputHandler = serializedPlayer.FindProperty("activeInputHandler");
                if (activeInputHandler != null)
                {
                    activeInputHandler.intValue = 2; // Both (Old Input Manager + New Input System)
                    serializedPlayer.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log("[UrpPipelineConfigurator] Set activeInputHandler = 2 (Both).");
                }
                else
                {
                    Debug.LogWarning("[UrpPipelineConfigurator] Could not find activeInputHandler property on ProjectSettings.asset.");
                }
            }
        }

        private static UniversalRendererData CreateOrLoadRendererData()
        {
            Shader postShader = AssetDatabase.LoadAssetAtPath<Shader>(BunkerPostShaderPath);
            if (postShader == null)
                throw new InvalidOperationException("Missing shader asset at " + BunkerPostShaderPath);

            PostProcessData postProcessData = LoadDefaultPostProcessData();

            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.name = "DeadpressRenderer";
                AssetDatabase.CreateAsset(rendererData, RendererAssetPath);
            }

            if (postProcessData != null)
                rendererData.postProcessData = postProcessData;

            ResourceReloader.ReloadAllNullIn(rendererData, UniversalRenderPipelineAsset.packagePath);
            if (rendererData.postProcessData != null)
                ResourceReloader.ReloadAllNullIn(rendererData.postProcessData, UniversalRenderPipelineAsset.packagePath);

            // Clear existing BunkerDitherRendererFeature sub-assets on re-run to stay idempotent.
            BunkerDitherRendererFeature feature = null;
            foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
            {
                if (existing is BunkerDitherRendererFeature existingDither)
                {
                    feature = existingDither;
                    break;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<BunkerDitherRendererFeature>();
                feature.name = "BunkerDitherRendererFeature";
                feature.postShader = postShader;
                feature.passEvent = RenderPassEvent.AfterRenderingPostProcessing;
                feature.virtualResolution = new Vector2(640f, 360f);

                AssetDatabase.AddObjectToAsset(feature, rendererData);
                AssetDatabase.SaveAssets();

                var serializedRenderer = new SerializedObject(rendererData);
                SerializedProperty featuresProp = serializedRenderer.FindProperty("m_RendererFeatures");
                SerializedProperty featureMapProp = serializedRenderer.FindProperty("m_RendererFeatureMap");

                int index = featuresProp.arraySize;
                featuresProp.InsertArrayElementAtIndex(index);
                featuresProp.GetArrayElementAtIndex(index).objectReferenceValue = feature;

                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
                    throw new InvalidOperationException("Failed to obtain local file identifier for BunkerDitherRendererFeature.");

                while (featureMapProp.arraySize < featuresProp.arraySize)
                    featureMapProp.InsertArrayElementAtIndex(featureMapProp.arraySize);

                featureMapProp.GetArrayElementAtIndex(index).longValue = localId;
                serializedRenderer.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                feature.postShader = postShader;
                feature.passEvent = RenderPassEvent.AfterRenderingPostProcessing;
                feature.virtualResolution = new Vector2(640f, 360f);
            }

            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
            rendererData.SetDirty();

            return rendererData;
        }

        private static PostProcessData LoadDefaultPostProcessData()
        {
            string[] guids = AssetDatabase.FindAssets("t:PostProcessData");
            PostProcessData fallback = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<PostProcessData>(path);
                if (data == null)
                    continue;
                if (path.Contains("com.unity.render-pipelines.universal"))
                    return data;
                if (fallback == null)
                    fallback = data;
            }
            if (fallback == null)
                Debug.LogWarning("[UrpPipelineConfigurator] Could not locate PostProcessData asset.");
            return fallback;
        }

        private static UniversalRenderPipelineAsset CreateOrLoadUrpAsset(UniversalRendererData rendererData)
        {
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                urpAsset.name = "DeadpressURP";
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
            }

            urpAsset.supportsHDR = true;
            urpAsset.renderScale = 1f;
            urpAsset.msaaSampleCount = 1;
            urpAsset.shadowDistance = 14f;

            var serializedUrp = new SerializedObject(urpAsset);
            SerializedProperty softShadowsProp = serializedUrp.FindProperty("m_SoftShadowsSupported");
            if (softShadowsProp != null)
                softShadowsProp.boolValue = true;
            else
                Debug.LogWarning("[UrpPipelineConfigurator] Could not find m_SoftShadowsSupported on UniversalRenderPipelineAsset.");

            SerializedProperty addLightsModeProp = serializedUrp.FindProperty("m_AdditionalLightsRenderingMode");
            if (addLightsModeProp != null)
                addLightsModeProp.intValue = (int)LightRenderingMode.PerPixel;
            else
                Debug.LogWarning("[UrpPipelineConfigurator] Could not find m_AdditionalLightsRenderingMode on UniversalRenderPipelineAsset.");

            SerializedProperty addLightsCountProp = serializedUrp.FindProperty("m_AdditionalLightsPerObjectLimit");
            if (addLightsCountProp != null)
                addLightsCountProp.intValue = 8;
            else
                Debug.LogWarning("[UrpPipelineConfigurator] Could not find m_AdditionalLightsPerObjectLimit on UniversalRenderPipelineAsset.");

            SerializedProperty rendererListProp = serializedUrp.FindProperty("m_RendererDataList");
            if (rendererListProp != null && rendererListProp.arraySize > 0)
                rendererListProp.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;

            serializedUrp.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);

            GraphicsSettings.defaultRenderPipeline = urpAsset;

            string[] qualityNames = QualitySettings.names;
            if (qualityNames != null && qualityNames.Length > 0)
            {
                for (int i = 0; i < qualityNames.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = urpAsset;
                    QualitySettings.vSyncCount = 0;
                }
                QualitySettings.SetQualityLevel(qualityNames.Length - 1, true);
                Debug.Log($"[UrpPipelineConfigurator] Assigned DeadpressURP + vSyncCount=0 to all {qualityNames.Length} quality levels; active = {qualityNames[qualityNames.Length - 1]}.");
            }

            return urpAsset;
        }

        private static void CreateOrReplaceGlobalVolume()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeAssetPath) != null)
                AssetDatabase.DeleteAsset(VolumeAssetPath);

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "DeadpressGlobalVolume";
            AssetDatabase.CreateAsset(profile, VolumeAssetPath);

            var tonemapping = AddOverride<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var bloom = AddOverride<Bloom>(profile);
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.68f);

            var colorAdjustments = AddOverride<ColorAdjustments>(profile);
            colorAdjustments.postExposure.Override(0.08f);
            colorAdjustments.contrast.Override(24f);
            colorAdjustments.saturation.Override(-10f);

            var vignette = AddOverride<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.34f);
            vignette.color.Override(DeadpressPalette.BunkerVoid);

            var filmGrain = AddOverride<FilmGrain>(profile);
            filmGrain.type.Override(FilmGrainLookup.Medium3);
            filmGrain.intensity.Override(0.34f);
            filmGrain.response.Override(0.8f);

            var chromaticAberration = AddOverride<ChromaticAberration>(profile);
            chromaticAberration.intensity.Override(0.05f);

            EditorUtility.SetDirty(profile);
        }

        private static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            component.active = true;
            AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(component);
            return component;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
