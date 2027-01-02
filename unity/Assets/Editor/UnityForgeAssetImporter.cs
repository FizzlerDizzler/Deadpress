#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Deadpress.ArtAudio;
using Deadpress.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// DEADPRESS In-House 3D Forge Unity URP/WebGL Importer.
/// Imports all forged textures & multi-material binary FBX assets under Assets/Art/Generated/,
/// builds URP Lit PBR materials (R=Metallic, A=Smoothness, OpenGL +Y Normal, AO),
/// wires multi-material FBX slots by Mat_* slot name (zero Default-Material!),
/// creates prefabs, and writes Assets/Deadpress/Resources/ForgeAssetCatalog.asset.
/// </summary>
public static class UnityForgeAssetImporter
{
    public const string RootDir = "Assets/Art/Generated";
    public const string ModelsDir = RootDir + "/Models";
    public const string TexturesDir = RootDir + "/Textures";
    public const string MaterialsDir = RootDir + "/Materials";
    public const string PrefabsDir = RootDir + "/Prefabs";
    public const string CatalogPath = "Assets/Deadpress/Resources/ForgeAssetCatalog.asset";

    private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int PropBumpMap = Shader.PropertyToID("_BumpMap");
    private static readonly int PropBumpScale = Shader.PropertyToID("_BumpScale");
    private static readonly int PropMetallicGlossMap = Shader.PropertyToID("_MetallicGlossMap");
    private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
    private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
    private static readonly int PropOcclusionMap = Shader.PropertyToID("_OcclusionMap");
    private static readonly int PropOcclusionStrength = Shader.PropertyToID("_OcclusionStrength");
    private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

    private static readonly string[] SharedMaterialKeys =
    {
        "PittedIron",
        "CharcoalIron",
        "TarnishedBrass",
        "DarkBrass",
        "StainedOak",
        "GuillotineSteel",
        "CensorRed",
        "BloodInk",
        "AgedNewsprint",
        "WoodcutSkin",
        "TweedWool",
        "GlassAmber",
        "PressCrestMedallion"
    };

    [MenuItem("Tools/3D Forge/Import & Build Prefabs")]
    public static void ImportAll()
    {
        EnsureFolder("Assets/Art");
        EnsureFolder(RootDir);
        EnsureFolder(ModelsDir);
        EnsureFolder(TexturesDir);
        EnsureFolder(MaterialsDir);
        EnsureFolder(PrefabsDir);
        EnsureFolder("Assets/Deadpress/Resources");

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null)
        {
            throw new InvalidOperationException("[3D Forge] Missing shader: Universal Render Pipeline/Lit");
        }

        // 1. Build shared Nano Banana URP PBR materials
        Dictionary<string, Material> matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        List<ForgeAssetCatalog.MaterialEntry> matEntries = new List<ForgeAssetCatalog.MaterialEntry>(SharedMaterialKeys.Length + 4);

        for (int i = 0; i < SharedMaterialKeys.Length; i++)
        {
            string key = SharedMaterialKeys[i];
            Material mat = BuildUrpMaterial(key, litShader);
            matMap[key] = mat;
            matEntries.Add(new ForgeAssetCatalog.MaterialEntry { key = key, material = mat });
        }

        // Add subtle palette-only helper materials for small accent slots (e.g. LampHot flame / BunkerVoid)
        Material bunkerVoidMat = BuildSolidAccentMaterial("BunkerVoid", DeadpressPalette.BunkerVoid, 0.05f, 0.10f, null, litShader);
        Material tungstenMat = BuildSolidAccentMaterial("TungstenAmber", DeadpressPalette.TungstenAmber, 0.15f, 0.55f, DeadpressPalette.TungstenAmber * 0.85f, litShader);
        Material lampHotMat = BuildSolidAccentMaterial("LampHot", DeadpressPalette.LampHot, 0.10f, 0.65f, DeadpressPalette.LampHot * 1.15f, litShader);
        matMap["BunkerVoid"] = bunkerVoidMat;
        matMap["TungstenAmber"] = tungstenMat;
        matMap["LampHot"] = lampHotMat;
        matEntries.Add(new ForgeAssetCatalog.MaterialEntry { key = "BunkerVoid", material = bunkerVoidMat });
        matEntries.Add(new ForgeAssetCatalog.MaterialEntry { key = "TungstenAmber", material = tungstenMat });
        matEntries.Add(new ForgeAssetCatalog.MaterialEntry { key = "LampHot", material = lampHotMat });

