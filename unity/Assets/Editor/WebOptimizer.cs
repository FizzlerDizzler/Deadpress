using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public class WebOptimizer
{
    private const string UserBuildSettingsTypeName = "UnityEditor.WebGL.UserBuildSettings";
    private const string CodeOptimizationPropName = "codeOptimization";

    [MenuItem("Tools/Apply Web Release Settings")]
    public static void Optimize()
    {
        NamedBuildTarget target = NamedBuildTarget.WebGL;

        LogSettings("WebGL baseline BEFORE Optimize", target);

        PlayerSettings.SetIl2CppCodeGeneration(target, Il2CppCodeGeneration.OptimizeSpeed);
        PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal);
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.stripUnusedMeshComponents = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.External;
        PlayerSettings.WebGL.initialMemorySize = 64;
        PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
        PlayerSettings.runInBackground = true;

        TrySetCodeOptimization("BuildTimes");

        AssetDatabase.SaveAssets();

        LogSettings("WebGL settings APPLIED AND SAVED", target);
    }

    private static void LogSettings(string header, NamedBuildTarget target)
    {
        string codeOpt = ReadCodeOptimizationString();
        Debug.Log(
            "[WebOptimizer] " + header + ":\n"
            + "  compressionFormat = " + PlayerSettings.WebGL.compressionFormat + "\n"
            + "  decompressionFallback = " + PlayerSettings.WebGL.decompressionFallback + "\n"
            + "  stripEngineCode = " + PlayerSettings.stripEngineCode + "\n"
            + "  managedStrippingLevel = " + PlayerSettings.GetManagedStrippingLevel(target) + "\n"
            + "  il2cppCodeGeneration = " + PlayerSettings.GetIl2CppCodeGeneration(target) + "\n"
            + "  stripUnusedMeshComponents = " + PlayerSettings.stripUnusedMeshComponents + "\n"
            + "  dataCaching = " + PlayerSettings.WebGL.dataCaching + "\n"
            + "  exceptionSupport = " + PlayerSettings.WebGL.exceptionSupport + "\n"
            + "  debugSymbolMode = " + PlayerSettings.WebGL.debugSymbolMode + "\n"
            + "  initialMemorySize = " + PlayerSettings.WebGL.initialMemorySize + "\n"
            + "  memoryGrowthMode = " + PlayerSettings.WebGL.memoryGrowthMode + "\n"
            + "  runInBackground = " + PlayerSettings.runInBackground + "\n"
            + "  vSyncCount = " + QualitySettings.vSyncCount + "\n"
            + "  targetFrameRate = " + Application.targetFrameRate + "\n"
            + "  codeOptimization = " + codeOpt);
    }

    private static Type FindType(string fullName)
    {
        Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < assemblies.Length; i++)
        {
            Type t = assemblies[i].GetType(fullName, false);
            if (t != null)
            {
                return t;
            }
        }
        return null;
    }

    private static string ReadCodeOptimizationString()
    {
        try
        {
            Type settingsType = FindType(UserBuildSettingsTypeName);
            if (settingsType == null)
            {
                return "<type not found>";
            }
            PropertyInfo prop = settingsType.GetProperty(CodeOptimizationPropName, BindingFlags.Public | BindingFlags.Static);
            if (prop == null)
            {
                return "<property not found>";
            }
            object val = prop.GetValue(null, null);
            return val != null ? val.ToString() : "<null>";
        }
        catch (Exception ex)
        {
            return "<error: " + ex.Message + ">";
        }
    }

    private static void TrySetCodeOptimization(string desiredName)
    {
        try
        {
            Type settingsType = FindType(UserBuildSettingsTypeName);
            if (settingsType == null)
            {
                Debug.LogWarning("[WebOptimizer] Could not find " + UserBuildSettingsTypeName + "; skipping codeOptimization.");
                return;
            }
            PropertyInfo prop = settingsType.GetProperty(CodeOptimizationPropName, BindingFlags.Public | BindingFlags.Static);
            if (prop == null)
            {
                Debug.LogWarning("[WebOptimizer] Could not find " + UserBuildSettingsTypeName + "." + CodeOptimizationPropName + ".");
                return;
            }
            Type enumType = prop.PropertyType;
            if (!enumType.IsEnum)
            {
                Debug.LogWarning("[WebOptimizer] Unexpected property type for codeOptimization: " + enumType.FullName);
                return;
            }
            if (Enum.IsDefined(enumType, desiredName))
            {
                object enumVal = Enum.Parse(enumType, desiredName);
                prop.SetValue(null, enumVal, null);
            }
            else
            {
                string[] names = Enum.GetNames(enumType);
                Debug.LogWarning("[WebOptimizer] Enum value '" + desiredName + "' not found on " + enumType.FullName
                    + ". Available values: " + string.Join(", ", names));
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[WebOptimizer] Failed to set codeOptimization via reflection: " + ex.Message);
        }
    }
}
