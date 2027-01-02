using System;
using System.Collections;
using System.Collections.Generic;
using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadpress.Presentation
{
    public enum InteractableKind
    {
        None = 0,
        Clamp = 1,
        Lever = 2
    }

    public sealed class InteractableMarker : MonoBehaviour
    {
        public InteractableKind kind = InteractableKind.None;
        public int columnIndex = -1;
    }

    /// <summary>
    /// Procedural 3D chiaroscuro print-bunker diorama and animation rig.
    /// Built strictly from ProceduralNoirTextures URP Lit materials and procedural meshes.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinotypeTabletopRig : MonoBehaviour
    {
        public static readonly Vector3 DefaultCameraPosition = new Vector3(0f, 1.94f, -3.90f);
        public static readonly Vector3 DefaultCameraTarget = new Vector3(0f, 1.00f, 0.30f);

        private const int DrumSlots = 12;
        private const float SlotAngleDeg = 30f;
        private const float DrumRadius = 0.80f;
        private const float DrumCenterY = 1.25f;
        private const float DrumCenterZ = 1.08f;
        private const float ColSpacing = 0.55f;
        private const float LeverIdleAngle = -10f;
        private const float LeverPullAngle = 56f;
        private const float BladeIdleY = 1.56f;
        private const float BladeDropY = 0.34f;
        private const float GuillotineIdleIntensity = 4.6f;
        private const float GuillotineFlareIntensity = 16.5f;
        private const float HandLocalZ = 0.72f;

        private static readonly GlyphId[] TitlePreviewGrid =
        {
            GlyphId.Fleuron, GlyphId.Sunburst, GlyphId.SectionMark,
            GlyphId.Dagger, GlyphId.Asterism, GlyphId.Ampersand,
            GlyphId.WireBolt, GlyphId.Manicule, GlyphId.DoubleDagger,
            GlyphId.Ampersand, GlyphId.Sunburst, GlyphId.Dagger,
            GlyphId.SectionMark, GlyphId.WireBolt, GlyphId.Fleuron
        };

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropEmissionMap = Shader.PropertyToID("_EmissionMap");
        private static readonly int PropAlphaClip = Shader.PropertyToID("_AlphaClip");
        private static readonly int PropCutoff = Shader.PropertyToID("_Cutoff");
        private static readonly int PropSurface = Shader.PropertyToID("_Surface");

        private sealed class DrumVisual
        {
            public Transform pivot;
            public MeshRenderer[] faceRenderers;
            public float angleDeg;
            public int lastTickStep;
            public bool isHeld;
        }

        private sealed class ClampVisual
        {
            public Transform switchPivot;
            public MeshRenderer switchCapRenderer;
            public MeshRenderer basePipRenderer;
            public MeshRenderer marqueePipRenderer;
            public float currentAngle;
            public float targetAngle;
        }

        private sealed class HandVisual
        {
            public Transform root;
            public Vector3 baseLocalPos;
            public float baseLocalZRot;
            public MeshRenderer palmRenderer;
            public MeshRenderer[] digitRenderers;
        }

        private readonly List<Mesh> _ownedMeshes = new List<Mesh>(32);
        private readonly List<Material> _ownedMaterials = new List<Material>(32);
        private readonly GlyphId[] _lastDisplayedGrid = new GlyphId[PressConstants.CellCount];

        private ProceduralNoirTextures _textures;
        private ProceduralBunkerAudio _audio;
        private Camera _targetCamera;
        private Transform _rigRoot;
        private Transform _handsRoot;

        private Light _mainSpotLight;
        private Light _rimSpotLight;
        private Light _guillotineLight;
        private Light _moltenPointLight;
        private Light _bayFillLight;
        private Light _deskBounceLight;
        private Light _leverGrazeLight;
        private Light _handGrazeLight;

        private Material _pipOffMat;
        private Material _pipAmberMat;
        private Material _pipRedMat;
        private Material _pipLockedMat;
        private Material _bulbEmissiveMat;
        private Material _moltenInstanceMat;
        private Material _frameAmberMat;
        private Material _frameRedMat;
        private Material _leftPalmMat;
        private Material _rightPalmMat;
        private Material _intactDigitMat;
        private Material _bandagedStubMat;
        private Material _brassSplintMat;
        private Material _windowBackdropMat;

        private DrumVisual[] _drums;
        private ClampVisual[] _clamps;
        private GameObject[,] _highlightFrames;
        private MeshRenderer[,][] _highlightFrameRenderers;
        private Transform _leverPivot;
        private Transform _guillotineBlade;
        private HandVisual _leftHand;
        private HandVisual _rightHand;
        private MeshRenderer _marqueePressurePip;

        private bool _rigBuilt;
        private bool _isAnimating;
        private Coroutine _activeSequence;

        private Vector3 _camBasePos = DefaultCameraPosition;
        private Quaternion _camBaseRot = Quaternion.identity;
        private float _camZoomOffset;
        private float _camZoomTarget;
        private float _shakeAmplitude;
        private float _shakeTime;

        private float _guillotineTargetIntensity = GuillotineIdleIntensity;
        private float _guillotineCurrentIntensity = GuillotineIdleIntensity;
        private float _leverBaseAngle = LeverIdleAngle;
        private float _leverCurrentAngle = LeverIdleAngle;
        private float _leverDragFactor = 1f;
        private float _animClock;
        private Vector3 _rightHandReachOffset = Vector3.zero;
        private bool _hasShownPullGrid;
        private uint _visualRng = 192411u;

        public bool RigBuilt
        {
            get { return _rigBuilt; }
        }

        public bool IsAnimating
        {
            get { return _isAnimating; }
        }

        public Vector3 CameraBasePosition
        {
            get { return _camBasePos; }
        }

        public Light MainSpotLight
        {
            get { return _mainSpotLight; }
        }

        public Light GuillotineLight
        {
            get { return _guillotineLight; }
        }

        public int DrumCount
        {
            get { return _drums != null ? _drums.Length : 0; }
        }

        public int ClampCount
        {
            get { return _clamps != null ? _clamps.Length : 0; }
        }

        public GlyphId[] LastDisplayedGrid
        {
            get { return (GlyphId[])_lastDisplayedGrid.Clone(); }
        }

        public void SetAudio(ProceduralBunkerAudio audio)
        {
            _audio = audio;
        }

        public void BuildRig(ProceduralNoirTextures tex)
        {
            if (tex == null)
            {
                throw new ArgumentNullException(nameof(tex));
            }

            TeardownRig();
            _textures = tex;
            _targetCamera = Camera.main;
            _camBasePos = DefaultCameraPosition;
            _camBaseRot = Quaternion.LookRotation((DefaultCameraTarget - DefaultCameraPosition).normalized, Vector3.up);

            if (_targetCamera != null)
            {
                _targetCamera.transform.position = _camBasePos;
                _targetCamera.transform.rotation = _camBaseRot;
            }

            GameObject rootGo = new GameObject("LinotypeDioramaRoot");
            rootGo.transform.SetParent(transform, false);
            _rigRoot = rootGo.transform;

            CreateAuxiliaryMaterials();
            ConfigureChiaroscuroLighting();
            BuildDeskAndWalls();
            BuildOverheadLamp();
            BuildPressChassis();
            BuildCylindersAndFrames();
            BuildClampSwitches();
            BuildThrowArmLever();
            BuildGuillotineProp();
            BuildMoltenCrucible();
            BuildForegroundHands();

            ApplyGridImmediateInternal(TitlePreviewGrid);
            _hasShownPullGrid = false;
            _rigBuilt = true;
            _isAnimating = false;
            ClearAllHighlights();
        }

        private void OnDestroy()
        {
            TeardownRig();
        }

        private void Update()
        {
            if (!_rigBuilt)
            {
                return;
            }

            float dt = Time.deltaTime;
            _animClock += dt;

            // Clamp switch smooth flip
            if (_clamps != null)
            {
                for (int i = 0; i < _clamps.Length; i++)
                {
                    ClampVisual cv = _clamps[i];
                    if (cv == null || cv.switchPivot == null) continue;
                    cv.currentAngle = Mathf.Lerp(cv.currentAngle, cv.targetAngle, 1f - Mathf.Exp(-14f * dt));
                    cv.switchPivot.localRotation = Quaternion.Euler(cv.currentAngle, 0f, 0f);
                }
            }

            // Molten lead surface pulse and ember point light flicker
            float emberWave = 0.5f + 0.5f * Mathf.Sin(_animClock * 2.7f)
                            + 0.25f * Mathf.Sin(_animClock * 6.3f + 1.1f);
            float emberNorm = Mathf.Clamp01(emberWave * 0.78f);
            if (_moltenInstanceMat != null)
            {
                Color glow = DeadpressPalette.TungstenAmber * Mathf.Lerp(1.8f, 3.1f, emberNorm);
                glow.a = 1f;
                _moltenInstanceMat.SetColor(PropEmissionColor, glow);
                _moltenInstanceMat.SetTextureOffset(PropBaseMap, new Vector2(_animClock * 0.03f, _animClock * 0.015f));
                _moltenInstanceMat.SetTextureOffset(PropEmissionMap, new Vector2(_animClock * 0.03f, _animClock * 0.015f));
            }
            if (_moltenPointLight != null)
            {
                _moltenPointLight.intensity = Mathf.Lerp(4.2f, 6.9f, emberNorm);
            }

            // Crimson guillotine flare smoothing
            if (_guillotineLight != null)
            {
                _guillotineCurrentIntensity = Mathf.Lerp(
                    _guillotineCurrentIntensity,
                    _guillotineTargetIntensity,
                    1f - Mathf.Exp(-8f * dt));
                _guillotineLight.intensity = _guillotineCurrentIntensity;
            }

            // Camera subtle zoom push-in & micro-shake decay
            _camZoomOffset = Mathf.Lerp(_camZoomOffset, _camZoomTarget, 1f - Mathf.Exp(-6.5f * dt));
            Vector3 shakeOffset = Vector3.zero;
            if (_shakeAmplitude > 0.0005f)
            {
                _shakeTime += dt * 42f;
                shakeOffset.x = Mathf.Sin(_shakeTime * 1.13f) * _shakeAmplitude;
                shakeOffset.y = Mathf.Cos(_shakeTime * 1.71f) * _shakeAmplitude * 0.75f;
                _shakeAmplitude = Mathf.MoveTowards(_shakeAmplitude, 0f, dt * 0.22f);
            }

            if (_targetCamera != null)
            {
                Vector3 forward = _camBaseRot * Vector3.forward;
                Vector3 finalPos = _camBasePos + forward * _camZoomOffset + shakeOffset;
                _targetCamera.transform.position = finalPos;
                _targetCamera.transform.rotation = _camBaseRot;
            }

            // Foreground hands follow camera with gentle idle breath & lever reach
            if (_handsRoot != null && _targetCamera != null)
            {
                _handsRoot.position = _targetCamera.transform.position;
                _handsRoot.rotation = _targetCamera.transform.rotation;

                float breathY = Mathf.Sin(_animClock * 1.9f) * 0.0055f;
                float breathRot = Mathf.Sin(_animClock * 1.25f) * 0.75f;

                if (_leftHand != null && _leftHand.root != null)
                {
                    _leftHand.root.localPosition = _leftHand.baseLocalPos + new Vector3(0f, breathY, 0f);
                    _leftHand.root.localRotation = Quaternion.Euler(0f, 0f, _leftHand.baseLocalZRot + breathRot);
                }
                if (_rightHand != null && _rightHand.root != null)
                {
                    _rightHand.root.localPosition = _rightHand.baseLocalPos
                        + new Vector3(0f, breathY * 0.9f, 0f)
                        + _rightHandReachOffset;
                    _rightHand.root.localRotation = Quaternion.Euler(0f, 0f, _rightHand.baseLocalZRot - breathRot);
                }
            }
        }

        public void ResetVisuals()
        {
            StopAllCoroutines();
            _activeSequence = null;

            _isAnimating = false;
            _camZoomTarget = 0f;
            _camZoomOffset = 0f;
            _shakeAmplitude = 0f;
            _rightHandReachOffset = Vector3.zero;
            _guillotineTargetIntensity = GuillotineIdleIntensity;
            _leverBaseAngle = LeverIdleAngle;
            _leverCurrentAngle = LeverIdleAngle;
            _leverDragFactor = 1f;

            if (_leverPivot != null)
            {
                _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            }
            if (_guillotineBlade != null)
            {
                _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);
            }
            if (_drums != null)
            {
                for (int i = 0; i < _drums.Length; i++)
                {
                    _drums[i].angleDeg = 0f;
                    _drums[i].isHeld = false;
                    _drums[i].pivot.localRotation = Quaternion.identity;
                }
            }
            if (_clamps != null)
            {
                for (int i = 0; i < _clamps.Length; i++)
                {
                    _clamps[i].targetAngle = -18f;
                    _clamps[i].currentAngle = -18f;
                    if (_clamps[i].basePipRenderer != null) _clamps[i].basePipRenderer.sharedMaterial = _pipOffMat;
                    if (_clamps[i].marqueePipRenderer != null) _clamps[i].marqueePipRenderer.sharedMaterial = _pipOffMat;
                }
            }

            ClearAllHighlights();
            ApplyGridImmediateInternal(TitlePreviewGrid);
            _hasShownPullGrid = false;
        }

        public void ShowGridImmediate(SliceSnapshot snapshot)
        {
            if (!_rigBuilt || snapshot == null)
            {
                return;
            }

            StopAllCoroutines();
            _activeSequence = null;
            _isAnimating = false;
            _camZoomTarget = 0f;
            _rightHandReachOffset = Vector3.zero;
            ClearAllHighlights();

            if (snapshot.LastPull != null)
            {
                ApplyGridImmediateInternal(snapshot.LastPull.ToFlatGridCopy());
                _hasShownPullGrid = true;
            }
            else if (!_hasShownPullGrid)
            {
                ApplyGridImmediateInternal(TitlePreviewGrid);
            }

            if (_drums != null)
            {
                for (int col = 0; col < _drums.Length; col++)
                {
                    _drums[col].angleDeg = 0f;
                    _drums[col].pivot.localRotation = Quaternion.identity;
                }
            }

            UpdateFromSnapshot(snapshot);
        }

        public void UpdateFromSnapshot(SliceSnapshot snapshot)
        {
            if (!_rigBuilt || snapshot == null)
            {
                return;
            }

            HandPenaltyState penalties = snapshot.HandPenalties;
            _leverDragFactor = penalties != null ? Mathf.Max(1f, penalties.LeverDragFactor) : 1f;
            float penaltyTilt = 0f;
            if (penalties != null)
            {
                if (penalties.RightPenalty == HandPenaltyKind.StiffLever) penaltyTilt = 10f;
                else if (penalties.RightPenalty == HandPenaltyKind.SlipperyHold) penaltyTilt = 15f;
                else if (penalties.RightPenalty == HandPenaltyKind.StickyClamp) penaltyTilt = 20f;
                else if (penalties.RightPenalty == HandPenaltyKind.DeadTrigger) penaltyTilt = 26f;
                else if (penalties.RightPenalty == HandPenaltyKind.Unusable) penaltyTilt = 32f;
            }
            _leverBaseAngle = LeverIdleAngle + penaltyTilt;
            if (!_isAnimating && _leverPivot != null)
            {
                _leverCurrentAngle = _leverBaseAngle;
                _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            }

            bool clampLocked = penalties != null && penalties.ColumnHoldDisabled;
            int heldCount = 0;
            if (snapshot.HeldColumns != null)
            {
                for (int i = 0; i < snapshot.HeldColumns.Count; i++)
                {
                    if (snapshot.HeldColumns[i]) heldCount += 1;
                }
            }

            if (_clamps != null)
            {
                for (int col = 0; col < _clamps.Length; col++)
                {
                    bool held = snapshot.HeldColumns != null
                        && col < snapshot.HeldColumns.Count
                        && snapshot.HeldColumns[col];

                    if (_drums != null && col < _drums.Length)
                    {
                        _drums[col].isHeld = held;
                    }

                    ClampVisual cv = _clamps[col];
                    cv.targetAngle = held ? 24f : -18f;

                    Material pipMat;
                    if (clampLocked)
                    {
                        pipMat = _pipLockedMat;
                    }
                    else if (held)
                    {
                        pipMat = (snapshot.CurrentJamChance >= 0.34f || heldCount >= 3) ? _pipRedMat : _pipAmberMat;
                    }
                    else
                    {
                        pipMat = _pipOffMat;
                    }

                    if (cv.basePipRenderer != null) cv.basePipRenderer.sharedMaterial = pipMat;
                    if (cv.marqueePipRenderer != null) cv.marqueePipRenderer.sharedMaterial = pipMat;
                }
            }

            if (_marqueePressurePip != null)
            {
                if (snapshot.Phase == RunPhase.GuillotineChoice || snapshot.IsOvertime)
                {
                    _marqueePressurePip.sharedMaterial = _pipRedMat;
                }
                else if (snapshot.PityValveBonus > 0)
                {
                    _marqueePressurePip.sharedMaterial = _pipAmberMat;
                }
                else
                {
                    _marqueePressurePip.sharedMaterial = _pipOffMat;
                }
            }

            // Crimson guillotine light flares on choice/overtime/blackout
            bool redAlert = snapshot.Phase == RunPhase.GuillotineChoice
                || snapshot.IsOvertime
                || snapshot.Phase == RunPhase.Overtime
                || snapshot.Phase == RunPhase.GameOver;
            _guillotineTargetIntensity = redAlert ? GuillotineFlareIntensity : GuillotineIdleIntensity;

            UpdateHandDigits(snapshot.Digits);
        }

        public void PlayPullSequence(PullResult result, Action onComplete)
        {
            if (!_rigBuilt)
            {
                if (onComplete != null) onComplete();
                return;
            }
            if (result == null)
            {
                if (onComplete != null) onComplete();
                return;
            }

            StopAllCoroutines();
            _activeSequence = StartCoroutine(PullSequenceRoutine(result, onComplete));
        }

        public void TriggerGuillotineChop(HandSide side, int digitIndex, Action onComplete)
        {
            if (!_rigBuilt)
            {
                if (onComplete != null) onComplete();
                return;
            }

            StopAllCoroutines();
            _activeSequence = StartCoroutine(GuillotineChopRoutine(side, digitIndex, onComplete));
        }

        public bool TryRaycastInteractable(Vector2 screenPos, out int clampCol, out bool hitLever)
        {
            clampCol = -1;
            hitLever = false;

            if (!_rigBuilt)
            {
                return false;
            }

            Camera cam = _targetCamera != null ? _targetCamera : Camera.main;
            if (cam == null)
            {
                return false;
            }

            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 25f);
            float bestDist = float.MaxValue;
            InteractableMarker bestMarker = null;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                InteractableMarker marker = col.GetComponent<InteractableMarker>();
                if (marker == null) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestMarker = marker;
                }
            }

            if (bestMarker == null)
            {
                return false;
            }

            if (bestMarker.kind == InteractableKind.Clamp)
            {
                clampCol = bestMarker.columnIndex;
                return clampCol >= 0 && clampCol < PressConstants.Cols;
            }

            if (bestMarker.kind == InteractableKind.Lever)
            {
                hitLever = true;
                return true;
            }

            return false;
        }

        private IEnumerator PullSequenceRoutine(PullResult result, Action onComplete)
        {
            _isAnimating = true;
            ClearAllHighlights();

            if (result.LeverJammed)
            {
                if (_audio != null) _audio.PlayLeverClunk();
                yield return AnimateLeverThrow(0.55f, 0.20f);
                TriggerShake(0.055f);
                BunkerDitherRendererFeature.RedFlash = Mathf.Max(BunkerDitherRendererFeature.RedFlash, 0.28f);
                yield return AnimateLeverRebound(0.28f);
                _rightHandReachOffset = Vector3.zero;
                _isAnimating = false;
                _activeSequence = null;
                if (onComplete != null) onComplete();
                yield break;
            }

            // Pull lever down with right hand reach
            if (_audio != null) _audio.PlayLeverClunk();
            yield return AnimateLeverThrow(1.0f, 0.16f * Mathf.Min(1.6f, _leverDragFactor));
            TriggerShake(0.025f);

            // Prepare spinning state per column
            bool[] spinning = new bool[PressConstants.Cols];
            float[] stopTimes = new float[PressConstants.Cols];
            float elapsed = 0f;
            float baseStop = 0.34f;
            float stagger = 0.20f;
            bool col5SlowRoll = result.IsCol5NearMiss && !result.IsColHeld(PressConstants.Cols - 1);
            bool slowRollStarted = false;

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                bool held = result.IsColHeld(col);
                spinning[col] = !held;
                _drums[col].isHeld = held;
                _drums[col].lastTickStep = 0;
                stopTimes[col] = baseStop + col * stagger;
                if (col == PressConstants.Cols - 1 && col5SlowRoll)
                {
                    stopTimes[col] += 0.56f;
                }
            }

            // Return lever while cylinders roll
            float leverReturnDuration = 0.32f * Mathf.Min(1.6f, _leverDragFactor);
            float leverStartAngle = _leverCurrentAngle;
            bool allStopped = false;

            while (!allStopped)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                // Smooth lever rebound + right hand returning to bottom-right
                float leverT = Mathf.Clamp01(elapsed / leverReturnDuration);
                float leverEase = Ease.OutBack(leverT);
                _leverCurrentAngle = Mathf.LerpUnclamped(leverStartAngle, _leverBaseAngle, leverEase);
                if (_leverPivot != null)
                {
                    _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
                }
                _rightHandReachOffset = Vector3.Lerp(new Vector3(0.06f, 0.05f, 0.02f), Vector3.zero, Ease.OutCubic(leverT));

                // Trigger Col 5 near-miss slow-roll once Col 4 (index 3) has stopped
                if (col5SlowRoll && !slowRollStarted && !spinning[3])
                {
                    slowRollStarted = true;
                    _camZoomTarget = 0.36f;
                    if (_audio != null) _audio.PlayNearMissSlowRoll();
                }

                allStopped = true;
                for (int col = 0; col < PressConstants.Cols; col++)
                {
                    if (!spinning[col])
                    {
                        continue;
                    }

                    if (elapsed >= stopTimes[col])
                    {
                        spinning[col] = false;
                        ApplyColumnFinalGlyphs(col, result);
                        _drums[col].angleDeg = 0f;
                        StartCoroutine(DrumStopDetentRoutine(col));
                        TriggerShake(col == 4 && col5SlowRoll ? 0.048f : 0.020f);
                        if (_audio != null) _audio.PlayReelStop(col);
                        continue;
                    }

                    allStopped = false;
                    float speed = 720f;
                    if (col == PressConstants.Cols - 1 && slowRollStarted)
                    {
                        speed *= PressConstants.Col5NearMissSlowRollThreshold;
                    }

                    _drums[col].angleDeg -= speed * dt;
                    _drums[col].pivot.localRotation = Quaternion.Euler(_drums[col].angleDeg, 0f, 0f);

                    int tickStep = Mathf.FloorToInt(Mathf.Abs(_drums[col].angleDeg) / SlotAngleDeg);
                    if (tickStep > _drums[col].lastTickStep)
                    {
                        _drums[col].lastTickStep = tickStep;
                        CycleRandomDrumSlot(col, tickStep % DrumSlots);
                        if (_audio != null && (col == 0 || !spinning[col - 1] || (tickStep & 1) == 0))
                        {
                            _audio.PlayReelTick(col);
                        }
                    }
                }

                yield return null;
            }

            // Copy final grid record
            GlyphId[] finalFlat = result.ToFlatGridCopy();
            Array.Copy(finalFlat, _lastDisplayedGrid, PressConstants.CellCount);
            _hasShownPullGrid = true;
            _camZoomTarget = 0f;
            _rightHandReachOffset = Vector3.zero;
            if (_leverPivot != null)
            {
                _leverCurrentAngle = _leverBaseAngle;
                _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            }

            // Censor Blackout flash
            if (result.TriggeredBlackout && !result.BlackoutBypassed)
            {
                if (_audio != null) _audio.PlayRedactedBlackout();
                BunkerDitherRendererFeature.RedFlash = 0.85f;
                _guillotineTargetIntensity = GuillotineFlareIntensity;
                TriggerShake(0.085f);
                HighlightGlyphCells(finalFlat, GlyphId.RedactedBar, true);
                yield return new WaitForSeconds(0.62f);
                ClearAllHighlights();
            }

            // Accelerating rising-pitch pattern tally cascade
            if (result.PatternHits != null && result.PatternHits.Count > 0)
            {
                yield return new WaitForSeconds(0.10f);
                for (int i = 0; i < result.PatternHits.Count; i++)
                {
                    PatternHit hit = result.PatternHits[i];
                    ClearAllHighlights();
                    ShowPatternHitFrames(hit, false);
                    if (_audio != null) _audio.PlayPatternChime(i);
                    TriggerShake(0.016f + Mathf.Min(0.025f, i * 0.004f));

                    float stepDuration = Mathf.Max(0.11f, 0.34f - i * 0.045f);
                    yield return StartCoroutine(PunchHitCellsRoutine(hit.Cells, stepDuration));
                }

                yield return new WaitForSeconds(0.24f);
                ClearAllHighlights();
            }
            else
            {
                yield return new WaitForSeconds(0.12f);
            }

            _isAnimating = false;
            _activeSequence = null;
            if (onComplete != null) onComplete();
        }

        private IEnumerator DrumStopDetentRoutine(int col)
        {
            DrumVisual dv = _drums[col];
            float t = 0f;
            float duration = 0.14f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / duration);
                float angle = -8.5f * (1f - Ease.OutBack(p));
                dv.pivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
                yield return null;
            }
            dv.pivot.localRotation = Quaternion.identity;
        }

        private IEnumerator PunchHitCellsRoutine(IReadOnlyList<GridCoord> cells, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / duration);
                float scale = 1f + 0.24f * Ease.Pulse(p, 0.7f);
                if (cells != null)
                {
                    for (int i = 0; i < cells.Count; i++)
                    {
                        GridCoord c = cells[i];
                        if (c.Col >= 0 && c.Col < PressConstants.Cols && c.Row >= 0 && c.Row < PressConstants.Rows)
                        {
                            GameObject frame = _highlightFrames[c.Col, c.Row];
                            if (frame != null)
                            {
                                frame.transform.localScale = Vector3.one * scale;
                            }
                            int slot = RowToSlot(c.Row);
                            MeshRenderer mr = _drums[c.Col].faceRenderers[slot];
                            if (mr != null)
                            {
                                mr.transform.localScale = Vector3.one * (1f + 0.16f * Ease.OutBack(Mathf.Clamp01(p * 1.8f)) * (1f - p));
                            }
                        }
                    }
                }
                yield return null;
            }

            if (cells != null)
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    GridCoord c = cells[i];
                    if (c.Col >= 0 && c.Col < PressConstants.Cols && c.Row >= 0 && c.Row < PressConstants.Rows)
                    {
                        GameObject frame = _highlightFrames[c.Col, c.Row];
                        if (frame != null) frame.transform.localScale = Vector3.one;
                        MeshRenderer mr = _drums[c.Col].faceRenderers[RowToSlot(c.Row)];
                        if (mr != null) mr.transform.localScale = Vector3.one;
                    }
                }
            }
        }

        private IEnumerator AnimateLeverThrow(float fraction, float duration)
        {
            float startAngle = _leverCurrentAngle;
            float endAngle = Mathf.Lerp(_leverBaseAngle, LeverPullAngle, fraction);
            Vector3 startReach = _rightHandReachOffset;
            Vector3 endReach = new Vector3(0.06f * fraction, 0.05f * fraction, 0.02f * fraction);

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Ease.OutQuad(Mathf.Clamp01(t / duration));
                _leverCurrentAngle = Mathf.Lerp(startAngle, endAngle, p);
                if (_leverPivot != null)
                {
                    _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
                }
                _rightHandReachOffset = Vector3.Lerp(startReach, endReach, p);
                yield return null;
            }
        }

        private IEnumerator AnimateLeverRebound(float duration)
        {
            float startAngle = _leverCurrentAngle;
            Vector3 startReach = _rightHandReachOffset;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Ease.OutBack(Mathf.Clamp01(t / duration));
                _leverCurrentAngle = Mathf.LerpUnclamped(startAngle, _leverBaseAngle, p);
                if (_leverPivot != null)
                {
                    _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
                }
                _rightHandReachOffset = Vector3.Lerp(startReach, Vector3.zero, Ease.OutCubic(Mathf.Clamp01(t / duration)));
                yield return null;
            }
            _leverCurrentAngle = _leverBaseAngle;
            if (_leverPivot != null)
            {
                _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            }
            _rightHandReachOffset = Vector3.zero;
        }

        private IEnumerator GuillotineChopRoutine(HandSide side, int digitIndex, Action onComplete)
        {
            _isAnimating = true;
            _guillotineTargetIntensity = GuillotineFlareIntensity;
            if (_audio != null) _audio.PlayGuillotineShingThunk();

            // Suspense tremble before release
            float t = 0f;
            while (t < 0.24f)
            {
                t += Time.deltaTime;
                if (_guillotineBlade != null)
                {
                    float jitterX = Mathf.Sin(t * 95f) * 0.012f;
                    _guillotineBlade.localPosition = new Vector3(jitterX, BladeIdleY + 0.05f * (t / 0.24f), 0f);
                }
                yield return null;
            }

            // Swift steel drop
            t = 0f;
            while (t < 0.14f)
            {
                t += Time.deltaTime;
                float p = Ease.InQuad(Mathf.Clamp01(t / 0.14f));
                if (_guillotineBlade != null)
                {
                    _guillotineBlade.localPosition = new Vector3(0f, Mathf.Lerp(BladeIdleY, BladeDropY, p), 0f);
                }
                yield return null;
            }

            // Impact: crimson RedFlash + heavy jolt + swap target digit to bandaged stub immediately
            BunkerDitherRendererFeature.RedFlash = 0.92f;
            TriggerShake(0.11f);
            SetSingleDigitVisual(side, digitIndex, DigitStatus.BandagedStub);

            yield return new WaitForSeconds(0.28f);

            // Hoist blade back up smoothly
            t = 0f;
            while (t < 0.44f)
            {
                t += Time.deltaTime;
                float p = Ease.OutCubic(Mathf.Clamp01(t / 0.44f));
                if (_guillotineBlade != null)
                {
                    _guillotineBlade.localPosition = new Vector3(0f, Mathf.Lerp(BladeDropY, BladeIdleY, p), 0f);
                }
                yield return null;
            }

            if (_guillotineBlade != null)
            {
                _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);
            }

            _isAnimating = false;
            _activeSequence = null;
            if (onComplete != null) onComplete();
        }

        private void TriggerShake(float amplitude)
        {
            if (amplitude > _shakeAmplitude)
            {
                _shakeAmplitude = amplitude;
            }
        }

        private void ApplyGridImmediateInternal(GlyphId[] flatGrid)
        {
            if (_drums == null || flatGrid == null || flatGrid.Length != PressConstants.CellCount)
            {
                return;
            }

            Array.Copy(flatGrid, _lastDisplayedGrid, PressConstants.CellCount);
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    GlyphId gid = flatGrid[col * PressConstants.Rows + row];
                    int slot = RowToSlot(row);
                    SetDrumSlotGlyph(col, slot, gid);
                }
                for (int s = 2; s <= 10; s++)
                {
                    GlyphId filler = StarterCatalog.Glyphs[(col * 3 + s) % (StarterCatalog.Glyphs.Count - 1)].Id;
                    SetDrumSlotGlyph(col, s, filler);
                }
            }
        }

        private void ApplyColumnFinalGlyphs(int col, PullResult result)
        {
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                GlyphId gid = result.GetCell(col, row);
                SetDrumSlotGlyph(col, RowToSlot(row), gid);
            }
        }

        private void CycleRandomDrumSlot(int col, int slot)
        {
            unchecked
            {
                _visualRng = _visualRng * 1664525u + 1013904223u;
                int count = StarterCatalog.Glyphs.Count;
                int idx = (int)((_visualRng >> 16) % (uint)count);
                SetDrumSlotGlyph(col, slot, StarterCatalog.Glyphs[idx].Id);
            }
        }

        private void SetDrumSlotGlyph(int col, int slot, GlyphId gid)
        {
            if (_drums == null || col < 0 || col >= _drums.Length) return;
            MeshRenderer mr = _drums[col].faceRenderers[slot];
            if (mr == null) return;
            GlyphDef def = StarterCatalog.GetGlyph(gid);
            mr.sharedMaterial = _textures.GetGlyphMaterial(def.Key);
        }

        private static int RowToSlot(int row)
        {
            // Slot 1 (+30 deg) = top row 0; Slot 0 (0 deg) = middle row 1; Slot 11 (-30 deg) = bottom row 2.
            if (row == 0) return 1;
            if (row == 1) return 0;
            return 11;
        }

        private void ShowPatternHitFrames(PatternHit hit, bool useRed)
        {
            if (hit == null || hit.Cells == null) return;
            Material mat = useRed ? _frameRedMat : _frameAmberMat;
            for (int i = 0; i < hit.Cells.Count; i++)
            {
                GridCoord c = hit.Cells[i];
                if (c.Col >= 0 && c.Col < PressConstants.Cols && c.Row >= 0 && c.Row < PressConstants.Rows)
                {
                    SetCellFrameActive(c.Col, c.Row, true, mat);
                }
            }
        }

        private void HighlightGlyphCells(GlyphId[] flatGrid, GlyphId target, bool useRed)
        {
            Material mat = useRed ? _frameRedMat : _frameAmberMat;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    if (flatGrid[col * PressConstants.Rows + row] == target)
                    {
                        SetCellFrameActive(col, row, true, mat);
                    }
                }
            }
        }

        private void SetCellFrameActive(int col, int row, bool active, Material mat)
        {
            if (_highlightFrames == null) return;
            GameObject go = _highlightFrames[col, row];
            if (go == null) return;
            go.SetActive(active);
            if (active && mat != null && _highlightFrameRenderers != null)
            {
                MeshRenderer[] bars = _highlightFrameRenderers[col, row];
                for (int i = 0; i < bars.Length; i++)
                {
                    if (bars[i] != null) bars[i].sharedMaterial = mat;
                }
            }
        }

        private void ClearAllHighlights()
        {
            if (_highlightFrames == null) return;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    GameObject go = _highlightFrames[col, row];
                    if (go != null)
                    {
                        go.SetActive(false);
                        go.transform.localScale = Vector3.one;
                    }
                    if (_drums != null && _drums[col] != null)
                    {
                        MeshRenderer mr = _drums[col].faceRenderers[RowToSlot(row)];
                        if (mr != null) mr.transform.localScale = Vector3.one;
                    }
                }
            }
        }

        private void UpdateHandDigits(IReadOnlyList<DigitState> digits)
        {
            if (digits == null) return;
            for (int i = 0; i < digits.Count; i++)
            {
                DigitState d = digits[i];
                SetSingleDigitVisual(d.Side, d.Index, d.Status);
            }
        }

        private void SetSingleDigitVisual(HandSide side, int digitIndex, DigitStatus status)
        {
            HandVisual hand = side == HandSide.Left ? _leftHand : _rightHand;
            if (hand == null || hand.digitRenderers == null) return;
            if (digitIndex < 0 || digitIndex >= hand.digitRenderers.Length) return;
            MeshRenderer mr = hand.digitRenderers[digitIndex];
            if (mr == null) return;

            if (status == DigitStatus.BandagedStub) mr.sharedMaterial = _bandagedStubMat;
            else if (status == DigitStatus.BrassSplint) mr.sharedMaterial = _brassSplintMat;
            else mr.sharedMaterial = _intactDigitMat;
        }

        private void CreateAuxiliaryMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            _pipOffMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipOff", DeadpressPalette.CharcoalIron, DeadpressPalette.BunkerVoid, 0f, 0.25f, 0.35f);
            _pipAmberMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipAmber", DeadpressPalette.TungstenAmber, DeadpressPalette.TungstenAmber, 1.50f, 0.2f, 0.65f);
            _pipRedMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipRed", DeadpressPalette.CensorRed, DeadpressPalette.CensorRed, 1.65f, 0.2f, 0.65f);
            _pipLockedMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipLocked", DeadpressPalette.BloodInk, DeadpressPalette.BloodInk, 0.55f, 0.1f, 0.3f);
            _bulbEmissiveMat = CreateSolidEmissiveMaterial(litShader, "MAT_LampBulb", DeadpressPalette.LampHot, DeadpressPalette.LampHot, 3.2f, 0f, 0.9f);
            _frameAmberMat = CreateSolidEmissiveMaterial(litShader, "MAT_FrameAmber", DeadpressPalette.TungstenAmber, DeadpressPalette.TungstenAmber, 1.35f, 0.35f, 0.55f);
            _frameRedMat = CreateSolidEmissiveMaterial(litShader, "MAT_FrameRed", DeadpressPalette.CensorRed, DeadpressPalette.CensorRed, 1.80f, 0.25f, 0.55f);
            _windowBackdropMat = CreateSolidEmissiveMaterial(litShader, "MAT_WindowVoid", DeadpressPalette.BunkerVoid, DeadpressPalette.BunkerVoid, 0f, 0.05f, 0.1f);

            _moltenInstanceMat = new Material(_textures.MoltenLeadEmissiveMaterial);
            _moltenInstanceMat.name = "MAT_MoltenLead_Instance";
            _ownedMaterials.Add(_moltenInstanceMat);

            _leftPalmMat = CreateAlphaClipLitMaterial(litShader, "MAT_FG_LeftPalm", _textures.LeftPalmSprite.texture);
            _rightPalmMat = CreateAlphaClipLitMaterial(litShader, "MAT_FG_RightPalm", _textures.RightPalmSprite.texture);
            _intactDigitMat = CreateAlphaClipLitMaterial(litShader, "MAT_FG_IntactDigit", _textures.IntactDigitSprite.texture);
            _bandagedStubMat = CreateAlphaClipLitMaterial(litShader, "MAT_FG_BandagedStub", _textures.BandagedStubSprite.texture);
            _brassSplintMat = CreateAlphaClipLitMaterial(litShader, "MAT_FG_BrassSplint", _textures.BrassSplintSprite.texture);
        }

        private Material CreateSolidEmissiveMaterial(
            Shader shader,
            string matName,
            Color baseColor,
            Color emissionColor,
            float emissionIntensity,
            float metallic,
            float smoothness)
        {
            Material mat = new Material(shader);
            mat.name = matName;
            mat.SetColor(PropBaseColor, baseColor);
            mat.SetFloat(PropMetallic, metallic);
            mat.SetFloat(PropSmoothness, smoothness);
            if (emissionIntensity > 0f)
            {
                Color em = emissionColor * emissionIntensity;
                em.a = 1f;
                mat.SetColor(PropEmissionColor, em);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            _ownedMaterials.Add(mat);
            return mat;
        }

        private Material CreateAlphaClipLitMaterial(Shader shader, string matName, Texture2D tex)
        {
            Material mat = new Material(shader);
            mat.name = matName;
            mat.SetColor(PropBaseColor, Color.white);
            mat.SetTexture(PropBaseMap, tex);
            mat.SetFloat(PropMetallic, 0.08f);
            mat.SetFloat(PropSmoothness, 0.16f);
            mat.SetFloat(PropSurface, 0f);
            mat.SetFloat(PropAlphaClip, 1f);
            mat.SetFloat(PropCutoff, 0.35f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            _ownedMaterials.Add(mat);
            return mat;
        }

        private void ConfigureChiaroscuroLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.024f, 0.022f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = DeadpressPalette.BunkerVoid;
            RenderSettings.fogDensity = 0.085f;

            // Main overhead warm tungsten Spot Light
            GameObject spotGo = new GameObject("TungstenMainSpot");
            spotGo.transform.SetParent(_rigRoot, false);
            spotGo.transform.position = new Vector3(0f, 3.10f, -0.85f);
            spotGo.transform.LookAt(new Vector3(0f, 1.00f, 0.42f));
            _mainSpotLight = spotGo.AddComponent<Light>();
            _mainSpotLight.type = LightType.Spot;
            _mainSpotLight.color = Color.Lerp(DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.45f);
            _mainSpotLight.intensity = 28f;
            _mainSpotLight.range = 10.5f;
            _mainSpotLight.spotAngle = 92f;
            _mainSpotLight.innerSpotAngle = 48f;
            _mainSpotLight.shadows = LightShadows.Soft;
            _mainSpotLight.shadowStrength = 0.88f;
            _mainSpotLight.shadowBias = 0.04f;
            _mainSpotLight.shadowNormalBias = 0.38f;

            // Faint brass back rim light (zero background washout)
            GameObject rimGo = new GameObject("BrassBackRimSpot");
            rimGo.transform.SetParent(_rigRoot, false);
            rimGo.transform.position = new Vector3(0.95f, 3.15f, 2.75f);
            rimGo.transform.LookAt(new Vector3(0f, 1.15f, 0.55f));
            _rimSpotLight = rimGo.AddComponent<Light>();
            _rimSpotLight.type = LightType.Spot;
            _rimSpotLight.color = DeadpressPalette.TarnishedBrass;
            _rimSpotLight.intensity = 9.0f;
            _rimSpotLight.range = 8.5f;
            _rimSpotLight.spotAngle = 76f;
            _rimSpotLight.shadows = LightShadows.None;

            // Crimson GuillotineLight (flares on choice/blackout/overtime)
            GameObject guillGo = new GameObject("GuillotineLight");
            guillGo.transform.SetParent(_rigRoot, false);
            guillGo.transform.position = new Vector3(-1.86f, 1.44f, -0.25f);
            _guillotineLight = guillGo.AddComponent<Light>();
            _guillotineLight.type = LightType.Point;
            _guillotineLight.color = DeadpressPalette.CensorRed;
            _guillotineLight.intensity = GuillotineIdleIntensity;
            _guillotineLight.range = 4.8f;
            _guillotineLight.shadows = LightShadows.None;

            // Warm ember Point Light over molten lead crucible
            GameObject moltenGo = new GameObject("MoltenEmberLight");
            moltenGo.transform.SetParent(_rigRoot, false);
            moltenGo.transform.position = new Vector3(2.24f, 0.78f, 0.80f);
            _moltenPointLight = moltenGo.AddComponent<Light>();
            _moltenPointLight.type = LightType.Point;
            _moltenPointLight.color = DeadpressPalette.TungstenAmber;
            _moltenPointLight.intensity = 5.4f;
            _moltenPointLight.range = 3.8f;
            _moltenPointLight.shadows = LightShadows.None;

            // Center-front press fill so all 5 columns read evenly warm newsprint without clipping Row 0
            GameObject bayGo = new GameObject("PressBayGlyphFill");
            bayGo.transform.SetParent(_rigRoot, false);
            bayGo.transform.position = new Vector3(0f, 1.04f, -1.10f);
            _bayFillLight = bayGo.AddComponent<Light>();
            _bayFillLight.type = LightType.Point;
            _bayFillLight.color = DeadpressPalette.AgedNewsprint;
            _bayFillLight.intensity = 4.0f;
            _bayFillLight.range = 4.0f;
            _bayFillLight.shadows = LightShadows.None;

            // Warm upward desk-bounce Spot Light aimed at Row 2 (bottom drum faces)
            GameObject bounceGo = new GameObject("DeskBounceSpot");
            bounceGo.transform.SetParent(_rigRoot, false);
            bounceGo.transform.position = new Vector3(0f, 0.42f, -1.35f);
            bounceGo.transform.LookAt(new Vector3(0f, 0.92f, 0.40f));
            _deskBounceLight = bounceGo.AddComponent<Light>();
            _deskBounceLight.type = LightType.Spot;
            _deskBounceLight.color = DeadpressPalette.TungstenAmber;
            _deskBounceLight.intensity = 12.5f;
            _deskBounceLight.range = 4.4f;
            _deskBounceLight.spotAngle = 104f;
            _deskBounceLight.innerSpotAngle = 58f;
            _deskBounceLight.shadows = LightShadows.None;

            // Subtle brass graze light revealing throw-arm lever shaft and grip
            GameObject leverGo = new GameObject("LeverGrazeLight");
            leverGo.transform.SetParent(_rigRoot, false);
            leverGo.transform.position = new Vector3(2.08f, 1.85f, -0.62f);
            _leverGrazeLight = leverGo.AddComponent<Light>();
            _leverGrazeLight.type = LightType.Point;
            _leverGrazeLight.color = DeadpressPalette.TarnishedBrass;
            _leverGrazeLight.intensity = 4.2f;
            _leverGrazeLight.range = 3.2f;
            _leverGrazeLight.shadows = LightShadows.None;

            // Short-range graze light strictly in front of foreground hands (z < -3.18 so N dot L > 0)
            GameObject handLightGo = new GameObject("HandGrazeLight");
            handLightGo.transform.SetParent(_rigRoot, false);
            handLightGo.transform.position = new Vector3(0f, 2.08f, -3.52f);
            _handGrazeLight = handLightGo.AddComponent<Light>();
            _handGrazeLight.type = LightType.Point;
            _handGrazeLight.color = DeadpressPalette.TungstenAmber;
            _handGrazeLight.intensity = 2.8f;
            _handGrazeLight.range = 2.1f;
            _handGrazeLight.shadows = LightShadows.None;
        }

        private void BuildDeskAndWalls()
        {
            Transform env = NewGroup("Environment", _rigRoot);

            // Stained oak tabletop slab (top surface Y = 0)
            AddBox("OakDeskTop", env, new Vector3(0f, -0.14f, 0.55f), new Vector3(8.6f, 0.28f, 4.8f), _textures.StainedOakMaterial);
            AddBox("DeskBrassEdge", env, new Vector3(0f, -0.05f, -1.86f), new Vector3(8.6f, 0.08f, 0.08f), _textures.DarkBrassMaterial);
            AddBox("DeskApron", env, new Vector3(0f, -0.55f, -1.55f), new Vector3(7.6f, 0.65f, 0.25f), _textures.CharcoalIronMaterial);
            AddBox("DeskLegLeft", env, new Vector3(-3.6f, -1.1f, -1.4f), new Vector3(0.32f, 1.8f, 0.32f), _textures.PittedIronMaterial);
            AddBox("DeskLegRight", env, new Vector3(3.6f, -1.1f, -1.4f), new Vector3(0.32f, 1.8f, 0.32f), _textures.PittedIronMaterial);

            // Pitted iron rear and side bunker walls + ceiling
            AddBox("RearWall", env, new Vector3(0f, 2.65f, 3.25f), new Vector3(10.0f, 6.4f, 0.36f), _textures.PittedIronMaterial);
            AddBox("LeftWall", env, new Vector3(-4.65f, 2.65f, 0.80f), new Vector3(0.36f, 6.4f, 6.2f), _textures.PittedIronMaterial);
            AddBox("RightWall", env, new Vector3(4.65f, 2.65f, 0.80f), new Vector3(0.36f, 6.4f, 6.2f), _textures.PittedIronMaterial);
            AddBox("CeilingSlab", env, new Vector3(0f, 4.95f, 1.0f), new Vector3(10.0f, 0.35f, 6.2f), _textures.CharcoalIronMaterial);

            // Structural steel wall ribs
            float[] ribXs = { -3.4f, -1.7f, 0f, 1.7f, 3.4f };
            for (int i = 0; i < ribXs.Length; i++)
            {
                AddBox("WallRib_" + i, env, new Vector3(ribXs[i], 2.5f, 2.98f), new Vector3(0.22f, 5.8f, 0.24f), _textures.CharcoalIronMaterial);
            }
            AddBox("WallCrossBeamLow", env, new Vector3(0f, 1.05f, 2.96f), new Vector3(9.2f, 0.16f, 0.20f), _textures.CharcoalIronMaterial);
            AddBox("WallCrossBeamHigh", env, new Vector3(0f, 2.82f, 2.96f), new Vector3(9.2f, 0.18f, 0.22f), _textures.CharcoalIronMaterial);

            // Brass electrical conduits along rear wall
            AddCylinder("ConduitVertLeft", env, new Vector3(-2.65f, 2.4f, 2.88f), new Vector3(0f, 0f, 0f), 0.045f, 5.2f, _textures.DarkBrassMaterial);
            AddCylinder("ConduitVertRight", env, new Vector3(2.65f, 2.4f, 2.88f), new Vector3(0f, 0f, 0f), 0.045f, 5.2f, _textures.DarkBrassMaterial);
            AddCylinder("ConduitHoriz", env, new Vector3(0f, 2.52f, 2.86f), new Vector3(0f, 0f, 90f), 0.052f, 5.5f, _textures.TarnishedBrassMaterial);
            AddBox("ConduitJunctionL", env, new Vector3(-2.65f, 2.52f, 2.84f), new Vector3(0.22f, 0.22f, 0.16f), _textures.CharcoalIronMaterial);
            AddBox("ConduitJunctionR", env, new Vector3(2.65f, 2.52f, 2.84f), new Vector3(0.22f, 0.22f, 0.16f), _textures.CharcoalIronMaterial);
        }

        private void BuildOverheadLamp()
        {
            Transform lamp = NewGroup("OverheadLamp", _rigRoot);
            lamp.localPosition = new Vector3(0f, 2.74f, 0.32f);

            AddCylinder("LampStem", lamp, new Vector3(0f, 1.35f, 0f), Vector3.zero, 0.032f, 2.4f, _textures.CharcoalIronMaterial);
            AddCylinder("LampSocket", lamp, new Vector3(0f, 0.22f, 0f), Vector3.zero, 0.11f, 0.22f, _textures.DarkBrassMaterial);

            // Hollow conical enamel lamp shade
            Mesh shadeMesh = CreateHollowFrustumMesh(0.14f, 0.54f, 0.32f, 20);
            AddMeshObject("LampShade", lamp, new Vector3(0f, -0.02f, 0f), Vector3.zero, shadeMesh, _textures.CharcoalIronMaterial);

            // Rim ring accent
            Mesh rimMesh = CreateFrustumMesh(0.55f, 0.55f, 0.03f, 20, false);
            AddMeshObject("LampBrassRim", lamp, new Vector3(0f, -0.18f, 0f), Vector3.zero, rimMesh, _textures.TarnishedBrassMaterial);

            // Emissive tungsten bulb peeking beneath rim
            Mesh bulbMesh = CreateFrustumMesh(0.085f, 0.045f, 0.14f, 12, true);
            AddMeshObject("LampBulb", lamp, new Vector3(0f, -0.10f, 0f), Vector3.zero, bulbMesh, _bulbEmissiveMat);
        }

        private void BuildPressChassis()
        {
            Transform press = NewGroup("LinotypeChassis", _rigRoot);

            // Heavy plinth base resting firmly on Y = 0
            AddBox("PlinthBase", press, new Vector3(0f, 0.18f, 0.90f), new Vector3(3.62f, 0.36f, 1.92f), _textures.CharcoalIronMaterial);
            AddBox("PlinthBrassTrim", press, new Vector3(0f, 0.38f, 0.10f), new Vector3(3.48f, 0.06f, 0.36f), _textures.TarnishedBrassMaterial);

            // Recessed dark backplate behind drums
            AddBox("DrumBayBack", press, new Vector3(0f, 1.25f, 1.66f), new Vector3(3.04f, 1.66f, 0.16f), _windowBackdropMat);
            AddBox("RearHousing", press, new Vector3(0f, 1.28f, 1.92f), new Vector3(3.46f, 1.94f, 0.42f), _textures.PittedIronMaterial);

            // Thick left & right structural cheeks (slightly trimmer so lever and guillotine frame tightly)
            AddBox("CheekLeft", press, new Vector3(-1.54f, 1.28f, 0.96f), new Vector3(0.20f, 1.94f, 1.60f), _textures.PittedIronMaterial);
            AddBox("CheekRight", press, new Vector3(1.54f, 1.28f, 0.96f), new Vector3(0.20f, 1.94f, 1.60f), _textures.PittedIronMaterial);

            // Riveted brass front bezel framing exact 3x5 ink window with zero peeking slot slivers
            AddBox("BezelLeft", press, new Vector3(-1.44f, 1.25f, 0.21f), new Vector3(0.14f, 1.54f, 0.14f), _textures.TarnishedBrassMaterial);
            AddBox("BezelRight", press, new Vector3(1.44f, 1.25f, 0.21f), new Vector3(0.14f, 1.54f, 0.14f), _textures.TarnishedBrassMaterial);
            AddBox("BezelTop", press, new Vector3(0f, 1.925f, 0.21f), new Vector3(3.02f, 0.18f, 0.16f), _textures.TarnishedBrassMaterial);
            AddBox("BezelBottom", press, new Vector3(0f, 0.575f, 0.21f), new Vector3(3.02f, 0.18f, 0.16f), _textures.TarnishedBrassMaterial);

            // Thin vertical brass dividers between the 5 cylinders
            for (int d = 0; d < PressConstants.Cols - 1; d++)
            {
                float divX = -0.825f + d * ColSpacing;
                AddBox("BezelDivider_" + d, press, new Vector3(divX, 1.25f, 0.23f), new Vector3(0.036f, 1.38f, 0.08f), _textures.DarkBrassMaterial);
            }

            // Corner brass rivets on front bezel
            float[] rx = { -1.46f, 1.46f };
            float[] ry = { 0.54f, 1.00f, 1.50f, 1.96f };
            for (int ix = 0; ix < rx.Length; ix++)
            {
                for (int iy = 0; iy < ry.Length; iy++)
                {
                    AddCylinder("Rivet_" + ix + "_" + iy, press, new Vector3(rx[ix], ry[iy], 0.14f), new Vector3(90f, 0f, 0f), 0.028f, 0.04f, _textures.DarkBrassMaterial);
                }
            }

            // Sloped cast-iron hood
            AddBox("HoodCrown", press, new Vector3(0f, 2.28f, 1.06f), new Vector3(3.54f, 0.34f, 1.58f), _textures.CharcoalIronMaterial);
            AddBox("HoodTrimTop", press, new Vector3(0f, 2.46f, 0.96f), new Vector3(3.40f, 0.05f, 1.44f), _textures.DarkBrassMaterial);

            // Top marquee plate carrying clamp jam-heat pips & pressure status lamp
            AddBox("MarqueeFrame", press, new Vector3(0f, 2.22f, 0.22f), new Vector3(3.34f, 0.26f, 0.12f), _textures.TarnishedBrassMaterial);
            AddBox("MarqueeInset", press, new Vector3(0f, 2.22f, 0.16f), new Vector3(3.16f, 0.18f, 0.04f), _textures.CharcoalIronMaterial);
            _marqueePressurePip = AddBox("MarqueePressurePip", press, new Vector3(0f, 2.32f, 0.13f), new Vector3(0.46f, 0.045f, 0.04f), _pipOffMat);
        }

        private void BuildCylindersAndFrames()
        {
            Transform drumsGroup = NewGroup("Cylinders", _rigRoot);
            _drums = new DrumVisual[PressConstants.Cols];
            _highlightFrames = new GameObject[PressConstants.Cols, PressConstants.Rows];
            _highlightFrameRenderers = new MeshRenderer[PressConstants.Cols, PressConstants.Rows][];

            Mesh drumBodyMesh = CreateCylinderMesh(DrumRadius - 0.01f, 0.46f, DrumSlots * 2);
            Mesh flangeMesh = CreateCylinderMesh(DrumRadius + 0.025f, 0.028f, DrumSlots * 2);
            Mesh glyphQuadMesh = CreateQuadMesh(0.40f, 0.40f);
            Mesh plateMesh = CreateQuadMesh(0.45f, 0.415f);

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                float colX = -1.10f + col * ColSpacing;
                Transform pivot = NewGroup("DrumPivot_" + col, drumsGroup);
                pivot.localPosition = new Vector3(colX, DrumCenterY, DrumCenterZ);

                // Drum horizontal cylinder rotated so cylinder axis aligns with X
                AddMeshObject("DrumCore_" + col, pivot, Vector3.zero, new Vector3(0f, 0f, 90f), drumBodyMesh, _textures.DarkBrassMaterial);
                AddMeshObject("FlangeL_" + col, pivot, new Vector3(-0.235f, 0f, 0f), new Vector3(0f, 0f, 90f), flangeMesh, _textures.TarnishedBrassMaterial);
                AddMeshObject("FlangeR_" + col, pivot, new Vector3(0.235f, 0f, 0f), new Vector3(0f, 0f, 90f), flangeMesh, _textures.TarnishedBrassMaterial);

                MeshRenderer[] faces = new MeshRenderer[DrumSlots];
                for (int slot = 0; slot < DrumSlots; slot++)
                {
                    float angle = slot * SlotAngleDeg;
                    Quaternion rot = Quaternion.Euler(angle, 0f, 0f);
                    Vector3 backingPos = rot * new Vector3(0f, 0f, -(DrumRadius + 0.002f));
                    Vector3 glyphPos = rot * new Vector3(0f, 0f, -(DrumRadius + 0.014f));

                    GameObject backing = AddMeshGameObject("Plate_" + col + "_" + slot, pivot, backingPos, rot, plateMesh, _textures.CharcoalIronMaterial);
                    backing.layer = 0;

                    GameObject face = AddMeshGameObject("Glyph_" + col + "_" + slot, pivot, glyphPos, rot, glyphQuadMesh, _textures.GetGlyphMaterial(0));
                    faces[slot] = face.GetComponent<MeshRenderer>();
                }

                _drums[col] = new DrumVisual
                {
                    pivot = pivot,
                    faceRenderers = faces,
                    angleDeg = 0f,
                    lastTickStep = 0,
                    isHeld = false
                };

                // Build fixed highlight frame for each visible row (0=top, 1=mid, 2=bottom)
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int slot = RowToSlot(row);
                    float angle = slot * SlotAngleDeg;
                    Quaternion rot = Quaternion.Euler(angle, 0f, 0f);
                    Vector3 framePos = new Vector3(colX, DrumCenterY, DrumCenterZ) + rot * new Vector3(0f, 0f, -(DrumRadius + 0.036f));

                    GameObject frameRoot = new GameObject("HighlightFrame_" + col + "_" + row);
                    frameRoot.transform.SetParent(drumsGroup, false);
                    frameRoot.transform.localPosition = framePos;
                    frameRoot.transform.localRotation = rot;

                    MeshRenderer[] bars = new MeshRenderer[4];
                    bars[0] = AddBox("Top", frameRoot.transform, new Vector3(0f, 0.21f, 0f), new Vector3(0.45f, 0.026f, 0.022f), _frameAmberMat);
                    bars[1] = AddBox("Bottom", frameRoot.transform, new Vector3(0f, -0.21f, 0f), new Vector3(0.45f, 0.026f, 0.022f), _frameAmberMat);
                    bars[2] = AddBox("Left", frameRoot.transform, new Vector3(-0.215f, 0f, 0f), new Vector3(0.026f, 0.44f, 0.022f), _frameAmberMat);
                    bars[3] = AddBox("Right", frameRoot.transform, new Vector3(0.215f, 0f, 0f), new Vector3(0.026f, 0.44f, 0.022f), _frameAmberMat);

                    frameRoot.SetActive(false);
                    _highlightFrames[col, row] = frameRoot;
                    _highlightFrameRenderers[col, row] = bars;
                }
            }
        }

        private void BuildClampSwitches()
        {
            Transform clampGroup = NewGroup("ClampSwitches", _rigRoot);
            _clamps = new ClampVisual[PressConstants.Cols];

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                float colX = -1.10f + col * ColSpacing;
                GameObject housing = new GameObject("Clamp_" + col);
                housing.transform.SetParent(clampGroup, false);
                housing.transform.localPosition = new Vector3(colX, 0.24f, -0.05f);

                // Forgiving collider for mouse/touch click
                BoxCollider bc = housing.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.08f, -0.05f);
                bc.size = new Vector3(0.44f, 0.36f, 0.36f);
                InteractableMarker marker = housing.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.Clamp;
                marker.columnIndex = col;

                AddBox("SlotBase", housing.transform, new Vector3(0f, -0.02f, 0f), new Vector3(0.32f, 0.14f, 0.24f), _textures.PittedIronMaterial);
                AddBox("SlotBezel", housing.transform, new Vector3(0f, 0.05f, -0.02f), new Vector3(0.34f, 0.03f, 0.26f), _textures.DarkBrassMaterial);

                Transform pivot = NewGroup("TogglePivot", housing.transform);
                pivot.localPosition = new Vector3(0f, 0.04f, -0.02f);
                pivot.localRotation = Quaternion.Euler(-18f, 0f, 0f);

                AddBox("LeverStem", pivot, new Vector3(0f, 0.10f, 0f), new Vector3(0.08f, 0.20f, 0.05f), _textures.TarnishedBrassMaterial);
                MeshRenderer cap = AddBox("LeverCap", pivot, new Vector3(0f, 0.20f, 0f), new Vector3(0.18f, 0.07f, 0.09f), _textures.DarkBrassMaterial);

                // Switch base pip indicator
                MeshRenderer basePip = AddBox("BasePip", housing.transform, new Vector3(0f, 0.08f, -0.13f), new Vector3(0.14f, 0.045f, 0.035f), _pipOffMat);

                // Matching top marquee pip indicator
                MeshRenderer marqueePip = AddBox("MarqueePip_" + col, clampGroup, new Vector3(colX, 2.22f, 0.12f), new Vector3(0.24f, 0.085f, 0.04f), _pipOffMat);

                _clamps[col] = new ClampVisual
                {
                    switchPivot = pivot,
                    switchCapRenderer = cap,
                    basePipRenderer = basePip,
                    marqueePipRenderer = marqueePip,
                    currentAngle = -18f,
                    targetAngle = -18f
                };
            }
        }

        private void BuildThrowArmLever()
        {
            Transform leverRoot = NewGroup("ThrowArmLever", _rigRoot);
            leverRoot.localPosition = new Vector3(1.80f, 0.18f, 0.44f);

            // Desk-bolted iron housing
            AddBox("LeverBox", leverRoot, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.48f, 0.58f), _textures.CharcoalIronMaterial);
            AddCylinder("LeverAxle", leverRoot, new Vector3(-0.08f, 0.22f, 0f), new Vector3(0f, 0f, 90f), 0.10f, 0.36f, _textures.TarnishedBrassMaterial);

            _leverPivot = NewGroup("LeverPivot", leverRoot);
            _leverPivot.localPosition = new Vector3(0.08f, 0.22f, 0f);
            _leverPivot.localRotation = Quaternion.Euler(LeverIdleAngle, 0f, 0f);

            // Cast-iron throw arm + brass collar + dark grip handle
            AddCylinder("ArmShaft", _leverPivot, new Vector3(0f, 0.72f, 0f), Vector3.zero, 0.048f, 1.44f, _textures.PittedIronMaterial);
            AddCylinder("ArmCollar", _leverPivot, new Vector3(0f, 1.24f, 0f), Vector3.zero, 0.072f, 0.12f, _textures.TarnishedBrassMaterial);
            AddCylinder("HandleGrip", _leverPivot, new Vector3(-0.14f, 1.44f, 0f), new Vector3(0f, 0f, 90f), 0.078f, 0.34f, _textures.CensorRedMaterial);
            AddCylinder("HandleEndCap", _leverPivot, new Vector3(-0.31f, 1.44f, 0f), new Vector3(0f, 0f, 90f), 0.084f, 0.04f, _textures.TarnishedBrassMaterial);

            // Forgiving clickable collider covering arm and handle
            GameObject hitGo = new GameObject("LeverHitVolume");
            hitGo.transform.SetParent(_leverPivot, false);
            hitGo.transform.localPosition = new Vector3(-0.10f, 0.96f, 0f);
            BoxCollider bc = hitGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.58f, 1.56f, 0.42f);
            InteractableMarker marker = hitGo.AddComponent<InteractableMarker>();
            marker.kind = InteractableKind.Lever;
            marker.columnIndex = -1;
        }

        private void BuildGuillotineProp()
        {
            Transform guill = NewGroup("GuillotineClamp", _rigRoot);
            guill.localPosition = new Vector3(-2.00f, 0f, 0.30f);
            guill.localRotation = Quaternion.Euler(0f, 24f, 0f);

            // Hand-rest chopping block
            AddBox("ChoppingBlock", guill, new Vector3(0f, 0.14f, 0f), new Vector3(0.68f, 0.28f, 0.64f), _textures.StainedOakMaterial);
            AddBox("HandRestPlate", guill, new Vector3(0f, 0.29f, -0.02f), new Vector3(0.60f, 0.04f, 0.50f), _textures.CharcoalIronMaterial);
            AddBox("InkTrough", guill, new Vector3(0f, 0.30f, 0.08f), new Vector3(0.56f, 0.02f, 0.10f), _textures.BloodInkMaterial);

            // Vertical steel guide rails + top crossbar
            AddBox("GuideLeft", guill, new Vector3(-0.34f, 1.12f, 0.04f), new Vector3(0.09f, 2.02f, 0.13f), _textures.PittedIronMaterial);
            AddBox("GuideRight", guill, new Vector3(0.34f, 1.12f, 0.04f), new Vector3(0.09f, 2.02f, 0.13f), _textures.PittedIronMaterial);
            AddBox("CrossbarTop", guill, new Vector3(0f, 2.12f, 0.04f), new Vector3(0.82f, 0.14f, 0.18f), _textures.DarkBrassMaterial);

            // Angled guillotine blade group (animated along local Y)
            _guillotineBlade = NewGroup("BladeAssembly", guill);
            _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);

            Mesh bladeMesh = CreateAngledBladeMesh(0.64f, 0.42f, 0.28f, 0.032f);
            AddMeshObject("SteelBlade", _guillotineBlade, new Vector3(0f, 0f, 0.04f), Vector3.zero, bladeMesh, _textures.GuillotineSteelMaterial);
            AddBox("BladeSpine", _guillotineBlade, new Vector3(0f, 0.20f, 0.04f), new Vector3(0.66f, 0.07f, 0.06f), _textures.DarkBrassMaterial);
            for (int r = 0; r < 4; r++)
            {
                float rx = -0.27f + r * 0.18f;
                AddCylinder("BladeRivet_" + r, _guillotineBlade, new Vector3(rx, 0.20f, 0.0f), new Vector3(90f, 0f, 0f), 0.022f, 0.04f, _textures.TarnishedBrassMaterial);
            }
        }

        private void BuildMoltenCrucible()
        {
            Transform pot = NewGroup("MoltenLeadCrucible", _rigRoot);
            pot.localPosition = new Vector3(2.28f, 0f, 0.92f);

            // Three short cast-iron feet resting on Y = 0
            for (int i = 0; i < 3; i++)
            {
                float ang = (i * 120f + 25f) * Mathf.Deg2Rad;
                Vector3 footPos = new Vector3(Mathf.Cos(ang) * 0.24f, 0.07f, Mathf.Sin(ang) * 0.24f);
                AddBox("Foot_" + i, pot, footPos, new Vector3(0.08f, 0.14f, 0.08f), _textures.CharcoalIronMaterial);
            }

            // Flared cauldron body
            Mesh cauldronMesh = CreateFrustumMesh(0.32f, 0.24f, 0.42f, 18, true);
            AddMeshObject("CauldronBody", pot, new Vector3(0f, 0.31f, 0f), Vector3.zero, cauldronMesh, _textures.PittedIronMaterial);

            // Brass rim collar
            Mesh rimMesh = CreateFrustumMesh(0.34f, 0.34f, 0.055f, 18, false);
            AddMeshObject("CauldronRim", pot, new Vector3(0f, 0.52f, 0f), Vector3.zero, rimMesh, _textures.DarkBrassMaterial);

            // Glowing molten lead pool surface
            Mesh poolMesh = CreateCylinderMesh(0.295f, 0.02f, 18);
            AddMeshObject("MoltenSurface", pot, new Vector3(0f, 0.515f, 0f), Vector3.zero, poolMesh, _moltenInstanceMat);

            // Iron ladle handle resting diagonally across rim
            AddCylinder("LadleHandle", pot, new Vector3(0.22f, 0.62f, -0.04f), new Vector3(0f, 0f, -52f), 0.022f, 0.58f, _textures.CharcoalIronMaterial);
        }

        private void BuildForegroundHands()
        {
            _handsRoot = NewGroup("ForegroundHandsRoot", _rigRoot);
            if (_targetCamera != null)
            {
                _handsRoot.position = _targetCamera.transform.position;
                _handsRoot.rotation = _targetCamera.transform.rotation;
            }

            _leftHand = BuildSingleHand("LeftHand", _handsRoot, true, new Vector3(-0.355f, -0.185f, HandLocalZ), -15f);
            _rightHand = BuildSingleHand("RightHand", _handsRoot, false, new Vector3(0.355f, -0.185f, HandLocalZ), 15f);
        }

        private HandVisual BuildSingleHand(string groupName, Transform parent, bool isLeft, Vector3 localPos, float zRot)
        {
            Transform handRoot = NewGroup(groupName, parent);
            handRoot.localPosition = localPos;
            handRoot.localRotation = Quaternion.Euler(0f, 0f, zRot);

            Mesh palmQuad = CreateQuadMesh(0.20f, 0.20f);
            Mesh digitQuad = CreateQuadMesh(0.062f, 0.105f);

            GameObject palmGo = AddMeshGameObject("Palm", handRoot, Vector3.zero, Quaternion.identity, palmQuad, isLeft ? _leftPalmMat : _rightPalmMat);
            MeshRenderer palmMr = palmGo.GetComponent<MeshRenderer>();

            // Digit indices 0..4: Thumb, Index, Middle, Ring, Pinky
            float sign = isLeft ? 1f : -1f;
            Vector3[] digitOffsets =
            {
                new Vector3(0.066f * sign, 0.011f, -0.008f),
                new Vector3(0.042f * sign, 0.066f, -0.006f),
                new Vector3(0.013f * sign, 0.072f, -0.004f),
                new Vector3(-0.016f * sign, 0.068f, -0.006f),
                new Vector3(-0.044f * sign, 0.055f, -0.008f)
            };
            float[] digitAngles =
            {
                -38f * sign,
                -10f * sign,
                -2f * sign,
                7f * sign,
                16f * sign
            };
            float[] digitScales = { 0.90f, 0.96f, 1.04f, 0.96f, 0.84f };

            MeshRenderer[] digits = new MeshRenderer[PressConstants.MaxDigitsPerHand];
            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                GameObject dg = AddMeshGameObject(
                    "Digit_" + i,
                    handRoot,
                    digitOffsets[i],
                    Quaternion.Euler(0f, 0f, digitAngles[i]),
                    digitQuad,
                    _intactDigitMat);
                dg.transform.localScale = new Vector3(digitScales[i], digitScales[i], 1f);
                digits[i] = dg.GetComponent<MeshRenderer>();
            }

            return new HandVisual
            {
                root = handRoot,
                baseLocalPos = localPos,
                baseLocalZRot = zRot,
                palmRenderer = palmMr,
                digitRenderers = digits
            };
        }

        private void TeardownRig()
        {
            StopAllCoroutines();
            _activeSequence = null;

            if (_rigRoot != null)
            {
                SafeDestroy(_rigRoot.gameObject);
                _rigRoot = null;
            }

            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                SafeDestroy(_ownedMeshes[i]);
            }
            _ownedMeshes.Clear();

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                SafeDestroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();

            _drums = null;
            _clamps = null;
            _highlightFrames = null;
            _highlightFrameRenderers = null;
            _handsRoot = null;
            _leftHand = null;
            _rightHand = null;
            _leverPivot = null;
            _guillotineBlade = null;
            _rigBuilt = false;
            _isAnimating = false;
        }

        private static Transform NewGroup(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private MeshRenderer AddBox(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat)
        {
            Mesh mesh = CreateBoxMesh(size);
            GameObject go = AddMeshGameObject(name, parent, localPos, Quaternion.identity, mesh, mat);
            return go.GetComponent<MeshRenderer>();
        }

        private MeshRenderer AddCylinder(string name, Transform parent, Vector3 localPos, Vector3 localEuler, float radius, float height, Material mat)
        {
            Mesh mesh = CreateCylinderMesh(radius, height, 14);
            GameObject go = AddMeshGameObject(name, parent, localPos, Quaternion.Euler(localEuler), mesh, mat);
            return go.GetComponent<MeshRenderer>();
        }

        private void AddMeshObject(string name, Transform parent, Vector3 localPos, Vector3 localEuler, Mesh mesh, Material mat)
        {
            AddMeshGameObject(name, parent, localPos, Quaternion.Euler(localEuler), mesh, mat);
        }

        private GameObject AddMeshGameObject(string name, Transform parent, Vector3 localPos, Quaternion localRot, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        private Mesh CreateQuadMesh(float width, float height)
        {
            float hx = width * 0.5f;
            float hy = height * 0.5f;
            Mesh mesh = new Mesh();
            mesh.name = "ProcQuad";
            mesh.vertices = new[]
            {
                new Vector3(-hx, -hy, 0f),
                new Vector3( hx, -hy, 0f),
                new Vector3(-hx,  hy, 0f),
                new Vector3( hx,  hy, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.normals = new[]
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateBoxMesh(Vector3 size)
        {
            float x = size.x * 0.5f;
            float y = size.y * 0.5f;
            float z = size.z * 0.5f;

            Vector3[] v =
            {
                // Front (-Z)
                new Vector3(-x, -y, -z), new Vector3( x, -y, -z), new Vector3(-x,  y, -z), new Vector3( x,  y, -z),
                // Back (+Z)
                new Vector3( x, -y,  z), new Vector3(-x, -y,  z), new Vector3( x,  y,  z), new Vector3(-x,  y,  z),
                // Left (-X)
                new Vector3(-x, -y,  z), new Vector3(-x, -y, -z), new Vector3(-x,  y,  z), new Vector3(-x,  y, -z),
                // Right (+X)
                new Vector3( x, -y, -z), new Vector3( x, -y,  z), new Vector3( x,  y, -z), new Vector3( x,  y,  z),
                // Top (+Y)
                new Vector3(-x,  y, -z), new Vector3( x,  y, -z), new Vector3(-x,  y,  z), new Vector3( x,  y,  z),
                // Bottom (-Y)
                new Vector3(-x, -y,  z), new Vector3( x, -y,  z), new Vector3(-x, -y, -z), new Vector3( x, -y, -z)
            };

            Vector2[] uv = new Vector2[24];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                uv[b] = new Vector2(0f, 0f);
                uv[b + 1] = new Vector2(1f, 0f);
                uv[b + 2] = new Vector2(0f, 1f);
                uv[b + 3] = new Vector2(1f, 1f);
            }

            int[] tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                int t = f * 6;
                tris[t] = b;
                tris[t + 1] = b + 2;
                tris[t + 2] = b + 3;
                tris[t + 3] = b;
                tris[t + 4] = b + 3;
                tris[t + 5] = b + 1;
            }

            Mesh mesh = new Mesh();
            mesh.name = "ProcBox";
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateCylinderMesh(float radius, float height, int segments)
        {
            return CreateFrustumMesh(radius, radius, height, segments, true);
        }

        private Mesh CreateFrustumMesh(float topRadius, float bottomRadius, float height, int segments, bool capEnds)
        {
            int segs = Mathf.Max(6, segments);
            float hy = height * 0.5f;
            List<Vector3> verts = new List<Vector3>((segs + 1) * 4);
            List<Vector2> uvs = new List<Vector2>((segs + 1) * 4);
            List<int> tris = new List<int>(segs * 12);

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts.Add(new Vector3(c * bottomRadius, -hy, s * bottomRadius));
                verts.Add(new Vector3(c * topRadius, hy, s * topRadius));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
            }

            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;
                tris.Add(b0);
                tris.Add(t0);
                tris.Add(t1);
                tris.Add(b0);
                tris.Add(t1);
                tris.Add(b1);
            }

            if (capEnds)
            {
                int topCenterIdx = verts.Count;
                verts.Add(new Vector3(0f, hy, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                    int v0 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a0) * topRadius, hy, Mathf.Sin(a0) * topRadius));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f));
                    int v1 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a1) * topRadius, hy, Mathf.Sin(a1) * topRadius));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f));
                    tris.Add(topCenterIdx);
                    tris.Add(v1);
                    tris.Add(v0);
                }

                int botCenterIdx = verts.Count;
                verts.Add(new Vector3(0f, -hy, 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < segs; i++)
                {
                    float a0 = (i / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                    int v0 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a0) * bottomRadius, -hy, Mathf.Sin(a0) * bottomRadius));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f));
                    int v1 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a1) * bottomRadius, -hy, Mathf.Sin(a1) * bottomRadius));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f));
                    tris.Add(botCenterIdx);
                    tris.Add(v0);
                    tris.Add(v1);
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "ProcFrustum";
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateHollowFrustumMesh(float topRadius, float bottomRadius, float height, int segments)
        {
            int segs = Mathf.Max(8, segments);
            float hy = height * 0.5f;
            List<Vector3> verts = new List<Vector3>((segs + 1) * 4);
            List<Vector2> uvs = new List<Vector2>((segs + 1) * 4);
            List<int> tris = new List<int>(segs * 12);

            // Outer wall
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts.Add(new Vector3(c * bottomRadius, -hy, s * bottomRadius));
                verts.Add(new Vector3(c * topRadius, hy, s * topRadius));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = i * 2;
                tris.Add(b0);
                tris.Add(b0 + 1);
                tris.Add(b0 + 3);
                tris.Add(b0);
                tris.Add(b0 + 3);
                tris.Add(b0 + 2);
            }

            // Inner wall (flipped winding)
            int innerStart = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts.Add(new Vector3(c * (bottomRadius - 0.01f), -hy, s * (bottomRadius - 0.01f)));
                verts.Add(new Vector3(c * (topRadius - 0.01f), hy, s * (topRadius - 0.01f)));
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < segs; i++)
            {
                int b0 = innerStart + i * 2;
                tris.Add(b0);
                tris.Add(b0 + 3);
                tris.Add(b0 + 1);
                tris.Add(b0);
                tris.Add(b0 + 2);
                tris.Add(b0 + 3);
            }

            Mesh mesh = new Mesh();
            mesh.name = "ProcHollowFrustum";
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
        }

        private Mesh CreateAngledBladeMesh(float width, float leftHeight, float rightHeight, float thickness)
        {
            float hx = width * 0.5f;
            float hz = thickness * 0.5f;
            float topY = 0.18f;
            float leftBotY = topY - leftHeight;
            float rightBotY = topY - rightHeight;

            Vector3[] v =
            {
                // Front (-Z)
                new Vector3(-hx, leftBotY, -hz), new Vector3(hx, rightBotY, -hz),
                new Vector3(-hx, topY, -hz),     new Vector3(hx, topY, -hz),
                // Back (+Z)
                new Vector3(hx, rightBotY, hz),  new Vector3(-hx, leftBotY, hz),
                new Vector3(hx, topY, hz),       new Vector3(-hx, topY, hz),
                // Left (-X)
                new Vector3(-hx, leftBotY, hz),  new Vector3(-hx, leftBotY, -hz),
                new Vector3(-hx, topY, hz),      new Vector3(-hx, topY, -hz),
                // Right (+X)
                new Vector3(hx, rightBotY, -hz), new Vector3(hx, rightBotY, hz),
                new Vector3(hx, topY, -hz),      new Vector3(hx, topY, hz),
                // Bottom beveled edge (-Y)
                new Vector3(-hx, leftBotY, hz),  new Vector3(hx, rightBotY, hz),
                new Vector3(-hx, leftBotY, -hz), new Vector3(hx, rightBotY, -hz),
                // Top (+Y)
                new Vector3(-hx, topY, -hz),     new Vector3(hx, topY, -hz),
                new Vector3(-hx, topY, hz),      new Vector3(hx, topY, hz)
            };

            Vector2[] uv = new Vector2[24];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                uv[b] = new Vector2(0f, 0f);
                uv[b + 1] = new Vector2(1f, 0f);
                uv[b + 2] = new Vector2(0f, 1f);
                uv[b + 3] = new Vector2(1f, 1f);
            }

            int[] tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int b = f * 4;
                int t = f * 6;
                tris[t] = b;
                tris[t + 1] = b + 2;
                tris[t + 2] = b + 3;
                tris[t + 3] = b;
                tris[t + 4] = b + 3;
                tris[t + 5] = b + 1;
            }

            Mesh mesh = new Mesh();
            mesh.name = "ProcGuillotineBlade";
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
