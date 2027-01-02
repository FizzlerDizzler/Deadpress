using System;
using System.Collections.Generic;
using Deadpress.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Deterministic seeded procedural PBR material, 2D glyph stamp, and 2.5D hand silhouette factory.
    /// Every color derives strictly from DeadpressPalette and every generated texture uses FilterMode.Point.
    /// </summary>
    public sealed class ProceduralNoirTextures : IDisposable
    {
        public const string KeyStainedOak = "StainedOak";
        public const string KeyPittedIron = "PittedIron";
        public const string KeyCharcoalIron = "CharcoalIron";
        public const string KeyTarnishedBrass = "TarnishedBrass";
        public const string KeyDarkBrass = "DarkBrass";
        public const string KeyAgedNewsprint = "AgedNewsprint";
        public const string KeyCensorRed = "CensorRed";
        public const string KeyBloodInk = "BloodInk";
        public const string KeyMoltenLeadEmissive = "MoltenLeadEmissive";
        public const string KeyGuillotineSteel = "GuillotineSteel";

        public const string GlyphFleuron = "slug_fleuron";
        public const string GlyphSection = "slug_sec";
        public const string GlyphAmpersand = "slug_amp";
        public const string GlyphDagger = "slug_dag";
        public const string GlyphDoubleDagger = "slug_ddag";
        public const string GlyphWireBolt = "slug_bolt";
        public const string GlyphManicule = "slug_manicule";
        public const string GlyphSunburst = "slug_sunburst";
        public const string GlyphAsterism = "slug_asterism";
        public const string GlyphPilcrow = "slug_pilcrow";
        public const string GlyphRedactedBar = "hazard_red";

        public const string FgLeftPalm = "LeftPalm";
        public const string FgRightPalm = "RightPalm";
        public const string FgIntactDigit = "IntactDigit";
        public const string FgBandagedStub = "BandagedStub";
        public const string FgBrassSplint = "BrassSplint";
        public const string FgGuillotineBladeCutout = "GuillotineBladeCutout";

        private const int GlyphSize = 48;
        private const int HandPalmSize = 96;
        private const int DigitSize = 64;
        private const int BladeSize = 96;

        private static readonly string[] OrderedGlyphKeys =
        {
            GlyphFleuron,
            GlyphSection,
            GlyphAmpersand,
            GlyphDagger,
            GlyphDoubleDagger,
            GlyphWireBolt,
            GlyphManicule,
            GlyphSunburst,
            GlyphAsterism,
            GlyphPilcrow,
            GlyphRedactedBar,
        };

        private static readonly string[] OrderedMaterialKeys =
        {
            KeyStainedOak,
            KeyPittedIron,
            KeyCharcoalIron,
            KeyTarnishedBrass,
            KeyDarkBrass,
            KeyAgedNewsprint,
            KeyCensorRed,
            KeyBloodInk,
            KeyMoltenLeadEmissive,
            KeyGuillotineSteel,
        };

        private static readonly string[] OrderedForegroundKeys =
        {
            FgLeftPalm,
            FgRightPalm,
            FgIntactDigit,
            FgBandagedStub,
            FgBrassSplint,
            FgGuillotineBladeCutout,
        };

        private static readonly int[] Bayer4x4 =
        {
             0,  8,  2, 10,
            12,  4, 14,  6,
             3, 11,  1,  9,
            15,  7, 13,  5,
        };

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropBumpMap = Shader.PropertyToID("_BumpMap");
        private static readonly int PropBumpScale = Shader.PropertyToID("_BumpScale");
        private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int PropEmissionMap = Shader.PropertyToID("_EmissionMap");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropAlphaClip = Shader.PropertyToID("_AlphaClip");
        private static readonly int PropCutoff = Shader.PropertyToID("_Cutoff");
        private static readonly int PropSurface = Shader.PropertyToID("_Surface");

        private readonly int _seed;
        private readonly Shader _urpLitShader;
        private readonly Shader _urpLitAlphaClipShader;
        private readonly Shader _urpUnlitShader;
        private readonly WoodcutPrintArt _woodcutArt;

        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>(48);
        private readonly List<Sprite> _ownedSprites = new List<Sprite>(20);
        private readonly List<Material> _ownedMaterials = new List<Material>(24);

        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>(12);
        private readonly Dictionary<string, Texture2D> _glyphTextures = new Dictionary<string, Texture2D>(12);
        private readonly Dictionary<string, Sprite> _glyphSprites = new Dictionary<string, Sprite>(12);
        private readonly Dictionary<string, Material> _glyphMaterials = new Dictionary<string, Material>(12);
        private readonly Dictionary<string, Sprite> _foregroundSprites = new Dictionary<string, Sprite>(8);
        private readonly Dictionary<string, string> _glyphAliases = new Dictionary<string, string>(48);

        private bool _disposed;

        public Material StainedOakMaterial { get; private set; }
        public Material PittedIronMaterial { get; private set; }
        public Material CharcoalIronMaterial { get; private set; }
        public Material TarnishedBrassMaterial { get; private set; }
        public Material DarkBrassMaterial { get; private set; }
        public Material AgedNewsprintMaterial { get; private set; }
        public Material CensorRedMaterial { get; private set; }
        public Material BloodInkMaterial { get; private set; }
        public Material MoltenLeadEmissiveMaterial { get; private set; }
        public Material GuillotineSteelMaterial { get; private set; }

        public Sprite LeftPalmSprite { get; private set; }
        public Sprite RightPalmSprite { get; private set; }
        public Sprite IntactDigitSprite { get; private set; }
        public Sprite BandagedStubSprite { get; private set; }
        public Sprite BrassSplintSprite { get; private set; }
        public Sprite GuillotineBladeCutoutSprite { get; private set; }

        public WoodcutPrintArt WoodcutArt { get { return _woodcutArt; } }

        public Sprite WoodcutLeftPalmSprite { get { return _woodcutArt.WoodcutLeftPalmSprite; } }
        public Sprite WoodcutRightPalmSprite { get { return _woodcutArt.WoodcutRightPalmSprite; } }
        public Sprite WoodcutFingerIntactSprite { get { return _woodcutArt.WoodcutFingerIntactSprite; } }
        public Sprite WoodcutBandagedStubSprite { get { return _woodcutArt.WoodcutBandagedStubSprite; } }
        public Sprite WoodcutBrassThimbleSprite { get { return _woodcutArt.WoodcutBrassThimbleSprite; } }
        public Sprite WoodcutIronKnuckleSplintSprite { get { return _woodcutArt.WoodcutIronKnuckleSplintSprite; } }
        public Sprite WoodcutBloodNibSprite { get { return _woodcutArt.WoodcutBloodNibSprite; } }

        public Material WoodcutLeftPalmMaterial { get { return _woodcutArt.WoodcutLeftPalmMaterial; } }
        public Material WoodcutRightPalmMaterial { get { return _woodcutArt.WoodcutRightPalmMaterial; } }
        public Material WoodcutFingerIntactMaterial { get { return _woodcutArt.WoodcutFingerIntactMaterial; } }
        public Material WoodcutBandagedStubMaterial { get { return _woodcutArt.WoodcutBandagedStubMaterial; } }
        public Material WoodcutBrassThimbleMaterial { get { return _woodcutArt.WoodcutBrassThimbleMaterial; } }
        public Material WoodcutIronKnuckleSplintMaterial { get { return _woodcutArt.WoodcutIronKnuckleSplintMaterial; } }
        public Material WoodcutBloodNibMaterial { get { return _woodcutArt.WoodcutBloodNibMaterial; } }

        public Material DecreeOrderSlipMaterial { get { return _woodcutArt.DecreeOrderSlipMaterial; } }
        public Sprite DecreeOrderSlipSprite { get { return _woodcutArt.DecreeOrderSlipSprite; } }
        public Material BloodInkStainDecalMaterial { get { return _woodcutArt.BloodInkStainDecalMaterial; } }
        public Sprite BloodInkStainDecalSprite { get { return _woodcutArt.BloodInkStainDecalSprite; } }
        public IReadOnlyDictionary<string, Material> TypeDieFaceplateMaterials
        {
            get { return _woodcutArt.TypeDieFaceplateMaterials; }
        }

        public static IReadOnlyList<string> MaterialKeys { get { return OrderedMaterialKeys; } }
        public static IReadOnlyList<string> GlyphKeys { get { return OrderedGlyphKeys; } }
        public static IReadOnlyList<string> ForegroundSpriteKeys { get { return OrderedForegroundKeys; } }
        public static IReadOnlyList<string> WoodcutHandKeys { get { return WoodcutPrintArt.HandKeys; } }
        public static IReadOnlyList<string> TypeDieArchetypeKeys { get { return WoodcutPrintArt.ArchetypeKeys; } }

        public int MaterialCount { get { return _materials.Count; } }
        public int GlyphCount { get { return _glyphSprites.Count; } }
        public int ForegroundSpriteCount { get { return _foregroundSprites.Count; } }
        public int WoodcutHandCount { get { return _woodcutArt.HandCount; } }
        public int ProofPlateCount { get { return _woodcutArt.ProofPlateCount; } }
        public int TypeDieFaceplateCount { get { return _woodcutArt.TypeDieFaceplateCount; } }

        public ProceduralNoirTextures(int seed = 1924)
        {
            _seed = seed == 0 ? 1924 : seed;
            _urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (_urpLitShader == null)
            {
                Material keepLit = Resources.Load<Material>("ShaderKeepers/KeepLitNormal");
                if (keepLit != null)
                {
                    _urpLitShader = keepLit.shader;
                }
            }

            _urpUnlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (_urpUnlitShader == null)
            {
                Material keepUnlit = Resources.Load<Material>("ShaderKeepers/KeepUnlit");
                if (keepUnlit != null)
                {
                    _urpUnlitShader = keepUnlit.shader;
                }
            }

            if (_urpLitShader == null)
            {
                Debug.LogError("[DEADPRESS] Shader 'Universal Render Pipeline/Lit' not found; falling back to Unlit.");
                _urpLitShader = _urpUnlitShader;
            }

            _urpLitAlphaClipShader = Shader.Find("Universal Render Pipeline/Lit");
            if (_urpLitAlphaClipShader == null)
            {
                Material keepAlphaClip = Resources.Load<Material>("ShaderKeepers/KeepLitAlphaClip");
                if (keepAlphaClip != null)
                {
                    _urpLitAlphaClipShader = keepAlphaClip.shader;
                }
            }
            if (_urpLitAlphaClipShader == null)
            {
                _urpLitAlphaClipShader = _urpLitShader;
            }

            RegisterGlyphAliases();
            BuildPbrMaterials();
            BuildGlyphSpritesAndMaterials();
            BuildForegroundSprites();
            _woodcutArt = new WoodcutPrintArt(_seed, _urpLitShader, _urpLitAlphaClipShader, _urpUnlitShader, NormalizeGlyphKey);
        }

        public Material GetMaterial(string key)
        {
            if (string.IsNullOrEmpty(key)) return PittedIronMaterial;
            Material mat;
            if (_materials.TryGetValue(key, out mat)) return mat;
            string compact = CompactKey(key);
            foreach (KeyValuePair<string, Material> pair in _materials)
            {
                if (CompactKey(pair.Key) == compact) return pair.Value;
            }
            return PittedIronMaterial;
        }

        public Sprite GetGlyphSprite(string idOrName)
        {
            string normalized = NormalizeGlyphKey(idOrName);
            Sprite sprite;
            if (_glyphSprites.TryGetValue(normalized, out sprite)) return sprite;
            return _glyphSprites[GlyphFleuron];
        }

        public Sprite GetGlyphSprite(int glyphIndex)
        {
            int idx = WrapGlyphIndex(glyphIndex);
            return _glyphSprites[OrderedGlyphKeys[idx]];
        }

        public Texture2D GetGlyphTexture(string idOrName)
        {
            string normalized = NormalizeGlyphKey(idOrName);
            Texture2D tex;
            if (_glyphTextures.TryGetValue(normalized, out tex)) return tex;
            return _glyphTextures[GlyphFleuron];
        }

        public Material GetGlyphMaterial(string idOrName)
        {
            string normalized = NormalizeGlyphKey(idOrName);
            Material mat;
            if (_glyphMaterials.TryGetValue(normalized, out mat)) return mat;
            return _glyphMaterials[GlyphFleuron];
        }

        public Material GetGlyphMaterial(int glyphIndex)
        {
            int idx = WrapGlyphIndex(glyphIndex);
            return _glyphMaterials[OrderedGlyphKeys[idx]];
        }

        public Sprite GetForegroundSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return LeftPalmSprite;
            Sprite sprite;
            if (_foregroundSprites.TryGetValue(key, out sprite)) return sprite;
            string compact = CompactKey(key);
            foreach (KeyValuePair<string, Sprite> pair in _foregroundSprites)
            {
                if (CompactKey(pair.Key) == compact) return pair.Value;
            }
            return LeftPalmSprite;
        }

        public Sprite GetWoodcutHandSprite(string key)
        {
            return _woodcutArt.GetHandSprite(key);
        }

        public Texture2D GetWoodcutHandTexture(string key)
        {
            return _woodcutArt.GetHandTexture(key);
        }

        public Material GetWoodcutHandMaterial(string key)
        {
            return _woodcutArt.GetHandMaterial(key);
        }

        public Material GetHandHoverMaterial(string key)
        {
            return _woodcutArt.GetHandHoverMaterial(key);
        }

        public Material CreateCensorRedHoverVariant(Material source, string variantName = null)
        {
            return _woodcutArt.CreateCensorRedHoverVariant(source, variantName);
        }

        public Texture2D GetProofPlateTexture(string glyphKey, bool hasGraftedDie)
        {
            return _woodcutArt.GetProofPlateTexture(glyphKey, hasGraftedDie);
        }

        public Sprite GetProofPlateSprite(string glyphKey, bool hasGraftedDie)
        {
            return _woodcutArt.GetProofPlateSprite(glyphKey, hasGraftedDie);
        }

        public Sprite GetProofPlateSprite(int glyphIndex, bool hasGraftedDie)
        {
            int idx = WrapGlyphIndex(glyphIndex);
            return _woodcutArt.GetProofPlateSprite(OrderedGlyphKeys[idx], hasGraftedDie);
        }

        public Material GetProofPlateMaterial(string glyphKey, bool hasGraftedDie)
        {
            return _woodcutArt.GetProofPlateMaterial(glyphKey, hasGraftedDie);
        }

        public Material GetProofPlateMaterial(int glyphIndex, bool hasGraftedDie)
        {
            int idx = WrapGlyphIndex(glyphIndex);
            return _woodcutArt.GetProofPlateMaterial(OrderedGlyphKeys[idx], hasGraftedDie);
        }

        public Material GetTypeDieFaceplateMaterial(string archetypeKey)
        {
            return _woodcutArt.GetTypeDieFaceplateMaterial(archetypeKey);
        }

        public Sprite GetTypeDieFaceplateSprite(string archetypeKey)
        {
            return _woodcutArt.GetTypeDieFaceplateSprite(archetypeKey);
        }

        public Texture2D GetTypeDieFaceplateTexture(string archetypeKey)
        {
            return _woodcutArt.GetTypeDieFaceplateTexture(archetypeKey);
        }

        public static int WrapGlyphIndex(int glyphIndex)
        {
            int count = OrderedGlyphKeys.Length;
            int m = glyphIndex % count;
            return m < 0 ? m + count : m;
        }

        public string NormalizeGlyphKey(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName)) return GlyphFleuron;
            string compact = CompactKey(idOrName);
            string canonical;
            if (_glyphAliases.TryGetValue(compact, out canonical)) return canonical;
            return GlyphFleuron;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_woodcutArt != null)
            {
                _woodcutArt.Dispose();
            }

            for (int i = 0; i < _ownedSprites.Count; i++)
            {
                SafeDestroy(_ownedSprites[i]);
            }
            _ownedSprites.Clear();

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                SafeDestroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                SafeDestroy(_ownedTextures[i]);
            }
            _ownedTextures.Clear();

            _materials.Clear();
            _glyphTextures.Clear();
            _glyphSprites.Clear();
            _glyphMaterials.Clear();
            _foregroundSprites.Clear();
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static string CompactKey(string raw)
        {
            char[] buf = new char[raw.Length];
            int len = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '_' || c == '-' || c == ' ' || c == '.') continue;
                if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                buf[len++] = c;
            }
            return new string(buf, 0, len);
        }

        private void RegisterGlyphAliases()
        {
            AddAlias(GlyphFleuron, "slugfleuron", "fleuron", "leaf", "ornament");
            AddAlias(GlyphSection, "slugsec", "sec", "section", "sectionmark");
            AddAlias(GlyphAmpersand, "slugamp", "amp", "ampersand", "and");
            AddAlias(GlyphDagger, "slugdag", "dag", "dagger", "obelisk");
            AddAlias(GlyphDoubleDagger, "slugddag", "ddag", "doubledagger", "diesis");
            AddAlias(GlyphWireBolt, "slugbolt", "bolt", "wirebolt", "lightning", "telegraph");
            AddAlias(GlyphManicule, "slugmanicule", "manicule", "hand", "pointer", "wild");
            AddAlias(GlyphSunburst, "slugsunburst", "sunburst", "seal", "masthead");
            AddAlias(GlyphAsterism, "slugasterism", "asterism", "triplestar", "jackpot");
            AddAlias(GlyphPilcrow, "slugpilcrow", "pilcrow", "paragraph", "para");
            AddAlias(GlyphRedactedBar, "hazardred", "hazard", "redacted", "redactedbar", "censor", "censorbar", "blackout");
        }

        private void AddAlias(string canonical, params string[] names)
        {
            _glyphAliases[CompactKey(canonical)] = canonical;
            for (int i = 0; i < names.Length; i++)
            {
                _glyphAliases[CompactKey(names[i])] = canonical;
            }
        }

        private void BuildPbrMaterials()
        {
            StainedOakMaterial = RegisterMaterial(KeyStainedOak, BuildStainedOak());
            PittedIronMaterial = RegisterMaterial(KeyPittedIron, BuildPittedIron());
            CharcoalIronMaterial = RegisterMaterial(KeyCharcoalIron, BuildCharcoalIron());
            TarnishedBrassMaterial = RegisterMaterial(KeyTarnishedBrass, BuildBrass(false));
            DarkBrassMaterial = RegisterMaterial(KeyDarkBrass, BuildBrass(true));
            AgedNewsprintMaterial = RegisterMaterial(KeyAgedNewsprint, BuildAgedNewsprint());
            CensorRedMaterial = RegisterMaterial(KeyCensorRed, BuildCensorRed());
            BloodInkMaterial = RegisterMaterial(KeyBloodInk, BuildBloodInk());
            MoltenLeadEmissiveMaterial = RegisterMaterial(KeyMoltenLeadEmissive, BuildMoltenLead());
            GuillotineSteelMaterial = RegisterMaterial(KeyGuillotineSteel, BuildGuillotineSteel());
        }

        private Material RegisterMaterial(string key, Material mat)
        {
            mat.name = "DEADPRESS_" + key;
            _materials[key] = mat;
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateLitMaterial(
            Texture2D albedo,
            Texture2D normalMap,
            float bumpScale,
            float metallic,
            float smoothness,
            Color? emissionColor = null,
            Texture2D emissionMap = null)
        {
            Material mat = new Material(_urpLitShader);
            mat.SetColor(PropBaseColor, Color.white);
            if (albedo != null) mat.SetTexture(PropBaseMap, albedo);
            mat.SetFloat(PropMetallic, metallic);
            mat.SetFloat(PropSmoothness, smoothness);

            if (normalMap != null)
            {
                mat.SetTexture(PropBumpMap, normalMap);
                mat.SetFloat(PropBumpScale, bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (emissionColor.HasValue)
            {
                mat.SetColor(PropEmissionColor, emissionColor.Value);
                if (emissionMap != null)
                {
                    mat.SetTexture(PropEmissionMap, emissionMap);
                }
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return mat;
        }

        private Material BuildStainedOak()
        {
            const int size = 64;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x101;

            for (int y = 0; y < size; y++)
            {
                int plankIndex = y / 16;
                int localY = y % 16;
                bool isSeam = (localY == 0 || localY == 15);
                float plankTone = 0.85f + 0.30f * Hash01(plankIndex, 7, s);
                float knotX = 12f + 40f * Hash01(plankIndex, 13, s);
                float knotY = plankIndex * 16f + 8f;

                for (int x = 0; x < size; x++)
                {
                    float dx = (x - knotX) * 0.45f;
                    float dy = (y - knotY) * 1.4f;
                    float knot = Mathf.Exp(-(dx * dx + dy * dy) * 0.045f);
                    float wave = Mathf.Sin((y + plankIndex * 3.1f + Mathf.Sin(x * 0.14f + plankIndex) * 1.8f) * 1.15f);
                    float grain = 0.5f + 0.5f * wave;
                    float n = ValueNoise(x * 0.25f, y * 0.65f, s);
                    float stain = ValueNoise(x * 0.09f + 4f, y * 0.09f + 2f, s + 19);

                    float h = 0.45f + grain * 0.28f + n * 0.16f - knot * 0.28f;
                    if (isSeam) h = 0.08f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(DeadpressPalette.BunkerVoid, DeadpressPalette.StainedOak, Clamp01(h * plankTone + 0.15f));
                    c = Color.Lerp(c, DeadpressPalette.DarkBrass, grain * 0.18f * (1f - stain));
                    if (stain > 0.66f) c = Color.Lerp(c, DeadpressPalette.CharcoalIron, (stain - 0.66f) * 1.4f);
                    if (knot > 0.45f) c = Color.Lerp(c, DeadpressPalette.BunkerVoid, (knot - 0.45f) * 1.1f);
                    if (isSeam) c = DeadpressPalette.BunkerVoid;
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_StainedOak_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_StainedOak_Normal", heights, size, 2.2f);
            return CreateLitMaterial(albedo, normal, 0.9f, 0.02f, 0.24f);
        }

        private Material BuildPittedIron()
        {
            const int size = 128;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x202;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float coarse = ValueNoise(x * 0.12f, y * 0.12f, s);
                    float fine = ValueNoise(x * 0.52f, y * 0.52f, s + 31);
                    float pit = Hash01(x, y, s + 53) > 0.90f ? 0.30f : 0f;

                    bool plateBorder = x < 2 || y < 2 || x >= size - 2 || y >= size - 2 || x == 64 || y == 64;
                    float rivet = RivetHeight(x % 64, y % 64, 64);

                    float h = 0.54f + (coarse - 0.5f) * 0.24f + (fine - 0.5f) * 0.18f - pit + rivet * 0.42f;
                    if (plateBorder) h = 0.12f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(DeadpressPalette.CharcoalIron, DeadpressPalette.PittedIron, Clamp01(h));
                    if (coarse > 0.68f && fine > 0.55f)
                    {
                        c = Color.Lerp(c, DeadpressPalette.StainedOak, 0.26f);
                    }
                    if (rivet > 0.2f)
                    {
                        c = Color.Lerp(c, DeadpressPalette.DarkBrass, rivet * 0.35f);
                    }
                    if (plateBorder) c = DeadpressPalette.BunkerVoid;
                    if (pit > 0f) c = Color.Lerp(c, DeadpressPalette.BunkerVoid, 0.55f);
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_PittedIron_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_PittedIron_Normal", heights, size, 2.8f);
            return CreateLitMaterial(albedo, normal, 1.0f, 0.78f, 0.36f);
        }

        private Material BuildCharcoalIron()
        {
            const int size = 128;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x303;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float macro = ValueNoise(x * 0.08f, y * 0.08f, s);
                    float brush = ValueNoise(x * 0.09f, y * 0.75f, s + 11);
                    float dimple = Hash01(x / 2, y / 2, s + 71) > 0.92f ? 0.22f : 0f;
                    bool seam = (y % 64 == 0) || (x % 64 == 0);

                    float h = 0.42f + (macro - 0.5f) * 0.22f + (brush - 0.5f) * 0.14f - dimple;
                    if (seam) h = 0.08f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(DeadpressPalette.BunkerVoid, DeadpressPalette.CharcoalIron, Clamp01(h + 0.22f));
                    c = Color.Lerp(c, DeadpressPalette.PittedIron, Clamp01((macro + brush) * 0.36f));
                    if (seam) c = DeadpressPalette.BunkerVoid;
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_CharcoalIron_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_CharcoalIron_Normal", heights, size, 2.0f);
            return CreateLitMaterial(albedo, normal, 0.85f, 0.72f, 0.30f);
        }

        private Material BuildBrass(bool darkVariant)
        {
            const int size = 64;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ (darkVariant ? 0x404 : 0x505);

            Color shadowTone = darkVariant ? DeadpressPalette.BunkerVoid : DeadpressPalette.DarkBrass;
            Color baseTone = darkVariant ? DeadpressPalette.DarkBrass : DeadpressPalette.TarnishedBrass;
            Color highlightTone = darkVariant ? DeadpressPalette.TarnishedBrass : DeadpressPalette.LampHot;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float streak = ValueNoise(x * 0.09f, y * 0.82f, s);
                    float tarnish = ValueNoise(x * 0.14f + 7f, y * 0.14f + 3f, s + 29);
                    bool groove = (x == 2 || x == size - 3 || y == 2 || y == size - 3);
                    bool rim = (x < 2 || x >= size - 2 || y < 2 || y >= size - 2);
                    float h = 0.56f + (streak - 0.5f) * 0.18f - (tarnish > 0.65f ? 0.14f : 0f);
                    if (groove) h = 0.18f;
                    if (rim) h = 0.72f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(shadowTone, baseTone, Clamp01(h * 1.15f));
                    if (streak > 0.72f && tarnish < 0.60f)
                    {
                        c = Color.Lerp(c, highlightTone, (streak - 0.72f) * (darkVariant ? 0.9f : 1.35f));
                    }
                    if (tarnish > 0.68f)
                    {
                        c = Color.Lerp(c, DeadpressPalette.StainedOak, (tarnish - 0.68f) * 1.1f);
                    }
                    if (groove) c = Color.Lerp(DeadpressPalette.BunkerVoid, DeadpressPalette.DarkBrass, 0.35f);
                    pixels[y * size + x] = c;
                }
            }

            string tag = darkVariant ? "DarkBrass" : "TarnishedBrass";
            Texture2D albedo = MakeTexture("TEX_" + tag + "_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_" + tag + "_Normal", heights, size, 1.8f);
            return CreateLitMaterial(albedo, normal, 0.7f, darkVariant ? 0.85f : 0.90f, darkVariant ? 0.40f : 0.56f);
        }

        private Material BuildAgedNewsprint()
        {
            const int size = 128;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x606;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float pulp = ValueNoise(x * 0.25f, y * 0.25f, s);
                    float fiber = ValueNoise(x * 0.85f, y * 0.16f, s + 41);
                    float speck = Hash01(x, y, s + 97);
                    float edgeX = Mathf.Min(x, size - 1 - x) / (float)(size * 0.5f);
                    float edgeY = Mathf.Min(y, size - 1 - y) / (float)(size * 0.5f);
                    float foxing = 1f - Clamp01(Mathf.Min(edgeX, edgeY) * 2.2f);

                    float h = 0.50f + (pulp - 0.5f) * 0.18f + (fiber - 0.5f) * 0.12f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = DeadpressPalette.AgedNewsprint;
                    c = Color.Lerp(c, DeadpressPalette.TarnishedBrass, Clamp01((pulp - 0.35f) * 0.35f + foxing * 0.28f));
                    if (speck > 0.965f) c = Color.Lerp(c, DeadpressPalette.StainedOak, 0.55f);
                    if (speck < 0.015f) c = Color.Lerp(c, DeadpressPalette.CharcoalIron, 0.35f);
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_AgedNewsprint_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_AgedNewsprint_Normal", heights, size, 1.1f);
            return CreateLitMaterial(albedo, normal, 0.45f, 0.0f, 0.10f);
        }

        private Material BuildCensorRed()
        {
            const int size = 64;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x707;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float smear = ValueNoise(x * 0.08f, y * 0.48f, s);
                    float grain = ValueNoise(x * 0.45f, y * 0.45f, s + 23);
                    float h = 0.45f + (smear - 0.5f) * 0.30f + (grain - 0.5f) * 0.14f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(DeadpressPalette.BloodInk, DeadpressPalette.CensorRed, Clamp01(0.28f + smear * 0.85f));
                    if (grain > 0.82f && smear < 0.35f) c = Color.Lerp(c, DeadpressPalette.BunkerVoid, 0.45f);
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_CensorRed_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_CensorRed_Normal", heights, size, 1.6f);
            Color subtleGlow = DeadpressPalette.CensorRed * 0.22f;
            subtleGlow.a = 1f;
            return CreateLitMaterial(albedo, normal, 0.65f, 0.04f, 0.22f, subtleGlow);
        }

        private Material BuildBloodInk()
        {
            const int size = 64;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x808;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float pool = ValueNoise(x * 0.12f, y * 0.12f, s);
                    float ripple = Mathf.Sin((x * 0.25f + y * 0.18f) + pool * 3.0f) * 0.5f + 0.5f;
                    float h = 0.50f + (pool - 0.5f) * 0.22f + (ripple - 0.5f) * 0.12f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(DeadpressPalette.BunkerVoid, DeadpressPalette.BloodInk, Clamp01(0.35f + pool * 0.72f));
                    if (pool > 0.76f) c = Color.Lerp(c, DeadpressPalette.CensorRed, (pool - 0.76f) * 1.4f);
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_BloodInk_Albedo", size, pixels, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_BloodInk_Normal", heights, size, 1.3f);
            Color subtleGlow = DeadpressPalette.BloodInk * 0.18f;
            subtleGlow.a = 1f;
            return CreateLitMaterial(albedo, normal, 0.55f, 0.08f, 0.76f, subtleGlow);
        }

        private Material BuildMoltenLead()
        {
            const int size = 64;
            Color[] albedoPx = new Color[size * size];
            Color[] emissivePx = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0x909;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float flow = ValueNoise(x * 0.11f, y * 0.11f, s);
                    float fissure = ValueNoise(x * 0.22f + 11f, y * 0.22f + 5f, s + 37);
                    float heat = Clamp01((flow * 0.58f + fissure * 0.52f - 0.22f) * 1.45f);
                    float crust = heat < 0.34f ? 1f : 0f;

                    heights[y * size + x] = Clamp01(0.35f + heat * 0.35f + crust * 0.18f);

                    Color baseCol = Color.Lerp(DeadpressPalette.CharcoalIron, DeadpressPalette.BloodInk, heat);
                    baseCol = Color.Lerp(baseCol, DeadpressPalette.TungstenAmber, Clamp01((heat - 0.30f) * 1.6f));
                    baseCol = Color.Lerp(baseCol, DeadpressPalette.LampHot, Clamp01((heat - 0.72f) * 2.8f));
                    albedoPx[y * size + x] = baseCol;

                    Color em = Color.Lerp(DeadpressPalette.BunkerVoid, DeadpressPalette.CensorRed, Clamp01((heat - 0.18f) * 1.1f));
                    em = Color.Lerp(em, DeadpressPalette.TungstenAmber, Clamp01((heat - 0.35f) * 1.5f));
                    em = Color.Lerp(em, DeadpressPalette.LampHot, Clamp01((heat - 0.70f) * 2.5f));
                    emissivePx[y * size + x] = em;
                }
            }

            Texture2D albedo = MakeTexture("TEX_MoltenLead_Albedo", size, albedoPx, false, TextureWrapMode.Repeat);
            Texture2D emissionMap = MakeTexture("TEX_MoltenLead_Emission", size, emissivePx, false, TextureWrapMode.Repeat);
            Texture2D normal = HeightToNormal("TEX_MoltenLead_Normal", heights, size, 1.9f);
            Color hdrGlow = DeadpressPalette.TungstenAmber * 2.6f;
            hdrGlow.a = 1f;
            return CreateLitMaterial(albedo, normal, 0.75f, 0.35f, 0.62f, hdrGlow, emissionMap);
        }

        private Material BuildGuillotineSteel()
        {
            const int size = 128;
            Color[] pixels = new Color[size * size];
            float[] heights = new float[size * size];
            int s = _seed ^ 0xA0A;

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                float bevel = v < 0.16f ? (1f - v / 0.16f) : 0f;
                for (int x = 0; x < size; x++)
                {
                    float scratch = ValueNoise(x * 0.08f, y * 0.85f, s);
                    float grime = ValueNoise(x * 0.15f + 2f, y * 0.15f + 9f, s + 43);
                    float h = 0.50f + (scratch - 0.5f) * 0.18f - bevel * 0.25f;
                    heights[y * size + x] = Clamp01(h);

                    Color c = Color.Lerp(DeadpressPalette.CharcoalIron, DeadpressPalette.PittedIron, Clamp01(0.45f + scratch * 0.55f));
                    c = Color.Lerp(c, DeadpressPalette.AgedNewsprint, bevel * 0.58f);
                    if (v < 0.03f) c = Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.LampHot, 0.45f);
                    else if (grime > 0.76f && v > 0.18f) c = Color.Lerp(c, DeadpressPalette.BunkerVoid, 0.42f);
                    pixels[y * size + x] = c;
                }
            }

            Texture2D albedo = MakeTexture("TEX_GuillotineSteel_Albedo", size, pixels, false, TextureWrapMode.Clamp);
            Texture2D normal = HeightToNormal("TEX_GuillotineSteel_Normal", heights, size, 1.7f);
            return CreateLitMaterial(albedo, normal, 0.8f, 0.96f, 0.74f);
        }

        private void BuildGlyphSpritesAndMaterials()
        {
            for (int i = 0; i < OrderedGlyphKeys.Length; i++)
            {
                string key = OrderedGlyphKeys[i];
                Color[] pixels = RasterizeGlyph(key, _seed + i * 79);
                Texture2D tex = MakeTexture("TEX_Glyph_" + key, GlyphSize, pixels, false, TextureWrapMode.Clamp);
                Sprite sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, GlyphSize, GlyphSize),
                    new Vector2(0.5f, 0.5f),
                    GlyphSize,
                    0u,
                    SpriteMeshType.FullRect);
                sprite.name = "SPR_Glyph_" + key;
                _ownedSprites.Add(sprite);

                Material mat = CreateGlyphQuadMaterial(key, tex);
                _glyphTextures[key] = tex;
                _glyphSprites[key] = sprite;
                _glyphMaterials[key] = mat;
            }
        }

        private Material CreateGlyphQuadMaterial(string key, Texture2D tex)
        {
            Material mat = new Material(_urpLitShader);
            mat.name = "MAT_Glyph_" + key;
            mat.SetColor(PropBaseColor, Color.white);
            mat.SetTexture(PropBaseMap, tex);
            mat.SetFloat(PropMetallic, 0.02f);
            mat.SetFloat(PropSmoothness, 0.08f);
            mat.SetFloat(PropSurface, 0f);
            mat.SetFloat(PropAlphaClip, 1f);
            mat.SetFloat(PropCutoff, 0.40f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;

            if (key == GlyphRedactedBar)
            {
                Color em = DeadpressPalette.CensorRed * 0.45f;
                em.a = 1f;
                mat.SetColor(PropEmissionColor, em);
                mat.SetTexture(PropEmissionMap, tex);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (key == GlyphAsterism)
            {
                Color em = DeadpressPalette.TungstenAmber * 0.32f;
                em.a = 1f;
                mat.SetColor(PropEmissionColor, em);
                mat.SetTexture(PropEmissionMap, tex);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else if (key == GlyphManicule)
            {
                Color em = DeadpressPalette.DarkBrass * 0.25f;
                em.a = 1f;
                mat.SetColor(PropEmissionColor, em);
                mat.SetTexture(PropEmissionMap, tex);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            _ownedMaterials.Add(mat);
            return mat;
        }

        private Color[] RasterizeGlyph(string key, int localSeed)
        {
            const int n = GlyphSize;
            Color[] buf = new Color[n * n];

            bool isHazard = key == GlyphRedactedBar;
            bool isWild = key == GlyphManicule;
            bool isJackpot = key == GlyphAsterism || key == GlyphSunburst;

            Color borderCol = isHazard ? DeadpressPalette.CensorRed : (isWild || isJackpot ? DeadpressPalette.TarnishedBrass : DeadpressPalette.DarkBrass);
            Color ink = DeadpressPalette.BunkerVoid;
            Color inkAlt = DeadpressPalette.CharcoalIron;
            Color paper = isHazard
                ? Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.38f)
                : DeadpressPalette.AgedNewsprint;

            // Die-cut aged newsprint ticket plate with corner notches and brass border frame.
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int dx = Mathf.Min(x, n - 1 - x);
                    int dy = Mathf.Min(y, n - 1 - y);
                    if (dx + dy < 3)
                    {
                        buf[y * n + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    bool outerEdge = dx == 0 || dy == 0 || (dx + dy == 3);
                    bool brassFrame = (dx == 2 || dy == 2) && dx >= 2 && dy >= 2;
                    bool innerTick = (dx == 4 && (dy == 4 || dy == 5)) || (dy == 4 && (dx == 4 || dx == 5));
                    float paperGrain = Hash01(x, y, localSeed);
                    bool bayerEdge = (dx <= 4 || dy <= 4) && BayerThreshold(x, y) < 0.28f;

                    Color c = paper;
                    if (paperGrain > 0.88f) c = Color.Lerp(c, DeadpressPalette.TarnishedBrass, 0.28f);
                    if (bayerEdge) c = Color.Lerp(c, DeadpressPalette.DarkBrass, 0.30f);
                    if (innerTick) c = borderCol;
                    if (brassFrame) c = borderCol;
                    if (outerEdge) c = DeadpressPalette.BunkerVoid;
                    buf[y * n + x] = c;
                }
            }

            if (key == GlyphFleuron)
            {
                // Symmetrical printer's leaf/trefoil ornament.
                FillEllipse(buf, n, 24f, 30f, 6.5f, 9f, ink);
                FillEllipse(buf, n, 16f, 22f, 7.5f, 5f, ink);
                FillEllipse(buf, n, 32f, 22f, 7.5f, 5f, ink);
                FillEllipse(buf, n, 24f, 31f, 2.2f, 4.5f, paper);
                FillRect(buf, n, 22, 10, 4, 15, ink);
                FillEllipse(buf, n, 19f, 12f, 4.5f, 2.2f, ink);
                FillEllipse(buf, n, 29f, 12f, 4.5f, 2.2f, ink);
                FillRect(buf, n, 19, 8, 10, 2, inkAlt);
                FillDisk(buf, n, 12f, 31f, 2.2f, borderCol);
                FillDisk(buf, n, 36f, 31f, 2.2f, borderCol);
            }
            else if (key == GlyphSection)
            {
                // Double-S legal section mark with central diamond loop.
                DrawRing(buf, n, 24f, 32f, 8.2f, 3.6f, ink);
                FillRect(buf, n, 24, 30, 10, 8, paper);
                FillDisk(buf, n, 31.5f, 34.5f, 2.7f, ink);
                DrawRing(buf, n, 24f, 24f, 8.2f, 3.6f, ink);
                DrawRing(buf, n, 24f, 16f, 8.2f, 3.6f, ink);
                FillRect(buf, n, 14, 10, 10, 8, paper);
                FillDisk(buf, n, 16.5f, 13.5f, 2.7f, ink);
                DrawLine(buf, n, 18f, 28f, 30f, 20f, 3.0f, ink);
                DrawLine(buf, n, 18f, 20f, 30f, 28f, 2.0f, inkAlt);
                FillDisk(buf, n, 24f, 24f, 2.6f, paper);
            }
            else if (key == GlyphAmpersand)
            {
                // Heavy 1920s serif ampersand.
                DrawRing(buf, n, 22f, 32f, 7.2f, 3.1f, ink);
                DrawRing(buf, n, 20f, 17f, 9.2f, 3.4f, ink);
                FillRect(buf, n, 26, 17, 7, 10, paper);
                DrawLine(buf, n, 17f, 27f, 33f, 9f, 4.4f, ink);
                DrawLine(buf, n, 26f, 12f, 35f, 23f, 3.2f, ink);
                FillRect(buf, n, 30, 21, 9, 3, ink);
                FillRect(buf, n, 31, 8, 8, 3, inkAlt);
            }
            else if (key == GlyphDagger)
            {
                // Single printer's dagger / obelisk.
                FillRect(buf, n, 22, 10, 4, 29, ink);
                FillRect(buf, n, 14, 27, 20, 4, ink);
                FillRect(buf, n, 12, 26, 4, 6, inkAlt);
                FillRect(buf, n, 32, 26, 4, 6, inkAlt);
                DrawLine(buf, n, 24f, 40f, 20f, 34f, 2.5f, ink);
                DrawLine(buf, n, 24f, 40f, 28f, 34f, 2.5f, ink);
                FillTriangle(buf, n, 24f, 8f, 19f, 15f, 29f, 15f, ink);
                FillDisk(buf, n, 24f, 29f, 2.0f, borderCol);
            }
            else if (key == GlyphDoubleDagger)
            {
                // Diesis / double dagger mark.
                FillRect(buf, n, 22, 9, 4, 30, ink);
                FillRect(buf, n, 13, 30, 22, 4, ink);
                FillRect(buf, n, 13, 14, 22, 4, ink);
                FillRect(buf, n, 11, 29, 3, 6, inkAlt);
                FillRect(buf, n, 34, 29, 3, 6, inkAlt);
                FillRect(buf, n, 11, 13, 3, 6, inkAlt);
                FillRect(buf, n, 34, 13, 3, 6, inkAlt);
                FillRect(buf, n, 20, 38, 8, 2, ink);
                FillRect(buf, n, 20, 8, 8, 2, ink);
                FillDiamond(buf, n, 24f, 24f, 4.2f, borderCol);
            }
            else if (key == GlyphWireBolt)
            {
                // Sharp angular telegraph lightning bolt.
                FillTriangle(buf, n, 29f, 40f, 15f, 22f, 26f, 22f, ink);
                FillTriangle(buf, n, 34f, 26f, 19f, 8f, 23f, 26f, ink);
                DrawLine(buf, n, 28f, 38f, 18f, 24f, 2.0f, DeadpressPalette.TungstenAmber);
                DrawLine(buf, n, 29f, 24f, 21f, 11f, 1.8f, DeadpressPalette.TungstenAmber);
                FillRect(buf, n, 10, 36, 6, 2, inkAlt);
                FillRect(buf, n, 32, 10, 6, 2, inkAlt);
            }
            else if (key == GlyphManicule)
            {
                // Wild pointing printer's hand (manicule) pointing right.
                FillRect(buf, n, 7, 17, 7, 14, ink);
                FillRect(buf, n, 8, 19, 5, 10, DeadpressPalette.TungstenAmber);
                FillDisk(buf, n, 10.5f, 21f, 1.4f, ink);
                FillEllipse(buf, n, 21f, 23f, 8.5f, 6.8f, ink);
                FillEllipse(buf, n, 21f, 23f, 5.8f, 4.4f, DeadpressPalette.TarnishedBrass);
                // Extended index finger pointing right.
                FillRect(buf, n, 25, 25, 15, 5, ink);
                FillRect(buf, n, 25, 26, 13, 3, DeadpressPalette.LampHot);
                // Curled thumb & knuckle folds.
                FillEllipse(buf, n, 21f, 30f, 4.5f, 2.8f, ink);
                FillRect(buf, n, 24, 17, 7, 7, ink);
                FillRect(buf, n, 25, 19, 5, 2, DeadpressPalette.TarnishedBrass);
                FillRect(buf, n, 25, 22, 5, 1, DeadpressPalette.TarnishedBrass);
                DrawLine(buf, n, 38f, 27.5f, 42f, 27.5f, 1.8f, DeadpressPalette.CensorRed);
            }
            else if (key == GlyphSunburst)
            {
                // Art Deco 8-ray radiating masthead seal.
                for (int r = 0; r < 8; r++)
                {
                    float ang = r * Mathf.PI * 0.25f;
                    float len = (r % 2 == 0) ? 16.5f : 12.0f;
                    float tx = 24f + Mathf.Cos(ang) * len;
                    float ty = 24f + Mathf.Sin(ang) * len;
                    float px = -Mathf.Sin(ang) * 2.8f;
                    float py = Mathf.Cos(ang) * 2.8f;
                    Color rayCol = (r % 2 == 0) ? ink : DeadpressPalette.DarkBrass;
                    FillTriangle(buf, n, tx, ty, 24f + px, 24f + py, 24f - px, 24f - py, rayCol);
                }
                DrawRing(buf, n, 24f, 24f, 8.0f, 2.8f, ink);
                FillDisk(buf, n, 24f, 24f, 5.2f, DeadpressPalette.TarnishedBrass);
                FillDisk(buf, n, 24f, 24f, 2.8f, ink);
            }
            else if (key == GlyphAsterism)
            {
                // Rare jackpot: three stars arranged in a triangle.
                DrawStar6(buf, n, 24f, 33f, 7.6f, ink, DeadpressPalette.LampHot);
                DrawStar6(buf, n, 15f, 16f, 7.2f, ink, DeadpressPalette.TungstenAmber);
                DrawStar6(buf, n, 33f, 16f, 7.2f, ink, DeadpressPalette.TungstenAmber);
            }
            else if (key == GlyphPilcrow)
            {
                // Classic reversed-P paragraph mark.
                FillRect(buf, n, 24, 9, 4, 29, ink);
                FillRect(buf, n, 31, 9, 4, 29, ink);
                FillRect(buf, n, 18, 35, 19, 4, ink);
                FillRect(buf, n, 21, 8, 17, 3, inkAlt);
                FillEllipse(buf, n, 19f, 28f, 8.5f, 9.2f, ink);
                FillRect(buf, n, 24, 19, 4, 16, ink);
                FillRect(buf, n, 28, 19, 3, 16, paper);
            }
            else
            {
                // RedactedBar: thick censor bars + black ink smear + diagonal red slash.
                for (int y = 10; y <= 38; y += 7)
                {
                    FillRect(buf, n, 8, y, 32, 2, DeadpressPalette.StainedOak);
                }
                FillRect(buf, n, 7, 27, 34, 9, ink);
                FillRect(buf, n, 8, 13, 32, 8, ink);
                DrawLine(buf, n, 7f, 11f, 41f, 37f, 4.4f, DeadpressPalette.CensorRed);
                DrawLine(buf, n, 9f, 36f, 39f, 12f, 2.6f, DeadpressPalette.BloodInk);
                // Splatters for unmistakable hazard read at 640x360.
                FillDisk(buf, n, 12f, 38f, 2.2f, DeadpressPalette.BloodInk);
                FillDisk(buf, n, 37f, 10f, 2.4f, DeadpressPalette.CensorRed);
                FillDisk(buf, n, 40f, 24f, 1.8f, ink);
                FillDisk(buf, n, 9f, 23f, 1.6f, DeadpressPalette.CensorRed);
            }

            // Stamp ink distress pass so glyphs feel inked on real lead/paper.
            for (int y = 4; y < n - 4; y++)
            {
                for (int x = 4; x < n - 4; x++)
                {
                    Color c = buf[y * n + x];
                    if (c.a < 0.5f) continue;
                    float r = Hash01(x, y, localSeed + 313);
                    if (r > 0.965f && c == ink)
                    {
                        buf[y * n + x] = Color.Lerp(ink, DeadpressPalette.PittedIron, 0.45f);
                    }
                }
            }

            return buf;
        }

        private void BuildForegroundSprites()
        {
            LeftPalmSprite = RegisterForegroundSprite(FgLeftPalm, RasterizePalm(true), HandPalmSize, new Vector2(0.5f, 0.15f));
            RightPalmSprite = RegisterForegroundSprite(FgRightPalm, RasterizePalm(false), HandPalmSize, new Vector2(0.5f, 0.15f));
            IntactDigitSprite = RegisterForegroundSprite(FgIntactDigit, RasterizeIntactDigit(), DigitSize, new Vector2(0.5f, 0.12f));
            BandagedStubSprite = RegisterForegroundSprite(FgBandagedStub, RasterizeBandagedStub(), DigitSize, new Vector2(0.5f, 0.12f));
            BrassSplintSprite = RegisterForegroundSprite(FgBrassSplint, RasterizeBrassSplint(), DigitSize, new Vector2(0.5f, 0.12f));
            GuillotineBladeCutoutSprite = RegisterForegroundSprite(FgGuillotineBladeCutout, RasterizeGuillotineBlade(), BladeSize, new Vector2(0.5f, 0.90f));
        }

        private Sprite RegisterForegroundSprite(string key, Color[] pixels, int size, Vector2 pivot)
        {
            Texture2D tex = MakeTexture("TEX_FG_" + key, size, pixels, false, TextureWrapMode.Clamp);
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, size, size),
                pivot,
                size,
                0u,
                SpriteMeshType.FullRect);
            sprite.name = "SPR_FG_" + key;
            _ownedSprites.Add(sprite);
            _foregroundSprites[key] = sprite;
            return sprite;
        }

        private Color[] RasterizePalm(bool isLeft)
        {
            const int n = HandPalmSize;
            Color[] buf = new Color[n * n];
            Color outline = DeadpressPalette.BunkerVoid;
            Color sleeve = DeadpressPalette.CharcoalIron;
            Color sleeveHi = DeadpressPalette.PittedIron;
            Color cuff = Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.35f);
            Color skinShadow = Color.Lerp(DeadpressPalette.StainedOak, DeadpressPalette.DarkBrass, 0.38f);
            Color skinMid = Color.Lerp(DeadpressPalette.DarkBrass, DeadpressPalette.AgedNewsprint, 0.45f);
            Color skinLit = Color.Lerp(DeadpressPalette.TarnishedBrass, DeadpressPalette.AgedNewsprint, 0.58f);

            // Heavy charcoal tweed sleeve at bottom.
            FillQuad(buf, n, 12f, 2f, 84f, 2f, 78f, 28f, 18f, 28f, outline);
            FillQuad(buf, n, 15f, 4f, 81f, 4f, 76f, 26f, 20f, 26f, sleeve);
            FillQuad(buf, n, 20f, 20f, 75f, 20f, 73f, 25f, 22f, 25f, sleeveHi);

            // Soiled newsprint cuff + brass cufflink.
            FillQuad(buf, n, 18f, 27f, 78f, 27f, 76f, 38f, 20f, 38f, outline);
            FillQuad(buf, n, 20f, 29f, 76f, 29f, 74f, 36f, 22f, 36f, cuff);
            FillDisk(buf, n, 28f, 32.5f, 3.2f, DeadpressPalette.TarnishedBrass);
            FillDisk(buf, n, 27.5f, 33.5f, 1.3f, DeadpressPalette.LampHot);
            FillEllipse(buf, n, 64f, 33f, 8f, 2.5f, DeadpressPalette.CharcoalIron);

            // Broad dorsal palm silhouette.
            FillEllipse(buf, n, 48f, 57f, 31f, 22f, outline);
            FillEllipse(buf, n, 48f, 57f, 28.5f, 19.5f, skinShadow);
            FillEllipse(buf, n, 48f, 61f, 25f, 15f, skinMid);
            FillEllipse(buf, n, 48f, 69f, 22f, 6.5f, skinLit);

            // Dorsal knuckle bases and tendon ridges.
            for (int t = 0; t < 4; t++)
            {
                float tx = 28f + t * 13f;
                DrawLine(buf, n, tx, 42f, tx + (t - 1.5f) * 1.4f, 70f, 1.8f, skinShadow);
                DrawLine(buf, n, tx + 1.8f, 43f, tx + 1.8f + (t - 1.5f) * 1.4f, 68f, 1.0f, skinLit);
                FillDisk(buf, n, tx + (t - 1.5f) * 1.2f, 72f, 4.2f, skinLit);
            }

            // Scar and printer's ink grime across back of palm.
            DrawLine(buf, n, 31f, 54f, 52f, 61f, 1.6f, DeadpressPalette.BloodInk);
            FillEllipse(buf, n, 68f, 53f, 6.5f, 4.5f, DeadpressPalette.CharcoalIron);

            // Bayer stipple shading pass.
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int idx = y * n + x;
                    if (buf[idx].a > 0.5f && y < 48 && BayerThreshold(x, y) < 0.16f)
                    {
                        buf[idx] = Color.Lerp(buf[idx], outline, 0.35f);
                    }
                }
            }

            if (!isLeft) FlipHorizontal(buf, n);
            return buf;
        }

        private Color[] RasterizeIntactDigit()
        {
            const int n = DigitSize;
            Color[] buf = new Color[n * n];
            Color outline = DeadpressPalette.BunkerVoid;
            Color skinShadow = Color.Lerp(DeadpressPalette.StainedOak, DeadpressPalette.DarkBrass, 0.36f);
            Color skinMid = Color.Lerp(DeadpressPalette.DarkBrass, DeadpressPalette.AgedNewsprint, 0.48f);
            Color skinLit = Color.Lerp(DeadpressPalette.TarnishedBrass, DeadpressPalette.AgedNewsprint, 0.62f);

            FillCapsule(buf, n, 32f, 8f, 32f, 52f, 12.5f, outline);
            FillCapsule(buf, n, 32f, 8f, 32f, 52f, 10.2f, skinShadow);
            FillCapsule(buf, n, 31f, 9f, 31f, 51f, 7.6f, skinMid);
            FillCapsule(buf, n, 29f, 14f, 29f, 47f, 3.6f, skinLit);

            // Heavy black printer's ink smudge on fingertip.
            FillCapsule(buf, n, 32f, 46f, 32f, 53f, 8.8f, DeadpressPalette.CharcoalIron);

            // Dirty newsprint fingernail.
            FillEllipse(buf, n, 32f, 49.5f, 5.2f, 6.2f, Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.35f));

            // Joint knuckle creases.
            DrawLine(buf, n, 24f, 23f, 40f, 23f, 1.5f, skinShadow);
            DrawLine(buf, n, 24f, 37f, 40f, 37f, 1.5f, skinShadow);
            return buf;
        }

        private Color[] RasterizeBandagedStub()
        {
            const int n = DigitSize;
            Color[] buf = new Color[n * n];
            Color outline = DeadpressPalette.BunkerVoid;
            Color gauze = Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.25f);
            Color blood = DeadpressPalette.BloodInk;
            Color red = DeadpressPalette.CensorRed;

            // Truncated stump wrapped tightly in soiled gauze.
            FillCapsule(buf, n, 32f, 8f, 32f, 28f, 13.0f, outline);
            FillCapsule(buf, n, 32f, 8f, 32f, 28f, 10.5f, gauze);

            // Crossed bandage wraps.
            DrawLine(buf, n, 22f, 14f, 42f, 22f, 2.2f, DeadpressPalette.DarkBrass);
            DrawLine(buf, n, 42f, 14f, 22f, 24f, 2.0f, blood);
            DrawLine(buf, n, 22f, 20f, 42f, 26f, 1.8f, DeadpressPalette.AgedNewsprint);

            // Vivid censor-red seepage crown soaking the top of the gauze + drip bead.
            FillEllipse(buf, n, 32f, 29f, 10.5f, 6.8f, red);
            FillEllipse(buf, n, 32f, 29f, 6.8f, 4.0f, blood);
            FillDisk(buf, n, 27f, 21f, 2.8f, blood);
            FillDisk(buf, n, 27f, 16f, 2.0f, red);
            return buf;
        }

        private Color[] RasterizeBrassSplint()
        {
            const int n = DigitSize;
            Color[] buf = new Color[n * n];
            Color outline = DeadpressPalette.BunkerVoid;
            Color brassDark = DeadpressPalette.DarkBrass;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color hot = DeadpressPalette.LampHot;

            // Mechanical prosthetic finger plate.
            FillRect(buf, n, 21, 7, 22, 48, outline);
            FillRect(buf, n, 23, 9, 18, 44, brassDark);
            FillRect(buf, n, 25, 11, 12, 40, brass);
            FillRect(buf, n, 26, 12, 3, 38, hot);

            // Hinged iron knuckle joints with amber rivets.
            FillRect(buf, n, 20, 20, 24, 5, outline);
            FillDisk(buf, n, 32f, 22.5f, 4.2f, DeadpressPalette.CharcoalIron);
            FillDisk(buf, n, 32f, 22.5f, 2.0f, DeadpressPalette.TungstenAmber);

            FillRect(buf, n, 20, 36, 24, 5, outline);
            FillDisk(buf, n, 32f, 38.5f, 4.2f, DeadpressPalette.CharcoalIron);
            FillDisk(buf, n, 32f, 38.5f, 2.0f, DeadpressPalette.TungstenAmber);

            // Tip cap plate.
            FillRect(buf, n, 23, 50, 18, 4, outline);
            FillRect(buf, n, 24, 51, 16, 2, hot);
            return buf;
        }

        private Color[] RasterizeGuillotineBlade()
        {
            const int n = BladeSize;
            Color[] buf = new Color[n * n];
            int s = _seed ^ 0xB0B;

            // Heavy angled steel blade from y=86 down to diagonal cutting edge (y=26 left -> y=8 right).
            for (int y = 0; y < n; y++)
            {
                for (int x = 4; x < n - 4; x++)
                {
                    float t = (x - 4f) / (n - 9f);
                    float edgeY = 26f - t * 18f;
                    if (y > 88 || y < edgeY) continue;

                    float distEdge = y - edgeY;
                    bool border = x == 4 || x == n - 5 || y == 88 || distEdge < 1.5f;
                    float streak = ValueNoise(x * 0.14f, y * 0.72f, s);

                    Color c = Color.Lerp(DeadpressPalette.CharcoalIron, DeadpressPalette.PittedIron, Clamp01(0.45f + streak * 0.55f));
                    if (y >= 74) c = Color.Lerp(c, DeadpressPalette.DarkBrass, 0.35f);
                    if (distEdge < 9f) c = Color.Lerp(c, DeadpressPalette.AgedNewsprint, (1f - distEdge / 9f) * 0.65f);
                    if (distEdge < 3f) c = Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.LampHot, 0.55f);
                    if (distEdge >= 4f && distEdge < 16f && streak > 0.72f && x > 32 && x < 72)
                    {
                        c = Color.Lerp(c, DeadpressPalette.BloodInk, 0.55f);
                    }
                    if (border) c = distEdge < 1.5f ? DeadpressPalette.AgedNewsprint : DeadpressPalette.BunkerVoid;
                    buf[y * n + x] = c;
                }
            }

            // Brass mounting rivets along top spine.
            for (int i = 0; i < 5; i++)
            {
                float rx = 14f + i * 17f;
                FillDisk(buf, n, rx, 80f, 3.2f, DeadpressPalette.BunkerVoid);
                FillDisk(buf, n, rx, 80f, 2.2f, DeadpressPalette.TarnishedBrass);
                FillDisk(buf, n, rx - 0.6f, 80.7f, 0.9f, DeadpressPalette.LampHot);
            }

            return buf;
        }

        private Texture2D MakeTexture(string name, int size, Color[] pixels, bool linear, TextureWrapMode wrap)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false, linear);
            tex.name = name;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = wrap;
            tex.anisoLevel = 0;
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _ownedTextures.Add(tex);
            return tex;
        }

        private Texture2D HeightToNormal(string name, float[] heights, int size, float strength)
        {
            Color[] normals = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int yUp = (y + 1) % size;
                int yDown = (y + size - 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xRight = (x + 1) % size;
                    int xLeft = (x + size - 1) % size;

                    float dx = (heights[y * size + xRight] - heights[y * size + xLeft]) * strength;
                    float dy = (heights[yUp * size + x] - heights[yDown * size + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    // Alpha = 1.0 keeps RG/AG (DXT5nm/BC5) and RGB normal unpacking both exact.
                    normals[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return MakeTexture(name, size, normals, true, TextureWrapMode.Repeat);
        }

        private static float RivetHeight(int lx, int ly, int tile)
        {
            int[] coords = { 6, tile - 7 };
            float best = 0f;
            for (int iy = 0; iy < 2; iy++)
            {
                for (int ix = 0; ix < 2; ix++)
                {
                    float dx = lx - coords[ix];
                    float dy = ly - coords[iy];
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 3.4f)
                    {
                        float v = 1f - d / 3.4f;
                        if (v > best) best = v;
                    }
                }
            }
            return best;
        }

        private static float BayerThreshold(int x, int y)
        {
            return Bayer4x4[(y & 3) * 4 + (x & 3)] / 16f;
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = h ^ (h >> 16);
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float xf = x - xi;
            float yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);

            float a = Hash01(xi, yi, seed);
            float b = Hash01(xi + 1, yi, seed);
            float c = Hash01(xi, yi + 1, seed);
            float d = Hash01(xi + 1, yi + 1, seed);

            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        private static void FlipHorizontal(Color[] buf, int n)
        {
            for (int y = 0; y < n; y++)
            {
                int row = y * n;
                for (int x = 0; x < n / 2; x++)
                {
                    int other = row + (n - 1 - x);
                    Color tmp = buf[row + x];
                    buf[row + x] = buf[other];
                    buf[other] = tmp;
                }
            }
        }

        private static void SetPx(Color[] buf, int n, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= n || y >= n) return;
            buf[y * n + x] = c;
        }

        private static void FillRect(Color[] buf, int n, int x, int y, int w, int h, Color c)
        {
            for (int py = y; py < y + h; py++)
            {
                for (int px = x; px < x + w; px++)
                {
                    SetPx(buf, n, px, py, c);
                }
            }
        }

        private static void FillDisk(Color[] buf, int n, float cx, float cy, float r, Color c)
        {
            float r2 = r * r;
            int minX = Mathf.FloorToInt(cx - r);
            int maxX = Mathf.CeilToInt(cx + r);
            int minY = Mathf.FloorToInt(cy - r);
            int maxY = Mathf.CeilToInt(cy + r);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx * dx + dy * dy <= r2) SetPx(buf, n, x, y, c);
                }
            }
        }

        private static void FillEllipse(Color[] buf, int n, float cx, float cy, float rx, float ry, Color c)
        {
            int minX = Mathf.FloorToInt(cx - rx);
            int maxX = Mathf.CeilToInt(cx + rx);
            int minY = Mathf.FloorToInt(cy - ry);
            int maxY = Mathf.CeilToInt(cy + ry);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    if (nx * nx + ny * ny <= 1f) SetPx(buf, n, x, y, c);
                }
            }
        }

        private static void DrawRing(Color[] buf, int n, float cx, float cy, float r, float thickness, Color c)
        {
            float outer = r + thickness * 0.5f;
            float inner = Mathf.Max(0f, r - thickness * 0.5f);
            float o2 = outer * outer;
            float i2 = inner * inner;
            int minX = Mathf.FloorToInt(cx - outer);
            int maxX = Mathf.CeilToInt(cx + outer);
            int minY = Mathf.FloorToInt(cy - outer);
            int maxY = Mathf.CeilToInt(cy + outer);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d2 = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d2 <= o2 && d2 >= i2) SetPx(buf, n, x, y, c);
                }
            }
        }

        private static void DrawLine(Color[] buf, int n, float x0, float y0, float x1, float y1, float width, Color c)
        {
            float r = width * 0.5f;
            float vx = x1 - x0;
            float vy = y1 - y0;
            float lenSq = vx * vx + vy * vy;
            int minX = Mathf.FloorToInt(Mathf.Min(x0, x1) - r - 1f);
            int maxX = Mathf.CeilToInt(Mathf.Max(x0, x1) + r + 1f);
            int minY = Mathf.FloorToInt(Mathf.Min(y0, y1) - r - 1f);
            int maxY = Mathf.CeilToInt(Mathf.Max(y0, y1) + r + 1f);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float proj = lenSq > 0.0001f ? Clamp01(((x - x0) * vx + (y - y0) * vy) / lenSq) : 0f;
                    float px = x0 + vx * proj;
                    float py = y0 + vy * proj;
                    float dx = x - px;
                    float dy = y - py;
                    if (dx * dx + dy * dy <= r * r) SetPx(buf, n, x, y, c);
                }
            }
        }

        private static void FillCapsule(Color[] buf, int n, float x0, float y0, float x1, float y1, float radius, Color c)
        {
            DrawLine(buf, n, x0, y0, x1, y1, radius * 2f, c);
        }

        private static void FillDiamond(Color[] buf, int n, float cx, float cy, float r, Color c)
        {
            int minX = Mathf.FloorToInt(cx - r);
            int maxX = Mathf.CeilToInt(cx + r);
            int minY = Mathf.FloorToInt(cy - r);
            int maxY = Mathf.CeilToInt(cy + r);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (Mathf.Abs(x - cx) + Mathf.Abs(y - cy) <= r) SetPx(buf, n, x, y, c);
                }
            }
        }

        private static void FillTriangle(Color[] buf, int n, float ax, float ay, float bx, float by, float cx, float cy, Color col)
        {
            int minX = Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx)));
            int maxX = Mathf.CeilToInt(Mathf.Max(ax, Mathf.Max(bx, cx)));
            int minY = Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy)));
            int maxY = Mathf.CeilToInt(Mathf.Max(ay, Mathf.Max(by, cy)));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float e1 = Edge(ax, ay, bx, by, x, y);
                    float e2 = Edge(bx, by, cx, cy, x, y);
                    float e3 = Edge(cx, cy, ax, ay, x, y);
                    bool allPos = e1 >= -0.01f && e2 >= -0.01f && e3 >= -0.01f;
                    bool allNeg = e1 <= 0.01f && e2 <= 0.01f && e3 <= 0.01f;
                    if (allPos || allNeg) SetPx(buf, n, x, y, col);
                }
            }
        }

        private static void FillQuad(Color[] buf, int n, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, Color col)
        {
            FillTriangle(buf, n, ax, ay, bx, by, cx, cy, col);
            FillTriangle(buf, n, ax, ay, cx, cy, dx, dy, col);
        }

        private static void DrawStar6(Color[] buf, int n, float cx, float cy, float r, Color outerCol, Color coreCol)
        {
            for (int i = 0; i < 3; i++)
            {
                float ang = i * (Mathf.PI / 3f);
                float dx = Mathf.Cos(ang) * r;
                float dy = Mathf.Sin(ang) * r;
                DrawLine(buf, n, cx - dx, cy - dy, cx + dx, cy + dy, 3.0f, outerCol);
            }
            FillDisk(buf, n, cx, cy, r * 0.42f, outerCol);
            FillDisk(buf, n, cx, cy, r * 0.24f, coreCol);
        }

        private static float Edge(float ax, float ay, float bx, float by, float px, float py)
        {
            return (px - ax) * (by - ay) - (py - ay) * (bx - ax);
        }
    }
}
