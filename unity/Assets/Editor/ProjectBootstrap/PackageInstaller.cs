using System;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace ProjectBootstrap
{
    public static class PackageInstaller
    {
        private const double TimeoutSeconds = 600.0;

        private static readonly string[] PackagesToAdd =
        {
            "com.unity.render-pipelines.universal",
            "com.unity.textmeshpro",
            "com.unity.ugui",
            "com.unity.inputsystem",
            "com.unity.test-framework"
        };

        private static AddAndRemoveRequest _request;
        private static double _startTime;

        public static void Install()
        {
            try
            {
                Debug.Log("[PackageInstaller] Installing packages: " + string.Join(", ", PackagesToAdd));
                _startTime = EditorApplication.timeSinceStartup;
                _request = Client.AddAndRemove(PackagesToAdd, Array.Empty<string>());
                EditorApplication.update += Poll;
            }
            catch (Exception ex)
            {
                Debug.LogError("[PackageInstaller] Exception starting AddAndRemove: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static void Poll()
        {
            if (_request == null)
            {
                EditorApplication.update -= Poll;
                Debug.LogError("[PackageInstaller] Request handle was unexpectedly null.");
                EditorApplication.Exit(1);
                return;
            }

            if (!_request.IsCompleted)
            {
                double elapsed = EditorApplication.timeSinceStartup - _startTime;
                if (elapsed > TimeoutSeconds)
                {
                    EditorApplication.update -= Poll;
                    Debug.LogError($"[PackageInstaller] Timed out after {elapsed:F1}s waiting for UPM.");
                    EditorApplication.Exit(2);
                }
                return;
            }

            EditorApplication.update -= Poll;

            if (_request.Status == StatusCode.Success)
            {
                Debug.Log("[PackageInstaller] UPM AddAndRemove succeeded.");
                foreach (var package in _request.Result)
                {
                    if (Array.IndexOf(PackagesToAdd, package.name) >= 0)
                    {
                        Debug.Log($"[PackageInstaller] Installed {package.name}@{package.version}");
                    }
                }
                AssetDatabase.Refresh();
                EditorApplication.Exit(0);
            }
            else
            {
                string err = _request.Error != null
                    ? $"{_request.Error.errorCode}: {_request.Error.message}"
                    : "Unknown UPM error";
                Debug.LogError("[PackageInstaller] UPM AddAndRemove failed: " + err);
                EditorApplication.Exit(1);
            }
        }
    }
}
