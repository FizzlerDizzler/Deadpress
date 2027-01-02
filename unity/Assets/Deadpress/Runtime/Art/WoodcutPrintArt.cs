using System;
using System.Collections.Generic;
using Deadpress.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadpress.ArtAudio
{
    /// <summary>
    /// Deterministic procedural 2.5D woodcut hand cutouts, crisp 64x64 proof-sheet glyph plates
    /// (standard and Type-Die grafted variants), and station print prop assets.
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

        private const int PalmWidth = 96;
        private const int PalmHeight = 96;
        private const int DigitWidth = 64;
        private const int DigitHeight = 96;
        private const int ProofPlateSize = 64;
        private const int DecreeWidth = 128;
        private const int DecreeHeight = 160;
        private const int StainSize = 128;
        private const int FaceplateSize = 96;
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

        public int HandCount { get { return _handSprites.Count; } }
        public int HandHoverCount { get { return _handHoverMaterials.Count; } }
        public int ProofPlateCount { get { return _proofStdMaterials.Count + _proofGraftMaterials.Count; } }
        public int TypeDieFaceplateCount { get { return _faceplateMaterials.Count; } }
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
            Color skinDark = Color.Lerp(DeadpressPalette.StainedOak, DeadpressPalette.CharcoalIron, 0.32f);
            Color skinMid = Color.Lerp(DeadpressPalette.StainedOak, DeadpressPalette.DarkBrass, 0.52f);
            Color skinWarm = Color.Lerp(DeadpressPalette.DarkBrass, DeadpressPalette.TarnishedBrass, 0.56f);
            Color skinLit = Color.Lerp(DeadpressPalette.TarnishedBrass, DeadpressPalette.AgedNewsprint, 0.68f);

            // Coat sleeve base with bold woodcut outline.
            FillQuad(buf, w, h, 10f, 1f, 86f, 1f, 80f, 29f, 16f, 29f, ink);
            FillQuad(buf, w, h, 14f, 4f, 82f, 4f, 77f, 26f, 19f, 26f, deep);
            for (int y = 5; y < 26; y++)
            {
                for (int x = 16; x < 80; x++)
                {
                    if (buf[y * w + x].a < 0.5f || buf[y * w + x] == ink) continue;
                    // Vertical tweed / woodcut sleeve ridges.
                    bool stripe = ((x + (y / 4)) % 5 == 0) || ((x + (y / 4)) % 5 == 1);
                    if (x < 34 && stripe) buf[y * w + x] = sleeveMid;
                    else if (y > 20 && ((x + y) % 3 == 0)) buf[y * w + x] = sleeveMid;
                    else if (x > 64 && BayerThreshold(x, y) < 0.4f) buf[y * w + x] = deep;
                    else if (stripe && x < 58) buf[y * w + x] = Color.Lerp(ink, sleeveMid, 0.72f);
                }
            }

            // Crisp AgedNewsprint shirt cuff + woodcut fold hatching + brass cufflink.
            FillQuad(buf, w, h, 17f, 26f, 79f, 26f, 76f, 41f, 20f, 41f, ink);
            FillQuad(buf, w, h, 20f, 29f, 76f, 29f, 73f, 38f, 23f, 38f, cuffPaper);
            for (int y = 29; y < 38; y++)
            {
                for (int x = 52; x < 76; x++)
                {
                    if (buf[y * w + x] == cuffPaper && ((x + y) % 3 == 0))
                    {
                        buf[y * w + x] = DeadpressPalette.DarkBrass;
                    }
                }
            }
            DrawLine(buf, w, h, 22f, 32f, 74f, 32f, 1.4f, DeadpressPalette.DarkBrass);
            // Brass cufflink.
            FillDisk(buf, w, h, 30f, 33.5f, 4.4f, ink);
            FillDisk(buf, w, h, 30f, 33.5f, 3.0f, DeadpressPalette.TarnishedBrass);
            FillDisk(buf, w, h, 29f, 34.5f, 1.2f, DeadpressPalette.LampHot);

            // Dorsal palm silhouette + subtle wrist taper.
            FillQuad(buf, w, h, 24f, 39f, 72f, 39f, 80f, 64f, 16f, 64f, ink);
            FillEllipse(buf, w, h, 48f, 62f, 33f, 22f, ink);
            FillQuad(buf, w, h, 27f, 41f, 69f, 41f, 76f, 63f, 20f, 63f, skinMid);
            FillEllipse(buf, w, h, 48f, 62f, 29.5f, 19f, skinMid);

            // Sculpted light plane across left-upper knuckles vs hatched right-lower shadow.
            for (int y = 41; y < 82; y++)
            {
                for (int x = 16; x < 82; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink || buf[idx] == deep) continue;
                    float nx = (x - 48f) / 30f;
                    float ny = (y - 60f) / 22f;
                    float dist = nx * nx + ny * ny;
                    if (dist > 0.96f && y >= 50) continue;

                    float lum = 0.56f - nx * 0.36f + ny * 0.32f;
                    bool diagA = ((x + y) % 4 == 0);
                    bool diagB = ((x - y + 256) % 5 == 0);

                    if (lum > 0.72f)
                    {
                        buf[idx] = diagB ? skinWarm : skinLit;
                    }
                    else if (lum > 0.50f)
                    {
                        buf[idx] = skinWarm;
                        if (diagA && lum < 0.60f) buf[idx] = skinMid;
                    }
                    else if (lum > 0.28f)
                    {
                        buf[idx] = diagA ? skinDark : skinMid;
                    }
                    else
                    {
                        buf[idx] = (diagA || diagB) ? ink : skinDark;
                    }
                }
            }

            // Carved dorsal tendon ridges & 4 knuckle domes with crisp woodcut cross-hatching.
            float[] knuckleX = { 25f, 40f, 56f, 70f };
            float[] knuckleY = { 71f, 75f, 74f, 69f };
            for (int k = 0; k < 4; k++)
            {
                float bx = 30f + k * 12f;
                DrawLine(buf, w, h, bx, 43f, knuckleX[k], knuckleY[k] - 3f, 2.2f, ink);
                DrawLine(buf, w, h, bx - 1.6f, 45f, knuckleX[k] - 1.5f, knuckleY[k] - 4f, 1.3f, skinLit);

                // Knuckle cap highlight & crease arcs.
                FillEllipse(buf, w, h, knuckleX[k], knuckleY[k], 6.4f, 4.8f, ink);
                FillEllipse(buf, w, h, knuckleX[k], knuckleY[k] + 0.3f, 4.8f, 3.3f, skinWarm);
                DrawLine(buf, w, h, knuckleX[k] - 3.0f, knuckleY[k] + 1.8f, knuckleX[k] + 2.0f, knuckleY[k] + 2.2f, 1.3f, skinLit);
                DrawLine(buf, w, h, knuckleX[k] - 3.5f, knuckleY[k] - 1.4f, knuckleX[k] + 3.5f, knuckleY[k] - 1.2f, 1.0f, ink);
            }

            // Printer's ink stains & scar detail.
            DrawLine(buf, w, h, 30f, 53f, 49f, 59f, 2.0f, DeadpressPalette.BloodInk);
            DrawLine(buf, w, h, 31f, 54f, 48f, 60f, 0.9f, DeadpressPalette.CensorRed);
            FillEllipse(buf, w, h, 66f, 53f, 7.5f, 4.8f, ink);
            FillDisk(buf, w, h, 61f, 48f, 2.4f, ink);
            FillDisk(buf, w, h, 59f, 56f, 1.8f, ink);
            if (!isLeft)
            {
                FlipHorizontal(buf, w, h);
                // Distinct asymmetric ink smudge on right hand.
                FillEllipse(buf, w, h, 68f, 61f, 5.2f, 3.2f, ink);
                FillDisk(buf, w, h, 63f, 66f, 1.8f, DeadpressPalette.BloodInk);
            }
            else
            {
                // Left hand extra woodcut hash flecks on thumb web.
                for (int i = 0; i < 6; i++)
                {
                    if (Hash01(i, 7, s) > 0.3f)
                    {
                        DrawLine(buf, w, h, 20f, 52f + i * 2.5f, 26f, 54f + i * 2.5f, 1.1f, ink);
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
            Color skinDark = Color.Lerp(DeadpressPalette.StainedOak, DeadpressPalette.CharcoalIron, 0.25f);
            Color skinMid = Color.Lerp(DeadpressPalette.StainedOak, DeadpressPalette.DarkBrass, 0.50f);
            Color skinWarm = Color.Lerp(DeadpressPalette.DarkBrass, DeadpressPalette.TarnishedBrass, 0.58f);
            Color skinLit = DeadpressPalette.AgedNewsprint;

            // Bold tapered silhouette.
            FillCapsule(buf, w, h, 32f, 9f, 32f, 78f, 15.5f, ink);
            FillCapsule(buf, w, h, 32f, 10f, 32f, 78f, 12.2f, skinMid);

            // Carved chiaroscuro cylinder hatching.
            for (int y = 4; y < h - 4; y++)
            {
                for (int x = 14; x < 50; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink) continue;
                    float nx = (x - 32f) / 13f;
                    bool hatchDiag = ((x + y) % 4 == 0);
                    bool hatchCross = ((x - y + 128) % 5 == 0);

                    if (nx < -0.38f)
                    {
                        buf[idx] = nx < -0.62f ? skinLit : skinWarm;
                        if (hatchCross && nx > -0.60f) buf[idx] = skinMid;
                    }
                    else if (nx > 0.30f)
                    {
                        buf[idx] = hatchDiag ? ink : skinDark;
                    }
                    else if (nx > 0.05f && hatchDiag)
                    {
                        buf[idx] = skinDark;
                    }
                    else if (nx < -0.05f)
                    {
                        buf[idx] = skinWarm;
                    }
                }
            }

            // Knuckle crease woodcut lines (PIP & DIP joints).
            float[] jointYs = { 29f, 52f };
            for (int j = 0; j < jointYs.Length; j++)
            {
                float jy = jointYs[j];
                DrawLine(buf, w, h, 21f, jy - 2f, 43f, jy - 2f, 1.8f, ink);
                DrawLine(buf, w, h, 23f, jy + 1.5f, 41f, jy + 1.5f, 1.5f, skinDark);
                DrawLine(buf, w, h, 24f, jy + 4.2f, 40f, jy + 4.2f, 1.2f, ink);
                DrawLine(buf, w, h, 22f, jy - 5.0f, 36f, jy - 5.0f, 1.1f, skinLit);
            }

            // Heavy printer's ink smudge around tip + inked fingernail.
            FillCapsule(buf, w, h, 32f, 70f, 32f, 80f, 11.2f, ink);
            FillEllipse(buf, w, h, 32f, 75f, 7.6f, 9.2f, DeadpressPalette.CharcoalIron);
            FillEllipse(buf, w, h, 32f, 75f, 6.0f, 7.6f, Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.32f));
            // Ink stain tucked under nailbed crescent.
            FillEllipse(buf, w, h, 32f, 79.5f, 5.4f, 3.2f, ink);
            DrawLine(buf, w, h, 27.5f, 71f, 27.5f, 78f, 1.4f, skinLit);
            DrawLine(buf, w, h, 35.5f, 70f, 35.5f, 77f, 1.2f, ink);

            return buf;
        }

        private Color[] RasterizeWoodcutBandagedStub()
        {
            const int w = DigitWidth;
            const int h = DigitHeight;
            Color[] buf = CreateTransparentBuffer(w, h);

            Color ink = DeadpressPalette.CharcoalIron;
            Color gauzeLit = DeadpressPalette.AgedNewsprint;
            Color gauzeMid = Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.38f);
            Color gauzeShade = DeadpressPalette.DarkBrass;
            Color blood = DeadpressPalette.BloodInk;
            Color red = DeadpressPalette.CensorRed;

            // Truncated wrapped stump.
            FillCapsule(buf, w, h, 32f, 9f, 32f, 44f, 16.5f, ink);
            FillCapsule(buf, w, h, 32f, 10f, 32f, 44f, 13.2f, gauzeMid);

            // Gauze shading + diagonal woodcut wrap lines.
            for (int y = 4; y < 58; y++)
            {
                for (int x = 14; x < 50; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink) continue;
                    float nx = (x - 32f) / 13.5f;
                    if (nx < -0.25f) buf[idx] = gauzeLit;
                    else if (nx > 0.30f) buf[idx] = ((x + y) % 3 == 0) ? ink : gauzeShade;
                }
            }

            // Crisp overlapping linen wrap bands.
            DrawLine(buf, w, h, 18f, 16f, 46f, 28f, 3.0f, ink);
            DrawLine(buf, w, h, 18f, 18f, 46f, 30f, 1.6f, gauzeLit);
            DrawLine(buf, w, h, 46f, 18f, 18f, 34f, 2.8f, ink);
            DrawLine(buf, w, h, 46f, 20f, 18f, 36f, 1.5f, gauzeLit);
            DrawLine(buf, w, h, 18f, 31f, 46f, 42f, 2.6f, ink);

            // Folded knot ear sticking out on right edge.
            FillTriangle(buf, w, h, 44f, 25f, 54f, 29f, 45f, 35f, ink);
            FillTriangle(buf, w, h, 45f, 27f, 51f, 29.5f, 45f, 33f, gauzeLit);

            // Soaked BloodInk & CensorRed crown + seeping trails.
            FillEllipse(buf, w, h, 32f, 46f, 13.6f, 9.2f, ink);
            FillEllipse(buf, w, h, 32f, 46f, 11.4f, 7.2f, red);
            FillEllipse(buf, w, h, 32f, 47f, 7.6f, 4.4f, blood);
            FillEllipse(buf, w, h, 28f, 49f, 2.6f, 1.2f, DeadpressPalette.AgedNewsprint);

            // Running blood drips down bandage front.
            DrawLine(buf, w, h, 25f, 41f, 25f, 23f, 3.2f, blood);
            FillDisk(buf, w, h, 25f, 22f, 2.2f, red);
            DrawLine(buf, w, h, 37f, 40f, 37f, 30f, 2.6f, blood);
            FillDisk(buf, w, h, 37f, 29f, 1.8f, red);
            FillDisk(buf, w, h, 31f, 35f, 2.4f, red);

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
            FillRect(buf, w, h, 16, 8, 32, 20, ink);
            FillRect(buf, w, h, 19, 11, 26, 14, darkBrass);
            FillRect(buf, w, h, 21, 13, 10, 10, brass);
            FillRect(buf, w, h, 22, 13, 3, 10, hot);
            FillDisk(buf, w, h, 24f, 18f, 2.2f, ink);
            FillDisk(buf, w, h, 40f, 18f, 2.2f, ink);

            // Ribbed conical thimble barrel + rounded dome tip.
            FillCapsule(buf, w, h, 32f, 24f, 32f, 75f, 15.6f, ink);
            FillCapsule(buf, w, h, 32f, 25f, 32f, 75f, 12.6f, darkBrass);

            for (int y = 22; y < 86; y++)
            {
                for (int x = 16; x < 48; x++)
                {
                    int idx = y * w + x;
                    if (buf[idx].a < 0.5f || buf[idx] == ink) continue;
                    float nx = (x - 32f) / 13f;
                    bool isRib = (y >= 28 && y <= 62 && (y % 6 == 0));
                    bool isRibShadow = (y >= 28 && y <= 62 && (y % 6 == 1));

                    if (isRibShadow)
                    {
                        buf[idx] = ink;
                    }
                    else if (isRib)
                    {
                        buf[idx] = nx < 0.15f ? hot : brass;
                    }
                    else if (nx < -0.45f)
                    {
                        buf[idx] = hot;
                    }
                    else if (nx < -0.10f)
                    {
                        buf[idx] = brass;
                    }
                    else if (nx < 0.25f)
                    {
                        buf[idx] = ((x + y) % 4 == 0) ? darkBrass : brass;
                    }
                    else
                    {
                        buf[idx] = ((x + y) % 3 == 0) ? ink : darkBrass;
                    }
                }
            }

            // Dimpled dome tip grip grid.
            for (int y = 66; y <= 82; y += 4)
            {
                for (int x = 24; x <= 40; x += 4)
                {
                    float dx = (x - 32f) / 10f;
                    float dy = (y - 74f) / 10f;
                    if (dx * dx + dy * dy <= 0.9f)
                    {
                        FillDisk(buf, w, h, x, y, 1.3f, ink);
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
            FillRect(buf, w, h, 17, 7, 30, 74, ink);
            FillRect(buf, w, h, 20, 10, 24, 68, iron);

            // Carved brushed steel hatching & left tungsten catchlight.
            for (int y = 10; y < 78; y++)
            {
                for (int x = 20; x < 44; x++)
                {
                    int idx = y * w + x;
                    if (x < 24) buf[idx] = ((y % 4 == 0) ? amber : brass);
                    else if (x < 30 && ((x + y) % 4 == 0)) buf[idx] = DeadpressPalette.AgedNewsprint;
                    else if (x > 36 && ((x + y) % 3 == 0)) buf[idx] = ink;
                }
            }

            // Three TarnishedBrass cross-brace straps + twin hinge barrels.
            int[] strapYs = { 13, 37, 61 };
            for (int i = 0; i < strapYs.Length; i++)
            {
                int sy = strapYs[i];
                FillRect(buf, w, h, 15, sy, 34, 9, ink);
                FillRect(buf, w, h, 18, sy + 2, 28, 5, i == 1 ? brass : darkBrass);
                FillRect(buf, w, h, 19, sy + 5, 16, 2, hot);

                // Brass rivets on each brace ear.
                FillDisk(buf, w, h, 21f, sy + 4.5f, 2.2f, ink);
                FillDisk(buf, w, h, 21f, sy + 4.5f, 1.3f, hot);
                FillDisk(buf, w, h, 43f, sy + 4.5f, 2.2f, ink);
                FillDisk(buf, w, h, 43f, sy + 4.5f, 1.3f, amber);
            }

            // Exposed iron knuckle pivot rings.
            FillDisk(buf, w, h, 32f, 29f, 6.2f, ink);
            FillDisk(buf, w, h, 32f, 29f, 4.0f, iron);
            FillDisk(buf, w, h, 32f, 29f, 2.0f, brass);

            FillDisk(buf, w, h, 32f, 53f, 6.2f, ink);
            FillDisk(buf, w, h, 32f, 53f, 4.0f, iron);
            FillDisk(buf, w, h, 32f, 53f, 2.0f, brass);

            // Chisel-edged iron tip cap.
            FillTriangle(buf, w, h, 17f, 75f, 47f, 75f, 32f, 89f, ink);
            FillTriangle(buf, w, h, 21f, 77f, 43f, 77f, 32f, 85f, iron);
            DrawLine(buf, w, h, 22f, 77f, 32f, 84f, 1.8f, DeadpressPalette.AgedNewsprint);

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
            FillRect(buf, w, h, 17, 7, 30, 32, ink);
            FillRect(buf, w, h, 20, 10, 24, 26, darkBrass);
            for (int y = 11; y < 35; y++)
            {
                for (int x = 20; x < 44; x++)
                {
                    if (x % 5 == 0) buf[y * w + x] = ink;
                    else if (x < 30 && (x % 5 == 1 || x % 5 == 2)) buf[y * w + x] = brass;
                    else if (x == 22 || x == 23) buf[y * w + x] = hot;
                }
            }
            // Collar flange ring.
            FillRect(buf, w, h, 15, 34, 34, 8, ink);
            FillRect(buf, w, h, 18, 36, 28, 4, brass);
            FillRect(buf, w, h, 19, 38, 13, 2, hot);

            // Sharp fountain-pen BloodInk nib spike with shoulders.
            FillQuad(buf, w, h, 21f, 41f, 43f, 41f, 47f, 58f, 17f, 58f, ink);
            FillTriangle(buf, w, h, 17f, 58f, 47f, 58f, 32f, 92f, ink);
            FillQuad(buf, w, h, 24f, 43f, 40f, 43f, 43f, 58f, 21f, 58f, blood);
            FillTriangle(buf, w, h, 21f, 58f, 43f, 58f, 32f, 88f, blood);

            // Bright wet CensorRed bevel edge & carved hatching on right shoulder.
            DrawLine(buf, w, h, 22f, 58f, 31f, 84f, 2.4f, red);
            DrawLine(buf, w, h, 24f, 44f, 22f, 57f, 2.0f, red);
            for (int y = 45; y < 62; y += 3)
            {
                DrawLine(buf, w, h, 35f, y, 42f, y + 2f, 1.0f, ink);
            }

            // Classic nib breather hole & capillary ink slit to tip.
            FillDisk(buf, w, h, 32f, 57f, 3.6f, ink);
            FillDisk(buf, w, h, 32f, 57f, 1.8f, DeadpressPalette.AgedNewsprint);
            DrawLine(buf, w, h, 32f, 60f, 32f, 88f, 1.8f, ink);
            // Wet crimson bead poised at tip.
            FillDisk(buf, w, h, 32f, 89f, 2.6f, red);
            SetPx(buf, w, h, 31, 90, hot);

            return buf;
        }

        // -----------------------------------------------------------------
        // 64x64 Flat Proof-Sheet Glyph Plate Rasterizers
        // -----------------------------------------------------------------

        private Color[] RasterizeProofPlate(string key, bool hasGraftedDie, int localSeed)
        {
            const int n = ProofPlateSize;
            Color[] buf = CreateTransparentBuffer(n, n);

            bool isHazard = key == ProceduralNoirTextures.GlyphRedactedBar;
            Color paper = isHazard
                ? Color.Lerp(DeadpressPalette.AgedNewsprint, DeadpressPalette.TarnishedBrass, 0.22f)
                : DeadpressPalette.AgedNewsprint;
            Color ink = DeadpressPalette.CharcoalIron;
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

                    if (hasGraftedDie && (dx + dy < 5))
                    {
                        // Beveled notch cutout corners on Type-Die grafted plates.
                        continue;
                    }

                    Color c = paper;
                    // Restrained newsprint fiber speckles.
                    float speck = Hash01(x, y, localSeed);
                    if (speck > 0.965f) c = Color.Lerp(paper, DeadpressPalette.DarkBrass, 0.28f);
                    else if (speck < 0.015f) c = Color.Lerp(paper, ink, 0.16f);

                    // Subtle aged edge vignette via Bayer dithering.
                    if ((dx <= 5 || dy <= 5) && BayerThreshold(x, y) < 0.22f)
                    {
                        c = Color.Lerp(c, DeadpressPalette.DarkBrass, 0.24f);
                    }

                    if (!hasGraftedDie)
                    {
                        // Standard crisp card frame + DarkBrass registration ticks.
                        if (dx == 0 || dy == 0) c = ink;
                        else if (dx == 2 || dy == 2) c = regMark;
                    }
                    else
                    {
                        // Type-Die grafted beveled TarnishedBrass frame with corner notch.
                        bool outerEdge = dx == 0 || dy == 0 || (dx + dy == 5);
                        bool innerEdge = (dx == 5 || dy == 5 || (dx + dy == 10)) && dx >= 5 && dy >= 5;
                        bool frameBand = (dx < 5 || dy < 5 || (dx + dy < 10));
                        if (outerEdge || innerEdge)
                        {
                            c = ink;
                        }
                        else if (frameBand)
                        {
                            bool topOrLeft = (y >= n - 5 || x < 5);
                            c = topOrLeft ? (dx == 1 || dy == 1 ? brassHi : brass) : (dx == 1 || dy == 1 ? brassDark : brass);
                        }
                    }

                    buf[y * n + x] = c;
                }
            }

            // Printer's registration marks (subtle DarkBrass crosshairs & midpoint hair-ticks).
            int tickInner = hasGraftedDie ? 7 : 4;
            int tickOuter = hasGraftedDie ? 11 : 8;
            // Center edge hair-ticks.
            DrawLine(buf, n, n, 31.5f, tickInner, 31.5f, tickInner + 2f, 1.0f, regMark);
            DrawLine(buf, n, n, 31.5f, n - 1 - tickInner - 2f, 31.5f, n - 1 - tickInner, 1.0f, regMark);
            DrawLine(buf, n, n, tickInner, 31.5f, tickInner + 2f, 31.5f, 1.0f, regMark);
            DrawLine(buf, n, n, n - 1 - tickInner - 2f, 31.5f, n - 1 - tickInner, 31.5f, 1.0f, regMark);

            if (!hasGraftedDie)
            {
                // Crisp L-shaped corner registration marks in DarkBrass.
                for (int cy = 0; cy < 2; cy++)
                {
                    for (int cx = 0; cx < 2; cx++)
                    {
                        int x0 = cx == 0 ? tickInner : n - 1 - tickInner;
                        int y0 = cy == 0 ? tickInner : n - 1 - tickInner;
                        int sx = cx == 0 ? 1 : -1;
                        int sy = cy == 0 ? 1 : -1;
                        for (int k = 0; k < 5; k++)
                        {
                            SetPx(buf, n, n, x0 + sx * k, y0, regMark);
                            SetPx(buf, n, n, x0, y0 + sy * k, regMark);
                        }
                    }
                }
            }
            else
            {
                // TarnishedBrass corner pips with LampHot highlight on grafted die plates.
                float[] px = { 8.5f, n - 9.5f };
                for (int iy = 0; iy < 2; iy++)
                {
                    for (int ix = 0; ix < 2; ix++)
                    {
                        FillDiamond(buf, n, n, px[ix], px[iy], 3.8f, ink);
                        FillDiamond(buf, n, n, px[ix], px[iy], 2.5f, brass);
                        SetPx(buf, n, n, Mathf.RoundToInt(px[ix]), Mathf.RoundToInt(px[iy] + 1f), brassHi);
                    }
                }
            }

            // Crisp woodcut ink glyph centered in [12..51].
            DrawProofGlyphIcon(buf, n, key, paper, ink);

            // Restrained press-wear ink fleck pass.
            for (int y = 10; y < n - 10; y++)
            {
                for (int x = 10; x < n - 10; x++)
                {
                    if (buf[y * n + x] == ink && Hash01(x, y, localSeed + 701) > 0.975f)
                    {
                        buf[y * n + x] = DeadpressPalette.PittedIron;
                    }
                }
            }

            return buf;
        }

        private static void DrawProofGlyphIcon(Color[] buf, int n, string key, Color paper, Color ink)
        {
            Color red = DeadpressPalette.CensorRed;
            Color blood = DeadpressPalette.BloodInk;

            if (key == ProceduralNoirTextures.GlyphFleuron)
            {
                // Classic Aldine fleuron leaf/trefoil.
                FillEllipse(buf, n, n, 32f, 40f, 8.6f, 11.8f, ink);
                FillEllipse(buf, n, n, 21f, 29f, 9.6f, 6.4f, ink);
                FillEllipse(buf, n, n, 43f, 29f, 9.6f, 6.4f, ink);
                // Carved negative-space veins.
                DrawLine(buf, n, n, 32f, 31f, 32f, 47f, 2.0f, paper);
                DrawLine(buf, n, n, 24f, 29f, 16f, 29f, 1.5f, paper);
                DrawLine(buf, n, n, 40f, 29f, 48f, 29f, 1.5f, paper);
                // Stem & base scroll leaves.
                FillRect(buf, n, n, 30, 12, 4, 21, ink);
                FillEllipse(buf, n, n, 25f, 16f, 6.0f, 2.8f, ink);
                FillEllipse(buf, n, n, 39f, 16f, 6.0f, 2.8f, ink);
                FillRect(buf, n, n, 24, 11, 16, 2, ink);
                FillDisk(buf, n, n, 17f, 41f, 2.4f, DeadpressPalette.DarkBrass);
                FillDisk(buf, n, n, 47f, 41f, 2.4f, DeadpressPalette.DarkBrass);
            }
            else if (key == ProceduralNoirTextures.GlyphSection)
            {
                // Sharp double-S section mark.
                DrawRing(buf, n, n, 32f, 43f, 10.6f, 4.4f, ink);
                FillRect(buf, n, n, 32, 40, 14, 10, paper);
                FillDisk(buf, n, n, 41.5f, 45.5f, 3.2f, ink);
                DrawRing(buf, n, n, 32f, 32f, 10.6f, 4.4f, ink);
                DrawRing(buf, n, n, 32f, 21f, 10.6f, 4.4f, ink);
                FillRect(buf, n, n, 18, 14, 14, 10, paper);
                FillDisk(buf, n, n, 22.5f, 18.5f, 3.2f, ink);
                DrawLine(buf, n, n, 24f, 37f, 40f, 27f, 3.6f, ink);
                DrawLine(buf, n, n, 24f, 27f, 40f, 37f, 2.4f, ink);
                FillDisk(buf, n, n, 32f, 32f, 3.4f, paper);
            }
            else if (key == ProceduralNoirTextures.GlyphAmpersand)
            {
                // Heavy 1920s Clarendon ampersand.
                DrawRing(buf, n, n, 29f, 43f, 9.4f, 4.2f, ink);
                DrawRing(buf, n, n, 27f, 23f, 11.8f, 4.6f, ink);
                FillRect(buf, n, n, 34, 22, 10, 14, paper);
                DrawLine(buf, n, n, 22f, 36f, 45f, 13f, 5.4f, ink);
                DrawLine(buf, n, n, 36f, 16f, 46f, 31f, 4.2f, ink);
                FillRect(buf, n, n, 40, 29, 11, 4, ink);
                FillRect(buf, n, n, 42, 11, 10, 4, ink);
            }
            else if (key == ProceduralNoirTextures.GlyphDagger)
            {
                // Single printer's dagger / obelisk.
                FillRect(buf, n, n, 29, 15, 6, 36, ink);
                FillRect(buf, n, n, 18, 36, 28, 5, ink);
                FillRect(buf, n, n, 16, 34, 4, 9, ink);
                FillRect(buf, n, n, 44, 34, 4, 9, ink);
                FillTriangle(buf, n, n, 32f, 54f, 25f, 46f, 39f, 46f, ink);
                FillTriangle(buf, n, n, 32f, 10f, 25f, 19f, 39f, 19f, ink);
                FillDiamond(buf, n, n, 32f, 38.5f, 2.8f, paper);
            }
            else if (key == ProceduralNoirTextures.GlyphDoubleDagger)
            {
                // Diesis double-dagger.
                FillRect(buf, n, n, 29, 11, 6, 42, ink);
                FillRect(buf, n, n, 17, 40, 30, 5, ink);
                FillRect(buf, n, n, 17, 19, 30, 5, ink);
                FillRect(buf, n, n, 15, 38, 4, 9, ink);
                FillRect(buf, n, n, 45, 38, 4, 9, ink);
                FillRect(buf, n, n, 15, 17, 4, 9, ink);
                FillRect(buf, n, n, 45, 17, 4, 9, ink);
                FillRect(buf, n, n, 26, 51, 12, 3, ink);
                FillRect(buf, n, n, 26, 10, 12, 3, ink);
                FillDiamond(buf, n, n, 32f, 32f, 5.2f, paper);
                FillDiamond(buf, n, n, 32f, 32f, 2.8f, ink);
            }
            else if (key == ProceduralNoirTextures.GlyphWireBolt)
            {
                // Telegraph lightning bolt.
                FillTriangle(buf, n, n, 38f, 54f, 19f, 29f, 35f, 29f, ink);
                FillTriangle(buf, n, n, 46f, 34f, 26f, 10f, 30f, 34f, ink);
                // Crisp carved spine highlight.
                DrawLine(buf, n, n, 35f, 49f, 25f, 32f, 2.0f, paper);
                DrawLine(buf, n, n, 38f, 32f, 30f, 16f, 1.8f, paper);
                // Telegraph line dashes.
                FillRect(buf, n, n, 12, 47, 9, 2, DeadpressPalette.DarkBrass);
                FillRect(buf, n, n, 43, 15, 9, 2, DeadpressPalette.DarkBrass);
            }
            else if (key == ProceduralNoirTextures.GlyphManicule)
            {
                // Pointing printer's hand (manicule) pointing right.
                FillRect(buf, n, n, 11, 22, 9, 20, ink);
                FillRect(buf, n, n, 13, 25, 5, 14, paper);
                FillDisk(buf, n, n, 15.5f, 28f, 1.6f, ink);
                FillEllipse(buf, n, n, 28f, 31f, 11.2f, 9.0f, ink);
                FillEllipse(buf, n, n, 28f, 31f, 7.6f, 5.6f, paper);
                // Extended index finger.
                FillRect(buf, n, n, 33, 33, 20, 7, ink);
                FillRect(buf, n, n, 34, 35, 16, 3, paper);
                // Curled thumb & lower fingers.
                FillEllipse(buf, n, n, 28f, 41f, 6.2f, 3.6f, ink);
                FillRect(buf, n, n, 33, 22, 9, 10, ink);
                DrawLine(buf, n, n, 35f, 25f, 41f, 25f, 1.6f, paper);
                DrawLine(buf, n, n, 35f, 29f, 41f, 29f, 1.6f, paper);
                // Red pointer accent line at fingertip.
                FillTriangle(buf, n, n, 53f, 36.5f, 49f, 39.5f, 49f, 33.5f, red);
            }
            else if (key == ProceduralNoirTextures.GlyphSunburst)
            {
                // Art Deco 8-ray radiating masthead seal.
                for (int r = 0; r < 8; r++)
                {
                    float ang = r * Mathf.PI * 0.25f;
                    float len = (r % 2 == 0) ? 22.0f : 16.0f;
                    float tx = 32f + Mathf.Cos(ang) * len;
                    float ty = 32f + Mathf.Sin(ang) * len;
                    float px = -Mathf.Sin(ang) * 3.8f;
                    float py = Mathf.Cos(ang) * 3.8f;
                    FillTriangle(buf, n, n, tx, ty, 32f + px, 32f + py, 32f - px, 32f - py, (r % 2 == 0) ? ink : DeadpressPalette.DarkBrass);
                }
                FillDisk(buf, n, n, 32f, 32f, 11.4f, paper);
                DrawRing(buf, n, n, 32f, 32f, 9.6f, 3.2f, ink);
                FillDisk(buf, n, n, 32f, 32f, 4.6f, ink);
                FillDisk(buf, n, n, 32f, 32f, 1.8f, paper);
            }
            else if (key == ProceduralNoirTextures.GlyphAsterism)
            {
                // Classic triangular triple-star asterism.
                DrawStar6(buf, n, n, 32f, 44f, 10.2f, ink, DeadpressPalette.TungstenAmber);
                DrawStar6(buf, n, n, 20f, 22f, 9.6f, ink, DeadpressPalette.TungstenAmber);
                DrawStar6(buf, n, n, 44f, 22f, 9.6f, ink, DeadpressPalette.TungstenAmber);
            }
            else if (key == ProceduralNoirTextures.GlyphPilcrow)
            {
                // Classic reversed-P paragraph mark.
                FillRect(buf, n, n, 32, 12, 5, 39, ink);
                FillRect(buf, n, n, 41, 12, 5, 39, ink);
                FillRect(buf, n, n, 24, 48, 25, 5, ink);
                FillRect(buf, n, n, 28, 11, 21, 3, ink);
                FillEllipse(buf, n, n, 25f, 37f, 11.2f, 12.2f, ink);
                FillRect(buf, n, n, 37, 25, 4, 23, paper);
            }
            else
            {
                // hazard_red: redacted newsprint lines + thick censor bars + bold CensorRed hazard bars.
                for (int ly = 13; ly <= 49; ly += 6)
                {
                    FillRect(buf, n, n, 11, ly, 42, 2, DeadpressPalette.StainedOak);
                }
                FillRect(buf, n, n, 10, 36, 44, 12, ink);
                FillRect(buf, n, n, 11, 17, 42, 11, ink);
                // Bold CensorRed diagonal hazard X-bars.
                DrawLine(buf, n, n, 10f, 14f, 54f, 50f, 5.6f, red);
                DrawLine(buf, n, n, 12f, 49f, 52f, 15f, 3.6f, blood);
                // Ink splatter droplets.
                FillDisk(buf, n, n, 15f, 51f, 2.8f, blood);
                FillDisk(buf, n, n, 50f, 13f, 3.0f, red);
                FillDisk(buf, n, n, 53f, 32f, 2.2f, ink);
                FillDisk(buf, n, n, 12f, 31f, 2.0f, red);
            }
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
                    bool frameRegion = dx < 12 && dy < 12 || dx < 5 || dy < 5;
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
