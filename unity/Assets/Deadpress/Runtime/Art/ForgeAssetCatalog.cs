using System;
using System.Collections.Generic;
using UnityEngine;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Resources-backed catalog of In-House 3D Forge URP materials, FBX prefabs, and primary meshes.
    /// Ensures forged assets remain referenced inside Windows and WebGL2 player builds.
    /// </summary>
    [CreateAssetMenu(fileName = "ForgeAssetCatalog", menuName = "Deadpress/Forge Asset Catalog")]
    public sealed class ForgeAssetCatalog : ScriptableObject
    {
        public const string ResourcesPath = "ForgeAssetCatalog";

        [Serializable]
        public sealed class MaterialEntry
        {
            public string key;
            public Material material;
        }

        [Serializable]
        public sealed class PrefabEntry
        {
            public string key;
            public GameObject prefab;
            public Mesh primaryMesh;
        }

        [SerializeField] private MaterialEntry[] materials = Array.Empty<MaterialEntry>();
        [SerializeField] private PrefabEntry[] prefabs = Array.Empty<PrefabEntry>();

        private Dictionary<string, Material> _matLookup;
        private Dictionary<string, PrefabEntry> _prefabLookup;

        public int MaterialCount
        {
            get { return materials != null ? materials.Length : 0; }
        }

        public int PrefabCount
        {
            get { return prefabs != null ? prefabs.Length : 0; }
        }

        public MaterialEntry[] Materials
        {
            get { return materials; }
        }

        public PrefabEntry[] Prefabs
        {
            get { return prefabs; }
        }

        public static ForgeAssetCatalog LoadDefault()
        {
            return Resources.Load<ForgeAssetCatalog>(ResourcesPath);
        }

        public void SetEntries(MaterialEntry[] materialEntries, PrefabEntry[] prefabEntries)
        {
            materials = materialEntries ?? Array.Empty<MaterialEntry>();
            prefabs = prefabEntries ?? Array.Empty<PrefabEntry>();
            _matLookup = null;
            _prefabLookup = null;
        }

        public bool TryGetMaterial(string key, out Material material)
        {
            EnsureLookups();
            if (string.IsNullOrEmpty(key))
            {
                material = null;
                return false;
            }
            return _matLookup.TryGetValue(key, out material) && material != null;
        }

        public bool TryGetPrefab(string key, out GameObject prefab)
        {
            EnsureLookups();
            prefab = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }
            PrefabEntry entry;
            if (_prefabLookup.TryGetValue(key, out entry) && entry != null && entry.prefab != null)
            {
                prefab = entry.prefab;
                return true;
            }
            return false;
        }

        public bool TryGetMesh(string key, out Mesh mesh)
        {
            EnsureLookups();
            mesh = null;
            if (string.IsNullOrEmpty(key))
            {
                return false;
            }
            PrefabEntry entry;
            if (_prefabLookup.TryGetValue(key, out entry) && entry != null && entry.primaryMesh != null)
            {
                mesh = entry.primaryMesh;
                return true;
            }
            return false;
        }

        private void EnsureLookups()
        {
            if (_matLookup != null && _prefabLookup != null)
            {
                return;
            }

            _matLookup = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            if (materials != null)
            {
                for (int i = 0; i < materials.Length; i++)
                {
                    MaterialEntry e = materials[i];
                    if (e != null && !string.IsNullOrEmpty(e.key) && e.material != null)
                    {
                        _matLookup[e.key] = e.material;
                    }
                }
            }

            _prefabLookup = new Dictionary<string, PrefabEntry>(StringComparer.OrdinalIgnoreCase);
            if (prefabs != null)
            {
                for (int i = 0; i < prefabs.Length; i++)
                {
                    PrefabEntry e = prefabs[i];
                    if (e != null && !string.IsNullOrEmpty(e.key) && e.prefab != null)
                    {
                        _prefabLookup[e.key] = e;
                    }
                }
            }
        }
    }
}
