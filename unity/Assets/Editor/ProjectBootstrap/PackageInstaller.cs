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
            "com.unity.render-pipelines.universal@14.0.8",
            "com.unity.textmeshpro@3.0.9",
            "com.unity.ugui@1.0.0",
            "com.unity.inputsystem@1.7.0",
            "com.unity.test-framework@1.4.6"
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
                    if (IsRequestedPackage(package.name))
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
        private static bool IsRequestedPackage(string packageName)
        {
            for (int i = 0; i < PackagesToAdd.Length; i++)
            {
                string spec = PackagesToAdd[i];
                int at = spec.IndexOf('@');
                string name = at >= 0 ? spec.Substring(0, at) : spec;
                if (string.Equals(name, packageName, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
