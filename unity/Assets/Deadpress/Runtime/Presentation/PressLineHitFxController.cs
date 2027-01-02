using System;
using System.Collections.Generic;
using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using TMPro;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Rendering;

namespace Deadpress.Presentation
{
    /// <summary>
    /// Pooled VFX controller driving 3D brass-rule line-hit beams, riveted junction nodes,
    /// Layer 30 floating score/callout popups, URP ParticleSystem ink sprays, ambient lamp
    /// dust motes, bezel wet ink splatter decals, safe unscaled hit-stop, and post-shader
    /// splatter/amber burst decay. Zero Instantiate/Destroy calls occur during pulls.
    /// </summary>
    [DisallowMultipleComponent]
    public class PressLineHitFxController : MonoBehaviour
    {
        private const int BeamPoolWarmCount = 24;
        private const int BeamPoolMaxCount = 64;
        private const int NodePoolWarmCount = 20;
        private const int NodePoolMaxCount = 48;
        private const int PopupPoolWarmCount = 8;
        private const int PopupPoolMaxCount = 24;
        private const int DecalPoolWarmCount = 8;
        private const int DecalPoolMaxCount = 24;
        private const int AmbientDustCount = 14;
        private const float PopupDuration = 0.85f;
        private const float SplatterHoldDuration = 0.60f;
        private const float SplatterDecayRate = 0.22f;
        private const float AmberFlashDecayRate = 1.80f;
        private const float HitStopTimeScale = 0.05f;
        private const float PopupPlateAlpha = 0.95f;
        private const float PopupBayMinX = -0.82f;
        private const float PopupBayMaxX = 0.82f;
        private const float PopupBayMinY = 0.94f;
        private const float PopupBayMaxY = 1.54f;

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropSurface = Shader.PropertyToID("_Surface");
        private static readonly int PropBlend = Shader.PropertyToID("_Blend");
        private static readonly int PropSrcBlend = Shader.PropertyToID("_SrcBlend");
        private static readonly int PropDstBlend = Shader.PropertyToID("_DstBlend");
        private static readonly int PropSrcBlendAlpha = Shader.PropertyToID("_SrcBlendAlpha");
        private static readonly int PropDstBlendAlpha = Shader.PropertyToID("_DstBlendAlpha");
        private static readonly int PropZWrite = Shader.PropertyToID("_ZWrite");
        private static readonly int PropCull = Shader.PropertyToID("_Cull");

        private sealed class ActiveBeam
        {
            public GameObject go;
            public MeshRenderer renderer;
            public float elapsed;
            public float duration;
            public int tier;
            public float baseThickness;
        }

        private sealed class ActiveNode
        {
            public GameObject go;
            public MeshRenderer renderer;
            public float elapsed;
            public float duration;
            public float baseScale;
        }

        private sealed class ActivePopup
        {
            public GameObject go;
            public TextMeshPro tmp;
            public MeshRenderer backingRenderer;
            public MeshRenderer borderRenderer;
            public Vector3 startPos;
            public Vector3 driftOffset;
            public Color baseColor;
            public float elapsed;
            public float duration;
            public float targetScale;
        }

        private sealed class ActiveDecal
        {
            public GameObject go;
            public MeshRenderer renderer;
            public float targetScale;
            public float age;
            public bool fadingOut;
            public float fadeElapsed;
        }

        private static readonly Vector3[] BezelDecalLocalOffsets =
        {
            new Vector3(-1.38f, 1.84f, 0.12f),
            new Vector3( 1.38f, 1.80f, 0.12f),
            new Vector3(-1.42f, 0.64f, 0.12f),
            new Vector3( 1.40f, 0.66f, 0.12f),
            new Vector3(-0.62f, 0.50f, 0.11f),
            new Vector3( 0.64f, 1.94f, 0.12f),
            new Vector3(-0.98f, 1.93f, 0.12f),
            new Vector3( 1.02f, 0.51f, 0.11f)
        };

        private static readonly Vector2[] PopupFanOffsets =
        {
            new Vector2(-0.74f, 0.25f),
            new Vector2( 0.74f, 0.25f),
            new Vector2(-0.60f, 0.54f),
            new Vector2( 0.60f, 0.54f),
            new Vector2(-0.85f, 0.40f),
            new Vector2( 0.85f, 0.40f),
            new Vector2( 0.00f, 0.28f),
            new Vector2( 0.00f, 0.68f)
        };

        private static readonly Vector2[] PopupFallbackSlots =
        {
            new Vector2(-0.74f, 1.48f),
            new Vector2( 0.74f, 1.48f),
            new Vector2(-0.74f, 1.21f),
            new Vector2( 0.74f, 1.21f),
            new Vector2(-0.74f, 0.94f),
            new Vector2( 0.74f, 0.94f),
            new Vector2( 0.00f, 1.34f),
            new Vector2( 0.00f, 1.07f)
        };

        private Transform _fxRoot;
        private ProceduralNoirTextures _textures;
        private TMP_FontAsset _worldFont;
        private Material _worldPlaqueTmpMat;

        private Mesh _beamMesh;
        private Mesh _nodeMesh;
        private Mesh _decalMesh;
        private Texture2D _particleDotTex;
        private Material _particleMat;
        private Material[] _beamTierMats;
        private Material _beamPulseAltMat;
        private Material _popupBackingMat;
        private Material _popupBorderMat;
        private MaterialPropertyBlock _popupMpb;
        private ParticleSystem _inkParticleSystem;
        private ParticleSystem _dustParticleSystem;

        private ObjectPool<GameObject> _beamPool;
        private ObjectPool<GameObject> _nodePool;
        private ObjectPool<GameObject> _popupPool;
        private ObjectPool<GameObject> _decalPool;

        private readonly List<ActiveBeam> _activeBeams = new List<ActiveBeam>(32);
        private readonly List<ActiveNode> _activeNodes = new List<ActiveNode>(32);
        private readonly List<ActivePopup> _activePopups = new List<ActivePopup>(16);
        private readonly List<ActiveDecal> _activeDecals = new List<ActiveDecal>(12);

        private int _totalCreated;
        private bool _initialized;
        private bool _externallyPaused;
        private bool _hitStopActive;
        private float _hitStopRemaining;
        private float _splatterHoldRemaining;
        private float _animClock;
        private uint _fxRng = 2463534242u;

        public int ActiveBeamCount
        {
            get { return _activeBeams.Count; }
        }

        public int ActiveNodeCount
        {
            get { return _activeNodes.Count; }
        }

        public int ActivePopupCount
        {
            get { return _activePopups.Count; }
        }

        public int ActiveDecalCount
        {
            get { return _activeDecals.Count; }
        }

        public int ActiveParticleCount
        {
            get { return _inkParticleSystem != null ? _inkParticleSystem.particleCount : 0; }
        }

        public int InkPoolTotalCreated
        {
            get { return _totalCreated; }
        }