        // 2. Import FBX models and build multi-material prefabs
        string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { ModelsDir });
        List<ForgeAssetCatalog.PrefabEntry> prefabEntries = new List<ForgeAssetCatalog.PrefabEntry>(fbxGuids.Length);
        int defaultMatFallbacks = 0;

        for (int i = 0; i < fbxGuids.Length; i++)
        {
            string fbxPath = AssetDatabase.GUIDToAssetPath(fbxGuids[i]);
            if (!fbxPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string assetName = Path.GetFileNameWithoutExtension(fbxPath);
            ConfigureModelImporter(fbxPath);
            Mesh primaryMesh;
            int fallbacks;
            GameObject prefab = BuildPrefab(fbxPath, assetName, matMap, out primaryMesh, out fallbacks);
            defaultMatFallbacks += fallbacks;
            if (prefab != null)
            {
                prefabEntries.Add(new ForgeAssetCatalog.PrefabEntry
                {
                    key = assetName,
                    prefab = prefab,
                    primaryMesh = primaryMesh
                });
            }
        }

        // 3. Sort stably and write Resources/ForgeAssetCatalog.asset
        matEntries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
        prefabEntries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));

        ForgeAssetCatalog catalog = AssetDatabase.LoadAssetAtPath<ForgeAssetCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ForgeAssetCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        catalog.SetEntries(matEntries.ToArray(), prefabEntries.ToArray());
        EditorUtility.SetDirty(catalog);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Debug.Log("[3D Forge] IMPORT_COMPLETE materials=" + matEntries.Count
            + " prefabs=" + prefabEntries.Count
            + " fallbackSlots=" + defaultMatFallbacks
            + " catalog=" + CatalogPath);
    }

    private static void ConfigureModelImporter(string fbxPath)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        importer.globalScale = 1f;
        importer.useFileUnits = true;
        importer.bakeAxisConversion = true;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.isReadable = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importAnimation = false;
        importer.SaveAndReimport();
    }

    private static Texture2D LoadAndConfigureTexture(string suffix, string texBase, bool isNormal, bool isLinear)
    {
        string path = TexturesDir + "/" + texBase + "_" + suffix + ".png";
        if (!File.Exists(path)) return null;

        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !isNormal && !isLinear;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = true;
            importer.mipMapBias = -0.35f;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 2;
            importer.textureCompression = isNormal
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material BuildUrpMaterial(string key, Shader litShader)
    {
        string matPath = MaterialsDir + "/" + key + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(litShader);
            mat.name = key;
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = litShader;
            mat.name = key;
        }

        Texture2D albedo = LoadAndConfigureTexture("Albedo", key, false, false);
        Texture2D normal = LoadAndConfigureTexture("Normal", key, true, true);
        Texture2D metalSmooth = LoadAndConfigureTexture("MetallicSmoothness", key, false, true);
        Texture2D ao = LoadAndConfigureTexture("AO", key, false, true);

        mat.SetColor(PropBaseColor, Color.white);
        if (albedo != null) mat.SetTexture(PropBaseMap, albedo);

        if (normal != null)
        {
            mat.SetTexture(PropBumpMap, normal);
            mat.SetFloat(PropBumpScale, key == "PressCrestMedallion" ? 1.15f : 0.85f);
            mat.EnableKeyword("_NORMALMAP");
        }
        else
        {
            mat.DisableKeyword("_NORMALMAP");
        }

        if (metalSmooth != null)
        {
            mat.SetTexture(PropMetallicGlossMap, metalSmooth);
            mat.SetFloat(PropMetallic, 1f);
            mat.SetFloat(PropSmoothness, 1f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        else
        {
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
        }

        if (ao != null)
        {
            mat.SetTexture(PropOcclusionMap, ao);
            mat.SetFloat(PropOcclusionStrength, 0.72f);
            mat.EnableKeyword("_OCCLUSIONMAP");
        }
        else
        {
            mat.DisableKeyword("_OCCLUSIONMAP");
        }

        if (key == "CensorRed")
        {
            Color glow = DeadpressPalette.CensorRed * 0.14f;
            glow.a = 1f;
            mat.SetColor(PropEmissionColor, glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else if (key == "BloodInk")
        {
            Color glow = DeadpressPalette.BloodInk * 0.16f;
            glow.a = 1f;
            mat.SetColor(PropEmissionColor, glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else if (key == "GlassAmber")
        {
            Color glow = DeadpressPalette.TungstenAmber * 0.48f;
            glow.a = 1f;
            mat.SetColor(PropEmissionColor, glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor(PropEmissionColor, Color.black);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material BuildSolidAccentMaterial(
        string key,
        Color baseColor,
        float metallic,
        float smoothness,
        Color? emission,
        Shader litShader)
    {
        string matPath = MaterialsDir + "/" + key + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(litShader);
            mat.name = key;
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = litShader;
            mat.name = key;
        }

        mat.SetColor(PropBaseColor, baseColor);
        mat.SetFloat(PropMetallic, metallic);
        mat.SetFloat(PropSmoothness, smoothness);
        if (emission.HasValue)
        {
            Color em = emission.Value;
            em.a = 1f;
            mat.SetColor(PropEmissionColor, em);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor(PropEmissionColor, Color.black);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject BuildPrefab(
        string fbxPath,
        string assetName,
        Dictionary<string, Material> matMap,
        out Mesh primaryMesh,
        out int fallbackCount)
    {
        primaryMesh = null;
        fallbackCount = 0;

        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (src == null) return null;

        GameObject instance = UnityEngine.Object.Instantiate(src);
        instance.name = assetName;

        Material defaultFallback = matMap[assetName == "PressCrestMedallion" ? "PressCrestMedallion" : "PittedIron"];
        MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
        for (int rIdx = 0; rIdx < renderers.Length; rIdx++)
        {
            MeshRenderer r = renderers[rIdx];
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (primaryMesh == null && mf != null && mf.sharedMesh != null)
            {
                primaryMesh = mf.sharedMesh;
            }

            Material[] srcMats = r.sharedMaterials;
            Material[] mapped = new Material[srcMats.Length];
            for (int m = 0; m < srcMats.Length; m++)
            {
                string rawName = srcMats[m] != null ? srcMats[m].name : string.Empty;
                string key = NormalizeSlotKey(rawName, assetName);
                Material target;
                if (matMap.TryGetValue(key, out target) && target != null)
                {
                    mapped[m] = target;
                }
                else
                {
                    mapped[m] = defaultFallback;
                    fallbackCount += 1;
                    Debug.LogWarning("[3D Forge] Unmapped material slot '" + rawName + "' on " + assetName + " -> fallback " + defaultFallback.name);
                }
            }
            r.sharedMaterials = mapped;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        string prefabPath = PrefabsDir + "/" + assetName + ".prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        UnityEngine.Object.DestroyImmediate(instance);
        return saved;
    }

    private static string NormalizeSlotKey(string slotName, string assetName)
    {
        if (string.Equals(assetName, "PressCrestMedallion", StringComparison.OrdinalIgnoreCase))
        {
            return "PressCrestMedallion";
        }
        if (string.IsNullOrEmpty(slotName))
        {
            return "PittedIron";
        }
        string clean = slotName.Trim();
        if (clean.StartsWith("Mat_", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean.Substring(4);
        }
        int instIdx = clean.IndexOf(" (Instance)", StringComparison.OrdinalIgnoreCase);
        if (instIdx >= 0)
        {
            clean = clean.Substring(0, instIdx);
        }
        int dotIdx = clean.IndexOf('.');
        if (dotIdx > 0)
        {
            clean = clean.Substring(0, dotIdx);
        }
        return clean;
    }

    private static void EnsureFolder(string dir)
    {
        if (AssetDatabase.IsValidFolder(dir)) return;
        string parent = Path.GetDirectoryName(dir).Replace("\\", "/");
        string leaf = Path.GetFileName(dir);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, leaf);
    }
}
#endif
