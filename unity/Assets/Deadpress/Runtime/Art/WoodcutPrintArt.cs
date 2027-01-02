using System;
using System.Collections.Generic;
using Deadpress.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Deterministic procedural 2.5D woodcut hand cutouts (128x128 palm / 96x128 digits),
    /// crisp 96x96 two-tone proof-sheet glyph plates (standard and Type-Die grafted variants),
    /// alpha-clipped ink splatter blotches, compact 48x48 Sundry emblems, and station print props.
    /// Every pixel color derives exclusively from DeadpressPalette and uses FilterMode.Point.
    /// </summary>
    public sealed class WoodcutPrintArt : IDisposable
    {
        public const string HandLeftPalm = "WoodcutLeftPalm";
        public const string HandRightPalm = "WoodcutRightPalm";
        public const string HandFingerIntact = "WoodcutFingerIntact";
        public const string HandBandagedStub = "WoodcutBandagedStub";
        public const string HandBrassThimble = "WoodcutBrassThimble";
        public const string HandIronKnuckleSplint = "WoodcutIronKnuckleSplint";
        public const string HandBloodNib = "WoodcutBloodNib";

        public const string ArchetypePressure = "Pressure";
        public const string ArchetypeInkScaling = "InkScaling";
        public const string ArchetypeCrucibleFlesh = "CrucibleFlesh";
        public const string ArchetypeSabotage = "Sabotage";

        public const string SundryKeroseneFlask = "kerosene_flask";
        public const string SundryBenzineRag = "benzine_rag";
        public const string SundryLeadRation = "lead_ration";
        public const string SundryBoneBurnisher = "bone_burnisher";
        public const string SundrySmuggledRagPaper = "smuggled_rag_paper";
        public const string SundryPneumaticBribe = "pneumatic_bribe";
        public const string SundryBloodTallowTaper = "blood_tallow_taper";
        public const string SundryRosinChalk = "rosin_chalk";

        public const int InkSplatterVariantCount = 4;

        private const int PalmWidth = 128;
        private const int PalmHeight = 128;
        private const int DigitWidth = 96;
        private const int DigitHeight = 128;
        private const int ProofPlateSize = 96;
        private const int DecreeWidth = 128;
        private const int DecreeHeight = 160;
        private const int StainSize = 128;
        private const int FaceplateSize = 96;
        private const int InkSplatterSize = 96;
        private const int SundrySize = 48;
        private const float DefaultCutoff = 0.40f;

        private static readonly string[] OrderedHandKeys =
        {
            HandLeftPalm,
            HandRightPalm,
            HandFingerIntact,
            HandBandagedStub,
            HandBrassThimble,
            HandIronKnuckleSplint,
            HandBloodNib
        };

        private static readonly string[] OrderedArchetypeKeys =
        {
            ArchetypePressure,
            ArchetypeInkScaling,
            ArchetypeCrucibleFlesh,
            ArchetypeSabotage
        };

        private static readonly string[] OrderedSundryKeys =
        {
            SundryKeroseneFlask,
            SundryBenzineRag,
            SundryLeadRation,
            SundryBoneBurnisher,
            SundrySmuggledRagPaper,
            SundryPneumaticBribe,
            SundryBloodTallowTaper,
            SundryRosinChalk
        };

        private static readonly int[] Bayer4x4 =
        {
             0,  8,  2, 10,
            12,  4, 14,  6,
             3, 11,  1,  9,
            15,  7, 13,  5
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
        private static readonly int PropAlphaToMask = Shader.PropertyToID("_AlphaToMask");
        private static readonly int PropCutoff = Shader.PropertyToID("_Cutoff");
        private static readonly int PropCull = Shader.PropertyToID("_Cull");
        private static readonly int PropSurface = Shader.PropertyToID("_Surface");
        private static readonly int PropBlend = Shader.PropertyToID("_Blend");
        private static readonly int PropSrcBlend = Shader.PropertyToID("_SrcBlend");
        private static readonly int PropDstBlend = Shader.PropertyToID("_DstBlend");
        private static readonly int PropZWrite = Shader.PropertyToID("_ZWrite");
        private static readonly int PropReceiveShadows = Shader.PropertyToID("_ReceiveShadows");

        private readonly int _seed;
        private readonly Shader _urpLitShader;
        private readonly Shader _urpLitAlphaClipShader;
        private readonly Shader _urpUnlitShader;
        private readonly Func<string, string> _normalizeGlyphKey;

        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>(96);
        private readonly List<Sprite> _ownedSprites = new List<Sprite>(48);
        private readonly List<Material> _ownedMaterials = new List<Material>(64);

        private readonly Dictionary<string, Texture2D> _handTextures = new Dictionary<string, Texture2D>(8);
        private readonly Dictionary<string, Sprite> _handSprites = new Dictionary<string, Sprite>(8);
        private readonly Dictionary<string, Material> _handMaterials = new Dictionary<string, Material>(8);
        private readonly Dictionary<string, Material> _handHoverMaterials = new Dictionary<string, Material>(8);
        private readonly Dictionary<string, string> _handAliases = new Dictionary<string, string>(32);

        private readonly Dictionary<string, Texture2D> _proofStdTextures = new Dictionary<string, Texture2D>(12);
        private readonly Dictionary<string, Sprite> _proofStdSprites = new Dictionary<string, Sprite>(12);
        private readonly Dictionary<string, Material> _proofStdMaterials = new Dictionary<string, Material>(12);
        private readonly Dictionary<string, Texture2D> _proofGraftTextures = new Dictionary<string, Texture2D>(12);
        private readonly Dictionary<string, Sprite> _proofGraftSprites = new Dictionary<string, Sprite>(12);
        private readonly Dictionary<string, Material> _proofGraftMaterials = new Dictionary<string, Material>(12);

        private readonly Dictionary<string, Texture2D> _faceplateTextures = new Dictionary<string, Texture2D>(4);
        private readonly Dictionary<string, Sprite> _faceplateSprites = new Dictionary<string, Sprite>(4);
        private readonly Dictionary<string, Material> _faceplateMaterials = new Dictionary<string, Material>(4);
        private readonly Dictionary<string, string> _archetypeAliases = new Dictionary<string, string>(24);

        private readonly Texture2D[] _inkSplatterTextures = new Texture2D[InkSplatterVariantCount];
        private readonly Sprite[] _inkSplatterSprites = new Sprite[InkSplatterVariantCount];
        private readonly Material[] _inkSplatterMaterials = new Material[InkSplatterVariantCount];

        private readonly Dictionary<string, Texture2D> _sundryTextures = new Dictionary<string, Texture2D>(8);
        private readonly Dictionary<string, Sprite> _sundrySprites = new Dictionary<string, Sprite>(8);
        private readonly Dictionary<string, Material> _sundryMaterials = new Dictionary<string, Material>(8);
        private readonly Dictionary<string, string> _sundryAliases = new Dictionary<string, string>(32);

        private int _inkSplatterCount;
        private bool _disposed;

        public Sprite WoodcutLeftPalmSprite { get; private set; }
        public Sprite WoodcutRightPalmSprite { get; private set; }
        public Sprite WoodcutFingerIntactSprite { get; private set; }
        public Sprite WoodcutBandagedStubSprite { get; private set; }
        public Sprite WoodcutBrassThimbleSprite { get; private set; }
        public Sprite WoodcutIronKnuckleSplintSprite { get; private set; }
        public Sprite WoodcutBloodNibSprite { get; private set; }

        public Material WoodcutLeftPalmMaterial { get; private set; }
        public Material WoodcutRightPalmMaterial { get; private set; }
        public Material WoodcutFingerIntactMaterial { get; private set; }
        public Material WoodcutBandagedStubMaterial { get; private set; }
        public Material WoodcutBrassThimbleMaterial { get; private set; }
        public Material WoodcutIronKnuckleSplintMaterial { get; private set; }
        public Material WoodcutBloodNibMaterial { get; private set; }

        public Texture2D DecreeOrderSlipTexture { get; private set; }
        public Sprite DecreeOrderSlipSprite { get; private set; }
        public Material DecreeOrderSlipMaterial { get; private set; }

        public Texture2D BloodInkStainDecalTexture { get; private set; }
        public Sprite BloodInkStainDecalSprite { get; private set; }
        public Material BloodInkStainDecalMaterial { get; private set; }

        public IReadOnlyDictionary<string, Material> TypeDieFaceplateMaterials
        {
            get { return _faceplateMaterials; }
        }

        public static IReadOnlyList<string> HandKeys { get { return OrderedHandKeys; } }
        public static IReadOnlyList<string> ArchetypeKeys { get { return OrderedArchetypeKeys; } }
        public static IReadOnlyList<string> SundryKeys { get { return OrderedSundryKeys; } }

        public int HandCount { get { return _handSprites.Count; } }
        public int HandHoverCount { get { return _handHoverMaterials.Count; } }
        public int ProofPlateCount { get { return _proofStdMaterials.Count + _proofGraftMaterials.Count; } }
        public int TypeDieFaceplateCount { get { return _faceplateMaterials.Count; } }
        public int InkSplatterCount { get { return _inkSplatterCount; } }
        public int SundryCount { get { return _sundryMaterials.Count; } }
        public int StationPropCount { get { return 2 + _faceplateMaterials.Count; } }
        public int OwnedTextureCount { get { return _ownedTextures.Count; } }
        public int OwnedSpriteCount { get { return _ownedSprites.Count; } }
        public int OwnedMaterialCount { get { return _ownedMaterials.Count; } }

        public WoodcutPrintArt(
            int seed = 1924,
            Shader urpLitShader = null,
            Shader urpLitAlphaClipShader = null,
            Shader urpUnlitShader = null,
            Func<string, string> normalizeGlyphKey = null)
        {
            _seed = seed == 0 ? 1924 : seed;
            _normalizeGlyphKey = normalizeGlyphKey;

            _urpUnlitShader = urpUnlitShader != null ? urpUnlitShader : ResolveUnlitShader();
            _urpLitShader = urpLitShader != null ? urpLitShader : ResolveLitShader(_urpUnlitShader);
            _urpLitAlphaClipShader = urpLitAlphaClipShader != null
                ? urpLitAlphaClipShader
                : ResolveLitAlphaClipShader(_urpLitShader);

            RegisterAliases();
            BuildWoodcutHands();
            BuildProofPlates();
            BuildStationPrintProps();
            BuildInkSplatters();
            BuildSundryEmblems();
        }

        public Sprite GetHandSprite(string key)
        {
            string normalized = NormalizeHandKey(key);
            Sprite sprite;
            if (_handSprites.TryGetValue(normalized, out sprite)) return sprite;
            return WoodcutLeftPalmSprite;
        }

        public Texture2D GetHandTexture(string key)
        {
            string normalized = NormalizeHandKey(key);
            Texture2D tex;
            if (_handTextures.TryGetValue(normalized, out tex)) return tex;
            return _handTextures[HandLeftPalm];
        }

        public Material GetHandMaterial(string key)
        {
            string normalized = NormalizeHandKey(key);
            Material mat;
            if (_handMaterials.TryGetValue(normalized, out mat)) return mat;
            return WoodcutLeftPalmMaterial;
        }

        public Material GetHandHoverMaterial(string key)
        {
            string normalized = NormalizeHandKey(key);
            Material mat;
            if (_handHoverMaterials.TryGetValue(normalized, out mat)) return mat;
            return _handHoverMaterials[HandFingerIntact];
        }

        /// <summary>
        /// Creates a CensorRed (#C1121F) highlight variant of a double-sided alpha-clipped
        /// woodcut hand material. The returned material is owned and disposed with this instance.
        /// </summary>
        public Material CreateCensorRedHoverVariant(Material source, string variantName = null)
        {
            if (source == null)
            {
                return GetHandHoverMaterial(HandFingerIntact);
            }

            Material mat = new Material(source);
            mat.name = string.IsNullOrEmpty(variantName) ? (source.name + "_CensorRedHover") : variantName;
            ApplyCutoutProperties(mat, DefaultCutoff);
            mat.SetColor(PropBaseColor, Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.CensorRed, 0.52f));

            Texture baseTex = source.HasProperty(PropBaseMap) ? source.GetTexture(PropBaseMap) : null;
            if (baseTex != null)
            {
                mat.SetTexture(PropBaseMap, baseTex);
                mat.SetTexture(PropEmissionMap, baseTex);
            }
            Color glow = DeadpressPalette.CensorRed * 0.85f;
            glow.a = 1f;
            mat.SetColor(PropEmissionColor, glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            _ownedMaterials.Add(mat);
            return mat;
        }

        public Texture2D GetProofPlateTexture(string glyphKey, bool hasGraftedDie)
        {
            string normalized = NormalizeGlyph(glyphKey);
            Dictionary<string, Texture2D> map = hasGraftedDie ? _proofGraftTextures : _proofStdTextures;
            Texture2D tex;
            if (map.TryGetValue(normalized, out tex)) return tex;
            return map[ProceduralNoirTextures.GlyphFleuron];
        }

        public Sprite GetProofPlateSprite(string glyphKey, bool hasGraftedDie)
        {
            string normalized = NormalizeGlyph(glyphKey);
            Dictionary<string, Sprite> map = hasGraftedDie ? _proofGraftSprites : _proofStdSprites;
            Sprite sprite;
            if (map.TryGetValue(normalized, out sprite)) return sprite;
            return map[ProceduralNoirTextures.GlyphFleuron];
        }

        public Material GetProofPlateMaterial(string glyphKey, bool hasGraftedDie)
        {
            string normalized = NormalizeGlyph(glyphKey);
            Dictionary<string, Material> map = hasGraftedDie ? _proofGraftMaterials : _proofStdMaterials;
            Material mat;
            if (map.TryGetValue(normalized, out mat)) return mat;
            return map[ProceduralNoirTextures.GlyphFleuron];
        }

        public Texture2D GetTypeDieFaceplateTexture(string archetypeKey)
        {
            string normalized = NormalizeArchetypeKey(archetypeKey);
            Texture2D tex;
            if (_faceplateTextures.TryGetValue(normalized, out tex)) return tex;
            return _faceplateTextures[ArchetypePressure];
        }

        public Sprite GetTypeDieFaceplateSprite(string archetypeKey)
        {
            string normalized = NormalizeArchetypeKey(archetypeKey);
            Sprite sprite;
            if (_faceplateSprites.TryGetValue(normalized, out sprite)) return sprite;
            return _faceplateSprites[ArchetypePressure];
        }

        public Material GetTypeDieFaceplateMaterial(string archetypeKey)
        {
            string normalized = NormalizeArchetypeKey(archetypeKey);
            Material mat;
            if (_faceplateMaterials.TryGetValue(normalized, out mat)) return mat;
            return _faceplateMaterials[ArchetypePressure];
        }

        public Texture2D GetInkSplatterTexture(int variant)
        {
            int idx = WrapSplatterVariant(variant);
            return _inkSplatterTextures[idx];
        }

        public Sprite GetInkSplatterSprite(int variant)
        {
            int idx = WrapSplatterVariant(variant);
            return _inkSplatterSprites[idx];
        }

        public Material GetInkSplatterMaterial(int variant)
        {
            int idx = WrapSplatterVariant(variant);
            return _inkSplatterMaterials[idx];
        }

        public Texture2D GetSundryTexture(string key)
        {
            string normalized = NormalizeSundryKey(key);
            Texture2D tex;
            if (_sundryTextures.TryGetValue(normalized, out tex)) return tex;
            return _sundryTextures[SundryKeroseneFlask];
        }

        public Sprite GetSundrySprite(string key)
        {
            string normalized = NormalizeSundryKey(key);
            Sprite spr;
            if (_sundrySprites.TryGetValue(normalized, out spr)) return spr;
            return _sundrySprites[SundryKeroseneFlask];
        }

        public Material GetSundryMaterial(string key)
        {
            string normalized = NormalizeSundryKey(key);
            Material mat;
            if (_sundryMaterials.TryGetValue(normalized, out mat)) return mat;
            return _sundryMaterials[SundryKeroseneFlask];
        }

        public string NormalizeSundryKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return SundryKeroseneFlask;
            string compact = CompactKey(key);
            string canonical;
            if (_sundryAliases.TryGetValue(compact, out canonical)) return canonical;
            return SundryKeroseneFlask;
        }

        private static int WrapSplatterVariant(int variant)
        {
            int m = variant % InkSplatterVariantCount;
            return m < 0 ? m + InkSplatterVariantCount : m;
        }

        public string NormalizeHandKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return HandLeftPalm;
            string compact = CompactKey(key);
            string canonical;
            if (_handAliases.TryGetValue(compact, out canonical)) return canonical;
            return HandLeftPalm;
        }

        public string NormalizeArchetypeKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return ArchetypePressure;
            string compact = CompactKey(key);
            string canonical;
            if (_archetypeAliases.TryGetValue(compact, out canonical)) return canonical;
            return ArchetypePressure;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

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

            _handTextures.Clear();
            _handSprites.Clear();
            _handMaterials.Clear();
            _handHoverMaterials.Clear();
            _proofStdTextures.Clear();
            _proofStdSprites.Clear();
            _proofStdMaterials.Clear();
            _proofGraftTextures.Clear();
            _proofGraftSprites.Clear();
            _proofGraftMaterials.Clear();
            _faceplateTextures.Clear();
            _faceplateSprites.Clear();
            _faceplateMaterials.Clear();
            _sundryTextures.Clear();
            _sundrySprites.Clear();
            _sundryMaterials.Clear();
            for (int i = 0; i < _inkSplatterTextures.Length; i++)
            {
                _inkSplatterTextures[i] = null;
                _inkSplatterSprites[i] = null;
                _inkSplatterMaterials[i] = null;
            }
            _inkSplatterCount = 0;
        }

        private string NormalizeGlyph(string glyphKey)
        {
            if (_normalizeGlyphKey != null)
            {
                return _normalizeGlyphKey(glyphKey);
            }
            if (string.IsNullOrEmpty(glyphKey))
            {
                return ProceduralNoirTextures.GlyphFleuron;
            }
            string compact = CompactKey(glyphKey);
            IReadOnlyList<string> keys = ProceduralNoirTextures.GlyphKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                if (CompactKey(keys[i]) == compact) return keys[i];
            }
            return ProceduralNoirTextures.GlyphFleuron;
        }

        private void RegisterAliases()
        {
            AddAlias(_handAliases, HandLeftPalm, "leftpalm", "left", "woodcutleft", "palmleft");
            AddAlias(_handAliases, HandRightPalm, "rightpalm", "right", "woodcutright", "palmright");
            AddAlias(_handAliases, HandFingerIntact, "fingerintact", "intactdigit", "intact", "finger");
            AddAlias(_handAliases, HandBandagedStub, "bandagedstub", "stub", "bandaged", "severed");
            AddAlias(_handAliases, HandBrassThimble, "brassthimble", "thimble", "brasssplint", "splint");
            AddAlias(_handAliases, HandIronKnuckleSplint, "ironknucklesplint", "ironknuckle", "knucklesplint", "ironsplint");
            AddAlias(_handAliases, HandBloodNib, "bloodnib", "nib", "inknib");

            AddAlias(_archetypeAliases, ArchetypePressure, "pressure", "steam", "valve", "gauge", "brasscaliper");
            AddAlias(_archetypeAliases, ArchetypeInkScaling, "inkscaling", "ink", "scaling", "halftone", "roller");
            AddAlias(_archetypeAliases, ArchetypeCrucibleFlesh, "crucibleflesh", "crucible", "flesh", "smelt", "prosthetic");
            AddAlias(_archetypeAliases, ArchetypeSabotage, "sabotage", "censor", "razor", "hazard", "pamphlet");

            AddAlias(_sundryAliases, SundryKeroseneFlask, "keroseneflask", "kerosene", "flask");
            AddAlias(_sundryAliases, SundryBenzineRag, "benzinerag", "benzine", "rag");
            AddAlias(_sundryAliases, SundryLeadRation, "leadration", "lead", "ingot", "ration");
            AddAlias(_sundryAliases, SundryBoneBurnisher, "boneburnisher", "burnisher", "bonefolder");
            AddAlias(_sundryAliases, SundrySmuggledRagPaper, "smuggledragpaper", "ragpaper", "paperroll", "scroll");
            AddAlias(_sundryAliases, SundryPneumaticBribe, "pneumaticbribe", "bribe", "capsule");
            AddAlias(_sundryAliases, SundryBloodTallowTaper, "bloodtallowtaper", "tallowtaper", "taper", "candle");
            AddAlias(_sundryAliases, SundryRosinChalk, "rosinchalk", "rosin", "chalk");
        }

        private static void AddAlias(Dictionary<string, string> map, string canonical, params string[] names)
        {
            map[CompactKey(canonical)] = canonical;
            for (int i = 0; i < names.Length; i++)
            {
                map[CompactKey(names[i])] = canonical;
            }
        }

        private void BuildWoodcutHands()
        {
            RegisterHand(HandLeftPalm, RasterizeWoodcutPalm(true), PalmWidth, PalmHeight, new Vector2(0.5f, 0.14f), 0.18f, 0.24f);
            RegisterHand(HandRightPalm, RasterizeWoodcutPalm(false), PalmWidth, PalmHeight, new Vector2(0.5f, 0.14f), 0.18f, 0.24f);
            RegisterHand(HandFingerIntact, RasterizeWoodcutFingerIntact(), DigitWidth, DigitHeight, new Vector2(0.5f, 0.10f), 0.06f, 0.22f);
            RegisterHand(HandBandagedStub, RasterizeWoodcutBandagedStub(), DigitWidth, DigitHeight, new Vector2(0.5f, 0.10f), 0.02f, 0.16f);
            RegisterHand(HandBrassThimble, RasterizeWoodcutBrassThimble(), DigitWidth, DigitHeight, new Vector2(0.5f, 0.10f), 0.86f, 0.56f);
            RegisterHand(HandIronKnuckleSplint, RasterizeWoodcutIronKnuckleSplint(), DigitWidth, DigitHeight, new Vector2(0.5f, 0.10f), 0.80f, 0.42f);
            RegisterHand(HandBloodNib, RasterizeWoodcutBloodNib(), DigitWidth, DigitHeight, new Vector2(0.5f, 0.10f), 0.78f, 0.62f);

            WoodcutLeftPalmSprite = _handSprites[HandLeftPalm];
            WoodcutRightPalmSprite = _handSprites[HandRightPalm];
            WoodcutFingerIntactSprite = _handSprites[HandFingerIntact];
            WoodcutBandagedStubSprite = _handSprites[HandBandagedStub];
            WoodcutBrassThimbleSprite = _handSprites[HandBrassThimble];
            WoodcutIronKnuckleSplintSprite = _handSprites[HandIronKnuckleSplint];
            WoodcutBloodNibSprite = _handSprites[HandBloodNib];

            WoodcutLeftPalmMaterial = _handMaterials[HandLeftPalm];
            WoodcutRightPalmMaterial = _handMaterials[HandRightPalm];
            WoodcutFingerIntactMaterial = _handMaterials[HandFingerIntact];
            WoodcutBandagedStubMaterial = _handMaterials[HandBandagedStub];
            WoodcutBrassThimbleMaterial = _handMaterials[HandBrassThimble];
            WoodcutIronKnuckleSplintMaterial = _handMaterials[HandIronKnuckleSplint];
            WoodcutBloodNibMaterial = _handMaterials[HandBloodNib];
        }

        private void RegisterHand(
            string key,
            Color[] pixels,
            int w,
            int h,
            Vector2 pivot,
            float metallic,
            float smoothness)
        {
            Texture2D albedo = MakeTexture("TEX_" + key, w, h, pixels, false, TextureWrapMode.Clamp);
            Texture2D normal = BuildReliefNormal("TEX_" + key + "_Normal", pixels, w, h, 1.35f);
            Sprite sprite = CreateSprite("SPR_" + key, albedo, w, h, pivot, h);

            Material mat = CreateCutoutLitMaterial(
                "MAT_" + key,
                albedo,
                normal,
                0.35f,
                metallic,
                smoothness,
                DefaultCutoff);

            Material hoverMat = CreateCensorRedHoverVariant(mat, "MAT_" + key + "_Hover");
            Texture2D hoverMask = BuildHoverEmissionMask("TEX_" + key + "_HoverEm", pixels, w, h);
            hoverMat.SetTexture(PropEmissionMap, hoverMask);

            _handTextures[key] = albedo;
            _handSprites[key] = sprite;
            _handMaterials[key] = mat;
            _handHoverMaterials[key] = hoverMat;
        }

        private void BuildProofPlates()
        {
            IReadOnlyList<string> glyphKeys = ProceduralNoirTextures.GlyphKeys;
            for (int i = 0; i < glyphKeys.Count; i++)
            {
                string key = glyphKeys[i];
                int localSeed = _seed ^ (0x3100 + i * 197);

                Color[] stdPx = RasterizeProofPlate(key, false, localSeed);
                Texture2D stdTex = MakeTexture("TEX_ProofStd_" + key, ProofPlateSize, ProofPlateSize, stdPx, false, TextureWrapMode.Clamp);
                Texture2D stdNorm = BuildReliefNormal("TEX_ProofStd_" + key + "_Nrm", stdPx, ProofPlateSize, ProofPlateSize, 0.90f);
                Sprite stdSpr = CreateSprite("SPR_ProofStd_" + key, stdTex, ProofPlateSize, ProofPlateSize, new Vector2(0.5f, 0.5f), ProofPlateSize);
                Material stdMat = CreateOpaqueDoubleSidedLitMaterial(
                    "MAT_ProofStd_" + key,
                    stdTex,
                    stdNorm,
                    0.24f,
                    0.02f,
                    0.12f,
                    key == ProceduralNoirTextures.GlyphRedactedBar ? (Color?)(DeadpressPalette.CensorRed * 0.28f) : null,
                    key == ProceduralNoirTextures.GlyphRedactedBar ? BuildColorMask("TEX_ProofStd_" + key + "_Em", stdPx, ProofPlateSize, ProofPlateSize, DeadpressPalette.CensorRed, 0.35f) : null);

                _proofStdTextures[key] = stdTex;
                _proofStdSprites[key] = stdSpr;
                _proofStdMaterials[key] = stdMat;

                Color[] graftPx = RasterizeProofPlate(key, true, localSeed ^ 0x55);
                Texture2D graftTex = MakeTexture("TEX_ProofGraft_" + key, ProofPlateSize, ProofPlateSize, graftPx, false, TextureWrapMode.Clamp);
                Texture2D graftNorm = BuildReliefNormal("TEX_ProofGraft_" + key + "_Nrm", graftPx, ProofPlateSize, ProofPlateSize, 1.35f);
                Sprite graftSpr = CreateSprite("SPR_ProofGraft_" + key, graftTex, ProofPlateSize, ProofPlateSize, new Vector2(0.5f, 0.5f), ProofPlateSize);
                Texture2D graftEm = BuildGraftedPipEmissionMask("TEX_ProofGraft_" + key + "_Em", graftPx, ProofPlateSize, ProofPlateSize);
                Color graftGlow = DeadpressPalette.TungstenAmber * 0.42f;
                graftGlow.a = 1f;

                Material graftMat = CreateCutoutLitMaterial(
                    "MAT_ProofGraft_" + key,
                    graftTex,
                    graftNorm,
                    0.38f,
                    0.24f,
                    0.30f,
                    DefaultCutoff,
                    graftGlow,
                    graftEm);

                _proofGraftTextures[key] = graftTex;
                _proofGraftSprites[key] = graftSpr;
                _proofGraftMaterials[key] = graftMat;
            }
        }

        private void BuildStationPrintProps()
        {
            // Decree order slip (upright 128x160 paper sheet).
            Color[] decreePx = RasterizeDecreeOrderSlip();
            DecreeOrderSlipTexture = MakeTexture("TEX_DecreeOrderSlip", DecreeWidth, DecreeHeight, decreePx, false, TextureWrapMode.Clamp);
            Texture2D decreeNorm = BuildReliefNormal("TEX_DecreeOrderSlip_Nrm", decreePx, DecreeWidth, DecreeHeight, 0.70f);
            DecreeOrderSlipSprite = CreateSprite("SPR_DecreeOrderSlip", DecreeOrderSlipTexture, DecreeWidth, DecreeHeight, new Vector2(0.5f, 0.5f), DecreeHeight);
            DecreeOrderSlipMaterial = CreateOpaqueDoubleSidedLitMaterial(
                "MAT_DecreeOrderSlip",
                DecreeOrderSlipTexture,
                decreeNorm,
                0.22f,
                0.0f,
                0.10f,
                null,
                null);

            // Blood ink stain decal (double-sided alpha-clipped wet splatter for oak guillotine rest).
            Color[] stainPx = RasterizeBloodInkStainDecal();
            BloodInkStainDecalTexture = MakeTexture("TEX_BloodInkStainDecal", StainSize, StainSize, stainPx, false, TextureWrapMode.Clamp);
            Texture2D stainNorm = BuildReliefNormal("TEX_BloodInkStainDecal_Nrm", stainPx, StainSize, StainSize, 1.15f);
            BloodInkStainDecalSprite = CreateSprite("SPR_BloodInkStainDecal", BloodInkStainDecalTexture, StainSize, StainSize, new Vector2(0.5f, 0.5f), StainSize);
            BloodInkStainDecalMaterial = CreateCutoutLitMaterial(
                "MAT_BloodInkStainDecal",
                BloodInkStainDecalTexture,
                stainNorm,
                0.35f,
                0.08f,
                0.72f,
                DefaultCutoff);

            // Type-Die metallic faceplates for all 4 archetypes.
            for (int i = 0; i < OrderedArchetypeKeys.Length; i++)
            {
                string key = OrderedArchetypeKeys[i];
                Color[] px = RasterizeTypeDieFaceplate(key, _seed ^ (0x8100 + i * 257));
                Texture2D tex = MakeTexture("TEX_TypeDie_" + key, FaceplateSize, FaceplateSize, px, false, TextureWrapMode.Clamp);
                Texture2D norm = BuildReliefNormal("TEX_TypeDie_" + key + "_Nrm", px, FaceplateSize, FaceplateSize, 1.95f);
                Sprite spr = CreateSprite("SPR_TypeDie_" + key, tex, FaceplateSize, FaceplateSize, new Vector2(0.5f, 0.5f), FaceplateSize);

                Color? emCol = null;
                Texture2D emTex = null;
                if (key == ArchetypeCrucibleFlesh)
                {
                    Color g = DeadpressPalette.TungstenAmber * 0.52f;
                    g.a = 1f;
                    emCol = g;
                    emTex = BuildColorMask("TEX_TypeDie_" + key + "_Em", px, FaceplateSize, FaceplateSize, DeadpressPalette.TungstenAmber, 0.25f);
                }
                else if (key == ArchetypeSabotage)
                {
                    Color g = DeadpressPalette.CensorRed * 0.36f;
                    g.a = 1f;
                    emCol = g;
                    emTex = BuildColorMask("TEX_TypeDie_" + key + "_Em", px, FaceplateSize, FaceplateSize, DeadpressPalette.CensorRed, 0.30f);
                }

                float metallic = key == ArchetypePressure ? 0.88f : (key == ArchetypeInkScaling ? 0.72f : 0.82f);
                float smoothness = key == ArchetypePressure ? 0.56f : (key == ArchetypeSabotage ? 0.44f : 0.48f);

                Material mat = CreateOpaqueDoubleSidedLitMaterial(
                    "MAT_TypeDie_" + key,
                    tex,
                    norm,
                    0.58f,
                    metallic,
                    smoothness,
                    emCol,
                    emTex);

                _faceplateTextures[key] = tex;
                _faceplateSprites[key] = spr;
                _faceplateMaterials[key] = mat;
            }
        }

        // -----------------------------------------------------------------
        // 4 Alpha-Clipped Ink Splatter Blotches & 8 Compact 48x48 Sundries
        // -----------------------------------------------------------------

        private void BuildInkSplatters()
        {
            _inkSplatterCount = 0;
            for (int v = 0; v < InkSplatterVariantCount; v++)
            {
                Color[] px = RasterizeInkSplatter(v, _seed ^ (0xD200 + v * 419));
                Texture2D tex = MakeTexture("TEX_InkSplatter_" + v, InkSplatterSize, InkSplatterSize, px, false, TextureWrapMode.Clamp);
                Texture2D norm = BuildReliefNormal("TEX_InkSplatter_" + v + "_Nrm", px, InkSplatterSize, InkSplatterSize, 1.05f);
                Sprite spr = CreateSprite("SPR_InkSplatter_" + v, tex, InkSplatterSize, InkSplatterSize, new Vector2(0.5f, 0.5f), InkSplatterSize);

                Color? emCol = null;
                Texture2D emTex = null;
                float smoothness = 0.72f;
                if (v == 2)
                {
                    Color g = DeadpressPalette.TungstenAmber * 0.65f;
                    g.a = 1f;
                    emCol = g;
                    emTex = BuildColorMask("TEX_InkSplatter_" + v + "_Em", px, InkSplatterSize, InkSplatterSize, DeadpressPalette.TungstenAmber, 0.35f);
                    smoothness = 0.64f;
                }
                else if (v == 3)
                {
                    Color g = DeadpressPalette.CensorRed * 0.42f;
                    g.a = 1f;
                    emCol = g;
                    emTex = BuildColorMask("TEX_InkSplatter_" + v + "_Em", px, InkSplatterSize, InkSplatterSize, DeadpressPalette.CensorRed, 0.35f);
                    smoothness = 0.68f;
                }
                else if (v == 1)
                {
                    smoothness = 0.78f;
                }

                Material mat = CreateCutoutLitMaterial(
                    "MAT_InkSplatter_" + v,
                    tex,
                    norm,
                    0.32f,
                    0.06f,
                    smoothness,
                    DefaultCutoff,
                    emCol,
                    emTex);

                _inkSplatterTextures[v] = tex;
                _inkSplatterSprites[v] = spr;
                _inkSplatterMaterials[v] = mat;
                _inkSplatterCount++;
            }
        }

        private Color[] RasterizeInkSplatter(int variant, int localSeed)
        {
            const int n = InkSplatterSize;
            Color[] buf = CreateTransparentBuffer(n, n);

            Color coreCol;
            Color bodyCol;
            Color edgeCol;
            if (variant == 0)
            {
                coreCol = DeadpressPalette.BunkerVoid;
                bodyCol = DeadpressPalette.CharcoalIron;
                edgeCol = DeadpressPalette.PittedIron;
            }
            else if (variant == 1)
            {
                coreCol = DeadpressPalette.BunkerVoid;
                bodyCol = DeadpressPalette.BloodInk;
                edgeCol = DeadpressPalette.CensorRed;
            }
            else if (variant == 2)
            {
                coreCol = DeadpressPalette.LampHot;
                bodyCol = DeadpressPalette.TungstenAmber;
                edgeCol = DeadpressPalette.DarkBrass;
            }
            else
            {
                coreCol = DeadpressPalette.BloodInk;
                bodyCol = DeadpressPalette.CensorRed;
                edgeCol = DeadpressPalette.BunkerVoid;
            }

            float lobes = 5f + (variant % 3);
            float phase = variant * 1.15f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - 48f) / 28f;
                    float dy = (y - 48f) / 28f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float wave = Mathf.Sin(ang * lobes + phase) * 0.22f + Mathf.Cos(ang * 3f - phase * 0.7f) * 0.16f;
                    float warp = (ValueNoise(x * 0.12f, y * 0.12f, localSeed) - 0.5f) * 0.55f;
                    float field = dist + wave + warp;

                    if (field <= 0.80f)
                    {
                        Color c = bodyCol;
                        if (field < 0.34f) c = coreCol;
                        else if (field > 0.64f && BayerThreshold(x, y) < 0.48f) c = edgeCol;
                        buf[y * n + x] = c;
                    }
                }
            }

            // Radiating streaks and satellite ink droplets.
            for (int i = 0; i < 12; i++)
            {
                float ang = (i / 12f) * Mathf.PI * 2f + Hash01(i, variant, localSeed) * 0.45f;
                float rDist = 25f + Hash01(i + 5, variant, localSeed + 13) * 19f;
                float dr = 2.0f + Hash01(i + 11, variant, localSeed + 29) * 3.6f;
                float sx = 48f + Mathf.Cos(ang) * rDist;
                float sy = 48f + Mathf.Sin(ang) * rDist;
                if (i < 7)
                {
                    DrawLine(buf, n, n, 48f + Mathf.Cos(ang) * 15f, 48f + Mathf.Sin(ang) * 15f, sx, sy, 2.2f + (i % 2), bodyCol);
                }
                FillDisk(buf, n, n, sx, sy, dr, (i % 3 == 0) ? edgeCol : bodyCol);
                if (dr > 3.6f)
                {
                    FillDisk(buf, n, n, sx - 0.8f, sy + 0.8f, dr * 0.38f, coreCol);
                }
            }

            return buf;
        }

        private void BuildSundryEmblems()
        {
            for (int i = 0; i < OrderedSundryKeys.Length; i++)
            {
                string key = OrderedSundryKeys[i];
                Color[] px = RasterizeSundryEmblem(key, _seed ^ (0xE400 + i * 313));
                Texture2D tex = MakeTexture("TEX_Sundry_" + key, SundrySize, SundrySize, px, false, TextureWrapMode.Clamp);
                Texture2D norm = BuildReliefNormal("TEX_Sundry_" + key + "_Nrm", px, SundrySize, SundrySize, 1.0f);
                Sprite spr = CreateSprite("SPR_Sundry_" + key, tex, SundrySize, SundrySize, new Vector2(0.5f, 0.5f), SundrySize);

                Color? emCol = null;
                Texture2D emTex = null;
                if (key == SundryBloodTallowTaper)
                {
                    Color g = DeadpressPalette.TungstenAmber * 0.45f;
                    g.a = 1f;
                    emCol = g;
                    emTex = BuildColorMask("TEX_Sundry_" + key + "_Em", px, SundrySize, SundrySize, DeadpressPalette.LampHot, 0.25f);
                }

                Material mat = CreateOpaqueDoubleSidedLitMaterial(
                    "MAT_Sundry_" + key,
                    tex,
                    norm,
                    0.34f,
                    0.22f,
                    0.26f,
                    emCol,
                    emTex);

                _sundryTextures[key] = tex;
                _sundrySprites[key] = spr;
                _sundryMaterials[key] = mat;
            }
        }

        private static Color[] RasterizeSundryEmblem(string key, int localSeed)
        {
            const int n = SundrySize;
            Color[] buf = CreateTransparentBuffer(n, n);

            Color voidCol = DeadpressPalette.BunkerVoid;
            Color ink = DeadpressPalette.CharcoalIron;
            Color iron = DeadpressPalette.PittedIron;
            Color oak = DeadpressPalette.StainedOak;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color amber = DeadpressPalette.TungstenAmber;
            Color hot = DeadpressPalette.LampHot;
            Color paper = DeadpressPalette.AgedNewsprint;
            Color red = DeadpressPalette.CensorRed;
            Color blood = DeadpressPalette.BloodInk;

            bool darkBg = key == SundryBloodTallowTaper || key == SundryLeadRation;
            Color bg = darkBg ? ink : paper;
            Color rim = darkBg ? brass : darkBrass;

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int dx = Mathf.Min(x, n - 1 - x);
                    int dy = Mathf.Min(y, n - 1 - y);
                    if (dx == 0 || dy == 0) buf[y * n + x] = voidCol;
                    else if (dx <= 2 || dy <= 2) buf[y * n + x] = rim;
                    else if (dx == 3 || dy == 3) buf[y * n + x] = voidCol;
                    else buf[y * n + x] = (Hash01(x, y, localSeed) > 0.96f) ? (darkBg ? iron : brass) : bg;
                }
            }

            if (key == SundryKeroseneFlask)
            {
                // bulbous glass/brass flask with amber fuel & side handle
                FillRect(buf, n, n, 29, 15, 7, 15, ink);
                FillRect(buf, n, n, 31, 18, 3, 9, bg);
                FillEllipse(buf, n, n, 22f, 18f, 12.0f, 10.5f, ink);
                FillEllipse(buf, n, n, 22f, 18f, 9.0f, 7.6f, amber);
                FillEllipse(buf, n, n, 22f, 14f, 8.2f, 4.2f, darkBrass);
                FillRect(buf, n, n, 18, 27, 8, 10, ink);
                FillRect(buf, n, n, 20, 29, 4, 6, brass);
                FillRect(buf, n, n, 16, 36, 12, 4, ink);
                FillRect(buf, n, n, 18, 37, 8, 2, hot);
                FillDisk(buf, n, n, 18f, 20f, 2.2f, hot);
            }
            else if (key == SundryBenzineRag)
            {
                // folded draped cloth + red/dark solvent stain corner
                FillQuad(buf, n, n, 9f, 14f, 39f, 14f, 36f, 32f, 12f, 32f, ink);
                FillQuad(buf, n, n, 12f, 17f, 36f, 17f, 33f, 29f, 15f, 29f, paper);
                DrawLine(buf, n, n, 14f, 26f, 34f, 20f, 3.0f, darkBrass);
                DrawLine(buf, n, n, 15f, 20f, 32f, 27f, 2.4f, ink);
                FillDisk(buf, n, n, 30f, 20f, 5.2f, blood);
                FillDisk(buf, n, n, 31f, 20f, 3.0f, red);
            }
            else if (key == SundryLeadRation)
            {
                // cast-lead ingot bar with beveled rim and twin foundry ribs
                FillQuad(buf, n, n, 8f, 14f, 40f, 14f, 35f, 32f, 13f, 32f, voidCol);
                FillQuad(buf, n, n, 11f, 17f, 37f, 17f, 33f, 29f, 15f, 29f, iron);
                FillRect(buf, n, n, 15, 25, 18, 4, paper);
                FillRect(buf, n, n, 17, 19, 4, 8, brass);
                FillRect(buf, n, n, 27, 19, 4, 8, brass);
            }
            else if (key == SundryBoneBurnisher)
            {
                // angled bone-folder knife silhouette
                DrawLine(buf, n, n, 10f, 14f, 38f, 36f, 10.5f, ink);
                DrawLine(buf, n, n, 12f, 16f, 36f, 34f, 6.0f, paper);
                DrawLine(buf, n, n, 14f, 18f, 28f, 29f, 2.4f, hot);
                FillDisk(buf, n, n, 37f, 35f, 3.8f, ink);
                FillDisk(buf, n, n, 37f, 35f, 1.8f, brass);
            }
            else if (key == SundrySmuggledRagPaper)
            {
                // rolled newsprint scroll tied with crimson twine
                FillRect(buf, n, n, 9, 16, 30, 16, ink);
                FillRect(buf, n, n, 12, 19, 24, 10, paper);
                DrawRing(buf, n, n, 13f, 24f, 5.2f, 2.4f, ink);
                FillDisk(buf, n, n, 13f, 24f, 2.6f, darkBrass);
                FillRect(buf, n, n, 22, 14, 5, 20, blood);
                FillRect(buf, n, n, 23, 15, 3, 18, red);
                FillTriangle(buf, n, n, 24f, 33f, 19f, 39f, 29f, 39f, red);
            }
            else if (key == SundryPneumaticBribe)
            {
                // cylindrical brass dispatch capsule with wax seal collar
                FillRect(buf, n, n, 14, 10, 20, 28, ink);
                FillRect(buf, n, n, 17, 13, 14, 22, brass);
                FillRect(buf, n, n, 12, 10, 24, 6, darkBrass);
                FillRect(buf, n, n, 12, 32, 24, 6, darkBrass);
                FillRect(buf, n, n, 16, 21, 16, 6, red);
                FillDisk(buf, n, n, 24f, 24f, 3.0f, hot);
            }
            else if (key == SundryBloodTallowTaper)
            {
                // crimson wax candle with glowing amber flame
                FillRect(buf, n, n, 18, 9, 12, 20, voidCol);
                FillRect(buf, n, n, 20, 11, 8, 16, blood);
                FillRect(buf, n, n, 20, 20, 3, 7, red);
                FillRect(buf, n, n, 26, 15, 2, 11, red);
                FillRect(buf, n, n, 23, 28, 2, 4, paper);
                FillEllipse(buf, n, n, 24f, 35f, 4.6f, 6.4f, amber);
                FillEllipse(buf, n, n, 24f, 34f, 2.4f, 4.0f, hot);
            }
            else
            {
                // rosin_chalk: hexagonal chamfered chalk cake
                FillDiamond(buf, n, n, 24f, 24f, 15.0f, ink);
                FillDiamond(buf, n, n, 24f, 24f, 11.4f, paper);
                FillDiamond(buf, n, n, 24f, 24f, 6.8f, brass);
                FillRect(buf, n, n, 17, 22, 14, 4, hot);
                FillDisk(buf, n, n, 24f, 14f, 2.2f, oak);
            }

            return buf;
        }

        // -----------------------------------------------------------------
        // 2.5D Woodcut Cutout Hand Rasterizers
        // -----------------------------------------------------------------

        private Color[] RasterizeWoodcutPalm(bool isLeft)
        {
            const int w = PalmWidth;
            const int h = PalmHeight;
            Color[] buf = CreateTransparentBuffer(w, h);
            int s = _seed ^ (isLeft ? 0x111 : 0x112);

            Color ink = DeadpressPalette.CharcoalIron;
            Color deep = DeadpressPalette.BunkerVoid;
            Color sleeveMid = DeadpressPalette.PittedIron;
            Color cuffPaper = DeadpressPalette.AgedNewsprint;
            Color skinDark = DeadpressPalette.StainedOak;
            Color skinMid = DeadpressPalette.DarkBrass;
            Color skinWarm = DeadpressPalette.TarnishedBrass;
            Color skinLit = DeadpressPalette.AgedNewsprint;

            // Coat sleeve base (V: 0.00..0.28) with bold woodcut outline and herringbone wool weave.
            FillQuad(buf, w, h, 14f, 1f, 114f, 1f, 106f, 38f, 22f, 38f, ink);
            FillQuad(buf, w, h, 19f, 5f, 109f, 5f, 102f, 34f, 26f, 34f, deep);
            for (int y = 6; y < 35; y++)
            {
                for (int x = 21; x < 107; x++)
                {
                    if (buf[y * w + x].a < 0.5f || buf[y * w + x] == ink) continue;
                    int zig = ((x / 4) & 1) == 0 ? (x + y) : (x - y + 256);
                    bool herring = (zig % 4 == 0);
                    bool heavyFold = (x == 38 || x == 39 || x == 62 || x == 84 || x == 85);
                    if (heavyFold) buf[y * w + x] = deep;
                    else if (x < 52 && herring) buf[y * w + x] = sleeveMid;
                    else if (y > 26 && ((x + y) % 3 == 0)) buf[y * w + x] = sleeveMid;
                    else if (x > 84 && BayerThreshold(x, y) < 0.35f) buf[y * w + x] = deep;
                    else if (herring && x < 78) buf[y * w + x] = BayerThreshold(x, y) < 0.55f ? sleeveMid : ink;
                }
            }
            // Sleeve hem stitch line.
            DrawLine(buf, w, h, 24f, 30f, 104f, 30f, 1.8f, DeadpressPalette.DarkBrass);

            // Crisp AgedNewsprint shirt cuff (V: 0.28..0.42) + stitched buttonhole + brass cufflink.
            FillQuad(buf, w, h, 22f, 35f, 106f, 35f, 101f, 55f, 27f, 55f, ink);
            FillQuad(buf, w, h, 26f, 38f, 102f, 38f, 97f, 51f, 31f, 51f, cuffPaper);
            for (int y = 39; y < 51; y++)
            {
                for (int x = 68; x < 101; x++)
                {
                    if (buf[y * w + x] == cuffPaper && (((x + y) % 3 == 0) || BayerThreshold(x, y) < 0.28f))
                    {
                        buf[y * w + x] = DeadpressPalette.DarkBrass;
                    }
                }
            }
            DrawLine(buf, w, h, 29f, 43f, 99f, 43f, 1.8f, DeadpressPalette.DarkBrass);
            DrawLine(buf, w, h, 29f, 48f, 97f, 48f, 1.2f, DeadpressPalette.PittedIron);
            // Ink grime thumbprint along lower cuff corner.
            FillEllipse(buf, w, h, 86f, 44f, 7.5f, 3.8f, ink);
            // Buttoned cufflink stud & thread cross.
            FillDisk(buf, w, h, 40f, 45f, 6.0f, ink);
            FillDisk(buf, w, h, 40f, 45f, 4.2f, DeadpressPalette.TarnishedBrass);
            FillDisk(buf, w, h, 38.5f, 46.5f, 1.8f, DeadpressPalette.LampHot);

            // Dorsal palm silhouette (V: 0.42..0.95) with angled thumb-thenar shoulder.
            FillQuad(buf, w, h, 32f, 52f, 96f, 52f, 107f, 86f, 21f, 86f, ink);
            FillEllipse(buf, w, h, 64f, 83f, 44f, 29f, ink);
            FillQuad(buf, w, h, 36f, 55f, 92f, 55f, 102f, 84f, 26f, 84f, skinMid);
            FillEllipse(buf, w, h, 64f, 83f, 39.5f, 25f, skinMid);

            // Sculpted chiaroscuro engraving across dorsal metacarpals using strict palette + Bayer dithering.
            for (int y = 55; y < 110; y++)
            {
                for (int x = 22; x < 108; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink || buf[idx] == deep) continue;
                    float nx = (x - 64f) / 40f;
                    float ny = (y - 80f) / 30f;
                    if (nx * nx + ny * ny > 0.96f && y >= 67) continue;

                    float lum = 0.58f - nx * 0.36f + ny * 0.30f;
                    float bt = BayerThreshold(x, y);
                    bool diagA = ((x + y) % 4 == 0);
                    bool diagB = ((x - y + 256) % 5 == 0);

                    if (lum > 0.78f)
                    {
                        buf[idx] = bt < 0.35f ? skinWarm : skinLit;
                    }
                    else if (lum > 0.52f)
                    {
                        buf[idx] = (diagB && lum > 0.64f) ? skinLit : (diagA && lum < 0.58f ? skinMid : skinWarm);
                    }
                    else if (lum > 0.28f)
                    {
                        buf[idx] = (diagA || bt < 0.25f) ? skinDark : skinMid;
                    }
                    else
                    {
                        buf[idx] = (diagA || diagB) ? ink : skinDark;
                    }
                }
            }

            // Raised dorsal extensor tendon ridges & 4 sculpted ink-stained knuckle domes.
            float[] knuckleX = { 33f, 53f, 75f, 94f };
            float[] knuckleY = { 95f, 101f, 99f, 92f };
            for (int k = 0; k < 4; k++)
            {
                float bx = 40f + k * 16f;
                DrawLine(buf, w, h, bx, 58f, knuckleX[k], knuckleY[k] - 4f, 3.2f, ink);
                DrawLine(buf, w, h, bx - 2.2f, 60f, knuckleX[k] - 2.0f, knuckleY[k] - 5f, 1.8f, skinLit);
                DrawLine(buf, w, h, bx + 2.0f, 62f, knuckleX[k] + 1.8f, knuckleY[k] - 6f, 1.4f, skinDark);

                FillEllipse(buf, w, h, knuckleX[k], knuckleY[k], 8.6f, 6.4f, ink);
                FillEllipse(buf, w, h, knuckleX[k], knuckleY[k] + 0.5f, 6.4f, 4.4f, skinWarm);
                DrawLine(buf, w, h, knuckleX[k] - 4.0f, knuckleY[k] + 2.4f, knuckleX[k] + 2.8f, knuckleY[k] + 2.8f, 1.8f, skinLit);
                // Knuckle crease & printer's ink dust tucked in folds.
                DrawLine(buf, w, h, knuckleX[k] - 4.8f, knuckleY[k] - 1.6f, knuckleX[k] + 4.8f, knuckleY[k] - 1.4f, 1.5f, ink);
                FillDisk(buf, w, h, knuckleX[k] + 1.5f, knuckleY[k] - 3.6f, 1.6f, ink);
            }

            // Printer's ink stains & scar across back of hand.
            DrawLine(buf, w, h, 40f, 70f, 66f, 78f, 2.8f, DeadpressPalette.BloodInk);
            DrawLine(buf, w, h, 41f, 72f, 64f, 80f, 1.3f, DeadpressPalette.CensorRed);
            FillEllipse(buf, w, h, 88f, 70f, 10.0f, 6.4f, ink);
            FillDisk(buf, w, h, 81f, 64f, 3.2f, ink);
            FillDisk(buf, w, h, 78f, 74f, 2.4f, DeadpressPalette.BunkerVoid);

            if (!isLeft)
            {
                FlipHorizontal(buf, w, h);
                FillEllipse(buf, w, h, 90f, 81f, 7.0f, 4.2f, ink);
                FillDisk(buf, w, h, 84f, 88f, 2.4f, DeadpressPalette.BloodInk);
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    if (Hash01(i, 7, s) > 0.25f)
                    {
                        DrawLine(buf, w, h, 26f, 69f + i * 3.0f, 35f, 71.5f + i * 3.0f, 1.5f, ink);
                    }
                }
            }

            return buf;
        }

        private Color[] RasterizeWoodcutFingerIntact()
        {
            const int w = DigitWidth;
            const int h = DigitHeight;
            Color[] buf = CreateTransparentBuffer(w, h);

            Color ink = DeadpressPalette.CharcoalIron;
            Color skinDark = DeadpressPalette.StainedOak;
            Color skinMid = DeadpressPalette.DarkBrass;
            Color skinWarm = DeadpressPalette.TarnishedBrass;
            Color skinLit = DeadpressPalette.AgedNewsprint;

            // Bold tapered woodcut finger silhouette.
            FillCapsule(buf, w, h, 48f, 12f, 48f, 104f, 23.0f, ink);
            FillCapsule(buf, w, h, 48f, 13f, 48f, 104f, 18.2f, skinMid);

            // Carved chiaroscuro cylinder engraving using strict palette swatches.
            for (int y = 5; y < h - 5; y++)
            {
                for (int x = 21; x < 75; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink) continue;
                    float nx = (x - 48f) / 19.5f;
                    bool hatchDiag = ((x + y) % 4 == 0);
                    bool hatchCross = ((x - y + 192) % 5 == 0);

                    if (nx < -0.36f)
                    {
                        buf[idx] = nx < -0.60f ? skinLit : skinWarm;
                        if (hatchCross && nx > -0.58f) buf[idx] = skinMid;
                    }
                    else if (nx > 0.30f)
                    {
                        buf[idx] = hatchDiag ? ink : skinDark;
                    }
                    else if (nx > 0.06f && hatchDiag)
                    {
                        buf[idx] = skinDark;
                    }
                    else if (nx < -0.05f)
                    {
                        buf[idx] = skinWarm;
                    }
                }
            }

            // Knuckle crease woodcut lines (PIP & DIP joints) with ink-stained folds.
            float[] jointYs = { 39f, 69f };
            for (int j = 0; j < jointYs.Length; j++)
            {
                float jy = jointYs[j];
                DrawLine(buf, w, h, 31f, jy - 2.6f, 65f, jy - 2.6f, 2.4f, ink);
                DrawLine(buf, w, h, 34f, jy + 2.0f, 62f, jy + 2.0f, 2.0f, skinDark);
                DrawLine(buf, w, h, 35f, jy + 5.6f, 61f, jy + 5.6f, 1.6f, ink);
                DrawLine(buf, w, h, 33f, jy - 6.6f, 54f, jy - 6.6f, 1.5f, skinLit);
            }

            // Printer's ink smudge around tip + realistic nailbed cuticle & inked free-edge grime.
            FillCapsule(buf, w, h, 48f, 94f, 48f, 108f, 16.5f, ink);
            FillEllipse(buf, w, h, 48f, 100f, 11.4f, 12.6f, DeadpressPalette.BunkerVoid);
            FillEllipse(buf, w, h, 48f, 100f, 9.0f, 10.4f, skinLit);
            // Cuticle lunula crescent & dark ink stained under free edge.
            FillEllipse(buf, w, h, 48f, 93f, 6.2f, 2.8f, skinWarm);
            FillEllipse(buf, w, h, 48f, 106.5f, 8.2f, 4.4f, ink);
            DrawLine(buf, w, h, 41.5f, 94f, 41.5f, 104f, 1.8f, DeadpressPalette.LampHot);
            DrawLine(buf, w, h, 53.5f, 93f, 53.5f, 103f, 1.6f, ink);

            return buf;
        }

        private Color[] RasterizeWoodcutBandagedStub()
        {
            const int w = DigitWidth;
            const int h = DigitHeight;
            Color[] buf = CreateTransparentBuffer(w, h);

            Color ink = DeadpressPalette.CharcoalIron;
            Color gauzeLit = DeadpressPalette.AgedNewsprint;
            Color gauzeMid = DeadpressPalette.TarnishedBrass;
            Color gauzeShade = DeadpressPalette.DarkBrass;
            Color blood = DeadpressPalette.BloodInk;
            Color red = DeadpressPalette.CensorRed;

            // Truncated wrapped stump.
            FillCapsule(buf, w, h, 48f, 12f, 48f, 59f, 24.5f, ink);
            FillCapsule(buf, w, h, 48f, 13f, 48f, 59f, 19.6f, gauzeLit);

            // Woven linen gauze grain + shading via strict Bayer dithering.
            for (int y = 6; y < 78; y++)
            {
                for (int x = 21; x < 75; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink) continue;
                    float nx = (x - 48f) / 20f;
                    bool weave = ((x % 4 == 0) || (y % 4 == 0));
                    if (nx < -0.25f) buf[idx] = weave ? gauzeMid : gauzeLit;
                    else if (nx > 0.30f) buf[idx] = ((x + y) % 3 == 0) ? ink : gauzeShade;
                    else buf[idx] = weave ? gauzeMid : gauzeLit;
                }
            }

            // Crisp overlapping linen wrap bands.
            DrawLine(buf, w, h, 27f, 21f, 69f, 37f, 4.0f, ink);
            DrawLine(buf, w, h, 27f, 24f, 69f, 40f, 2.2f, gauzeLit);
            DrawLine(buf, w, h, 69f, 24f, 27f, 45f, 3.8f, ink);
            DrawLine(buf, w, h, 69f, 27f, 27f, 48f, 2.0f, gauzeLit);
            DrawLine(buf, w, h, 27f, 41f, 69f, 56f, 3.4f, ink);

            // Folded knot ear protruding on right edge.
            FillTriangle(buf, w, h, 66f, 33f, 81f, 39f, 67f, 47f, ink);
            FillTriangle(buf, w, h, 68f, 36f, 77f, 39.5f, 68f, 44f, gauzeLit);

            // Soaked BloodInk & CensorRed crown + seeping trails.
            FillEllipse(buf, w, h, 48f, 61f, 20.4f, 12.6f, ink);
            FillEllipse(buf, w, h, 48f, 61f, 17.2f, 9.6f, red);
            FillEllipse(buf, w, h, 48f, 62.5f, 11.4f, 6.0f, blood);
            FillEllipse(buf, w, h, 42f, 65f, 3.8f, 1.8f, DeadpressPalette.AgedNewsprint);

            // Running blood drips down bandage front.
            DrawLine(buf, w, h, 37f, 55f, 37f, 30f, 4.4f, blood);
            FillDisk(buf, w, h, 37f, 29f, 3.0f, red);
            DrawLine(buf, w, h, 56f, 54f, 56f, 40f, 3.6f, blood);
            FillDisk(buf, w, h, 56f, 39f, 2.5f, red);
            FillDisk(buf, w, h, 47f, 47f, 3.2f, red);

            return buf;
        }

        private Color[] RasterizeWoodcutBrassThimble()
        {
            const int w = DigitWidth;
            const int h = DigitHeight;
            Color[] buf = CreateTransparentBuffer(w, h);

            Color ink = DeadpressPalette.CharcoalIron;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color amber = DeadpressPalette.TungstenAmber;
            Color hot = DeadpressPalette.LampHot;

            // Flared socket collar seated over stump base.
            FillRect(buf, w, h, 24, 10, 48, 27, ink);
            FillRect(buf, w, h, 28, 14, 40, 19, darkBrass);
            FillRect(buf, w, h, 31, 17, 15, 13, brass);
            FillRect(buf, w, h, 33, 17, 5, 13, hot);
            FillDisk(buf, w, h, 36f, 24f, 3.0f, ink);
            FillDisk(buf, w, h, 60f, 24f, 3.0f, ink);

            // Ribbed conical thimble barrel + rounded dome tip.
            FillCapsule(buf, w, h, 48f, 32f, 48f, 100f, 23.4f, ink);
            FillCapsule(buf, w, h, 48f, 33f, 48f, 100f, 19.0f, darkBrass);

            for (int y = 29; y < 115; y++)
            {
                for (int x = 24; x < 72; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink) continue;
                    float nx = (x - 48f) / 19.5f;
                    bool isRib = (y >= 37 && y <= 84 && (y % 8 == 0));
                    bool isRibShadow = (y >= 37 && y <= 84 && (y % 8 == 1 || y % 8 == 2));

                    if (isRibShadow) buf[idx] = ink;
                    else if (isRib) buf[idx] = nx < 0.16f ? hot : brass;
                    else if (nx < -0.45f) buf[idx] = hot;
                    else if (nx < -0.10f) buf[idx] = brass;
                    else if (nx < 0.25f) buf[idx] = ((x + y) % 4 == 0) ? darkBrass : brass;
                    else buf[idx] = ((x + y) % 3 == 0) ? ink : darkBrass;
                }
            }

            // Dimpled dome tip grip grid.
            for (int y = 88; y <= 110; y += 5)
            {
                for (int x = 36; x <= 60; x += 5)
                {
                    float dx = (x - 48f) / 15f;
                    float dy = (y - 99f) / 13f;
                    if (dx * dx + dy * dy <= 0.9f)
                    {
                        FillDisk(buf, w, h, x, y, 1.8f, ink);
                        SetPx(buf, w, h, x - 1, y + 1, amber);
                    }
                }
            }

            return buf;
        }

        private Color[] RasterizeWoodcutIronKnuckleSplint()
        {
            const int w = DigitWidth;
            const int h = DigitHeight;
            Color[] buf = CreateTransparentBuffer(w, h);

            Color ink = DeadpressPalette.CharcoalIron;
            Color iron = DeadpressPalette.PittedIron;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color hot = DeadpressPalette.LampHot;
            Color amber = DeadpressPalette.TungstenAmber;

            // Armored finger box plates with heavy rivets.
            FillRect(buf, w, h, 25, 9, 46, 99, ink);
            FillRect(buf, w, h, 30, 13, 36, 91, iron);

            for (int y = 13; y < 104; y++)
            {
                for (int x = 30; x < 66; x++)
                {
                    int idx = y * w + x;
                    if (x < 36) buf[idx] = ((y % 5 == 0) ? amber : brass);
                    else if (x < 45 && ((x + y) % 4 == 0)) buf[idx] = DeadpressPalette.AgedNewsprint;
                    else if (x > 54 && ((x + y) % 3 == 0)) buf[idx] = ink;
                }
            }

            // Three TarnishedBrass cross-brace straps + twin hinge rivets.
            int[] strapYs = { 17, 49, 81 };
            for (int i = 0; i < strapYs.Length; i++)
            {
                int sy = strapYs[i];
                FillRect(buf, w, h, 22, sy, 52, 12, ink);
                FillRect(buf, w, h, 27, sy + 3, 42, 6, i == 1 ? brass : darkBrass);
                FillRect(buf, w, h, 28, sy + 7, 24, 2, hot);

                FillDisk(buf, w, h, 32f, sy + 6f, 3.0f, ink);
                FillDisk(buf, w, h, 32f, sy + 6f, 1.8f, hot);
                FillDisk(buf, w, h, 64f, sy + 6f, 3.0f, ink);
                FillDisk(buf, w, h, 64f, sy + 6f, 1.8f, amber);
            }

            // Exposed iron knuckle pivot rings.
            FillDisk(buf, w, h, 48f, 39f, 9.0f, ink);
            FillDisk(buf, w, h, 48f, 39f, 5.8f, iron);
            FillDisk(buf, w, h, 48f, 39f, 2.8f, brass);

            FillDisk(buf, w, h, 48f, 71f, 9.0f, ink);
            FillDisk(buf, w, h, 48f, 71f, 5.8f, iron);
            FillDisk(buf, w, h, 48f, 71f, 2.8f, brass);

            // Chisel-edged iron tip cap.
            FillTriangle(buf, w, h, 25f, 100f, 71f, 100f, 48f, 119f, ink);
            FillTriangle(buf, w, h, 31f, 103f, 65f, 103f, 48f, 114f, iron);
            DrawLine(buf, w, h, 33f, 103f, 48f, 112f, 2.4f, DeadpressPalette.AgedNewsprint);

            return buf;
        }

        private Color[] RasterizeWoodcutBloodNib()
        {
            const int w = DigitWidth;
            const int h = DigitHeight;
            Color[] buf = CreateTransparentBuffer(w, h);

            Color ink = DeadpressPalette.CharcoalIron;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color hot = DeadpressPalette.LampHot;
            Color blood = DeadpressPalette.BloodInk;
            Color red = DeadpressPalette.CensorRed;

            // Fluted brass ferrule socket mounting onto finger stump.
            FillRect(buf, w, h, 25, 9, 46, 43, ink);
            FillRect(buf, w, h, 30, 13, 36, 35, darkBrass);
            for (int y = 14; y < 47; y++)
            {
                for (int x = 30; x < 66; x++)
                {
                    if (x % 6 == 0) buf[y * w + x] = ink;
                    else if (x < 45 && (x % 6 == 1 || x % 6 == 2)) buf[y * w + x] = brass;
                    else if (x == 33 || x == 34) buf[y * w + x] = hot;
                }
            }
            // Collar flange ring.
            FillRect(buf, w, h, 22, 45, 52, 11, ink);
            FillRect(buf, w, h, 27, 48, 42, 5, brass);
            FillRect(buf, w, h, 28, 50, 20, 2, hot);

            // Sharp fountain-pen BloodInk nib spike with shoulders.
            FillQuad(buf, w, h, 31f, 55f, 65f, 55f, 71f, 77f, 25f, 77f, ink);
            FillTriangle(buf, w, h, 25f, 77f, 71f, 77f, 48f, 122f, ink);
            FillQuad(buf, w, h, 36f, 57f, 60f, 57f, 65f, 77f, 31f, 77f, blood);
            FillTriangle(buf, w, h, 31f, 77f, 65f, 77f, 48f, 117f, blood);

            // Bright wet CensorRed bevel edge & carved hatching on right shoulder.
            DrawLine(buf, w, h, 33f, 77f, 46.5f, 112f, 3.2f, red);
            DrawLine(buf, w, h, 36f, 59f, 33f, 76f, 2.8f, red);
            for (int y = 60; y < 83; y += 4)
            {
                DrawLine(buf, w, h, 52f, y, 63f, y + 2.5f, 1.4f, ink);
            }

            // Classic nib breather hole & capillary ink slit to tip.
            FillDisk(buf, w, h, 48f, 76f, 5.2f, ink);
            FillDisk(buf, w, h, 48f, 76f, 2.6f, DeadpressPalette.AgedNewsprint);
            DrawLine(buf, w, h, 48f, 80f, 48f, 117f, 2.6f, ink);
            FillDisk(buf, w, h, 48f, 119f, 3.6f, red);
            SetPx(buf, w, h, 46, 120, hot);

            return buf;
        }

        // -----------------------------------------------------------------
        // 96x96 Two-Tone Proof-Sheet Glyph Plate Rasterizers
        // -----------------------------------------------------------------

        private Color[] RasterizeProofPlate(string key, bool hasGraftedDie, int localSeed)
        {
            const int n = ProofPlateSize;
            Color[] buf = CreateTransparentBuffer(n, n);

            bool isHazard = key == ProceduralNoirTextures.GlyphRedactedBar;
            bool isWild = key == ProceduralNoirTextures.GlyphManicule;
            bool isJackpot = key == ProceduralNoirTextures.GlyphAsterism;
            bool isSun = key == ProceduralNoirTextures.GlyphSunburst;

            Color paper = DeadpressPalette.AgedNewsprint;
            Color ink = DeadpressPalette.CharcoalIron;
            Color voidCol = DeadpressPalette.BunkerVoid;
            Color regMark = DeadpressPalette.DarkBrass;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color brassHi = DeadpressPalette.LampHot;
            Color brassDark = DeadpressPalette.DarkBrass;

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int dx = Mathf.Min(x, n - 1 - x);
                    int dy = Mathf.Min(y, n - 1 - y);

                    if ((hasGraftedDie || isWild || isJackpot) && (dx + dy < 8))
                    {
                        continue;
                    }

                    Color c = paper;
                    float speck = Hash01(x, y, localSeed);
                    if (isHazard)
                    {
                        if ((dx <= 7 || dy <= 7) && BayerThreshold(x, y) < 0.35f) c = brass;
                    }
                    else
                    {
                        if (speck > 0.975f) c = regMark;
                        else if (speck < 0.010f) c = ink;
                        if ((dx <= 8 || dy <= 8) && BayerThreshold(x, y) < 0.14f) c = brass;
                    }

                    if (hasGraftedDie)
                    {
                        bool outerEdge = dx <= 1 || dy <= 1 || (dx + dy <= 9);
                        bool innerEdge = (dx == 7 || dy == 7 || (dx + dy == 14)) && dx >= 7 && dy >= 7;
                        bool frameBand = (dx < 7 || dy < 7 || (dx + dy < 14));
                        if (outerEdge || innerEdge) c = ink;
                        else if (frameBand)
                        {
                            bool topOrLeft = (y >= n - 7 || x < 7);
                            c = topOrLeft ? (dx == 2 || dy == 2 ? brassHi : brass) : (dx == 2 || dy == 2 ? brassDark : brass);
                        }
                    }
                    else if (isWild || isJackpot)
                    {
                        bool outerEdge = dx <= 1 || dy <= 1 || (dx + dy <= 9);
                        bool innerEdge = (dx == 6 || dy == 6 || (dx + dy == 13)) && dx >= 6 && dy >= 6;
                        bool frameBand = (dx < 6 || dy < 6 || (dx + dy < 13));
                        if (outerEdge || innerEdge) c = ink;
                        else if (frameBand)
                        {
                            bool topOrLeft = (y >= n - 6 || x < 6);
                            c = topOrLeft ? brassHi : brass;
                        }
                    }
                    else if (isHazard)
                    {
                        if (dx <= 1 || dy <= 1) c = voidCol;
                        else if (dx <= 4 || dy <= 4) c = ((x + y) % 10 < 5) ? DeadpressPalette.CensorRed : voidCol;
                    }
                    else if (isSun)
                    {
                        if (dx <= 1 || dy <= 1) c = ink;
                        else if (dx <= 4 || dy <= 4) c = brass;
                    }
                    else
                    {
                        if (dx <= 1 || dy <= 1) c = ink;
                        else if (dx == 3 || dy == 3) c = regMark;
                    }

                    buf[y * n + x] = c;
                }
            }

            // Printer's registration crosshairs & corner pips.
            int tickInner = (hasGraftedDie || isWild || isJackpot) ? 10 : 6;
            DrawLine(buf, n, n, 47.5f, tickInner, 47.5f, tickInner + 3f, 1.5f, regMark);
            DrawLine(buf, n, n, 47.5f, n - 1 - tickInner - 3f, 47.5f, n - 1 - tickInner, 1.5f, regMark);
            DrawLine(buf, n, n, tickInner, 47.5f, tickInner + 3f, 47.5f, 1.5f, regMark);
            DrawLine(buf, n, n, n - 1 - tickInner - 3f, 47.5f, n - 1 - tickInner, 47.5f, 1.5f, regMark);

            if (hasGraftedDie)
            {
                float[] px = { 12.5f, n - 13.5f };
                for (int iy = 0; iy < 2; iy++)
                {
                    for (int ix = 0; ix < 2; ix++)
                    {
                        FillDiamond(buf, n, n, px[ix], px[iy], 5.6f, ink);
                        FillDiamond(buf, n, n, px[ix], px[iy], 3.8f, brass);
                        FillDisk(buf, n, n, px[ix], px[iy] + 1f, 1.2f, brassHi);
                    }
                }
            }
            else if (isWild)
            {
                // CensorRed wild-seal corner notches.
                FillDiamond(buf, n, n, 12.5f, 12.5f, 4.4f, DeadpressPalette.CensorRed);
                FillDiamond(buf, n, n, n - 13.5f, 12.5f, 4.4f, DeadpressPalette.CensorRed);
                FillDiamond(buf, n, n, 12.5f, n - 13.5f, 4.4f, DeadpressPalette.CensorRed);
                FillDiamond(buf, n, n, n - 13.5f, n - 13.5f, 4.4f, DeadpressPalette.CensorRed);
            }
            else if (!isHazard && !isJackpot)
            {
                for (int cy = 0; cy < 2; cy++)
                {
                    for (int cx = 0; cx < 2; cx++)
                    {
                        int x0 = cx == 0 ? tickInner : n - 1 - tickInner;
                        int y0 = cy == 0 ? tickInner : n - 1 - tickInner;
                        int sx = cx == 0 ? 1 : -1;
                        int sy = cy == 0 ? 1 : -1;
                        for (int k = 0; k < 7; k++)
                        {
                            SetPx(buf, n, n, x0 + sx * k, y0, regMark);
                            SetPx(buf, n, n, x0, y0 + sy * k, regMark);
                        }
                    }
                }
            }

            // Thick high-contrast two-tone woodcut glyph (>= 4px strokes).
            DrawProofGlyphIcon(buf, n, key, paper, ink);

            return buf;
        }

        private static void DrawProofGlyphIcon(Color[] buf, int n, string key, Color paper, Color ink)
        {
            Color voidCol = DeadpressPalette.BunkerVoid;
            Color iron = DeadpressPalette.PittedIron;
            Color oak = DeadpressPalette.StainedOak;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color amber = DeadpressPalette.TungstenAmber;
            Color hot = DeadpressPalette.LampHot;
            Color red = DeadpressPalette.CensorRed;
            Color blood = DeadpressPalette.BloodInk;

            if (key == ProceduralNoirTextures.GlyphFleuron)
            {
                // Bold solid 3-petal botanical leaf filling wide horizontal base + DarkBrass corner dots.
                FillEllipse(buf, n, n, 48f, 60f, 13.0f, 20.0f, ink);
                FillEllipse(buf, n, n, 28f, 44f, 16.5f, 11.2f, ink);
                FillEllipse(buf, n, n, 68f, 44f, 16.5f, 11.2f, ink);
                // Solid broad horizontal base & stout stem.
                FillRect(buf, n, n, 42, 22, 12, 28, ink);
                FillRect(buf, n, n, 18, 15, 60, 10, ink);
                FillTriangle(buf, n, n, 48f, 36f, 24f, 22f, 72f, 22f, ink);
                // Crisp wide negative-space leaf midrib cuts (>= 4px).
                DrawLine(buf, n, n, 48f, 46f, 48f, 72f, 4.2f, paper);
                DrawLine(buf, n, n, 36f, 44f, 19f, 44f, 4.0f, paper);
                DrawLine(buf, n, n, 60f, 44f, 77f, 44f, 4.0f, paper);
                // DarkBrass corner accent dots.
                FillDisk(buf, n, n, 18f, 76f, 4.4f, darkBrass);
                FillDisk(buf, n, n, 78f, 76f, 4.4f, darkBrass);
                FillDisk(buf, n, n, 18f, 30f, 3.6f, darkBrass);
                FillDisk(buf, n, n, 78f, 30f, 3.6f, darkBrass);
            }
            else if (key == ProceduralNoirTextures.GlyphSection)
            {
                // Tall hollow S-ribbon twin-loop with wide negative-space opening + horizontal cut band + PittedIron side bars.
                FillRect(buf, n, n, 14, 24, 6, 48, iron);
                FillRect(buf, n, n, 76, 24, 6, 48, iron);
                // Top and bottom bold hollow rings with generous white openings.
                DrawRing(buf, n, n, 48f, 65f, 16.5f, 7.2f, ink);
                FillRect(buf, n, n, 48, 56, 24, 15, paper);
                FillDisk(buf, n, n, 63f, 66f, 5.2f, ink);

                DrawRing(buf, n, n, 48f, 31f, 16.5f, 7.2f, ink);
                FillRect(buf, n, n, 24, 25, 24, 15, paper);
                FillDisk(buf, n, n, 33f, 30f, 5.2f, ink);

                // Central hollow twin-loop eye + wide horizontal cut band.
                DrawRing(buf, n, n, 48f, 48f, 15.5f, 7.0f, ink);
                FillEllipse(buf, n, n, 48f, 48f, 10.5f, 9.5f, paper);
                FillRect(buf, n, n, 28, 45, 40, 6, ink);
                FillRect(buf, n, n, 35, 46, 26, 4, paper);
            }
            else if (key == ProceduralNoirTextures.GlyphAmpersand)
            {
                // StainedOak recessed drop-shadow (+5, -4 px).
                DrawRing(buf, n, n, 41f, 62f, 13.5f, 8.6f, oak);
                DrawRing(buf, n, n, 39f, 32f, 17.5f, 9.6f, oak);
                DrawLine(buf, n, n, 30f, 58f, 74f, 14f, 11.4f, oak);
                FillRect(buf, n, n, 58, 10, 26, 10, oak);
                // Heavy solid diagonal block '&' anchored lower-right with fat flared serif foot.
                DrawRing(buf, n, n, 36f, 66f, 13.5f, 8.6f, ink);
                DrawRing(buf, n, n, 34f, 36f, 17.5f, 9.6f, ink);
                FillRect(buf, n, n, 46, 36, 16, 18, paper);
                DrawLine(buf, n, n, 25f, 62f, 69f, 18f, 11.4f, ink);
                DrawLine(buf, n, n, 52f, 22f, 70f, 44f, 8.2f, ink);
                FillRect(buf, n, n, 58, 42, 20, 7, ink);
                FillRect(buf, n, n, 54, 14, 27, 9, ink);
                // Clean inner loop openings so silhouette reads crisply at 640x360.
                FillDisk(buf, n, n, 36f, 66f, 6.2f, paper);
                FillEllipse(buf, n, n, 33f, 34f, 9.0f, 8.2f, paper);
            }
            else if (key == ProceduralNoirTextures.GlyphDagger)
            {
                // Single high top crossguard + long sharp downward needle tip + BloodInk vertical blade spine.
                FillRect(buf, n, n, 21, 61, 54, 9, ink);
                FillRect(buf, n, n, 18, 57, 7, 17, ink);
                FillRect(buf, n, n, 71, 57, 7, 17, ink);
                // Short top finial diamond above guard.
                FillTriangle(buf, n, n, 48f, 86f, 38f, 70f, 58f, 70f, ink);
                // Long sharp downward needle blade.
                FillTriangle(buf, n, n, 48f, 10f, 36f, 61f, 60f, 61f, ink);
                // Bold BloodInk vertical blade spine running straight down the blade center.
                FillTriangle(buf, n, n, 48f, 19f, 43.5f, 60f, 52.5f, 60f, blood);
                FillDisk(buf, n, n, 48f, 65.5f, 3.2f, paper);
            }
            else if (key == ProceduralNoirTextures.GlyphDoubleDagger)
            {
                // Thick double vertical edge rails forming architectural boxed frame.
                FillRect(buf, n, n, 14, 22, 6, 52, iron);
                FillRect(buf, n, n, 76, 22, 6, 52, iron);
                // Central vertical bar + twin parallel wide horizontal bars.
                FillRect(buf, n, n, 43, 12, 10, 72, ink);
                FillRect(buf, n, n, 20, 62, 56, 10, ink);
                FillRect(buf, n, n, 20, 24, 56, 10, ink);
                // End caps connecting bars cleanly to vertical rails.
                FillRect(buf, n, n, 34, 78, 28, 6, ink);
                FillRect(buf, n, n, 34, 12, 28, 6, ink);
                // Boxed diamond core + CensorRed central diamond pip.
                FillDiamond(buf, n, n, 48f, 48f, 15.0f, ink);
                FillDiamond(buf, n, n, 48f, 48f, 9.6f, paper);
                FillDiamond(buf, n, n, 48f, 48f, 5.4f, red);
            }
            else if (key == ProceduralNoirTextures.GlyphWireBolt)
            {
                // Dark beveled octagonal plaque so Z-bolt pops instantly at 640x360.
                for (int y = 12; y <= 84; y++)
                {
                    for (int x = 12; x <= 84; x++)
                    {
                        int d = Mathf.Min(Mathf.Min(x - 12, 84 - x), Mathf.Min(y - 12, 84 - y));
                        if ((x - 12) + (y - 12) < 10 || (84 - x) + (y - 12) < 10 ||
                            (x - 12) + (84 - y) < 10 || (84 - x) + (84 - y) < 10) continue;
                        buf[y * n + x] = d < 3 ? darkBrass : (d < 5 ? voidCol : ink);
                    }
                }
                // Chunky filled stepped Z-bolt spanning corner-to-corner with TungstenAmber hot-wire core.
                FillQuad(buf, n, n, 18f, 78f, 64f, 78f, 64f, 64f, 18f, 64f, paper);
                FillQuad(buf, n, n, 44f, 68f, 64f, 68f, 52f, 41f, 32f, 41f, paper);
                FillQuad(buf, n, n, 32f, 45f, 78f, 45f, 78f, 31f, 32f, 31f, paper);
                FillTriangle(buf, n, n, 78f, 16f, 36f, 36f, 62f, 36f, paper);

                FillQuad(buf, n, n, 22f, 74f, 59f, 74f, 59f, 68f, 22f, 68f, amber);
                FillQuad(buf, n, n, 46f, 68f, 58f, 68f, 48f, 42f, 36f, 42f, amber);
                FillQuad(buf, n, n, 36f, 41f, 72f, 41f, 72f, 35f, 36f, 35f, amber);
                FillTriangle(buf, n, n, 72f, 21f, 44f, 36f, 60f, 36f, amber);
                FillDisk(buf, n, n, 48f, 51f, 4.2f, hot);
            }
            else if (key == ProceduralNoirTextures.GlyphManicule)
            {
                // Solid dark pointing cuff on left + TarnishedBrass cuff band.
                FillRect(buf, n, n, 11, 29, 17, 38, ink);
                FillRect(buf, n, n, 24, 29, 6, 38, brass);
                FillDisk(buf, n, n, 18f, 38f, 2.8f, hot);
                // High-contrast newsprint palm & extended pointing finger pointing right.
                FillEllipse(buf, n, n, 42f, 47f, 17.5f, 14.5f, ink);
                FillEllipse(buf, n, n, 42f, 47f, 12.6f, 9.6f, paper);
                FillRect(buf, n, n, 46, 48, 30, 12, ink);
                FillRect(buf, n, n, 44, 51, 28, 6, paper);
                // Raised thumb & curled lower fingers.
                FillEllipse(buf, n, n, 42f, 62f, 9.8f, 5.8f, ink);
                FillEllipse(buf, n, n, 42f, 62f, 5.6f, 2.6f, paper);
                FillRect(buf, n, n, 48, 31, 16, 17, ink);
                FillRect(buf, n, n, 50, 35, 11, 3, paper);
                FillRect(buf, n, n, 50, 41, 11, 3, paper);
                // Bold CensorRed tip arrow at right edge.
                FillTriangle(buf, n, n, 85f, 54f, 70f, 64f, 70f, 44f, red);
            }
            else if (key == ProceduralNoirTextures.GlyphSunburst)
            {
                // Heavy circular Art Deco disk seal with thick cardinal rays + dark inner eye ring + LampHot pin.
                for (int r = 0; r < 8; r++)
                {
                    float ang = r * Mathf.PI * 0.25f;
                    bool cardinal = (r % 2 == 0);
                    float len = cardinal ? 37.5f : 31.0f;
                    float baseW = cardinal ? 7.2f : 5.4f;
                    float tx = 48f + Mathf.Cos(ang) * len;
                    float ty = 48f + Mathf.Sin(ang) * len;
                    float px = -Mathf.Sin(ang) * baseW;
                    float py = Mathf.Cos(ang) * baseW;
                    FillTriangle(buf, n, n, tx, ty, 48f + px, 48f + py, 48f - px, 48f - py, cardinal ? ink : brass);
                }
                FillDisk(buf, n, n, 48f, 48f, 24.5f, ink);
                DrawRing(buf, n, n, 48f, 48f, 18.8f, 5.0f, brass);
                DrawRing(buf, n, n, 48f, 48f, 11.4f, 4.4f, voidCol);
                FillDisk(buf, n, n, 48f, 48f, 8.6f, paper);
                FillDisk(buf, n, n, 48f, 48f, 5.2f, hot);
            }
            else if (key == ProceduralNoirTextures.GlyphAsterism)
            {
                // 3 oversized chunky geometric diamond-stars in wide inverted triangle.
                DrawChunkyDiamondStar(buf, n, 29f, 62f, 16.5f, ink, amber, hot);
                DrawChunkyDiamondStar(buf, n, 67f, 62f, 16.5f, ink, amber, hot);
                DrawChunkyDiamondStar(buf, n, 48f, 29f, 17.5f, ink, amber, hot);
            }
            else if (key == ProceduralNoirTextures.GlyphPilcrow)
            {
                FillRect(buf, n, n, 48, 17, 8, 60, ink);
                FillRect(buf, n, n, 62, 17, 8, 60, ink);
                FillRect(buf, n, n, 35, 72, 39, 8, ink);
                FillRect(buf, n, n, 42, 15, 32, 6, ink);
                FillEllipse(buf, n, n, 38f, 55f, 17.5f, 19.0f, ink);
                FillRect(buf, n, n, 56, 37, 6, 35, paper);
            }
            else
            {
                // RedactedBar: twin solid BunkerVoid censor blocks + wide diagonal CensorRed/BloodInk hazard X-slashes + wax drips.
                for (int ly = 16; ly <= 78; ly += 9)
                {
                    FillRect(buf, n, n, 12, ly, 72, 3, oak);
                }
                FillRect(buf, n, n, 12, 54, 72, 20, voidCol);
                FillRect(buf, n, n, 12, 22, 72, 20, voidCol);
                // Hanging wax drips under twin censor blocks.
                FillRect(buf, n, n, 22, 46, 5, 10, blood);
                FillDisk(buf, n, n, 24.5f, 45f, 3.0f, red);
                FillRect(buf, n, n, 68, 48, 4, 8, voidCol);
                FillRect(buf, n, n, 36, 12, 5, 12, blood);
                FillDisk(buf, n, n, 38.5f, 11f, 3.2f, red);
                FillRect(buf, n, n, 58, 15, 5, 9, voidCol);
                // Heavy diagonal X-slashes bordered cleanly so they pop instantaneously.
                DrawLine(buf, n, n, 13f, 16f, 83f, 80f, 13.0f, voidCol);
                DrawLine(buf, n, n, 13f, 80f, 83f, 16f, 11.5f, voidCol);
                DrawLine(buf, n, n, 13f, 16f, 83f, 80f, 8.6f, red);
                DrawLine(buf, n, n, 13f, 80f, 83f, 16f, 6.8f, blood);
                // Subtle red corner splatter dots.
                FillDisk(buf, n, n, 18f, 78f, 3.5f, red);
                FillDisk(buf, n, n, 78f, 18f, 3.5f, blood);
            }
        }

        private static void DrawChunkyDiamondStar(Color[] buf, int n, float cx, float cy, float r, Color outerCol, Color midCol, Color coreCol)
        {
            FillQuad(buf, n, n, cx, cy + r, cx + r * 0.42f, cy, cx, cy - r, cx - r * 0.42f, cy, outerCol);
            FillQuad(buf, n, n, cx + r, cy, cx, cy + r * 0.42f, cx - r, cy, cx, cy - r * 0.42f, outerCol);
            float rm = r * 0.72f;
            FillQuad(buf, n, n, cx, cy + rm, cx + rm * 0.40f, cy, cx, cy - rm, cx - rm * 0.40f, cy, midCol);
            FillQuad(buf, n, n, cx + rm, cy, cx, cy + rm * 0.40f, cx - rm, cy, cx, cy - rm * 0.40f, midCol);
            FillDiamond(buf, n, n, cx, cy, r * 0.34f, coreCol);
        }

        // -----------------------------------------------------------------
        // Station Print Props (Decree Slip, Blood Decal, 4 Type-Die Plates)
        // -----------------------------------------------------------------

        private Color[] RasterizeDecreeOrderSlip()
        {
            const int w = DecreeWidth;
            const int h = DecreeHeight;
            Color[] buf = CreateTransparentBuffer(w, h);
            int s = _seed ^ 0x9911;

            Color paper = DeadpressPalette.AgedNewsprint;
            Color ink = DeadpressPalette.CharcoalIron;
            Color red = DeadpressPalette.CensorRed;
            Color blood = DeadpressPalette.BloodInk;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color oak = DeadpressPalette.StainedOak;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    float pulp = ValueNoise(x * 0.14f, y * 0.14f, s);
                    float fox = 1f - Clamp01(Mathf.Min(dx, dy) / 14f);

                    Color c = paper;
                    c = Color.Lerp(c, DeadpressPalette.TarnishedBrass, Clamp01((pulp - 0.50f) * 0.30f + fox * 0.34f));
                    if (Hash01(x, y, s + 47) > 0.975f) c = oak;
                    if (dx <= 1 || dy <= 1) c = ink;
                    else if (dx == 4 || dy == 4) c = darkBrass;
                    buf[y * w + x] = c;
                }
            }

            // Bold CensorRed header banner + stencil bars suggesting official bureau masthead.
            FillRect(buf, w, h, 8, h - 30, w - 16, 20, red);
            FillRect(buf, w, h, 8, h - 32, w - 16, 2, ink);
            FillRect(buf, w, h, 8, h - 10, w - 16, 2, ink);
            for (int bx = 18; bx < w - 22; bx += 11)
            {
                int bw = (bx % 3 == 0) ? 7 : 5;
                FillRect(buf, w, h, bx, h - 24, bw, 8, paper);
            }

            // Double CharcoalIron rule lines below header (body left clean for TMP Decree copy).
            FillRect(buf, w, h, 10, h - 38, w - 20, 2, ink);
            FillRect(buf, w, h, 10, h - 42, w - 20, 1, ink);

            // Circular BloodInk/CensorRed official wax seal stamp in lower-right.
            FillDisk(buf, w, h, w - 30f, 26f, 16.5f, blood);
            FillDisk(buf, w, h, w - 30f, 26f, 14.0f, red);
            DrawRing(buf, w, h, w - 30f, 26f, 11.2f, 2.0f, paper);
            DrawLine(buf, w, h, w - 36f, 20f, w - 24f, 32f, 2.6f, paper);
            DrawLine(buf, w, h, w - 36f, 32f, w - 24f, 20f, 2.6f, paper);

            // Top corner brass staples.
            FillRect(buf, w, h, 16, h - 7, 12, 3, ink);
            FillRect(buf, w, h, 17, h - 6, 10, 1, DeadpressPalette.TarnishedBrass);
            FillRect(buf, w, h, w - 28, h - 7, 12, 3, ink);
            FillRect(buf, w, h, w - 27, h - 6, 10, 1, DeadpressPalette.TarnishedBrass);

            return buf;
        }

        private Color[] RasterizeBloodInkStainDecal()
        {
            const int n = StainSize;
            Color[] buf = CreateTransparentBuffer(n, n);
            int s = _seed ^ 0xBB44;

            Color voidCol = DeadpressPalette.BunkerVoid;
            Color blood = DeadpressPalette.BloodInk;
            Color red = DeadpressPalette.CensorRed;

            // Main organic pooled splatter via warped radial noise.
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x - 64f) / 42f;
                    float dy = (y - 62f) / 36f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float lobe = Mathf.Sin(ang * 5f + 0.8f) * 0.14f + Mathf.Cos(ang * 3f - 1.1f) * 0.12f;
                    float warp = (ValueNoise(x * 0.09f, y * 0.09f, s) - 0.5f) * 0.52f;
                    float field = dist + lobe + warp;

                    if (field <= 0.78f)
                    {
                        Color c = blood;
                        if (field < 0.34f) c = Color.Lerp(voidCol, blood, 0.58f);
                        else if (field > 0.68f && BayerThreshold(x, y) < 0.45f) c = red;
                        else if (x < 56 && y > 68 && field > 0.42f && field < 0.56f) c = Color.Lerp(blood, red, 0.55f);
                        buf[y * n + x] = c;
                    }
                }
            }

            // Secondary radiating droplets & smear tails.
            float[] dropX = { 18f, 26f, 102f, 108f, 44f, 84f, 94f, 34f, 74f, 22f };
            float[] dropY = { 74f, 96f, 82f, 54f, 108f, 104f, 24f, 22f, 18f, 44f };
            float[] dropR = { 6.2f, 4.4f, 7.0f, 3.8f, 5.2f, 4.8f, 6.4f, 5.5f, 3.4f, 3.8f };
            for (int i = 0; i < dropX.Length; i++)
            {
                FillDisk(buf, n, n, dropX[i], dropY[i], dropR[i], i % 3 == 0 ? voidCol : blood);
                if (dropR[i] >= 5f)
                {
                    FillDisk(buf, n, n, dropX[i] - 1.2f, dropY[i] + 1.2f, dropR[i] * 0.42f, red);
                }
                if (i < 6)
                {
                    DrawLine(buf, n, n, 64f + (dropX[i] - 64f) * 0.55f, 62f + (dropY[i] - 62f) * 0.55f, dropX[i], dropY[i], 2.4f, blood);
                }
            }

            return buf;
        }

        private Color[] RasterizeTypeDieFaceplate(string archetypeKey, int localSeed)
        {
            const int n = FaceplateSize;
            Color[] buf = CreateTransparentBuffer(n, n);

            Color ink = DeadpressPalette.CharcoalIron;
            Color iron = DeadpressPalette.PittedIron;
            Color brass = DeadpressPalette.TarnishedBrass;
            Color darkBrass = DeadpressPalette.DarkBrass;
            Color hot = DeadpressPalette.LampHot;
            Color amber = DeadpressPalette.TungstenAmber;
            Color news = DeadpressPalette.AgedNewsprint;
            Color red = DeadpressPalette.CensorRed;
            Color blood = DeadpressPalette.BloodInk;

            Color frameCol = brass;
            Color innerCol = iron;
            if (archetypeKey == ArchetypePressure)
            {
                frameCol = brass;
                innerCol = darkBrass;
            }
            else if (archetypeKey == ArchetypeInkScaling)
            {
                frameCol = darkBrass;
                innerCol = iron;
            }
            else if (archetypeKey == ArchetypeCrucibleFlesh)
            {
                frameCol = iron;
                innerCol = DeadpressPalette.BunkerVoid;
            }
            else
            {
                frameCol = darkBrass;
                innerCol = ink;
            }

            // Beveled cast-metal base plate with corner rivets.
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int dx = Mathf.Min(x, n - 1 - x);
                    int dy = Mathf.Min(y, n - 1 - y);
                    float grain = ValueNoise(x * 0.16f, y * 0.58f, localSeed);
                    bool topOrLeft = (y >= n - 10 || x < 10);

                    Color c;
                    if (dx <= 1 || dy <= 1) c = ink;
                    else if (dx < 9 || dy < 9)
                    {
                        c = topOrLeft ? Color.Lerp(frameCol, hot, 0.34f) : Color.Lerp(frameCol, ink, 0.42f);
                    }
                    else if (dx == 9 || dy == 9) c = ink;
                    else
                    {
                        c = Color.Lerp(innerCol, frameCol, grain * 0.24f);
                        if (archetypeKey == ArchetypeSabotage && (x + y) % 10 < 2 && dx < 16 && dy < 16)
                        {
                            c = red;
                        }
                    }
                    buf[y * n + x] = c;
                }
            }

            // Corner brass rivets.
            float[] rx = { 13f, n - 14f };
            for (int iy = 0; iy < 2; iy++)
            {
                for (int ix = 0; ix < 2; ix++)
                {
                    FillDisk(buf, n, n, rx[ix], rx[iy], 4.2f, ink);
                    FillDisk(buf, n, n, rx[ix], rx[iy], 2.8f, brass);
                    SetPx(buf, n, n, Mathf.RoundToInt(rx[ix] - 1f), Mathf.RoundToInt(rx[iy] + 1f), hot);
                }
            }

            // Crisp stamped archetype emblem.
            if (archetypeKey == ArchetypePressure)
            {
                // Steam pressure dial + red zone arc + indicator needle.
                FillDisk(buf, n, n, 48f, 48f, 27.5f, ink);
                FillDisk(buf, n, n, 48f, 48f, 23.0f, news);
                DrawRing(buf, n, n, 48f, 48f, 20.5f, 3.0f, darkBrass);
                // Danger arc (upper right).
                for (int i = 0; i < 16; i++)
                {
                    float ang = Mathf.Lerp(0.1f, 1.05f, i / 15f);
                    float px = 48f + Mathf.Cos(ang) * 18f;
                    float py = 48f + Mathf.Sin(ang) * 18f;
                    FillDisk(buf, n, n, px, py, 2.2f, red);
                }
                // Gauge ticks & bold brass needle.
                for (int i = 0; i < 7; i++)
                {
                    float ang = Mathf.Lerp(3.6f, -0.45f, i / 6f);
                    DrawLine(buf, n, n,
                        48f + Mathf.Cos(ang) * 14f, 48f + Mathf.Sin(ang) * 14f,
                        48f + Mathf.Cos(ang) * 20f, 48f + Mathf.Sin(ang) * 20f,
                        2.0f, ink);
                }
                DrawLine(buf, n, n, 48f, 48f, 62f, 61f, 4.0f, ink);
                DrawLine(buf, n, n, 48f, 48f, 61f, 60f, 2.0f, red);
                FillDisk(buf, n, n, 48f, 48f, 5.2f, brass);
                FillDisk(buf, n, n, 48f, 48f, 2.2f, hot);
            }
            else if (archetypeKey == ArchetypeInkScaling)
            {
                // Ink brayer roller above ascending halftone dot matrix.
                DrawLine(buf, n, n, 26f, 62f, 70f, 62f, 16f, ink);
                DrawLine(buf, n, n, 28f, 62f, 68f, 62f, 10f, news);
                DrawLine(buf, n, n, 28f, 64f, 68f, 64f, 3f, brass);
                FillRect(buf, n, n, 46, 46, 4, 10, ink);
                FillRect(buf, n, n, 42, 44, 12, 4, brass);

                // Ascending halftone dot rows.
                for (int r = 0; r < 3; r++)
                {
                    float cy = 22f + r * 9f;
                    float rad = 1.6f + (2 - r) * 1.1f;
                    for (int c = 0; c < 6; c++)
                    {
                        float cx = 24f + c * 9.5f;
                        FillDisk(buf, n, n, cx, cy, rad + 1.0f, ink);
                        FillDisk(buf, n, n, cx, cy, rad, r == 0 ? brass : news);
                    }
                }
            }
            else if (archetypeKey == ArchetypeCrucibleFlesh)
            {
                // Molten crucible ladle pouring amber lead over cast-iron knuckle block.
                FillQuad(buf, n, n, 26f, 72f, 66f, 72f, 58f, 52f, 34f, 52f, iron);
                FillQuad(buf, n, n, 30f, 69f, 62f, 69f, 55f, 55f, 37f, 55f, amber);
                FillRect(buf, n, n, 34, 65, 24, 4, hot);
                // Pouring molten stream.
                FillRect(buf, n, n, 45, 34, 6, 20, amber);
                FillRect(buf, n, n, 47, 36, 2, 16, hot);
                // Iron knuckle mold base + blood seam.
                FillRect(buf, n, n, 24, 20, 48, 17, iron);
                FillRect(buf, n, n, 26, 22, 44, 13, ink);
                for (int k = 0; k < 4; k++)
                {
                    FillDisk(buf, n, n, 32f + k * 10.6f, 29f, 3.6f, brass);
                    FillDisk(buf, n, n, 32f + k * 10.6f, 29f, 1.5f, hot);
                }
                FillRect(buf, n, n, 24, 16, 48, 4, blood);
                FillRect(buf, n, n, 30, 17, 16, 2, red);
            }
            else
            {
                // Sabotage: bold diagonal razor blade slicing CensorRed hazard bars.
                FillRect(buf, n, n, 20, 56, 56, 10, red);
                FillRect(buf, n, n, 20, 32, 56, 10, red);
                FillRect(buf, n, n, 20, 56, 56, 2, blood);
                FillRect(buf, n, n, 20, 32, 56, 2, blood);
                // Angled razor blade silhouette across center.
                FillQuad(buf, n, n, 22f, 22f, 70f, 72f, 78f, 62f, 30f, 14f, news);
                FillQuad(buf, n, n, 25f, 24f, 68f, 69f, 73f, 63f, 30f, 18f, iron);
                DrawLine(buf, n, n, 23f, 22f, 71f, 71f, 2.2f, news);
                // Center razor slot + pinholes.
                DrawLine(buf, n, n, 41f, 37f, 59f, 55f, 4.0f, ink);
                FillDisk(buf, n, n, 34f, 30f, 3.0f, ink);
                FillDisk(buf, n, n, 65f, 61f, 3.0f, ink);
            }

            return buf;
        }

        // -----------------------------------------------------------------
        // Material & Texture Creation Helpers
        // -----------------------------------------------------------------

        private Material CreateCutoutLitMaterial(
            string matName,
            Texture2D albedo,
            Texture2D normalMap,
            float bumpScale,
            float metallic,
            float smoothness,
            float cutoff,
            Color? emissionColor = null,
            Texture2D emissionMap = null)
        {
            Shader shader = _urpLitAlphaClipShader != null ? _urpLitAlphaClipShader : _urpLitShader;
            Material mat = new Material(shader);
            mat.name = matName;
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

            ApplyCutoutProperties(mat, cutoff);

            if (emissionColor.HasValue)
            {
                mat.SetColor(PropEmissionColor, emissionColor.Value);
                if (emissionMap != null) mat.SetTexture(PropEmissionMap, emissionMap);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateOpaqueDoubleSidedLitMaterial(
            string matName,
            Texture2D albedo,
            Texture2D normalMap,
            float bumpScale,
            float metallic,
            float smoothness,
            Color? emissionColor,
            Texture2D emissionMap)
        {
            Material mat = new Material(_urpLitShader);
            mat.name = matName;
            mat.SetColor(PropBaseColor, Color.white);
            if (albedo != null) mat.SetTexture(PropBaseMap, albedo);
            mat.SetFloat(PropMetallic, metallic);
            mat.SetFloat(PropSmoothness, smoothness);
            mat.SetFloat(PropSurface, 0f);
            mat.SetFloat(PropAlphaClip, 0f);
            mat.SetFloat(PropCull, 0f);
            mat.SetFloat(PropZWrite, 1f);
            mat.SetFloat(PropReceiveShadows, 1f);

            if (normalMap != null)
            {
                mat.SetTexture(PropBumpMap, normalMap);
                mat.SetFloat(PropBumpScale, bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (emissionColor.HasValue)
            {
                mat.SetColor(PropEmissionColor, emissionColor.Value);
                if (emissionMap != null) mat.SetTexture(PropEmissionMap, emissionMap);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            _ownedMaterials.Add(mat);
            return mat;
        }

        private static void ApplyCutoutProperties(Material mat, float cutoff)
        {
            mat.SetFloat(PropSurface, 0f);
            mat.SetFloat(PropBlend, 0f);
            mat.SetFloat(PropSrcBlend, (float)BlendMode.One);
            mat.SetFloat(PropDstBlend, (float)BlendMode.Zero);
            mat.SetFloat(PropZWrite, 1f);
            mat.SetFloat(PropAlphaClip, 1f);
            mat.SetFloat(PropAlphaToMask, 0f);
            mat.SetFloat(PropCutoff, cutoff);
            mat.SetFloat(PropCull, 0f);
            mat.SetFloat(PropReceiveShadows, 1f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
        }

        private Texture2D MakeTexture(string name, int w, int h, Color[] pixels, bool linear, TextureWrapMode wrap)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            tex.name = name;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = wrap;
            tex.anisoLevel = 0;
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _ownedTextures.Add(tex);
            return tex;
        }

        private Sprite CreateSprite(string name, Texture2D tex, int w, int h, Vector2 pivot, float pixelsPerUnit)
        {
            Sprite spr = Sprite.Create(
                tex,
                new Rect(0f, 0f, w, h),
                pivot,
                pixelsPerUnit,
                0u,
                SpriteMeshType.FullRect);
            spr.name = name;
            _ownedSprites.Add(spr);
            return spr;
        }

        private Texture2D BuildReliefNormal(string name, Color[] pixels, int w, int h, float strength)
        {
            float[] heights = new float[w * h];
            for (int i = 0; i < w * h; i++)
            {
                Color c = pixels[i];
                if (c.a < 0.5f) heights[i] = 0f;
                else heights[i] = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            }

            Color[] normals = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int yUp = y + 1 < h ? y + 1 : h - 1;
                int yDn = y > 0 ? y - 1 : 0;
                for (int x = 0; x < w; x++)
                {
                    int xRt = x + 1 < w ? x + 1 : w - 1;
                    int xLt = x > 0 ? x - 1 : 0;
                    float dx = (heights[y * w + xRt] - heights[y * w + xLt]) * strength;
                    float dy = (heights[yUp * w + x] - heights[yDn * w + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    normals[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return MakeTexture(name, w, h, normals, true, TextureWrapMode.Clamp);
        }

        private Texture2D BuildHoverEmissionMask(string name, Color[] pixels, int w, int h)
        {
            Color[] mask = new Color[w * h];
            Color black = DeadpressPalette.BunkerVoid;
            Color red = DeadpressPalette.CensorRed;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (pixels[idx].a < 0.5f)
                    {
                        mask[idx] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    bool nearEdge = false;
                    for (int oy = -2; oy <= 2 && !nearEdge; oy++)
                    {
                        for (int ox = -2; ox <= 2; ox++)
                        {
                            int nx = x + ox;
                            int ny = y + oy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h || pixels[ny * w + nx].a < 0.5f)
                            {
                                nearEdge = true;
                                break;
                            }
                        }
                    }
                    mask[idx] = nearEdge ? red : Color.Lerp(black, red, 0.28f);
                }
            }
            return MakeTexture(name, w, h, mask, false, TextureWrapMode.Clamp);
        }

        private Texture2D BuildGraftedPipEmissionMask(string name, Color[] pixels, int w, int h)
        {
            Color[] mask = new Color[w * h];
            Color target = DeadpressPalette.LampHot;
            Color amber = DeadpressPalette.TungstenAmber;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    Color c = pixels[idx];
                    if (c.a < 0.5f)
                    {
                        mask[idx] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }
                    float distHot = ColorDistance(c, target);
                    float distBrass = ColorDistance(c, DeadpressPalette.TarnishedBrass);
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    bool frameRegion = (dx < 18 && dy < 18) || dx < 7 || dy < 7;
                    if (frameRegion && (distHot < 0.22f || distBrass < 0.16f))
                    {
                        mask[idx] = amber;
                    }
                    else
                    {
                        mask[idx] = Color.black;
                    }
                }
            }
            return MakeTexture(name, w, h, mask, false, TextureWrapMode.Clamp);
        }

        private Texture2D BuildColorMask(string name, Color[] pixels, int w, int h, Color target, float maxDistance)
        {
            Color[] mask = new Color[w * h];
            for (int i = 0; i < w * h; i++)
            {
                Color c = pixels[i];
                if (c.a >= 0.5f && ColorDistance(c, target) <= maxDistance)
                {
                    mask[i] = target;
                }
                else
                {
                    mask[i] = Color.black;
                }
            }
            return MakeTexture(name, w, h, mask, false, TextureWrapMode.Clamp);
        }

        private static Shader ResolveUnlitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s != null) return s;
            Material keep = Resources.Load<Material>("ShaderKeepers/KeepUnlit");
            return keep != null ? keep.shader : null;
        }

        private static Shader ResolveLitShader(Shader fallback)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            Material keep = Resources.Load<Material>("ShaderKeepers/KeepLitNormal");
            if (keep != null) return keep.shader;
            return fallback;
        }

        private static Shader ResolveLitAlphaClipShader(Shader fallback)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            Material keep = Resources.Load<Material>("ShaderKeepers/KeepLitAlphaClip");
            if (keep != null) return keep.shader;
            return fallback;
        }

        // -----------------------------------------------------------------
        // Deterministic Pixel Rasterization & Utility Helpers
        // -----------------------------------------------------------------

        private static Color[] CreateTransparentBuffer(int w, int h)
        {
            Color[] buf = new Color[w * h];
            Color clear = new Color(
                DeadpressPalette.BunkerVoid.r,
                DeadpressPalette.BunkerVoid.g,
                DeadpressPalette.BunkerVoid.b,
                0f);
            for (int i = 0; i < buf.Length; i++)
            {
                buf[i] = clear;
            }
            return buf;
        }

        private static float ColorDistance(Color a, Color b)
        {
            float dr = a.r - b.r;
            float dg = a.g - b.g;
            float db = a.b - b.b;
            return Mathf.Sqrt(dr * dr + dg * dg + db * db);
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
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

        private static void FlipHorizontal(Color[] buf, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w / 2; x++)
                {
                    int other = row + (w - 1 - x);
                    Color tmp = buf[row + x];
                    buf[row + x] = buf[other];
                    buf[other] = tmp;
                }
            }
        }

        private static void SetPx(Color[] buf, int w, int h, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            buf[y * w + x] = c;
        }

        private static void FillRect(Color[] buf, int w, int h, int x, int y, int rw, int rh, Color c)
        {
            for (int py = y; py < y + rh; py++)
            {
                for (int px = x; px < x + rw; px++)
                {
                    SetPx(buf, w, h, px, py, c);
                }
            }
        }

        private static void FillDisk(Color[] buf, int w, int h, float cx, float cy, float r, Color c)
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
                    if (dx * dx + dy * dy <= r2) SetPx(buf, w, h, x, y, c);
                }
            }
        }

        private static void FillEllipse(Color[] buf, int w, int h, float cx, float cy, float rx, float ry, Color c)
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
                    if (nx * nx + ny * ny <= 1f) SetPx(buf, w, h, x, y, c);
                }
            }
        }

        private static void DrawRing(Color[] buf, int w, int h, float cx, float cy, float r, float thickness, Color c)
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
                    if (d2 <= o2 && d2 >= i2) SetPx(buf, w, h, x, y, c);
                }
            }
        }

        private static void DrawLine(Color[] buf, int w, int h, float x0, float y0, float x1, float y1, float width, Color c)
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
                    if (dx * dx + dy * dy <= r * r) SetPx(buf, w, h, x, y, c);
                }
            }
        }

        private static void FillCapsule(Color[] buf, int w, int h, float x0, float y0, float x1, float y1, float radius, Color c)
        {
            DrawLine(buf, w, h, x0, y0, x1, y1, radius * 2f, c);
        }

        private static void FillDiamond(Color[] buf, int w, int h, float cx, float cy, float r, Color c)
        {
            int minX = Mathf.FloorToInt(cx - r);
            int maxX = Mathf.CeilToInt(cx + r);
            int minY = Mathf.FloorToInt(cy - r);
            int maxY = Mathf.CeilToInt(cy + r);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if (Mathf.Abs(x - cx) + Mathf.Abs(y - cy) <= r) SetPx(buf, w, h, x, y, c);
                }
            }
        }

        private static void FillTriangle(Color[] buf, int w, int h, float ax, float ay, float bx, float by, float cx, float cy, Color col)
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
                    if (allPos || allNeg) SetPx(buf, w, h, x, y, col);
                }
            }
        }

        private static void FillQuad(Color[] buf, int w, int h, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, Color col)
        {
            FillTriangle(buf, w, h, ax, ay, bx, by, cx, cy, col);
            FillTriangle(buf, w, h, ax, ay, cx, cy, dx, dy, col);
        }

        private static void DrawStar6(Color[] buf, int w, int h, float cx, float cy, float r, Color outerCol, Color coreCol)
        {
            for (int i = 0; i < 3; i++)
            {
                float ang = i * (Mathf.PI / 3f);
                float dx = Mathf.Cos(ang) * r;
                float dy = Mathf.Sin(ang) * r;
                DrawLine(buf, w, h, cx - dx, cy - dy, cx + dx, cy + dy, 3.6f, outerCol);
            }
            FillDisk(buf, w, h, cx, cy, r * 0.42f, outerCol);
            FillDisk(buf, w, h, cx, cy, r * 0.20f, coreCol);
        }

        private static float Edge(float ax, float ay, float bx, float by, float px, float py)
        {
            return (px - ax) * (by - ay) - (py - ay) * (bx - ax);
        }
    }
}