        public bool HitStopActive
        {
            get { return _hitStopActive; }
        }

        public int AmbientDustParticleCount
        {
            get { return _dustParticleSystem != null ? _dustParticleSystem.particleCount : 0; }
        }

        public void Initialize(
            Transform fxParent,
            ProceduralNoirTextures tex,
            TMP_FontAsset worldFont,
            Material worldPlaqueTmpMat)
        {
            DisposeResources();

            _textures = tex;
            _worldFont = worldFont != null ? worldFont : TMP_Settings.defaultFontAsset;
            _worldPlaqueTmpMat = worldPlaqueTmpMat;

            GameObject rootGo = new GameObject("PressLineHitFxRoot");
            if (fxParent != null)
            {
                rootGo.transform.SetParent(fxParent, false);
            }
            else
            {
                rootGo.transform.SetParent(transform, false);
            }
            _fxRoot = rootGo.transform;

            BuildSharedMeshesAndMaterials();
            BuildParticleSystems();
            BuildAndWarmPools();

            _hitStopActive = false;
            _hitStopRemaining = 0f;
            _splatterHoldRemaining = 0f;
            _initialized = true;
        }

        public void SetPaused(bool paused)
        {
            _externallyPaused = paused;
            if (paused && _hitStopActive)
            {
                _hitStopActive = false;
                _hitStopRemaining = 0f;
            }
        }

        public void ClearPullFx()
        {
            if (!_initialized) return;

            for (int i = _activeBeams.Count - 1; i >= 0; i--)
            {
                ReleaseBeamAt(i);
            }
            for (int i = _activeNodes.Count - 1; i >= 0; i--)
            {
                ReleaseNodeAt(i);
            }
            for (int i = _activeDecals.Count - 1; i >= 0; i--)
            {
                _activeDecals[i].fadingOut = true;
                _activeDecals[i].fadeElapsed = 0f;
            }
        }

        public void ResetAllFx()
        {
            RestoreTimeScaleSafely();
            _hitStopActive = false;
            _hitStopRemaining = 0f;
            _splatterHoldRemaining = 0f;

            BunkerDitherRendererFeature.InkSplatterIntensity = 0f;
            BunkerDitherRendererFeature.InkSplatterSeed = 0f;
            BunkerDitherRendererFeature.AmberBurstFlash = 0f;

            if (!_initialized) return;

            for (int i = _activeBeams.Count - 1; i >= 0; i--)
            {
                ReleaseBeamAt(i);
            }
            for (int i = _activeNodes.Count - 1; i >= 0; i--)
            {
                ReleaseNodeAt(i);
            }
            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                ReleasePopupAt(i);
            }
            for (int i = _activeDecals.Count - 1; i >= 0; i--)
            {
                ReleaseDecalAt(i);
            }
            if (_inkParticleSystem != null)
            {
                _inkParticleSystem.Clear();
            }
        }

        public void TriggerPatternHitFx(
            PatternHit hit,
            Vector3[] cellCenters,
            int comboIndex,
            int comboTier,
            Action<float> addShake,
            Action<float> triggerLampSwing)
        {
            if (!_initialized || hit == null || cellCenters == null || cellCenters.Length == 0)
            {
                return;
            }

            int clampedTier = Mathf.Clamp(comboTier, 1, 4);
            float beamLife = Mathf.Max(0.42f, 0.72f - comboIndex * 0.03f);
            float thickness = clampedTier >= 4 ? 0.044f : (clampedTier == 3 ? 0.038f : 0.030f);

            Material beamMat = GetBeamMaterialForTier(clampedTier);

            SpawnOrderedBeams(hit.PatternId, hit.Cells, cellCenters, beamMat, clampedTier, thickness, beamLife);

            // Junction rivets at every matched cell center
            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < cellCenters.Length; i++)
            {
                centroid += cellCenters[i];
                SpawnNode(cellCenters[i], beamMat, beamLife, thickness * 2.15f);
            }
            centroid /= cellCenters.Length;

            // Layer 30 floating score popup with dark plaque backing and staggered bay placement
            string label = hit.PatternName.ToUpperInvariant() + "  +" + hit.Score;
            Color popupColor = clampedTier >= 3 ? DeadpressPalette.LampHot : DeadpressPalette.TungstenAmber;
            Vector3 popupPos = ComputeStaggeredPopupPosition(centroid, comboIndex);
            SpawnPopup(popupPos, label, popupColor, 0.92f, 1.0f, new Vector3(0f, 0.14f, -0.04f));

