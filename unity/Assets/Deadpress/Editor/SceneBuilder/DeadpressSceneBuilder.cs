using System;
using Deadpress.ArtAudio;
using Deadpress.Presentation;
using Deadpress.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Deadpress.Editor
{
    /// <summary>
    /// Builds and registers the DEADPRESS 3-station vertical slice scene (PrintBunkerSlice.unity).
    /// </summary>
    public static class DeadpressSceneBuilder
    {
        public const string SceneDirectory = "Assets/Deadpress/Scenes";
        public const string ScenePath = "Assets/Deadpress/Scenes/PrintBunkerSlice.unity";
        public const string VolumeProfilePath = "Assets/Deadpress/Settings/DeadpressGlobalVolume.asset";
        private const int UiLayer = 5;

        [MenuItem("Deadpress/Build Print Bunker Scene")]
        public static void BuildAndSaveScene()
        {
            EnsureFolder("Assets/Deadpress", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Global Volume
            GameObject volumeGo = new GameObject("Global Volume");
            Volume volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                throw new InvalidOperationException(
                    "Missing VolumeProfile asset at " + VolumeProfilePath);
            }
            volume.sharedProfile = profile;

            // Main Camera (excludes UI Layer 5 and World Text Layer 30 so overlay cameras composite post-dither)
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = LinotypeTabletopRig.DefaultCameraPosition;
            camGo.transform.LookAt(LinotypeTabletopRig.DefaultCameraTarget);

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = DeadpressPalette.BunkerVoid;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 45f;
            cam.fieldOfView = 42f;
            cam.allowHDR = true;
            cam.cullingMask = ~((1 << UiLayer) | (1 << BunkerShellHUD.CrispWorldTextLayer));

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.renderShadows = true;
            camGo.AddComponent<AudioListener>();

            // EventSystem using the Input System UI module; keep disabled and clear all
            // Reset() default action references so DefaultInputActions is not serialized for WebGL 1.7.0.
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            InputSystemUIInputModule uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            uiModule.enabled = false;
            uiModule.actionsAsset = null;
            uiModule.point = null;
            uiModule.move = null;
            uiModule.submit = null;
            uiModule.cancel = null;
            uiModule.leftClick = null;
            uiModule.middleClick = null;
            uiModule.rightClick = null;
            uiModule.scrollWheel = null;
            uiModule.trackedDevicePosition = null;
            uiModule.trackedDeviceOrientation = null;

            // Root coordinator hosting procedural audio, 3-station rig, input controller, HUD, and driver.
            GameObject rootGo = new GameObject("DeadpressRoot");
            ProceduralBunkerAudio audio = rootGo.AddComponent<ProceduralBunkerAudio>();
            LinotypeTabletopRig rig = rootGo.AddComponent<LinotypeTabletopRig>();
            BunkerInputController input = rootGo.AddComponent<BunkerInputController>();
            BunkerShellHUD hud = rootGo.AddComponent<BunkerShellHUD>();
            BunkerSceneDriver driver = rootGo.AddComponent<BunkerSceneDriver>();

            SerializedObject so = new SerializedObject(driver);
            so.FindProperty("rig").objectReferenceValue = rig;
            so.FindProperty("inputController").objectReferenceValue = input;
            so.FindProperty("hud").objectReferenceValue = hud;
            so.FindProperty("bunkerAudio").objectReferenceValue = audio;
            so.FindProperty("uiCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            if (!saved)
            {
                throw new InvalidOperationException("Failed to save scene to " + ScenePath);
            }

            RegisterBuildScene(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DEADPRESS] Built and saved 3-station scene at " + ScenePath + " (registered as build index 0).");
        }

        private static void RegisterBuildScene(string path)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            int extraCount = 0;
            for (int i = 0; i < existing.Length; i++)
            {
                if (!string.Equals(existing[i].path, path, StringComparison.OrdinalIgnoreCase))
                {
                    extraCount += 1;
                }
            }

            EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[extraCount + 1];
            updated[0] = new EditorBuildSettingsScene(path, true);
            int writeIdx = 1;
            for (int i = 0; i < existing.Length; i++)
            {
                if (!string.Equals(existing[i].path, path, StringComparison.OrdinalIgnoreCase))
                {
                    updated[writeIdx] = existing[i];
                    writeIdx += 1;
                }
            }

            EditorBuildSettings.scenes = updated;
        }

        private static void EnsureFolder(string parent, string childName)
        {
            string combined = parent + "/" + childName;
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, childName);
            }
        }
    }
}