            // Subtle tray ink puff even on Tier 1
            if (clampedTier == 1)
            {
                EmitInkBurst(centroid, 6, 1, clampedTier);
                if (addShake != null) addShake(0.020f);
            }
            else
            {
                EmitInkBurst(centroid, 6 + clampedTier * 2, clampedTier, clampedTier);
                if (addShake != null) addShake(0.020f + (clampedTier - 1) * 0.008f);
                if (triggerLampSwing != null && clampedTier >= 3)
                {
                    triggerLampSwing(clampedTier == 4 ? 2.2f : 1.1f);
                }
            }
        }

        public void TriggerComboEruption(
            int comboTier,
            int totalHits,
            int totalImpressions,
            uint seed,
            Action<float> addShake,
            Action<float> triggerLampSwing)
        {
            if (!_initialized) return;

            int tier = Mathf.Clamp(comboTier, 1, 4);
            Vector3 burstOrigin = new Vector3(0f, 1.24f, 0.08f);

            if (tier == 1)
            {
                if (addShake != null) addShake(0.020f);
                return;
            }

            BunkerDitherRendererFeature.InkSplatterSeed = (float)(seed % 10000u) * 0.137f;

            if (tier == 2)
            {
                EmitInkBurst(burstOrigin, 18, 2, 2);
                SpawnBezelDecals(2, seed);
                if (addShake != null) addShake(0.048f);
                BunkerDitherRendererFeature.AmberBurstFlash = Mathf.Max(BunkerDitherRendererFeature.AmberBurstFlash, 0.28f);
                SpawnPopup(
                    new Vector3(0f, 1.72f, -0.18f),
                    totalHits + "x COMBO!  +" + totalImpressions,
                    DeadpressPalette.TungstenAmber,
                    PopupDuration,
                    1.14f,
                    new Vector3(0f, 0.10f, -0.04f));
                return;
            }

            if (tier == 3)
            {
                StartHitStop(0.055f);
                EmitInkBurst(burstOrigin, 36, 3, 3);
                SpawnBezelDecals(4, seed);
                if (addShake != null) addShake(0.082f);
                BunkerDitherRendererFeature.InkSplatterIntensity = Mathf.Max(BunkerDitherRendererFeature.InkSplatterIntensity, 0.58f);
                BunkerDitherRendererFeature.AmberBurstFlash = Mathf.Max(BunkerDitherRendererFeature.AmberBurstFlash, 0.52f);
                _splatterHoldRemaining = Mathf.Max(_splatterHoldRemaining, SplatterHoldDuration);
                if (triggerLampSwing != null) triggerLampSwing(3.1f);
                SpawnPopup(
                    new Vector3(0f, 1.74f, -0.18f),
                    totalHits + "x HOT PRESS!  +" + totalImpressions,
                    DeadpressPalette.LampHot,
                    PopupDuration + 0.10f,
                    1.24f,
                    new Vector3(0f, 0.10f, -0.04f));
                return;
            }

            // Tier 4: Full broadsheet eruption
            StartHitStop(0.075f);
            EmitInkBurst(burstOrigin, 55, 4, 4);
            SpawnBezelDecals(6, seed);
            if (addShake != null) addShake(0.115f);
            BunkerDitherRendererFeature.InkSplatterIntensity = Mathf.Max(BunkerDitherRendererFeature.InkSplatterIntensity, 0.92f);
            BunkerDitherRendererFeature.AmberBurstFlash = Mathf.Max(BunkerDitherRendererFeature.AmberBurstFlash, 0.78f);
            _splatterHoldRemaining = Mathf.Max(_splatterHoldRemaining, SplatterHoldDuration);
            if (triggerLampSwing != null) triggerLampSwing(5.6f);
            SpawnPopup(
                new Vector3(0f, 1.76f, -0.20f),
                "ERUPTION!  +" + totalImpressions,
                DeadpressPalette.LampHot,
                PopupDuration + 0.18f,
                1.32f,
                new Vector3(0f, 0.10f, -0.04f));
        }

        private void Update()
        {
            float udt = Time.unscaledDeltaTime;
            _animClock += udt;

            // Safe unscaled hit-stop restore
            if (_hitStopActive)
            {
                _hitStopRemaining -= udt;
                if (_hitStopRemaining <= 0f)
                {
                    _hitStopActive = false;
                    _hitStopRemaining = 0f;
                    RestoreTimeScaleSafely();
                }
            }

            // Post-shader InkSplatterIntensity & AmberBurstFlash decay
            if (_splatterHoldRemaining > 0f)
            {
                _splatterHoldRemaining = Mathf.Max(0f, _splatterHoldRemaining - udt);
            }
            else if (BunkerDitherRendererFeature.InkSplatterIntensity > 0f)
            {
                BunkerDitherRendererFeature.InkSplatterIntensity = Mathf.MoveTowards(
                    BunkerDitherRendererFeature.InkSplatterIntensity,
                    0f,
                    udt * SplatterDecayRate);
            }

            if (BunkerDitherRendererFeature.AmberBurstFlash > 0f)
            {
                BunkerDitherRendererFeature.AmberBurstFlash = Mathf.MoveTowards(
                    BunkerDitherRendererFeature.AmberBurstFlash,
                    0f,
                    udt * AmberFlashDecayRate);
            }

            if (!_initialized) return;

            UpdateBeams(udt);
            UpdateNodes(udt);
            UpdatePopups(udt);
            UpdateDecals(udt);
        }

        private void OnDisable()
        {
            if (_hitStopActive)
            {
                _hitStopActive = false;
                _hitStopRemaining = 0f;
                RestoreTimeScaleSafely();
            }
        }

        private void OnDestroy()
        {
            RestoreTimeScaleSafely();
            BunkerDitherRendererFeature.InkSplatterIntensity = 0f;
            BunkerDitherRendererFeature.InkSplatterSeed = 0f;
            BunkerDitherRendererFeature.AmberBurstFlash = 0f;
            DisposeResources();
        }

        private void StartHitStop(float durationSec)
        {
            if (_externallyPaused) return;
            if (Time.timeScale <= 0.001f) return;

            _hitStopActive = true;
            _hitStopRemaining = Mathf.Max(_hitStopRemaining, durationSec);
            Time.timeScale = HitStopTimeScale;
        }

        private void RestoreTimeScaleSafely()
        {
            if (!_externallyPaused && Time.timeScale > 0f && Time.timeScale < 0.99f)
            {
                Time.timeScale = 1f;
            }
            else if (!_externallyPaused && _hitStopActive)
            {
                Time.timeScale = 1f;
            }
        }

        private void UpdateBeams(float dt)
        {
            for (int i = _activeBeams.Count - 1; i >= 0; i--)
            {
                ActiveBeam b = _activeBeams[i];
                b.elapsed += dt;
                float t = b.elapsed / Mathf.Max(0.01f, b.duration);
                if (t >= 1f)
                {
                    ReleaseBeamAt(i);
                    continue;
                }

                // Tier 4 pulses between CensorRed and LampHot
                if (b.tier >= 4 && b.renderer != null && _beamPulseAltMat != null)
                {
                    bool useAlt = Mathf.Sin(_animClock * 24f + i * 0.6f) > 0f;
                    b.renderer.sharedMaterial = useAlt ? _beamPulseAltMat : _beamTierMats[3];
                }

                float shrink = t < 0.72f ? 1f : Mathf.Lerp(1f, 0.05f, (t - 0.72f) / 0.28f);
                Vector3 ls = b.go.transform.localScale;
                float xy = b.baseThickness * shrink;
                ls.x = xy;
                ls.y = xy;
                b.go.transform.localScale = ls;
            }
        }

        private void UpdateNodes(float dt)
        {
            for (int i = _activeNodes.Count - 1; i >= 0; i--)
            {
                ActiveNode n = _activeNodes[i];
                n.elapsed += dt;
                float t = n.elapsed / Mathf.Max(0.01f, n.duration);
                if (t >= 1f)
                {
                    ReleaseNodeAt(i);
                    continue;
                }

                float s = t < 0.16f
                    ? Mathf.LerpUnclamped(0.25f, 1.15f, Ease.OutBack(t / 0.16f))
                    : (t < 0.72f ? 1.0f : Mathf.Lerp(1.0f, 0.05f, (t - 0.72f) / 0.28f));
                n.go.transform.localScale = Vector3.one * (n.baseScale * s);
            }
        }

        private void UpdatePopups(float dt)
        {
            Camera cam = Camera.main;
            for (int i = _activePopups.Count - 1; i >= 0; i--)
            {
                ActivePopup p = _activePopups[i];
                p.elapsed += dt;
                float t = p.elapsed / Mathf.Max(0.01f, p.duration);
                if (t >= 1f)
                {
                    ReleasePopupAt(i);
                    continue;
                }

                float moveEase = Ease.OutCubic(t);
                p.go.transform.position = p.startPos + p.driftOffset * moveEase;
                if (cam != null)
                {
                    p.go.transform.rotation = cam.transform.rotation;
                }

                float scaleT = Mathf.Clamp01(p.elapsed / 0.18f);
                float scaleMul = scaleT < 1f ? Mathf.LerpUnclamped(0.25f, 1.0f, Ease.OutBack(scaleT)) : 1.0f;
                p.go.transform.localScale = Vector3.one * (p.targetScale * scaleMul);

                float alpha = t < 0.58f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.58f) / 0.42f);
                if (p.tmp != null)
                {
                    Color c = p.baseColor;
                    c.a = alpha;
                    p.tmp.color = c;
                }
                ApplyPopupPlateColor(p.backingRenderer, DeadpressPalette.CharcoalIron, alpha * PopupPlateAlpha);
                ApplyPopupPlateColor(p.borderRenderer, DeadpressPalette.TarnishedBrass, alpha * PopupPlateAlpha);
            }
        }

        private void UpdateDecals(float dt)
        {
            for (int i = _activeDecals.Count - 1; i >= 0; i--)
            {
                ActiveDecal d = _activeDecals[i];
                d.age += dt;
                if (d.fadingOut)
                {
                    d.fadeElapsed += dt;
                    float ft = Mathf.Clamp01(d.fadeElapsed / 0.25f);
                    float s = Mathf.Lerp(d.targetScale, 0f, ft);
                    d.go.transform.localScale = Vector3.one * s;
                    if (ft >= 1f)
                    {
                        ReleaseDecalAt(i);
                    }
                }
                else if (d.age < 0.12f)
                {
                    float pop = Mathf.LerpUnclamped(0.2f, 1.0f, Ease.OutBack(d.age / 0.12f));
                    d.go.transform.localScale = Vector3.one * (d.targetScale * pop);
                }
            }
        }

        private void SpawnOrderedBeams(
            PatternId patternId,
            IReadOnlyList<GridCoord> cells,
            Vector3[] cellCenters,
            Material mat,
            int tier,
            float thickness,
            float duration)
        {
            int count = cellCenters.Length;
            if (count < 2) return;

            if (patternId == PatternId.Cross5 || patternId == PatternId.X5)
            {
                int centerIdx = FindClosestToCentroidIndex(cellCenters);
                Vector3 centerPos = cellCenters[centerIdx];
                for (int i = 0; i < count; i++)
                {
                    if (i == centerIdx) continue;
                    SpawnBeam(centerPos, cellCenters[i], mat, tier, thickness, duration);
                }
                return;
            }

            if (patternId == PatternId.Frame10 || patternId == PatternId.Masthead15)
            {
                int minCol = 99, maxCol = -1, minRow = 99, maxRow = -1;
                if (cells != null && cells.Count == count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        GridCoord g = cells[i];
                        if (g.Col < minCol) minCol = g.Col;
                        if (g.Col > maxCol) maxCol = g.Col;
                        if (g.Row < minRow) minRow = g.Row;
                        if (g.Row > maxRow) maxRow = g.Row;
                    }
                }

                // Collect perimeter loop indices clockwise around bounding frame
                List<int> loop = new List<int>(count);
                if (cells != null && cells.Count == count)
                {
                    AddMatchingSorted(cells, loop, g => g.Row == minRow, true, true);
                    AddMatchingSorted(cells, loop, g => g.Col == maxCol && g.Row > minRow, false, true);
                    AddMatchingSorted(cells, loop, g => g.Row == maxRow && g.Col < maxCol, true, false);
                    AddMatchingSorted(cells, loop, g => g.Col == minCol && g.Row > minRow && g.Row < maxRow, false, false);
                }

                if (loop.Count >= 3)
                {
                    for (int i = 0; i < loop.Count; i++)
                    {
                        Vector3 a = cellCenters[loop[i]];
                        Vector3 b = cellCenters[loop[(i + 1) % loop.Count]];
                        SpawnBeam(a, b, mat, tier, thickness, duration);
                    }
                }

                if (patternId == PatternId.Masthead15 && cells != null && cells.Count == count)
                {
                    List<int> midRow = new List<int>(5);
                    AddMatchingSorted(cells, midRow, g => g.Row == 1, true, true);
                    for (int i = 0; i < midRow.Count - 1; i++)
                    {
                        SpawnBeam(cellCenters[midRow[i]], cellCenters[midRow[i + 1]], _beamPulseAltMat != null ? _beamPulseAltMat : mat, tier, thickness * 0.85f, duration);
                    }
                }
                return;
            }

            // Sort indices left-to-right then top-to-bottom
            int[] order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            if (cells != null && cells.Count == count)
            {
                Array.Sort(order, (ia, ib) =>
                {
                    int colCmp = cells[ia].Col.CompareTo(cells[ib].Col);
                    return colCmp != 0 ? colCmp : cells[ia].Row.CompareTo(cells[ib].Row);
                });
            }

            if (patternId == PatternId.Corner4 && count == 4)
            {
                // order is TL(minC,minR), BL(minC,maxR), TR(maxC,minR), BR(maxC,maxR)
                SpawnBeam(cellCenters[order[0]], cellCenters[order[2]], mat, tier, thickness, duration);
                SpawnBeam(cellCenters[order[2]], cellCenters[order[3]], mat, tier, thickness, duration);
                SpawnBeam(cellCenters[order[3]], cellCenters[order[1]], mat, tier, thickness, duration);
                SpawnBeam(cellCenters[order[1]], cellCenters[order[0]], mat, tier, thickness, duration);
                return;
            }

            for (int i = 0; i < order.Length - 1; i++)
            {
                SpawnBeam(cellCenters[order[i]], cellCenters[order[i + 1]], mat, tier, thickness, duration);
            }
        }

        private static void AddMatchingSorted(
            IReadOnlyList<GridCoord> cells,
            List<int> dest,
            Func<GridCoord, bool> predicate,
            bool sortByCol,
            bool ascending)
        {
            List<int> temp = new List<int>(6);
            for (int i = 0; i < cells.Count; i++)
            {
                if (predicate(cells[i])) temp.Add(i);
            }
            temp.Sort((ia, ib) =>
            {
                int va = sortByCol ? cells[ia].Col : cells[ia].Row;
                int vb = sortByCol ? cells[ib].Col : cells[ib].Row;
                return ascending ? va.CompareTo(vb) : vb.CompareTo(va);
            });
            for (int i = 0; i < temp.Count; i++) dest.Add(temp[i]);
        }

        private static int FindClosestToCentroidIndex(Vector3[] points)
        {
            Vector3 avg = Vector3.zero;
            for (int i = 0; i < points.Length; i++) avg += points[i];
            avg /= points.Length;

            int bestIdx = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                float sq = (points[i] - avg).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void SpawnBeam(Vector3 worldA, Vector3 worldB, Material mat, int tier, float thickness, float duration)
        {
            Vector3 delta = worldB - worldA;
            float len = delta.magnitude;
            if (len < 0.01f) return;

            GameObject go = _beamPool.Get();
            go.transform.position = (worldA + worldB) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(delta / len, Vector3.up);
            go.transform.localScale = new Vector3(thickness, thickness, len);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }

            _activeBeams.Add(new ActiveBeam
            {
                go = go,
                renderer = mr,
                elapsed = 0f,
                duration = duration,
                tier = tier,
                baseThickness = thickness
            });
        }

        private void SpawnNode(Vector3 worldPos, Material mat, float duration, float baseScale)
        {
            GameObject go = _nodePool.Get();
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            go.transform.localScale = Vector3.one * (baseScale * 0.4f);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
            }

            _activeNodes.Add(new ActiveNode
            {
                go = go,
                renderer = mr,
                elapsed = 0f,
                duration = duration,
                baseScale = baseScale
            });
        }

        private Vector3 ComputeStaggeredPopupPosition(Vector3 centroid, int comboIndex)
        {
            int slotIdx = comboIndex < 0 ? 0 : comboIndex;
            Vector2 fan = PopupFanOffsets[slotIdx % PopupFanOffsets.Length];
            float z = -0.12f - (slotIdx % 4) * 0.01f;
            Vector3 candidate = new Vector3(
                Mathf.Clamp(centroid.x + fan.x, PopupBayMinX, PopupBayMaxX),
                Mathf.Clamp(centroid.y + fan.y, PopupBayMinY, PopupBayMaxY),
                z);

            if (!OverlapsActivePopup(candidate))
            {
                return candidate;
            }

            Vector3 best = candidate;
            float bestMinDistSq = -1f;
            for (int i = 0; i < PopupFallbackSlots.Length; i++)
            {
                int idx = (slotIdx + i) % PopupFallbackSlots.Length;
                Vector2 s = PopupFallbackSlots[idx];
                Vector3 test = new Vector3(s.x, s.y, z);
                if (!OverlapsActivePopup(test))
                {
                    return test;
                }

                float minDistSq = GetMinActivePopupDistanceSq(test);
                if (minDistSq > bestMinDistSq)
                {
                    bestMinDistSq = minDistSq;
                    best = test;
                }
            }
            return best;
        }

        private bool OverlapsActivePopup(Vector3 candidate)
        {
            for (int i = 0; i < _activePopups.Count; i++)
            {
                Vector3 other = _activePopups[i].startPos;
                if (Mathf.Abs(candidate.x - other.x) < 0.98f && Mathf.Abs(candidate.y - other.y) < 0.24f)
                {
                    return true;
                }
            }
            return false;
        }

        private float GetMinActivePopupDistanceSq(Vector3 candidate)
        {
            float minSq = float.MaxValue;
            for (int i = 0; i < _activePopups.Count; i++)
            {
                Vector3 other = _activePopups[i].startPos;
                float dx = candidate.x - other.x;
                float dy = (candidate.y - other.y) * 2.5f;
                float sq = dx * dx + dy * dy;
                if (sq < minSq) minSq = sq;
            }
            return minSq;
        }

        private void SpawnPopup(Vector3 worldPos, string text, Color color, float duration, float scale, Vector3 driftOffset)
        {
            GameObject go = _popupPool.Get();
            go.transform.position = worldPos;
            Camera cam = Camera.main;
            if (cam != null)
            {
                go.transform.rotation = cam.transform.rotation;
            }
            go.transform.localScale = Vector3.one * (scale * 0.25f);

            TextMeshPro tmp = go.GetComponent<TextMeshPro>();
            float textW = text.Length * 0.056f;
            float textH = 0.088f;
            if (tmp != null)
            {
                tmp.text = text;
                tmp.color = color;
                Vector2 preferred = tmp.GetPreferredValues(text);
                if (preferred.x > 0.01f) textW = preferred.x;
                if (preferred.y > 0.01f) textH = preferred.y;
            }

            float backW = Mathf.Clamp(textW + 0.16f, 0.58f, 2.15f);
            float backH = Mathf.Clamp(textH + 0.064f, 0.148f, 0.24f);
            const float borderPad = 0.028f;

            Transform backingTr = go.transform.Find("PopupBacking");
            MeshRenderer backingMr = null;
            if (backingTr != null)
            {
                backingTr.localPosition = new Vector3(0f, 0f, 0.020f);
                backingTr.localScale = new Vector3(backW, backH, 1f);
                backingMr = backingTr.GetComponent<MeshRenderer>();
                ApplyPopupPlateColor(backingMr, DeadpressPalette.CharcoalIron, PopupPlateAlpha);
            }

            Transform borderTr = go.transform.Find("PopupBorder");
            MeshRenderer borderMr = null;
            if (borderTr != null)
            {
                borderTr.localPosition = new Vector3(0f, 0f, 0.028f);
                borderTr.localScale = new Vector3(backW + borderPad, backH + borderPad, 1f);
                borderMr = borderTr.GetComponent<MeshRenderer>();
                ApplyPopupPlateColor(borderMr, DeadpressPalette.TarnishedBrass, PopupPlateAlpha);
            }

            _activePopups.Add(new ActivePopup
            {
                go = go,
                tmp = tmp,
                backingRenderer = backingMr,
                borderRenderer = borderMr,
                startPos = worldPos,
                driftOffset = driftOffset,
                baseColor = color,
                elapsed = 0f,
                duration = duration,
                targetScale = scale
            });
        }

        private void SpawnBezelDecals(int count, uint seed)
        {
            if (_textures == null || _fxRoot == null) return;

            int variantBase = (int)(seed % (uint)WoodcutPrintArt.InkSplatterVariantCount);
            for (int i = 0; i < count; i++)
            {
                if (_activeDecals.Count >= 12)
                {
                    ReleaseDecalAt(0);
                }

                int slotIdx = (variantBase + i * 3) % BezelDecalLocalOffsets.Length;
                Vector3 localPos = BezelDecalLocalOffsets[slotIdx];
                localPos.x += NextSigned() * 0.14f;
                localPos.y += NextSigned() * 0.08f;
                localPos.z -= _activeDecals.Count * 0.002f;

                int matVariant = i % WoodcutPrintArt.InkSplatterVariantCount;
                Material mat = _textures.GetInkSplatterMaterial(matVariant);

                GameObject go = _decalPool.Get();
                go.transform.localPosition = localPos;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, NextRange(0f, 360f));
                float size = NextRange(0.26f, 0.44f);
                go.transform.localScale = Vector3.one * (size * 0.2f);

                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null && mat != null)
                {
                    mr.sharedMaterial = mat;
                }

                _activeDecals.Add(new ActiveDecal
                {
                    go = go,
                    renderer = mr,
                    targetScale = size,
                    age = 0f,
                    fadingOut = false,
                    fadeElapsed = 0f
                });
            }
        }

        private void EmitInkBurst(Vector3 worldOrigin, int count, int colorMode, int tier)
        {
            if (_inkParticleSystem == null) return;

            float speedBase = tier >= 4 ? 2.4f : (tier == 3 ? 1.85f : (tier == 2 ? 1.35f : 0.85f));
            for (int i = 0; i < count; i++)
            {
                ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
                ep.position = worldOrigin + new Vector3(NextSigned() * 0.45f, NextSigned() * 0.24f, NextSigned() * 0.06f);
                ep.velocity = new Vector3(
                    NextSigned() * speedBase,
                    NextRange(0.35f, speedBase * 1.15f),
                    NextRange(-0.95f, -0.15f));
                ep.startSize = NextRange(0.032f, tier >= 4 ? 0.095f : 0.068f);
                ep.startLifetime = NextRange(0.35f, 0.75f);
                ep.startColor = PickInkParticleColor(colorMode, i);
                _inkParticleSystem.Emit(ep, 1);
            }
        }

        private static Color PickInkParticleColor(int colorMode, int index)
        {
            if (colorMode == 1)
            {
                return (index % 3 == 0) ? DeadpressPalette.TungstenAmber : DeadpressPalette.CharcoalIron;
            }
            if (colorMode == 2)
            {
                return (index % 2 == 0) ? DeadpressPalette.CharcoalIron : DeadpressPalette.TungstenAmber;
            }
            if (colorMode == 3)
            {
                return (index % 2 == 0) ? DeadpressPalette.CharcoalIron : DeadpressPalette.BloodInk;
            }
            int m = index % 4;
            if (m == 0) return DeadpressPalette.CharcoalIron;
            if (m == 1) return DeadpressPalette.BloodInk;
            if (m == 2) return DeadpressPalette.CensorRed;
            return DeadpressPalette.TungstenAmber;
        }

        private Material GetBeamMaterialForTier(int tier)
        {
            int idx = Mathf.Clamp(tier - 1, 0, _beamTierMats.Length - 1);
            return _beamTierMats[idx];
        }

        private void ReleaseBeamAt(int idx)
        {
            ActiveBeam b = _activeBeams[idx];
            _activeBeams.RemoveAt(idx);
            if (b.go != null) _beamPool.Release(b.go);
        }

        private void ReleaseNodeAt(int idx)
        {
            ActiveNode n = _activeNodes[idx];
            _activeNodes.RemoveAt(idx);
            if (n.go != null) _nodePool.Release(n.go);
        }

        private void ReleasePopupAt(int idx)
        {
            ActivePopup p = _activePopups[idx];
            _activePopups.RemoveAt(idx);
            if (p.go != null) _popupPool.Release(p.go);
        }

        private void ReleaseDecalAt(int idx)
        {
            ActiveDecal d = _activeDecals[idx];
            _activeDecals.RemoveAt(idx);
            if (d.go != null) _decalPool.Release(d.go);
        }

        private void BuildSharedMeshesAndMaterials()
        {
            _beamMesh = CreateUnitBoxMesh("FX_BeamUnitBox");
            _nodeMesh = CreateOctaNodeMesh("FX_JunctionNode");
            _decalMesh = CreateUnitQuadMesh("FX_DecalQuad");

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Unlit");

            _beamTierMats = new Material[4];
            _beamTierMats[0] = CreateEmissiveMat(lit, "MAT_BeamTier1_Brass", DeadpressPalette.DarkBrass, DeadpressPalette.TarnishedBrass, 0.78f);
            _beamTierMats[1] = CreateEmissiveMat(lit, "MAT_BeamTier2_Amber", DeadpressPalette.DarkBrass, DeadpressPalette.TungstenAmber, 0.96f);
            _beamTierMats[2] = CreateEmissiveMat(lit, "MAT_BeamTier3_LampHot", DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.88f);
            _beamTierMats[3] = CreateEmissiveMat(lit, "MAT_BeamTier4_CensorRed", DeadpressPalette.BloodInk, DeadpressPalette.CensorRed, 1.08f);
            _beamPulseAltMat = CreateEmissiveMat(lit, "MAT_BeamTier4_PulseHot", DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.86f);

            Shader popupShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (popupShader == null) popupShader = Shader.Find("Sprites/Default");
            Color backingColor = DeadpressPalette.CharcoalIron;
            backingColor.a = PopupPlateAlpha;
            Color borderColor = DeadpressPalette.TarnishedBrass;
            borderColor.a = PopupPlateAlpha;
            _popupBorderMat = CreatePopupPlateMaterial(popupShader, "MAT_FX_PopupBorder", borderColor, (int)RenderQueue.Transparent - 12);
            _popupBackingMat = CreatePopupPlateMaterial(popupShader, "MAT_FX_PopupBacking", backingColor, (int)RenderQueue.Transparent - 11);
            _popupMpb = new MaterialPropertyBlock();

            _particleDotTex = CreateHardDotTexture(16);
            Shader partShader = Shader.Find("Sprites/Default");
            if (partShader == null) partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (partShader == null) partShader = Shader.Find("Universal Render Pipeline/Unlit");

            _particleMat = new Material(partShader);
            _particleMat.name = "MAT_FX_InkParticles";
            if (_particleMat.HasProperty(PropMainTex)) _particleMat.SetTexture(PropMainTex, _particleDotTex);
            if (_particleMat.HasProperty(PropBaseColor)) _particleMat.SetColor(PropBaseColor, Color.white);
            if (_particleMat.HasProperty(PropColor)) _particleMat.SetColor(PropColor, Color.white);
        }

        private void BuildParticleSystems()
        {
            // Ink Spray Burst emitter (explicit Emit() only, zero auto emission)
            GameObject inkGo = new GameObject("InkSprayParticleSystem");
            inkGo.transform.SetParent(_fxRoot, false);
            inkGo.transform.localPosition = new Vector3(0f, 1.24f, 0.08f);

            _inkParticleSystem = inkGo.AddComponent<ParticleSystem>();
            _inkParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _inkParticleSystem.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 192;
            main.gravityModifier = 1.65f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(DeadpressPalette.CharcoalIron);

            ParticleSystem.EmissionModule emission = _inkParticleSystem.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.SizeOverLifetimeModule sol = _inkParticleSystem.sizeOverLifetime;
            sol.enabled = true;
            sol.separateAxes = false;
            AnimationCurve shrinkCurve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.75f, 0.65f),
                new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, shrinkCurve);

            ParticleSystemRenderer inkRenderer = inkGo.GetComponent<ParticleSystemRenderer>();
            if (inkRenderer != null)
            {
                inkRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                inkRenderer.sharedMaterial = _particleMat;
                inkRenderer.shadowCastingMode = ShadowCastingMode.Off;
                inkRenderer.receiveShadows = false;
            }
            _inkParticleSystem.Play();

            // Ambient Tungsten Dust Motes (14 slow-drifting LampHot specks under overhead cone)
            GameObject dustGo = new GameObject("AmbientTungstenDustMotes");
            dustGo.transform.SetParent(_fxRoot, false);
            dustGo.transform.localPosition = new Vector3(0f, 1.88f, 0.32f);

            _dustParticleSystem = dustGo.AddComponent<ParticleSystem>();
            _dustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule dMain = _dustParticleSystem.main;
            dMain.playOnAwake = true;
            dMain.loop = true;
            dMain.simulationSpace = ParticleSystemSimulationSpace.World;
            dMain.maxParticles = AmbientDustCount;
            dMain.gravityModifier = 0f;
            dMain.startLifetime = new ParticleSystem.MinMaxCurve(4.6f, 6.4f);
            dMain.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            dMain.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.032f);
            Color dustColor = DeadpressPalette.LampHot;
            dustColor.a = 0.72f;
            dMain.startColor = new ParticleSystem.MinMaxGradient(dustColor);

            ParticleSystem.ShapeModule dShape = _dustParticleSystem.shape;
            dShape.enabled = true;
            dShape.shapeType = ParticleSystemShapeType.Box;
            dShape.scale = new Vector3(1.85f, 0.90f, 0.95f);

            ParticleSystem.EmissionModule dEmit = _dustParticleSystem.emission;
            dEmit.enabled = true;
            dEmit.rateOverTime = 2.6f;

            ParticleSystem.SizeOverLifetimeModule dSol = _dustParticleSystem.sizeOverLifetime;
            dSol.enabled = true;
            dSol.separateAxes = false;
            AnimationCurve moteCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.22f, 1f),
                new Keyframe(0.78f, 1f),
                new Keyframe(1f, 0f));
            dSol.size = new ParticleSystem.MinMaxCurve(1f, moteCurve);

            ParticleSystem.VelocityOverLifetimeModule dVol = _dustParticleSystem.velocityOverLifetime;
            dVol.enabled = true;
            dVol.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            dVol.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.02f);
            dVol.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);

            ParticleSystemRenderer dustRenderer = dustGo.GetComponent<ParticleSystemRenderer>();
            if (dustRenderer != null)
            {
                dustRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                dustRenderer.sharedMaterial = _particleMat;
                dustRenderer.shadowCastingMode = ShadowCastingMode.Off;
                dustRenderer.receiveShadows = false;
            }
            _dustParticleSystem.Play();

            // Seed all 14 ambient motes immediately so first captured frame shows dust inside cone
            for (int i = 0; i < AmbientDustCount; i++)
            {
                ParticleSystem.EmitParams dep = new ParticleSystem.EmitParams();
                dep.position = dustGo.transform.position + new Vector3(NextSigned() * 0.9f, NextSigned() * 0.42f, NextSigned() * 0.42f);
                dep.velocity = new Vector3(NextSigned() * 0.03f, NextRange(-0.04f, 0.01f), NextSigned() * 0.015f);
                dep.startSize = NextRange(0.018f, 0.032f);
                dep.startLifetime = NextRange(2.4f, 6.0f);
                dep.startColor = dustColor;
                _dustParticleSystem.Emit(dep, 1);
            }
        }

        private void BuildAndWarmPools()
        {
            _beamPool = new ObjectPool<GameObject>(
                CreateBeamObject,
                go => go.SetActive(true),
                go => go.SetActive(false),
                SafeDestroy,
                false,
                BeamPoolWarmCount,
                BeamPoolMaxCount);

            _nodePool = new ObjectPool<GameObject>(
                CreateNodeObject,
                go => go.SetActive(true),
                go => go.SetActive(false),
                SafeDestroy,
                false,
                NodePoolWarmCount,
                NodePoolMaxCount);

            _popupPool = new ObjectPool<GameObject>(
                CreatePopupObject,
                go => go.SetActive(true),
                go => go.SetActive(false),
                SafeDestroy,
                false,
                PopupPoolWarmCount,
                PopupPoolMaxCount);

            _decalPool = new ObjectPool<GameObject>(
                CreateDecalObject,
                go => go.SetActive(true),
                go => go.SetActive(false),
                SafeDestroy,
                false,
                DecalPoolWarmCount,
                DecalPoolMaxCount);

            WarmPool(_beamPool, BeamPoolWarmCount);
            WarmPool(_nodePool, NodePoolWarmCount);
            WarmPool(_popupPool, PopupPoolWarmCount);
            WarmPool(_decalPool, DecalPoolWarmCount);
        }

        private static void WarmPool(ObjectPool<GameObject> pool, int count)
        {
            List<GameObject> temp = new List<GameObject>(count);
            for (int i = 0; i < count; i++) temp.Add(pool.Get());
            for (int i = 0; i < temp.Count; i++) pool.Release(temp[i]);
        }

        private GameObject CreateBeamObject()
        {
            _totalCreated += 1;
            GameObject go = new GameObject("FxBeam_" + _totalCreated);
            go.transform.SetParent(_fxRoot, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _beamMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _beamTierMats[0];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        private GameObject CreateNodeObject()
        {
            _totalCreated += 1;
            GameObject go = new GameObject("FxNode_" + _totalCreated);
            go.transform.SetParent(_fxRoot, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _nodeMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _beamTierMats[0];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        private GameObject CreatePopupObject()
        {
            _totalCreated += 1;
            GameObject go = new GameObject("FxPopup_" + _totalCreated);
            go.layer = BunkerShellHUD.CrispWorldTextLayer;
            go.transform.SetParent(_fxRoot, false);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            if (_worldFont != null) tmp.font = _worldFont;
            if (_worldPlaqueTmpMat != null) tmp.fontSharedMaterial = _worldPlaqueTmpMat;
            tmp.rectTransform.sizeDelta = new Vector2(2.40f, 0.34f);
            tmp.fontSize = 0.72f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableAutoSizing = false;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;

            CreatePopupPlateChild(go.transform, "PopupBorder", new Vector3(0f, 0f, 0.028f), _popupBorderMat);
            CreatePopupPlateChild(go.transform, "PopupBacking", new Vector3(0f, 0f, 0.020f), _popupBackingMat);

            go.SetActive(false);
            return go;
        }

        private MeshRenderer CreatePopupPlateChild(Transform parent, string childName, Vector3 localPos, Material mat)
        {
            GameObject plateGo = new GameObject(childName);
            plateGo.layer = BunkerShellHUD.CrispWorldTextLayer;
            plateGo.transform.SetParent(parent, false);
            plateGo.transform.localPosition = localPos;
            MeshFilter mf = plateGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _decalMesh;
            MeshRenderer mr = plateGo.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        private GameObject CreateDecalObject()
        {
            _totalCreated += 1;
            GameObject go = new GameObject("FxDecal_" + _totalCreated);
            go.transform.SetParent(_fxRoot, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _decalMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material initialMat = _textures != null ? _textures.GetInkSplatterMaterial(0) : null;
            if (initialMat == null && _beamTierMats != null && _beamTierMats.Length > 0)
            {
                initialMat = _beamTierMats[0];
            }
            if (initialMat != null)
            {
                mr.sharedMaterial = initialMat;
            }
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go;
        }

        private void DisposeResources()
        {
            if (_fxRoot != null)
            {
                SafeDestroy(_fxRoot.gameObject);
                _fxRoot = null;
            }
            _activeBeams.Clear();
            _activeNodes.Clear();
            _activePopups.Clear();
            _activeDecals.Clear();
            _beamPool = null;
            _nodePool = null;
            _popupPool = null;
            _decalPool = null;
            _inkParticleSystem = null;
            _dustParticleSystem = null;

            SafeDestroy(_beamMesh); _beamMesh = null;
            SafeDestroy(_nodeMesh); _nodeMesh = null;
            SafeDestroy(_decalMesh); _decalMesh = null;
            SafeDestroy(_particleDotTex); _particleDotTex = null;
            SafeDestroy(_particleMat); _particleMat = null;
            SafeDestroy(_beamPulseAltMat); _beamPulseAltMat = null;
            SafeDestroy(_popupBackingMat); _popupBackingMat = null;
            SafeDestroy(_popupBorderMat); _popupBorderMat = null;
            _popupMpb = null;
            if (_beamTierMats != null)
            {
                for (int i = 0; i < _beamTierMats.Length; i++) SafeDestroy(_beamTierMats[i]);
                _beamTierMats = null;
            }
            _initialized = false;
            _totalCreated = 0;
        }

        private void ApplyPopupPlateColor(MeshRenderer renderer, Color baseColor, float alpha)
        {
            if (renderer == null) return;
            if (_popupMpb == null) _popupMpb = new MaterialPropertyBlock();
            Color c = baseColor;
            c.a = alpha;
            _popupMpb.Clear();
            _popupMpb.SetColor(PropBaseColor, c);
            _popupMpb.SetColor(PropColor, c);
            renderer.SetPropertyBlock(_popupMpb);
        }

        private static Material CreatePopupPlateMaterial(Shader shader, string matName, Color baseColor, int renderQueue)
        {
            Material mat = new Material(shader);
            mat.name = matName;
            if (mat.HasProperty(PropBaseColor)) mat.SetColor(PropBaseColor, baseColor);
            if (mat.HasProperty(PropColor)) mat.SetColor(PropColor, baseColor);
            if (mat.HasProperty(PropSurface)) mat.SetFloat(PropSurface, 1f);
            if (mat.HasProperty(PropBlend)) mat.SetFloat(PropBlend, 0f);
            if (mat.HasProperty(PropSrcBlend)) mat.SetFloat(PropSrcBlend, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(PropDstBlend)) mat.SetFloat(PropDstBlend, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(PropSrcBlendAlpha)) mat.SetFloat(PropSrcBlendAlpha, (float)BlendMode.One);
            if (mat.HasProperty(PropDstBlendAlpha)) mat.SetFloat(PropDstBlendAlpha, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(PropZWrite)) mat.SetFloat(PropZWrite, 0f);
            if (mat.HasProperty(PropCull)) mat.SetFloat(PropCull, (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = renderQueue;
            return mat;
        }

        private static Material CreateEmissiveMat(Shader shader, string matName, Color baseColor, Color emissionColor, float intensity)
        {
            Material mat = new Material(shader);
            mat.name = matName;
            mat.SetColor(PropBaseColor, baseColor);
            if (mat.HasProperty(PropMetallic)) mat.SetFloat(PropMetallic, 0.22f);
            if (mat.HasProperty(PropSmoothness)) mat.SetFloat(PropSmoothness, 0.30f);
            Color em = emissionColor * intensity;
            em.a = 1f;
            if (mat.HasProperty(PropEmissionColor))
            {
                mat.SetColor(PropEmissionColor, em);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return mat;
        }

        private static Texture2D CreateHardDotTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "TEX_FX_InkDot";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (size - 1) * 0.5f;
            float maxR = half * 0.92f;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = d <= maxR ? (byte)255 : (byte)0;
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private static Mesh CreateUnitBoxMesh(string name)
        {
            const float h = 0.5f;
            Vector3[] v =
            {
                new Vector3(-h, -h, -h), new Vector3( h, -h, -h), new Vector3(-h,  h, -h), new Vector3( h,  h, -h),
                new Vector3( h, -h,  h), new Vector3(-h, -h,  h), new Vector3( h,  h,  h), new Vector3(-h,  h,  h),
                new Vector3(-h, -h,  h), new Vector3(-h, -h, -h), new Vector3(-h,  h,  h), new Vector3(-h,  h, -h),
                new Vector3( h, -h, -h), new Vector3( h, -h,  h), new Vector3( h,  h, -h), new Vector3( h,  h,  h),
                new Vector3(-h,  h, -h), new Vector3( h,  h, -h), new Vector3(-h,  h,  h), new Vector3( h,  h,  h),
                new Vector3(-h, -h,  h), new Vector3( h, -h,  h), new Vector3(-h, -h, -h), new Vector3( h, -h, -h)
            };
            int[] tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                int t = f * 6;
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 3;
                tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 1;
            }
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateOctaNodeMesh(string name)
        {
            const float r = 0.5f;
            Vector3[] v =
            {
                new Vector3( 0f,  r,  0f), new Vector3( r,  0f,  0f), new Vector3( 0f,  0f, -r),
                new Vector3( 0f,  r,  0f), new Vector3( 0f,  0f,  r), new Vector3( r,  0f,  0f),
                new Vector3( 0f,  r,  0f), new Vector3(-r,  0f,  0f), new Vector3( 0f,  0f,  r),
                new Vector3( 0f,  r,  0f), new Vector3( 0f,  0f, -r), new Vector3(-r,  0f,  0f),
                new Vector3( 0f, -r,  0f), new Vector3( 0f,  0f, -r), new Vector3( r,  0f,  0f),
                new Vector3( 0f, -r,  0f), new Vector3( r,  0f,  0f), new Vector3( 0f,  0f,  r),
                new Vector3( 0f, -r,  0f), new Vector3( 0f,  0f,  r), new Vector3(-r,  0f,  0f),
                new Vector3( 0f, -r,  0f), new Vector3(-r,  0f,  0f), new Vector3( 0f,  0f, -r)
            };
            int[] tris = new int[24];
            for (int i = 0; i < 24; i++) tris[i] = i;
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateUnitQuadMesh(string name)
        {
            const float h = 0.5f;
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = new[]
            {
                new Vector3(-h, -h, 0f),
                new Vector3( h, -h, 0f),
                new Vector3(-h,  h, 0f),
                new Vector3( h,  h, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private float NextUnit()
        {
            unchecked
            {
                _fxRng ^= _fxRng << 13;
                _fxRng ^= _fxRng >> 17;
                _fxRng ^= _fxRng << 5;
                return (_fxRng & 0x00FFFFFFu) / 16777216f;
            }
        }

        private float NextSigned()
        {
            return NextUnit() * 2f - 1f;
        }

        private float NextRange(float min, float max)
        {
            return min + (max - min) * NextUnit();
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
