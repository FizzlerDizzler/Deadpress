using System;
using System.Collections;
using System.Collections.Generic;
using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadpress.Presentation
{
    public enum BunkerStation
    {
        LeftCrucible = 0,
        CenterPress = 1,
        RightDumbwaiter = 2
    }

    /// <summary>
    /// Procedural 3-station chiaroscuro print-bunker diorama, diegetic 3D controls,
    /// 5x3 flat proof-sheet plates, 2.5D shadow-casting woodcut hands, sliding guillotine,
    /// and heat-driven tungsten lighting rig. Built strictly from DeadpressPalette.
    /// </summary>
    [DisallowMultipleComponent]
    public class LinotypeTabletopRig : MonoBehaviour
    {
        public static readonly Vector3 DefaultCameraPosition = new Vector3(0f, 1.94f, -3.90f);
        public static readonly Vector3 DefaultCameraTarget = new Vector3(0f, 1.00f, 0.30f);

        public static readonly Vector3 LeftCrucibleCameraPosition = new Vector3(-4.106f, 1.720f, -3.476f);
        public static readonly Vector3 LeftCrucibleCameraTarget = new Vector3(-6.209f, 0.620f, 0.468f);

        public static readonly Vector3 RightDumbwaiterCameraPosition = new Vector3(4.106f, 1.760f, -3.476f);
        public static readonly Vector3 RightDumbwaiterCameraTarget = new Vector3(6.209f, 0.680f, 0.468f);

        public static readonly Vector3 GuillotineFocusCameraPosition = new Vector3(-0.42f, 1.56f, -2.42f);
        public static readonly Vector3 GuillotineFocusCameraTarget = new Vector3(-0.30f, 0.54f, -0.28f);

        private static readonly Vector3 LeftStationOrigin = new Vector3(-6.20f, 0f, 0.45f);
        private static readonly Vector3 RightStationOrigin = new Vector3(6.20f, 0f, 0.45f);

        private const int DrumSlots = 12;
        private const int MaxUnassignedDieRackSlots = 6;
        private const int ShopUpgradeCount = 5;
        private const int ShopTypeDieCount = 3;
        private const float SlotAngleDeg = 30f;
        private const float DrumRadius = 0.80f;
        private const float DrumCenterY = 1.25f;
        private const float DrumCenterZ = 1.08f;
        private const float ColSpacing = 0.55f;
        private const float LeverIdleAngle = -10f;
        private const float LeverPullAngle = 56f;
        private const float BladeIdleY = 0.96f;
        private const float BladeHoverLift = 0.08f;
        private const float BladeDropY = 0.34f;
        private const float MainSpotBaseIntensity = 24.8f;
        private const float GuillotineIdleIntensity = 4.2f;
        private const float GuillotineFlareIntensity = 16.5f;
        private const float StationTurnDuration = 0.38f;
        private const float PlungerDepressedY = 0.20f;
        private const float PlungerPoppedY = 0.39f;

        private static readonly Vector3 GuillotineParkPos = new Vector3(-2.50f, 0f, 0.04f);
        private static readonly Vector3 GuillotineActivePos = new Vector3(-0.30f, 0f, -0.34f);

        private static readonly Vector3 LeftHandDeskPos = new Vector3(-1.14f, 0.64f, -0.96f);
        private static readonly Vector3 LeftHandDeskEuler = new Vector3(34f, 12f, -14f);
        private static readonly Vector3 RightHandDeskPos = new Vector3(1.14f, 0.64f, -0.96f);
        private static readonly Vector3 RightHandDeskEuler = new Vector3(34f, -12f, 14f);

        private static readonly Vector3 LeftHandGuillPos = new Vector3(-0.62f, 0.26f, -0.46f);
        private static readonly Vector3 LeftHandGuillEuler = new Vector3(78f, 0f, -4f);
        private static readonly Vector3 RightHandGuillPos = new Vector3(0.02f, 0.26f, -0.46f);
        private static readonly Vector3 RightHandGuillEuler = new Vector3(78f, 0f, 4f);

        private static readonly GlyphId[] TitlePreviewGrid =
        {
            GlyphId.Fleuron, GlyphId.Sunburst, GlyphId.SectionMark,
            GlyphId.Dagger, GlyphId.Asterism, GlyphId.Ampersand,
            GlyphId.WireBolt, GlyphId.Manicule, GlyphId.DoubleDagger,
            GlyphId.Ampersand, GlyphId.Sunburst, GlyphId.Dagger,
            GlyphId.SectionMark, GlyphId.WireBolt, GlyphId.Fleuron
        };

        private static readonly string[] RomanCols = { "I", "II", "III", "IV", "V" };

        private static readonly ProstheticKind[] OrderedMolds =
        {
            ProstheticKind.BrassThimble,
            ProstheticKind.IronKnuckleSplint,
            ProstheticKind.BloodNib
        };

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int PropEmissionMap = Shader.PropertyToID("_EmissionMap");

        private sealed class DrumVisual
        {
            public Transform pivot;
            public MeshRenderer[] faceRenderers;
            public float angleDeg;
            public int lastTickStep;
            public bool isHeld;
        }

        private sealed class ProofPlateVisual
        {
            public Transform plateTransform;
            public MeshRenderer renderer;
            public Vector3 restLocalPos;
            public Vector3 forwardLocalDir;
            public float punchElapsed;
            public bool isPunching;
            public bool isActive;
        }

        private sealed class ClampVisual
        {
            public Transform switchPivot;
            public MeshRenderer switchCapRenderer;
            public MeshRenderer basePipRenderer;
            public MeshRenderer marqueePipRenderer;
            public InteractableMarker marker;
            public float currentAngle;
            public float targetAngle;
        }

        private sealed class DigitVisual
        {
            public MeshRenderer renderer;
            public BoxCollider collider;
            public InteractableMarker marker;
            public string woodcutKey;
            public DigitStatus status;
            public ProstheticKind prosthetic;
        }

        private sealed class HandVisual
        {
            public Transform root;
            public Vector3 currentPos;
            public Quaternion currentRot;
            public MeshRenderer palmRenderer;
            public DigitVisual[] digits;
        }

        private sealed class UnassignedDieVisual
        {
            public GameObject root;
            public MeshRenderer faceRenderer;
            public MeshRenderer selectPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class DrumSocketVisual
        {
            public MeshRenderer rimPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class ProstheticMoldVisual
        {
            public ProstheticKind kind;
            public MeshRenderer selectPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class StumpTargetVisual
        {
            public HandSide side;
            public int digitIndex;
            public MeshRenderer pipRenderer;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class ShopUpgradeVisual
        {
            public GameObject root;
            public MeshRenderer valveRenderer;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class ShopTypeDieVisual
        {
            public GameObject root;
            public MeshRenderer faceRenderer;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private readonly List<Mesh> _ownedMeshes = new List<Mesh>(64);
        private readonly List<Material> _ownedMaterials = new List<Material>(32);
        private readonly Dictionary<string, Material> _boostedHoverMats = new Dictionary<string, Material>(8);
        private readonly List<GameObject> _spawnedBloodStains = new List<GameObject>(16);
        private readonly List<GameObject> _centerWorldLabels = new List<GameObject>(8);
        private readonly List<GameObject> _leftWorldLabels = new List<GameObject>(32);
        private readonly List<GameObject> _rightWorldLabels = new List<GameObject>(16);
        private readonly GlyphId[] _lastDisplayedGrid = new GlyphId[PressConstants.CellCount];
        private readonly bool[] _lastDisplayedDieActive = new bool[PressConstants.CellCount];

        private static readonly string HexAgedNewsprint = "#" + ColorUtility.ToHtmlStringRGB(DeadpressPalette.AgedNewsprint);
        private static readonly string HexCensorRed = "#" + ColorUtility.ToHtmlStringRGB(DeadpressPalette.CensorRed);
        private static readonly string HexTungstenAmber = "#" + ColorUtility.ToHtmlStringRGB(DeadpressPalette.TungstenAmber);

        private ProceduralNoirTextures _textures;
        private ProceduralBunkerAudio _audio;
        private TMP_FontAsset _worldFont;
        private Material _worldPlaqueTmpMat;
        private Material _worldPaperInkTmpMat;
        private List<GameObject> _activeLabelBucket;
        private Camera _targetCamera;
        private Transform _rigRoot;
        private Transform _leftStationRoot;
        private Transform _rightStationRoot;
        private Transform _overheadLampRoot;
        private Transform _guillotineRoot;
        private Transform _guillotineBlade;
        private Transform _leverPivot;
        private Transform _gearLeverPivot;
        private Transform _dispatchPlungerCap;
        private Transform _advanceBellPivot;

        private Light _mainSpotLight;
        private Light _rimSpotLight;
        private Light _guillotineLight;
        private Light _bayFillLight;
        private Light _deskBounceLight;
        private Light _leverGrazeLight;
        private Light _handRestFillLight;
        private Light _underChassisRedLight;
        private Light _dispatchRimLight;
        private Light _digitHoverLight;
        private Light _crucibleStationSpot;
        private Light _moltenPointLight;
        private Light _crucibleRimLight;
        private Light _dumbwaiterStationSpot;
        private Light _decreePaperFill;
        private Light _editionBellLight;

        private Material _pipOffMat;
        private Material _pipAmberMat;
        private Material _pipRedMat;
        private Material _pipLockedMat;
        private Material _dispatchCapArmedMat;
        private Material _bulbEmissiveMat;
        private Material _moltenInstanceMat;
        private Material _frameAmberMat;
        private Material _frameRedMat;
        private Material _windowBackdropMat;

        private DrumVisual[] _drums;
        private ProofPlateVisual[,] _proofPlates;
        private ClampVisual[] _clamps;
        private GameObject[,] _highlightFrames;
        private MeshRenderer[,][] _highlightFrameRenderers;
        private HandVisual _leftHand;
        private HandVisual _rightHand;

        private MeshRenderer _marqueePressurePip;
        private MeshRenderer _gearBeaconPip;
        private TextMeshPro _gearNameplate;
        private InteractableMarker _gearMarker;
        private MeshRenderer _dispatchCapRenderer;
        private TextMeshPro _dispatchNameplate;
        private InteractableMarker _dispatchMarker;
        private MeshRenderer _advanceBeaconPip;
        private TextMeshPro _advanceNameplate;
        private InteractableMarker _advanceMarker;
        private TextMeshPro _decreeHeaderLabel;
        private TextMeshPro _decreeBodyLabel;
        private InteractableMarker _decreeMarker;

        private UnassignedDieVisual[] _rackDies;
        private DrumSocketVisual[] _drumSockets;
        private ProstheticMoldVisual[] _moldVisuals;
        private StumpTargetVisual[] _stumpTargets;
        private ShopUpgradeVisual[] _shopUpgrades;
        private ShopTypeDieVisual[] _shopTypeDies;

        private bool _rigBuilt;
        private bool _isAnimating;
        private bool _hasShownPullGrid;
        private Coroutine _activeSequence;

        private BunkerStation _currentStation = BunkerStation.CenterPress;
        private bool _isGuillotineFocusActive;
        private bool _cameraTweenActive;
        private float _cameraTweenElapsed;
        private Vector3 _camTweenStartPos;
        private Quaternion _camTweenStartRot;
        private Vector3 _camTargetPos = DefaultCameraPosition;
        private Quaternion _camTargetRot = Quaternion.identity;
        private Vector3 _camBasePos = DefaultCameraPosition;
        private Quaternion _camBaseRot = Quaternion.identity;
        private float _camZoomOffset;
        private float _camZoomTarget;
        private float _shakeAmplitude;
        private float _shakeTime;

        private float _heatLevel01;
        private float _lampSwingAngle;
        private float _lampSwingVelocity;
        private float _guillotineTargetIntensity = GuillotineIdleIntensity;
        private float _guillotineCurrentIntensity = GuillotineIdleIntensity;
        private float _bladeTargetY = BladeIdleY;
        private float _bladeCurrentY = BladeIdleY;
        private float _leverBaseAngle = LeverIdleAngle;
        private float _leverCurrentAngle = LeverIdleAngle;
        private float _leverDragFactor = 1f;
        private float _gearCurrentAngle = -28f;
        private float _gearTargetAngle = -28f;
        private float _plungerCurrentY = PlungerDepressedY;
        private float _plungerTargetY = PlungerDepressedY;
        private float _plungerSlamTimer;
        private float _animClock;
        private Vector3 _rightHandReachOffset = Vector3.zero;

        private CycleMode _previewCycleMode = CycleMode.FullPress;
        private string _selectedUnassignedDieId = string.Empty;
        private ProstheticKind _selectedMold = ProstheticKind.None;
        private bool _canLockInEarly;
        private bool _editionClearedReady;
        private bool _cycleSelectActive;
        private DigitVisual _hoveredDigit;
        private InteractableMarker _hoveredMarker;
        private uint _visualRng = 192411u;

        public bool RigBuilt { get { return _rigBuilt; } }
        public bool IsAnimating { get { return _isAnimating; } }
        public Vector3 CameraBasePosition { get { return _camBasePos; } }
        public Light MainSpotLight { get { return _mainSpotLight; } }
        public Light GuillotineLight { get { return _guillotineLight; } }
        public BunkerStation CurrentStation { get { return _currentStation; } }
        public bool IsGuillotineFocusActive { get { return _isGuillotineFocusActive; } }
        public CycleMode SelectedCycleModePreview { get { return _previewCycleMode; } }
        public InteractableMarker HoveredMarker { get { return _hoveredMarker; } }
        public int DrumCount { get { return _drums != null ? _drums.Length : 0; } }
        public int ClampCount { get { return _clamps != null ? _clamps.Length : 0; } }
        public int BloodStainDecalCount { get { return _spawnedBloodStains.Count; } }

        public int ProofPlateCount
        {
            get { return _proofPlates != null ? _proofPlates.Length : 0; }
        }

        public int VisibleProofPlateCount
        {
            get
            {
                if (_proofPlates == null) return 0;
                int count = 0;
                for (int c = 0; c < PressConstants.Cols; c++)
                {
                    for (int r = 0; r < PressConstants.Rows; r++)
                    {
                        ProofPlateVisual pv = _proofPlates[c, r];
                        if (pv != null && pv.renderer != null && pv.renderer.enabled)
                        {
                            count += 1;
                        }
                    }
                }
                return count;
            }
        }

        public int WoodcutHandPlaneCount
        {
            get
            {
                int count = 0;
                if (_leftHand != null && _leftHand.palmRenderer != null) count += 1 + _leftHand.digits.Length;
                if (_rightHand != null && _rightHand.palmRenderer != null) count += 1 + _rightHand.digits.Length;
                return count;
            }
        }

        public int ShadowCastingHandPlaneCount
        {
            get
            {
                int count = 0;
                count += CountShadowCastingPlanes(_leftHand);
                count += CountShadowCastingPlanes(_rightHand);
                return count;
            }
        }

        public GlyphId[] LastDisplayedGrid
        {
            get { return (GlyphId[])_lastDisplayedGrid.Clone(); }
        }

        public void SetAudio(ProceduralBunkerAudio audio)
        {
            _audio = audio;
        }

        public void SetHeatLevel(float heat01)
        {
            _heatLevel01 = Mathf.Clamp01(heat01);
        }

        public void SetCycleModePreview(CycleMode mode)
        {
            _previewCycleMode = mode;
            _gearTargetAngle = mode == CycleMode.ShortEdition ? 28f : -28f;
            RefreshGearNameplate(null);
        }

        public void SetSelectedDieAndMold(string unassignedDieId, ProstheticKind mold)
        {
            _selectedUnassignedDieId = unassignedDieId ?? string.Empty;
            _selectedMold = mold;
        }

        public void BuildRig(ProceduralNoirTextures tex)
        {
            if (tex == null)
            {
                throw new ArgumentNullException(nameof(tex));
            }

            TeardownRig();
            _textures = tex;
            ResolveWorldFont();
            _targetCamera = Camera.main;

            _currentStation = BunkerStation.CenterPress;
            _isGuillotineFocusActive = false;
            GetStationPose(BunkerStation.CenterPress, out _camBasePos, out _camBaseRot);
            _camTargetPos = _camBasePos;
            _camTargetRot = _camBaseRot;
            _cameraTweenActive = false;

            if (_targetCamera != null)
            {
                _targetCamera.transform.position = _camBasePos;
                _targetCamera.transform.rotation = _camBaseRot;
            }

            GameObject rootGo = new GameObject("LinotypeDioramaRoot");
            rootGo.transform.SetParent(transform, false);
            _rigRoot = rootGo.transform;

            CreateAuxiliaryMaterials();
            CreateTmpMaterialPresets();
            ConfigureChiaroscuroLighting();
            BuildDeskAndWalls();
            BuildOverheadLamp();
            BuildPressChassis();
            BuildCylindersAndProofPlates();
            BuildClampSwitches();
            _activeLabelBucket = _centerWorldLabels;
            BuildCycleGearLever();
            BuildEarlyDispatchPlunger();
            _activeLabelBucket = null;
            BuildThrowArmLever();
            BuildGuillotineProp();
            BuildRightApronOilProp();
            BuildForegroundHands();
            _activeLabelBucket = _leftWorldLabels;
            BuildLeftCrucibleStation();
            _activeLabelBucket = _rightWorldLabels;
            BuildRightDumbwaiterStation();
            _activeLabelBucket = null;

            ApplyGridImmediateInternal(TitlePreviewGrid, _lastDisplayedDieActive);
            _hasShownPullGrid = false;
            _rigBuilt = true;
            _isAnimating = false;
            UpdateStationLabelVisibility();
            ClearAllHighlights();
        }

        public void TurnStation(int delta)
        {
            if (_isGuillotineFocusActive || delta == 0)
            {
                return;
            }
            int next = Mathf.Clamp((int)_currentStation + (delta > 0 ? 1 : -1), 0, 2);
            BunkerStation nextStation = (BunkerStation)next;
            if (nextStation == _currentStation)
            {
                return;
            }
            SnapToStation(nextStation, false);
            UpdateStationLabelVisibility();
            if (_audio != null)
            {
                _audio.PlayStationSnapTurn(delta);
            }
        }

        public void SnapToStation(BunkerStation station, bool immediate = false)
        {
            _currentStation = station;
            ClearHoveredDigitHighlight();
            UpdateStationLabelVisibility();

            Vector3 targetPos;
            Quaternion targetRot;
            GetStationPose(station, out targetPos, out targetRot);

            if (_isGuillotineFocusActive)
            {
                return;
            }

            BeginCameraPose(targetPos, targetRot, immediate);
        }

        private void UpdateStationLabelVisibility()
        {
            bool showCenter = _currentStation == BunkerStation.CenterPress && !_isGuillotineFocusActive;
            bool showLeft = _currentStation == BunkerStation.LeftCrucible && !_isGuillotineFocusActive;
            bool showRight = _currentStation == BunkerStation.RightDumbwaiter && !_isGuillotineFocusActive;

            SetLabelBucketActive(_centerWorldLabels, showCenter);
            SetLabelBucketActive(_leftWorldLabels, showLeft);
            SetLabelBucketActive(_rightWorldLabels, showRight);
        }

        private static void SetLabelBucketActive(List<GameObject> bucket, bool active)
        {
            for (int i = 0; i < bucket.Count; i++)
            {
                if (bucket[i] != null && bucket[i].activeSelf != active)
                {
                    bucket[i].SetActive(active);
                }
            }
        }

        public int GetInteractableColliderCount()
        {
            if (_rigRoot == null) return 0;
            InteractableMarker[] markers = _rigRoot.GetComponentsInChildren<InteractableMarker>(true);
            int count = 0;
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] != null && markers[i].GetComponent<Collider>() != null)
                {
                    count += 1;
                }
            }
            return count;
        }

        public int GetInteractableColliderCount(BunkerStation station)
        {
            if (_rigRoot == null) return 0;
            Transform scope = _rigRoot;
            if (station == BunkerStation.LeftCrucible && _leftStationRoot != null)
            {
                scope = _leftStationRoot;
            }
            else if (station == BunkerStation.RightDumbwaiter && _rightStationRoot != null)
            {
                scope = _rightStationRoot;
            }

            InteractableMarker[] markers = scope.GetComponentsInChildren<InteractableMarker>(true);
            int count = 0;
            for (int i = 0; i < markers.Length; i++)
            {
                InteractableMarker m = markers[i];
                if (m == null || m.GetComponent<Collider>() == null) continue;
                if (station == BunkerStation.CenterPress)
                {
                    if (_leftStationRoot != null && m.transform.IsChildOf(_leftStationRoot)) continue;
                    if (_rightStationRoot != null && m.transform.IsChildOf(_rightStationRoot)) continue;
                }
                count += 1;
            }
            return count;
        }

        public int GetInteractableCountByKind(InteractableKind kind)
        {
            if (_rigRoot == null) return 0;
            InteractableMarker[] markers = _rigRoot.GetComponentsInChildren<InteractableMarker>(true);
            int count = 0;
            for (int i = 0; i < markers.Length; i++)
            {
                if (markers[i] != null && markers[i].kind == kind && markers[i].GetComponent<Collider>() != null)
                {
                    count += 1;
                }
            }
            return count;
        }

        public void TriggerEarlyDispatchPlunger()
        {
            _plungerSlamTimer = 0.34f;
            _plungerTargetY = PlungerDepressedY;
            TriggerShake(0.032f);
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

            UpdateCameraRig(dt);
            UpdateProofPlatePunches(dt);
            UpdateMechanicalControls(dt);
            UpdateHandsAndGuillotine(dt);
            UpdateHeatAtmosphere(dt);
        }

        private void UpdateCameraRig(float dt)
        {
            if (_cameraTweenActive)
            {
                _cameraTweenElapsed += dt;
                float rawT = Mathf.Clamp01(_cameraTweenElapsed / StationTurnDuration);
                float eased = Ease.OutCubic(rawT);
                _camBasePos = Vector3.Lerp(_camTweenStartPos, _camTargetPos, eased);
                _camBaseRot = Quaternion.Slerp(_camTweenStartRot, _camTargetRot, eased);
                if (rawT >= 1f)
                {
                    _cameraTweenActive = false;
                    _camBasePos = _camTargetPos;
                    _camBaseRot = _camTargetRot;
                }
            }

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
                _targetCamera.transform.position = _camBasePos + forward * _camZoomOffset + shakeOffset;
                _targetCamera.transform.rotation = _camBaseRot;
            }
        }

        private void UpdateProofPlatePunches(float dt)
        {
            if (_proofPlates == null) return;
            const float punchDuration = 0.22f;
            for (int c = 0; c < PressConstants.Cols; c++)
            {
                for (int r = 0; r < PressConstants.Rows; r++)
                {
                    ProofPlateVisual pv = _proofPlates[c, r];
                    if (pv == null || !pv.isPunching) continue;

                    pv.punchElapsed += dt;
                    float t = Mathf.Clamp01(pv.punchElapsed / punchDuration);
                    float e = Ease.OutBack(t);
                    float scale = Mathf.LerpUnclamped(0.76f, 1.0f, e);
                    float zPunch = Mathf.LerpUnclamped(0.036f, 0f, Ease.OutCubic(t));
                    pv.plateTransform.localScale = new Vector3(scale, scale, 1f);
                    pv.plateTransform.localPosition = pv.restLocalPos + pv.forwardLocalDir * zPunch;

                    if (t >= 1f)
                    {
                        pv.isPunching = false;
                        pv.plateTransform.localScale = Vector3.one;
                        pv.plateTransform.localPosition = pv.restLocalPos;
                    }
                }
            }
        }

        private void UpdateMechanicalControls(float dt)
        {
            // Clamp switches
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

            // Cycle Gear Lever
            if (_gearLeverPivot != null)
            {
                _gearCurrentAngle = Mathf.Lerp(_gearCurrentAngle, _gearTargetAngle, 1f - Mathf.Exp(-12f * dt));
                _gearLeverPivot.localRotation = Quaternion.Euler(0f, 0f, _gearCurrentAngle);
            }
            if (_gearBeaconPip != null)
            {
                if (_cycleSelectActive)
                {
                    bool pulseOn = Mathf.Sin(_animClock * 5.2f) > -0.15f;
                    _gearBeaconPip.sharedMaterial = pulseOn ? _pipAmberMat : _pipOffMat;
                }
                else
                {
                    _gearBeaconPip.sharedMaterial = _previewCycleMode == CycleMode.ShortEdition ? _pipRedMat : _pipOffMat;
                }
            }

            // Early Dispatch Plunger
            if (_plungerSlamTimer > 0f)
            {
                _plungerSlamTimer = Mathf.Max(0f, _plungerSlamTimer - dt);
                _plungerTargetY = PlungerDepressedY;
            }
            else
            {
                _plungerTargetY = _canLockInEarly ? PlungerPoppedY : PlungerDepressedY;
            }
            if (_dispatchPlungerCap != null)
            {
                _plungerCurrentY = Mathf.Lerp(_plungerCurrentY, _plungerTargetY, 1f - Mathf.Exp(-14f * dt));
                Vector3 lp = _dispatchPlungerCap.localPosition;
                lp.y = _plungerCurrentY;
                _dispatchPlungerCap.localPosition = lp;
            }
            if (_dispatchRimLight != null)
            {
                float target = _canLockInEarly ? (4.2f + 1.4f * Mathf.Sin(_animClock * 5.6f)) : 0f;
                _dispatchRimLight.intensity = Mathf.Lerp(_dispatchRimLight.intensity, target, 1f - Mathf.Exp(-10f * dt));
            }

            // Right-station Next Edition Dispatch Bell
            if (_editionBellLight != null)
            {
                float target = _editionClearedReady ? (4.2f + 1.4f * Mathf.Sin(_animClock * 4.5f)) : 0.8f;
                _editionBellLight.intensity = Mathf.Lerp(_editionBellLight.intensity, target, 1f - Mathf.Exp(-8f * dt));
            }
            if (_advanceBellPivot != null && _editionClearedReady)
            {
                _advanceBellPivot.localRotation = Quaternion.Euler(Mathf.Sin(_animClock * 3.0f) * 4f, 0f, 0f);
            }
        }

        private void UpdateHandsAndGuillotine(float dt)
        {
            float blend = 1f - Mathf.Exp(-8.5f * dt);

            Vector3 targetGuillPos = _isGuillotineFocusActive ? GuillotineActivePos : GuillotineParkPos;
            Quaternion targetGuillRot = _isGuillotineFocusActive ? Quaternion.identity : Quaternion.Euler(0f, 22f, 0f);
            if (_guillotineRoot != null)
            {
                _guillotineRoot.localPosition = Vector3.Lerp(_guillotineRoot.localPosition, targetGuillPos, blend);
                _guillotineRoot.localRotation = Quaternion.Slerp(_guillotineRoot.localRotation, targetGuillRot, blend);
            }

            if (_guillotineBlade != null && !_isAnimating)
            {
                _bladeTargetY = BladeIdleY + (_hoveredDigit != null && _isGuillotineFocusActive ? BladeHoverLift : 0f);
                _bladeCurrentY = Mathf.Lerp(_bladeCurrentY, _bladeTargetY, 1f - Mathf.Exp(-12f * dt));
                _guillotineBlade.localPosition = new Vector3(0f, _bladeCurrentY, 0f);
            }

            if (_guillotineLight != null)
            {
                if (_guillotineRoot != null)
                {
                    Vector3 targetLightPos = _guillotineRoot.localPosition + new Vector3(0f, 1.38f, -0.32f);
                    _guillotineLight.transform.localPosition = Vector3.Lerp(_guillotineLight.transform.localPosition, targetLightPos, blend);
                }
                _guillotineCurrentIntensity = Mathf.Lerp(
                    _guillotineCurrentIntensity,
                    _guillotineTargetIntensity,
                    1f - Mathf.Exp(-8f * dt));
                _guillotineLight.intensity = _guillotineCurrentIntensity;
            }

            float breathY = Mathf.Sin(_animClock * 1.9f) * 0.008f;
            float breathRot = Mathf.Sin(_animClock * 1.25f) * 0.9f;

            if (_leftHand != null && _leftHand.root != null)
            {
                Vector3 dstPos = _isGuillotineFocusActive
                    ? LeftHandGuillPos
                    : LeftHandDeskPos + new Vector3(0f, breathY, 0f);
                Quaternion dstRot = _isGuillotineFocusActive
                    ? Quaternion.Euler(LeftHandGuillEuler)
                    : Quaternion.Euler(LeftHandDeskEuler.x, LeftHandDeskEuler.y, LeftHandDeskEuler.z + breathRot);
                _leftHand.currentPos = Vector3.Lerp(_leftHand.currentPos, dstPos, blend);
                _leftHand.currentRot = Quaternion.Slerp(_leftHand.currentRot, dstRot, blend);
                _leftHand.root.localPosition = _leftHand.currentPos;
                _leftHand.root.localRotation = _leftHand.currentRot;
            }
            if (_rightHand != null && _rightHand.root != null)
            {
                Vector3 dstPos = _isGuillotineFocusActive
                    ? RightHandGuillPos
                    : RightHandDeskPos + new Vector3(0f, breathY * 0.9f, 0f) + _rightHandReachOffset;
                Quaternion dstRot = _isGuillotineFocusActive
                    ? Quaternion.Euler(RightHandGuillEuler)
                    : Quaternion.Euler(RightHandDeskEuler.x, RightHandDeskEuler.y, RightHandDeskEuler.z - breathRot);
                _rightHand.currentPos = Vector3.Lerp(_rightHand.currentPos, dstPos, blend);
                _rightHand.currentRot = Quaternion.Slerp(_rightHand.currentRot, dstRot, blend);
                _rightHand.root.localPosition = _rightHand.currentPos;
                _rightHand.root.localRotation = _rightHand.currentRot;
            }
        }

        private void UpdateHeatAtmosphere(float dt)
        {
            // Damped overhead lamp-shade swing (amplified at heat 0.34..0.55+)
            float springK = 14.0f;
            float damp = 2.6f;
            float accel = -springK * _lampSwingAngle - damp * _lampSwingVelocity;
            _lampSwingVelocity += accel * dt;
            _lampSwingAngle += _lampSwingVelocity * dt;

            if (_heatLevel01 >= 0.34f && Mathf.Abs(_lampSwingAngle) < 0.05f && Mathf.Abs(_lampSwingVelocity) < 0.05f)
            {
                float gentleSway = Mathf.Sin(_animClock * 1.45f) * Mathf.Lerp(0.8f, 2.2f, Mathf.InverseLerp(0.34f, 0.86f, _heatLevel01));
                if (_overheadLampRoot != null)
                {
                    _overheadLampRoot.localRotation = Quaternion.Euler(0f, 0f, gentleSway);
                }
            }
            else if (_overheadLampRoot != null)
            {
                _overheadLampRoot.localRotation = Quaternion.Euler(0f, 0f, _lampSwingAngle);
            }

            // Tungsten filament flicker at heat >= 0.55
            float flickerMul = 1f;
            if (_heatLevel01 >= 0.55f)
            {
                float tHigh = Mathf.InverseLerp(0.55f, 0.86f, _heatLevel01);
                float fWave = Mathf.Sin(_animClock * 23.0f) * Mathf.Sin(_animClock * 9.7f + 0.6f);
                float dip = fWave > 0.58f ? Mathf.Lerp(0.18f, 0.42f, tHigh) : 0f;
                flickerMul = 1f - dip;
            }

            if (_mainSpotLight != null)
            {
                float heatBright = 1f + Mathf.InverseLerp(0.18f, 0.55f, _heatLevel01) * 0.14f;
                _mainSpotLight.intensity = MainSpotBaseIntensity * heatBright * flickerMul;
                float swingX = (_overheadLampRoot != null ? _overheadLampRoot.localRotation.eulerAngles.z : 0f);
                if (swingX > 180f) swingX -= 360f;
                _mainSpotLight.transform.localRotation = Quaternion.LookRotation(
                    (new Vector3(swingX * 0.045f, 1.00f, 0.42f) - _mainSpotLight.transform.localPosition).normalized,
                    Vector3.up);
            }

            if (_bulbEmissiveMat != null)
            {
                Color em = DeadpressPalette.LampHot * (2.4f * flickerMul);
                em.a = 1f;
                _bulbEmissiveMat.SetColor(PropEmissionColor, em);
            }

            // Pulsing under-chassis CensorRed rim light at heat >= 0.55
            if (_underChassisRedLight != null)
            {
                float targetRed = 0f;
                if (_heatLevel01 >= 0.55f)
                {
                    float tHigh = Mathf.InverseLerp(0.55f, 0.86f, _heatLevel01);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(_animClock * Mathf.Lerp(3.2f, 6.4f, tHigh));
                    targetRed = Mathf.Lerp(3.8f, 12.5f, tHigh) * (0.45f + 0.55f * pulse);
                }
                _underChassisRedLight.intensity = Mathf.Lerp(_underChassisRedLight.intensity, targetRed, 1f - Mathf.Exp(-8f * dt));
            }

            // Molten lead crucible glow rises smoothly with heat
            float emberBoost = Mathf.Lerp(1.0f, 1.65f, Mathf.InverseLerp(0.34f, 0.86f, _heatLevel01));
            float emberWave = 0.5f + 0.5f * Mathf.Sin(_animClock * 2.7f) + 0.25f * Mathf.Sin(_animClock * 6.3f + 1.1f);
            float emberNorm = Mathf.Clamp01(emberWave * 0.78f);
            if (_moltenInstanceMat != null)
            {
                Color glow = DeadpressPalette.TungstenAmber * (Mathf.Lerp(1.45f, 2.35f, emberNorm) * emberBoost);
                glow.a = 1f;
                _moltenInstanceMat.SetColor(PropEmissionColor, glow);
                _moltenInstanceMat.SetTextureOffset(PropBaseMap, new Vector2(_animClock * 0.03f, _animClock * 0.015f));
                _moltenInstanceMat.SetTextureOffset(PropEmissionMap, new Vector2(_animClock * 0.03f, _animClock * 0.015f));
            }
            if (_moltenPointLight != null)
            {
                _moltenPointLight.intensity = Mathf.Lerp(4.8f, 8.2f, emberNorm) * emberBoost;
            }
        }

        public void ResetVisuals()
        {
            StopAllCoroutines();
            _activeSequence = null;
            _isAnimating = false;
            _isGuillotineFocusActive = false;
            _camZoomTarget = 0f;
            _camZoomOffset = 0f;
            _shakeAmplitude = 0f;
            _lampSwingAngle = 0f;
            _lampSwingVelocity = 0f;
            _rightHandReachOffset = Vector3.zero;
            _guillotineTargetIntensity = GuillotineIdleIntensity;
            _leverBaseAngle = LeverIdleAngle;
            _leverCurrentAngle = LeverIdleAngle;
            _leverDragFactor = 1f;
            _gearCurrentAngle = -28f;
            _gearTargetAngle = -28f;
            _plungerCurrentY = PlungerDepressedY;
            _plungerTargetY = PlungerDepressedY;
            _plungerSlamTimer = 0f;
            _canLockInEarly = false;
            _editionClearedReady = false;
            _cycleSelectActive = false;
            _hoveredDigit = null;
            _hoveredMarker = null;

            ClearBloodStains();

            if (_leverPivot != null) _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            if (_guillotineBlade != null) _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);
            if (_guillotineRoot != null)
            {
                _guillotineRoot.localPosition = GuillotineParkPos;
                _guillotineRoot.localRotation = Quaternion.Euler(0f, 22f, 0f);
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
            if (_leftHand != null && _leftHand.root != null)
            {
                _leftHand.currentPos = LeftHandDeskPos;
                _leftHand.currentRot = Quaternion.Euler(LeftHandDeskEuler);
                _leftHand.root.localPosition = _leftHand.currentPos;
                _leftHand.root.localRotation = _leftHand.currentRot;
            }
            if (_rightHand != null && _rightHand.root != null)
            {
                _rightHand.currentPos = RightHandDeskPos;
                _rightHand.currentRot = Quaternion.Euler(RightHandDeskEuler);
                _rightHand.root.localPosition = _rightHand.currentPos;
                _rightHand.root.localRotation = _rightHand.currentRot;
            }

            Array.Clear(_lastDisplayedDieActive, 0, _lastDisplayedDieActive.Length);
            ClearAllHighlights();
            ApplyGridImmediateInternal(TitlePreviewGrid, _lastDisplayedDieActive);
            _hasShownPullGrid = false;
            SnapToStation(BunkerStation.CenterPress, true);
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

            bool[] dieMask = new bool[PressConstants.CellCount];
            for (int c = 0; c < PressConstants.Cols; c++)
            {
                for (int r = 0; r < PressConstants.Rows; r++)
                {
                    dieMask[c * PressConstants.Rows + r] = snapshot.IsCellDieActive(c, r);
                }
            }

            if (snapshot.LastPull != null)
            {
                ApplyGridImmediateInternal(snapshot.LastPull.ToFlatGridCopy(), dieMask);
                _hasShownPullGrid = true;
            }
            else if (!_hasShownPullGrid)
            {
                ApplyGridImmediateInternal(TitlePreviewGrid, dieMask);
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

            // Snap camera, guillotine frame, and hands immediately for deterministic sync/capture.
            if (snapshot.Phase == RunPhase.GuillotineChoice)
            {
                _isGuillotineFocusActive = true;
                UpdateStationLabelVisibility();
                BeginCameraPose(
                    GuillotineFocusCameraPosition,
                    Quaternion.LookRotation((GuillotineFocusCameraTarget - GuillotineFocusCameraPosition).normalized, Vector3.up),
                    true);
                if (_guillotineRoot != null)
                {
                    _guillotineRoot.localPosition = GuillotineActivePos;
                    _guillotineRoot.localRotation = Quaternion.identity;
                }
                if (_guillotineLight != null)
                {
                    _guillotineLight.transform.localPosition = GuillotineActivePos + new Vector3(0f, 1.38f, -0.32f);
                    _guillotineCurrentIntensity = GuillotineFlareIntensity;
                    _guillotineLight.intensity = GuillotineFlareIntensity;
                }
                if (_leftHand != null && _leftHand.root != null)
                {
                    _leftHand.currentPos = LeftHandGuillPos;
                    _leftHand.currentRot = Quaternion.Euler(LeftHandGuillEuler);
                    _leftHand.root.localPosition = _leftHand.currentPos;
                    _leftHand.root.localRotation = _leftHand.currentRot;
                }
                if (_rightHand != null && _rightHand.root != null)
                {
                    _rightHand.currentPos = RightHandGuillPos;
                    _rightHand.currentRot = Quaternion.Euler(RightHandGuillEuler);
                    _rightHand.root.localPosition = _rightHand.currentPos;
                    _rightHand.root.localRotation = _rightHand.currentRot;
                }
            }
        }

        public void UpdateFromSnapshot(SliceSnapshot snapshot)
        {
            if (!_rigBuilt || snapshot == null)
            {
                return;
            }

            _cycleSelectActive = snapshot.Phase == RunPhase.CycleSelect;
            _canLockInEarly = snapshot.CanLockInEarly;
            _editionClearedReady = snapshot.Phase == RunPhase.EditionCleared;

            bool wantGuillFocus = snapshot.Phase == RunPhase.GuillotineChoice;
            if (wantGuillFocus != _isGuillotineFocusActive)
            {
                _isGuillotineFocusActive = wantGuillFocus;
                ClearHoveredDigitHighlight();
                if (wantGuillFocus)
                {
                    BeginCameraPose(
                        GuillotineFocusCameraPosition,
                        Quaternion.LookRotation((GuillotineFocusCameraTarget - GuillotineFocusCameraPosition).normalized, Vector3.up),
                        false);
                }
                else
                {
                    Vector3 sPos;
                    Quaternion sRot;
                    GetStationPose(_currentStation, out sPos, out sRot);
                    BeginCameraPose(sPos, sRot, false);
                }
            }
            UpdateStationLabelVisibility();

            // Lever drag & tilt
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

            // Clamps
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
                    Material pipMat = clampLocked
                        ? _pipLockedMat
                        : (held ? ((snapshot.CurrentJamChance >= 0.34f || heldCount >= 3) ? _pipRedMat : _pipAmberMat) : _pipOffMat);
                    if (cv.basePipRenderer != null) cv.basePipRenderer.sharedMaterial = pipMat;
                    if (cv.marqueePipRenderer != null) cv.marqueePipRenderer.sharedMaterial = pipMat;
                    if (cv.marker != null)
                    {
                        cv.marker.hoverTitle = "CLAMP C" + (col + 1);
                        cv.marker.hoverDetail = clampLocked
                            ? "LOCKED BY RIGHT HAND INJURY"
                            : (held ? "HOLDING COLUMN (CLICK TO RELEASE)" : "CLICK OR [" + (col + 1) + "] TO HOLD");
                    }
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

            RefreshGearNameplate(snapshot);
            RefreshDispatchNameplate(snapshot);
            RefreshHandDigitsAndColliders(snapshot.Digits, snapshot.Phase == RunPhase.GuillotineChoice);
            RefreshLeftStation(snapshot);
            RefreshRightStation(snapshot);

            // Sync proof plates with active grafted die mask without interrupting spin
            if (!_isAnimating && _proofPlates != null)
            {
                for (int c = 0; c < PressConstants.Cols; c++)
                {
                    for (int r = 0; r < PressConstants.Rows; r++)
                    {
                        int idx = c * PressConstants.Rows + r;
                        bool hasDie = snapshot.IsCellDieActive(c, r);
                        _lastDisplayedDieActive[idx] = hasDie;
                        ProofPlateVisual pv = _proofPlates[c, r];
                        if (pv != null && pv.renderer != null && pv.isActive)
                        {
                            GlyphDef def = StarterCatalog.GetGlyph(_lastDisplayedGrid[idx]);
                            pv.renderer.sharedMaterial = _textures.GetProofPlateMaterial(def.Key, hasDie);
                        }
                    }
                }
            }

            bool redAlert = snapshot.Phase == RunPhase.GuillotineChoice
                || snapshot.IsOvertime
                || snapshot.Phase == RunPhase.Overtime
                || snapshot.Phase == RunPhase.GameOver;
            _guillotineTargetIntensity = redAlert ? GuillotineFlareIntensity : GuillotineIdleIntensity;
        }

        public void PlayPullSequence(PullResult result, Action onComplete)
        {
            if (!_rigBuilt || result == null)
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
            InteractableMarker marker;
            if (!TryRaycastInteractable(screenPos, out marker) || marker == null)
            {
                return false;
            }
            if (marker.kind == InteractableKind.Clamp)
            {
                clampCol = marker.columnIndex;
                return clampCol >= 0 && clampCol < PressConstants.Cols;
            }
            if (marker.kind == InteractableKind.Lever)
            {
                hitLever = true;
                return true;
            }
            return false;
        }

        public bool TryRaycastInteractable(Vector2 screenPos, out InteractableMarker bestMarker)
        {
            bestMarker = null;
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
            RaycastHit[] hits = Physics.RaycastAll(ray, 30f);
            float bestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || !col.enabled) continue;
                InteractableMarker marker = col.GetComponent<InteractableMarker>();
                if (marker == null) continue;
                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestMarker = marker;
                }
            }

            return bestMarker != null;
        }

        public void SetHoveredMarker(InteractableMarker marker, SliceSnapshot snap)
        {
            string dummyT;
            string dummyD;
            bool dummyA;
            SetHoveredMarker(marker, snap, out dummyT, out dummyD, out dummyA);
        }

        public void SetHoveredMarker(
            InteractableMarker marker,
            SliceSnapshot snap,
            out string title,
            out string detail,
            out bool alert)
        {
            title = string.Empty;
            detail = string.Empty;
            alert = false;

            if (marker == null)
            {
                ClearHoveredDigitHighlight();
                _hoveredMarker = null;
                return;
            }

            _hoveredMarker = marker;
            if (marker.kind == InteractableKind.GuillotineFinger && snap != null && snap.Phase == RunPhase.GuillotineChoice)
            {
                DigitVisual dv = GetDigitVisual(marker.handSide, marker.digitIndex);
                if (dv != null && dv.status != DigitStatus.BandagedStub)
                {
                    if (_hoveredDigit != dv)
                    {
                        ClearHoveredDigitHighlight();
                        _hoveredDigit = dv;
                        dv.renderer.sharedMaterial = GetBoostedCensorRedHoverMaterial(dv.woodcutKey);
                        if (_digitHoverLight != null)
                        {
                            _digitHoverLight.transform.position = dv.renderer.transform.position + new Vector3(0f, 0.05f, -0.14f);
                            _digitHoverLight.intensity = 6.5f;
                        }
                        if (_audio != null)
                        {
                            _audio.PlayGuillotineBladeRatchet();
                        }
                    }

                    SeverPenaltySummary prev = ComputeSeverPreview(snap.Digits, marker.handSide, marker.digitIndex);
                    title = (marker.handSide == HandSide.Left ? "LEFT L" : "RIGHT R") + (marker.digitIndex + 1);
                    string odNote = prev.TotalRemainingFunctional < PressConstants.BloodInkOverdriveFingerThreshold
                        ? " | OVERDRIVE +" + ((PressConstants.BloodInkOverdriveFingerThreshold - prev.TotalRemainingFunctional) * PressConstants.BloodInkOverdrivePerStack).ToString("0.00") + "x"
                        : string.Empty;
                    detail = prev.IsGameOver
                        ? "FINAL DIGIT -- OPERATOR INCAPACITATED"
                        : "PENALTY: " + FormatPenaltyKind(prev.HandPenalty) + " | BI x" + prev.BloodInkMult.ToString("0.00") + odNote;
                    alert = true;
                    return;
                }
            }

            ClearHoveredDigitHighlight();
            title = marker.hoverTitle ?? string.Empty;
            detail = marker.hoverDetail ?? string.Empty;
            alert = marker.kind == InteractableKind.DecreeSlip || marker.kind == InteractableKind.EarlyDispatchPlunger;
        }

        private void ClearHoveredDigitHighlight()
        {
            if (_hoveredDigit != null && _hoveredDigit.renderer != null && _textures != null)
            {
                _hoveredDigit.renderer.sharedMaterial = _textures.GetWoodcutHandMaterial(_hoveredDigit.woodcutKey);
            }
            if (_digitHoverLight != null)
            {
                _digitHoverLight.intensity = 0f;
            }
            _hoveredDigit = null;
        }

        private Material GetBoostedCensorRedHoverMaterial(string woodcutKey)
        {
            string key = string.IsNullOrEmpty(woodcutKey) ? WoodcutPrintArt.HandFingerIntact : woodcutKey;
            Material cached;
            if (_boostedHoverMats.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            Material src = _textures.GetHandHoverMaterial(key);
            Material mat = new Material(src);
            mat.name = src.name + "_BoostedCensorRed";
            mat.SetColor(PropBaseColor, Color.Lerp(DeadpressPalette.CensorRed, DeadpressPalette.AgedNewsprint, 0.16f));
            Texture baseTex = src.HasProperty(PropBaseMap) ? src.GetTexture(PropBaseMap) : null;
            if (baseTex != null)
            {
                mat.SetTexture(PropBaseMap, baseTex);
                mat.SetTexture(PropEmissionMap, baseTex);
            }
            Color glow = DeadpressPalette.CensorRed * 2.0f;
            glow.a = 1f;
            mat.SetColor(PropEmissionColor, glow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            _ownedMaterials.Add(mat);
            _boostedHoverMats[key] = mat;
            return mat;
        }

        private IEnumerator PullSequenceRoutine(PullResult result, Action onComplete)
        {
            _isAnimating = true;
            ClearAllHighlights();

            // Trigger heat-amplified overhead lamp swing impulse
            _lampSwingVelocity += Mathf.Lerp(1.6f, 6.2f, _heatLevel01) * ((result.PullIndex & 1) == 0 ? 1f : -1f);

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

            if (_audio != null) _audio.PlayLeverClunk();
            yield return AnimateLeverThrow(1.0f, 0.16f * Mathf.Min(1.6f, _leverDragFactor));
            TriggerShake(0.025f);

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
                if (!held)
                {
                    SetColumnProofPlatesVisible(col, false, false, null);
                }
                stopTimes[col] = baseStop + col * stagger;
                if (col == PressConstants.Cols - 1 && col5SlowRoll)
                {
                    stopTimes[col] += 0.56f;
                }
            }

            float leverReturnDuration = 0.32f * Mathf.Min(1.6f, _leverDragFactor);
            float leverStartAngle = _leverCurrentAngle;
            bool allStopped = false;

            while (!allStopped)
            {
                float dt = Time.deltaTime;
                elapsed += dt;

                float leverT = Mathf.Clamp01(elapsed / leverReturnDuration);
                float leverEase = Ease.OutBack(leverT);
                _leverCurrentAngle = Mathf.LerpUnclamped(leverStartAngle, _leverBaseAngle, leverEase);
                if (_leverPivot != null)
                {
                    _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
                }
                _rightHandReachOffset = Vector3.Lerp(new Vector3(0.32f, 0.22f, 0.28f), Vector3.zero, Ease.OutCubic(leverT));

                if (col5SlowRoll && !slowRollStarted && !spinning[3])
                {
                    slowRollStarted = true;
                    _camZoomTarget = 0.36f;
                    if (_audio != null) _audio.PlayNearMissSlowRoll();
                }

                allStopped = true;
                for (int col = 0; col < PressConstants.Cols; col++)
                {
                    if (!spinning[col]) continue;

                    if (elapsed >= stopTimes[col])
                    {
                        spinning[col] = false;
                        ApplyColumnFinalGlyphs(col, result);
                        SetColumnProofPlatesVisible(col, true, true, result);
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

            GlyphId[] finalFlat = result.ToFlatGridCopy();
            Array.Copy(finalFlat, _lastDisplayedGrid, PressConstants.CellCount);
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    _lastDisplayedDieActive[col * PressConstants.Rows + row] = result.IsCellDieActive(col, row);
                }
            }

            _hasShownPullGrid = true;
            _camZoomTarget = 0f;
            _rightHandReachOffset = Vector3.zero;
            if (_leverPivot != null)
            {
                _leverCurrentAngle = _leverBaseAngle;
                _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            }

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
                float scale = 1f + 0.20f * Ease.Pulse(p, 0.7f);
                if (cells != null)
                {
                    for (int i = 0; i < cells.Count; i++)
                    {
                        GridCoord c = cells[i];
                        if (c.Col >= 0 && c.Col < PressConstants.Cols && c.Row >= 0 && c.Row < PressConstants.Rows)
                        {
                            GameObject frame = _highlightFrames[c.Col, c.Row];
                            if (frame != null) frame.transform.localScale = Vector3.one * scale;
                            ProofPlateVisual pv = _proofPlates[c.Col, c.Row];
                            if (pv != null && pv.plateTransform != null && pv.isActive)
                            {
                                pv.plateTransform.localScale = new Vector3(scale, scale, 1f);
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
                        ProofPlateVisual pv = _proofPlates[c.Col, c.Row];
                        if (pv != null && pv.plateTransform != null && pv.isActive)
                        {
                            pv.plateTransform.localScale = Vector3.one;
                        }
                    }
                }
            }
        }

        private IEnumerator AnimateLeverThrow(float fraction, float duration)
        {
            float startAngle = _leverCurrentAngle;
            float endAngle = Mathf.Lerp(_leverBaseAngle, LeverPullAngle, fraction);
            Vector3 startReach = _rightHandReachOffset;
            Vector3 endReach = new Vector3(0.32f * fraction, 0.22f * fraction, 0.28f * fraction);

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

            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.deltaTime;
                if (_guillotineBlade != null)
                {
                    float jitterX = Mathf.Sin(t * 95f) * 0.012f;
                    _guillotineBlade.localPosition = new Vector3(jitterX, BladeIdleY + 0.06f * (t / 0.22f), 0f);
                }
                yield return null;
            }

            t = 0f;
            while (t < 0.13f)
            {
                t += Time.deltaTime;
                float p = Ease.InQuad(Mathf.Clamp01(t / 0.13f));
                if (_guillotineBlade != null)
                {
                    _guillotineBlade.localPosition = new Vector3(0f, Mathf.Lerp(BladeIdleY + 0.06f, BladeDropY, p), 0f);
                }
                yield return null;
            }

            // Impact: full RedFlash + shake + persistent BloodInk splatter + swap digit to bandaged stub
            BunkerDitherRendererFeature.RedFlash = 1.0f;
            TriggerShake(0.11f);
            SpawnBloodInkStain(side, digitIndex);
            SetSingleDigitVisual(side, digitIndex, DigitStatus.BandagedStub, ProstheticKind.None, false);

            yield return new WaitForSeconds(0.28f);

            t = 0f;
            while (t < 0.42f)
            {
                t += Time.deltaTime;
                float p = Ease.OutCubic(Mathf.Clamp01(t / 0.42f));
                if (_guillotineBlade != null)
                {
                    _guillotineBlade.localPosition = new Vector3(0f, Mathf.Lerp(BladeDropY, BladeIdleY, p), 0f);
                }
                yield return null;
            }

            _bladeCurrentY = BladeIdleY;
            if (_guillotineBlade != null)
            {
                _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);
            }

            _isAnimating = false;
            _activeSequence = null;
            if (onComplete != null) onComplete();
        }

        private void SpawnBloodInkStain(HandSide side, int digitIndex)
        {
            if (_textures == null || _textures.BloodInkStainDecalMaterial == null || _rigRoot == null)
            {
                return;
            }
            float baseX = side == HandSide.Left ? -0.62f : 0.02f;
            float sign = side == HandSide.Left ? 1f : -1f;
            float offsetX = (0.066f - digitIndex * 0.028f) * sign * 1.45f;
            float y = 0.228f + _spawnedBloodStains.Count * 0.002f;
            float z = -0.34f + ((digitIndex & 1) == 0 ? 0.03f : -0.02f);
            float scale = 0.26f + (digitIndex % 3) * 0.04f;
            float yaw = (digitIndex * 67f + (side == HandSide.Left ? 12f : 143f)) % 360f;

            Mesh quad = CreateQuadMesh(scale, scale);
            GameObject stainGo = AddMeshGameObject(
                "BloodInkStain_" + _spawnedBloodStains.Count,
                _rigRoot,
                new Vector3(baseX + offsetX, y, z),
                Quaternion.Euler(90f, yaw, 0f),
                quad,
                _textures.BloodInkStainDecalMaterial);
            MeshRenderer mr = stainGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            _spawnedBloodStains.Add(stainGo);
        }

        private void ClearBloodStains()
        {
            for (int i = 0; i < _spawnedBloodStains.Count; i++)
            {
                SafeDestroy(_spawnedBloodStains[i]);
            }
            _spawnedBloodStains.Clear();
        }

        private void GetStationPose(BunkerStation station, out Vector3 pos, out Quaternion rot)
        {
            Vector3 target;
            if (station == BunkerStation.LeftCrucible)
            {
                pos = LeftCrucibleCameraPosition;
                target = LeftCrucibleCameraTarget;
            }
            else if (station == BunkerStation.RightDumbwaiter)
            {
                pos = RightDumbwaiterCameraPosition;
                target = RightDumbwaiterCameraTarget;
            }
            else
            {
                pos = DefaultCameraPosition;
                target = DefaultCameraTarget;
            }
            rot = Quaternion.LookRotation((target - pos).normalized, Vector3.up);
        }

        private void BeginCameraPose(Vector3 targetPos, Quaternion targetRot, bool immediate)
        {
            _camTargetPos = targetPos;
            _camTargetRot = targetRot;
            if (immediate)
            {
                _cameraTweenActive = false;
                _camBasePos = targetPos;
                _camBaseRot = targetRot;
                if (_targetCamera != null)
                {
                    _targetCamera.transform.position = targetPos;
                    _targetCamera.transform.rotation = targetRot;
                }
            }
            else
            {
                _camTweenStartPos = _camBasePos;
                _camTweenStartRot = _camBaseRot;
                _cameraTweenElapsed = 0f;
                _cameraTweenActive = true;
            }
        }

        private void TriggerShake(float amplitude)
        {
            if (amplitude > _shakeAmplitude)
            {
                _shakeAmplitude = amplitude;
            }
        }

        private void ApplyGridImmediateInternal(GlyphId[] flatGrid, bool[] dieActiveMask)
        {
            if (_drums == null || flatGrid == null || flatGrid.Length != PressConstants.CellCount)
            {
                return;
            }

            Array.Copy(flatGrid, _lastDisplayedGrid, PressConstants.CellCount);
            if (dieActiveMask != null && dieActiveMask.Length == PressConstants.CellCount)
            {
                Array.Copy(dieActiveMask, _lastDisplayedDieActive, PressConstants.CellCount);
            }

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

                if (_proofPlates != null)
                {
                    for (int row = 0; row < PressConstants.Rows; row++)
                    {
                        ProofPlateVisual pv = _proofPlates[col, row];
                        if (pv == null || pv.renderer == null) continue;
                        GlyphDef def = StarterCatalog.GetGlyph(flatGrid[col * PressConstants.Rows + row]);
                        bool hasDie = _lastDisplayedDieActive[col * PressConstants.Rows + row];
                        pv.renderer.sharedMaterial = _textures.GetProofPlateMaterial(def.Key, hasDie);
                        pv.renderer.enabled = true;
                        pv.isActive = true;
                        pv.isPunching = false;
                        pv.plateTransform.localScale = Vector3.one;
                        pv.plateTransform.localPosition = pv.restLocalPos;
                    }
                }
            }
        }

        private void SetColumnProofPlatesVisible(int col, bool visible, bool punch, PullResult result)
        {
            if (_proofPlates == null || col < 0 || col >= PressConstants.Cols) return;
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                ProofPlateVisual pv = _proofPlates[col, row];
                if (pv == null || pv.renderer == null) continue;

                pv.isActive = visible;
                pv.renderer.enabled = visible;
                if (!visible)
                {
                    pv.isPunching = false;
                    pv.plateTransform.localScale = Vector3.zero;
                    continue;
                }

                GlyphId gid = result != null ? result.GetCell(col, row) : _lastDisplayedGrid[col * PressConstants.Rows + row];
                bool hasDie = result != null ? result.IsCellDieActive(col, row) : _lastDisplayedDieActive[col * PressConstants.Rows + row];
                GlyphDef def = StarterCatalog.GetGlyph(gid);
                pv.renderer.sharedMaterial = _textures.GetProofPlateMaterial(def.Key, hasDie);

                if (punch)
                {
                    pv.punchElapsed = 0f;
                    pv.isPunching = true;
                    pv.plateTransform.localScale = new Vector3(0.76f, 0.76f, 1f);
                }
                else
                {
                    pv.isPunching = false;
                    pv.plateTransform.localScale = Vector3.one;
                    pv.plateTransform.localPosition = pv.restLocalPos;
                }
            }
        }

        private void ApplyColumnFinalGlyphs(int col, PullResult result)
        {
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                SetDrumSlotGlyph(col, RowToSlot(row), result.GetCell(col, row));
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
                    if (_proofPlates != null)
                    {
                        ProofPlateVisual pv = _proofPlates[col, row];
                        if (pv != null && pv.plateTransform != null && pv.isActive)
                        {
                            pv.plateTransform.localScale = Vector3.one;
                        }
                    }
                }
            }
        }

        private void RefreshHandDigitsAndColliders(IReadOnlyList<DigitState> digits, bool enableFingerColliders)
        {
            if (digits == null) return;
            for (int i = 0; i < digits.Count; i++)
            {
                DigitState d = digits[i];
                SetSingleDigitVisual(d.Side, d.Index, d.Status, d.Prosthetic, enableFingerColliders);
            }
        }

        private void SetSingleDigitVisual(HandSide side, int digitIndex, DigitStatus status, ProstheticKind prosthetic, bool enableCollider)
        {
            DigitVisual dv = GetDigitVisual(side, digitIndex);
            if (dv == null || dv.renderer == null) return;

            dv.status = status;
            dv.prosthetic = prosthetic;
            dv.woodcutKey = ResolveWoodcutDigitKey(status, prosthetic);
            if (_hoveredDigit != dv)
            {
                dv.renderer.sharedMaterial = _textures.GetWoodcutHandMaterial(dv.woodcutKey);
            }
            if (dv.collider != null)
            {
                dv.collider.enabled = enableCollider && status != DigitStatus.BandagedStub;
            }
        }

        private DigitVisual GetDigitVisual(HandSide side, int digitIndex)
        {
            HandVisual hand = side == HandSide.Left ? _leftHand : _rightHand;
            if (hand == null || hand.digits == null || digitIndex < 0 || digitIndex >= hand.digits.Length)
            {
                return null;
            }
            return hand.digits[digitIndex];
        }

        private static string ResolveWoodcutDigitKey(DigitStatus status, ProstheticKind prosthetic)
        {
            if (status == DigitStatus.BandagedStub)
            {
                return WoodcutPrintArt.HandBandagedStub;
            }
            if (status == DigitStatus.BrassSplint)
            {
                if (prosthetic == ProstheticKind.IronKnuckleSplint) return WoodcutPrintArt.HandIronKnuckleSplint;
                if (prosthetic == ProstheticKind.BloodNib) return WoodcutPrintArt.HandBloodNib;
                return WoodcutPrintArt.HandBrassThimble;
            }
            return WoodcutPrintArt.HandFingerIntact;
        }

        private static string ArchetypeToKey(TypeDieArchetype archetype)
        {
            switch (archetype)
            {
                case TypeDieArchetype.InkScaling: return WoodcutPrintArt.ArchetypeInkScaling;
                case TypeDieArchetype.CrucibleFlesh: return WoodcutPrintArt.ArchetypeCrucibleFlesh;
                case TypeDieArchetype.Sabotage: return WoodcutPrintArt.ArchetypeSabotage;
                default: return WoodcutPrintArt.ArchetypePressure;
            }
        }

        private static string ArchetypeShortTag(TypeDieArchetype archetype)
        {
            switch (archetype)
            {
                case TypeDieArchetype.InkScaling: return "INK";
                case TypeDieArchetype.CrucibleFlesh: return "FLESH";
                case TypeDieArchetype.Sabotage: return "SABOTAGE";
                default: return "PRESSURE";
            }
        }

        private void RefreshGearNameplate(SliceSnapshot snap)
        {
            if (_gearNameplate == null) return;
            bool shortMandate = snap != null && snap.ActiveDecree != null && snap.ActiveDecree.Id == CensorDecreeId.ShortShiftMandate;
            string fullText = shortMandate ? "5P / +1 ST" : "6P / +1 ST";
            string shortText = shortMandate ? "4P / +4S+1P" : "4P / +3 ST";
            bool isShort = _previewCycleMode == CycleMode.ShortEdition;

            _gearNameplate.text = isShort
                ? "SHORT\n" + shortText
                : "FULL\n" + fullText;
            _gearNameplate.color = isShort ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;

            if (_gearMarker != null)
            {
                _gearMarker.hoverTitle = isShort ? "GEAR: SHORT EDITION (" + shortText + ")" : "GEAR: FULL PRESS (" + fullText + ")";
                _gearMarker.hoverDetail = _cycleSelectActive
                    ? "CLICK TO TOGGLE, THEN PULL RIGHT LEVER [SPACE]"
                    : "ACTIVE MODE (" + (isShort ? "SHORT" : "FULL") + ")";
            }
        }

        private void RefreshDispatchNameplate(SliceSnapshot snap)
        {
            if (_dispatchNameplate == null || _dispatchCapRenderer == null) return;
            bool armed = snap != null && snap.CanLockInEarly;
            int bonus = snap != null ? snap.EarlyLockInBonusStamps : 0;
            _dispatchCapRenderer.sharedMaterial = armed ? _dispatchCapArmedMat : _textures.PittedIronMaterial;
            _dispatchNameplate.text = armed ? ("DISPATCH\n+" + bonus + " ST") : "DISPATCH\nLOCKED";
            _dispatchNameplate.color = armed ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;

            if (_dispatchMarker != null)
            {
                _dispatchMarker.hoverTitle = armed ? "EARLY DISPATCH (+" + bonus + " ST)" : "EARLY DISPATCH PLUNGER";
                _dispatchMarker.hoverDetail = armed
                    ? "CLICK OR [ENTER/L] TO BANK PROOF & CLAIM BONUS STAMPS"
                    : "HIT PROOF TARGET WITH 1+ PULL REMAINING TO ARM";
            }
        }

        private void RefreshLeftStation(SliceSnapshot snap)
        {
            if (snap == null) return;

            // Unassigned Type-Die rack (up to 6)
            if (_rackDies != null)
            {
                int count = snap.UnassignedDies != null ? snap.UnassignedDies.Count : 0;
                for (int i = 0; i < _rackDies.Length; i++)
                {
                    UnassignedDieVisual dv = _rackDies[i];
                    if (dv == null || dv.root == null) continue;
                    bool hasDie = i < count;
                    dv.root.SetActive(hasDie);
                    if (!hasDie) continue;

                    TypeDieDef def = snap.UnassignedDies[i];
                    bool selected = string.Equals(def.Id, _selectedUnassignedDieId, StringComparison.OrdinalIgnoreCase);
                    dv.faceRenderer.sharedMaterial = _textures.GetTypeDieFaceplateMaterial(ArchetypeToKey(def.Archetype));
                    dv.selectPip.sharedMaterial = selected ? _pipAmberMat : _pipOffMat;
                    dv.label.text = def.Name.ToUpperInvariant();
                    dv.label.color = selected ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    dv.marker.itemId = def.Id;
                    dv.marker.hoverTitle = def.Name.ToUpperInvariant() + " [" + ArchetypeShortTag(def.Archetype) + "]";
                    dv.marker.hoverDetail = (selected ? "SELECTED -- " : "CLICK TO SELECT -- ") + def.Description;
                }
            }

            // 5 Brass Drum Grafting Sockets
            if (_drumSockets != null)
            {
                for (int col = 0; col < _drumSockets.Length; col++)
                {
                    DrumSocketVisual sv = _drumSockets[col];
                    if (sv == null) continue;
                    int count = 0;
                    string topName = "EMPTY";
                    if (snap.GraftedDies != null)
                    {
                        for (int g = 0; g < snap.GraftedDies.Count; g++)
                        {
                            if (snap.GraftedDies[g].Col == col)
                            {
                                count += 1;
                                topName = snap.GraftedDies[g].Name;
                            }
                        }
                    }
                    bool readyToGraft = !string.IsNullOrEmpty(_selectedUnassignedDieId);
                    sv.rimPip.sharedMaterial = readyToGraft ? _pipAmberMat : (count > 0 ? _pipLockedMat : _pipOffMat);
                    sv.label.text = "DRUM " + RomanCols[col] + "\n<color=" + HexAgedNewsprint + ">" + count + " GRAFTED</color>";
                    sv.label.color = DeadpressPalette.LampHot;
                    sv.marker.hoverTitle = "DRUM " + RomanCols[col] + " (" + count + "/12 SLOTS)";
                    sv.marker.hoverDetail = readyToGraft
                        ? "CLICK TO GRAFT SELECTED DIE ONTO DRUM " + RomanCols[col]
                        : (count > 0 ? "TOP DIE: " + topName : "BUY & SELECT A TYPE-DIE TO GRAFT");
                }
            }

            // 3 Physical Prosthetic Molds
            if (_moldVisuals != null)
            {
                for (int i = 0; i < _moldVisuals.Length; i++)
                {
                    ProstheticMoldVisual mv = _moldVisuals[i];
                    if (mv == null) continue;
                    ProstheticOffer offer = FindProstheticOffer(snap.ProstheticOffers, mv.kind);
                    bool selected = _selectedMold == mv.kind;
                    mv.selectPip.sharedMaterial = selected ? _pipAmberMat : (offer != null && offer.CanAfford ? _pipOffMat : _pipLockedMat);
                    mv.label.color = selected ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    if (offer != null)
                    {
                        mv.marker.hoverTitle = offer.Name.ToUpperInvariant() + " (" + offer.StampCost + " ST)";
                        mv.marker.hoverDetail = (selected ? "SELECTED -- " : "") + offer.Description;
                    }
                }
            }

            // 10 Stump Anvil Targets
            if (_stumpTargets != null && snap.Digits != null)
            {
                for (int i = 0; i < _stumpTargets.Length; i++)
                {
                    StumpTargetVisual st = _stumpTargets[i];
                    if (st == null) continue;
                    DigitState ds = FindDigit(snap.Digits, st.side, st.digitIndex);
                    string code = (st.side == HandSide.Left ? "L" : "R") + (st.digitIndex + 1);
                    if (ds.Status == DigitStatus.BandagedStub)
                    {
                        st.pipRenderer.sharedMaterial = _selectedMold != ProstheticKind.None ? _pipAmberMat : _pipRedMat;
                        st.label.text = code + "\n<color=" + HexCensorRed + ">CUT</color>";
                        st.label.color = DeadpressPalette.LampHot;
                        st.marker.hoverTitle = code + " -- BANDAGED STUB";
                        st.marker.hoverDetail = _selectedMold != ProstheticKind.None
                            ? "CLICK TO SMELT " + _selectedMold.ToString().ToUpperInvariant() + " (2 ST)"
                            : "SELECT A PROSTHETIC MOLD TO FIT";
                    }
                    else if (ds.Status == DigitStatus.BrassSplint)
                    {
                        st.pipRenderer.sharedMaterial = _pipAmberMat;
                        string shortP = ds.Prosthetic == ProstheticKind.BloodNib ? "NIB"
                            : (ds.Prosthetic == ProstheticKind.IronKnuckleSplint ? "SPLT" : "THMB");
                        st.label.text = code + "\n<color=" + HexTungstenAmber + ">" + shortP + "</color>";
                        st.label.color = DeadpressPalette.LampHot;
                        st.marker.hoverTitle = code + " -- " + ds.Prosthetic.ToString().ToUpperInvariant();
                        st.marker.hoverDetail = "PROSTHETIC FITTED & FUNCTIONAL";
                    }
                    else
                    {
                        st.pipRenderer.sharedMaterial = _pipOffMat;
                        st.label.text = code + "\n<color=" + HexAgedNewsprint + ">OK</color>";
                        st.label.color = DeadpressPalette.LampHot;
                        st.marker.hoverTitle = code + " -- INTACT DIGIT";
                        st.marker.hoverDetail = "HEALTHY BIOLOGICAL DIGIT";
                    }
                }
            }
        }

        private void RefreshRightStation(SliceSnapshot snap)
        {
            if (snap == null) return;

            // Censor Decree Order Slip
            if (snap.ActiveDecree != null)
            {
                if (_decreeHeaderLabel != null)
                {
                    _decreeHeaderLabel.text = snap.ActiveDecree.Title.ToUpperInvariant();
                }
                if (_decreeBodyLabel != null)
                {
                    _decreeBodyLabel.text = "[" + snap.ActiveDecree.PenaltyTag.ToUpperInvariant() + "]\n\n"
                        + snap.ActiveDecree.RuleSummary.ToUpperInvariant();
                }
                if (_decreeMarker != null)
                {
                    _decreeMarker.hoverTitle = "DECREE: " + snap.ActiveDecree.Title.ToUpperInvariant();
                    _decreeMarker.hoverDetail = snap.ActiveDecree.RuleSummary;
                }
            }

            bool shopLocked = snap.HandPenalties != null && snap.HandPenalties.ShopDisabled;

            // 5 Brass Stamp Canisters
            if (_shopUpgrades != null && snap.Upgrades != null)
            {
                for (int i = 0; i < _shopUpgrades.Length; i++)
                {
                    ShopUpgradeVisual uv = _shopUpgrades[i];
                    if (uv == null) continue;
                    bool active = i < snap.Upgrades.Count;
                    uv.root.SetActive(active);
                    if (!active) continue;

                    UpgradeOffer offer = snap.Upgrades[i];
                    bool canBuy = offer.Available && offer.CanAfford && !shopLocked;
                    uv.marker.itemId = offer.Id;
                    uv.statusPip.sharedMaterial = offer.Purchased ? _pipOffMat : (canBuy ? _pipAmberMat : _pipLockedMat);
                    uv.valveRenderer.sharedMaterial = canBuy ? _textures.TarnishedBrassMaterial : _textures.DarkBrassMaterial;
                    string tag = offer.Purchased ? "FITTED" : (shopLocked ? "LOCKED" : offer.StampCost + " ST");
                    uv.label.text = ShortUpgradeName(offer.Kind) + "\n" + tag;
                    uv.label.color = canBuy ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    uv.marker.hoverTitle = offer.Name.ToUpperInvariant() + " (" + tag + ")";
                    uv.marker.hoverDetail = shopLocked ? "LEFT HAND UNUSABLE -- REQUISITION LOCKED" : offer.Description;
                }
            }

            // 3 Rolled Type-Die Slugs
            if (_shopTypeDies != null && snap.TypeDieOffers != null)
            {
                for (int i = 0; i < _shopTypeDies.Length; i++)
                {
                    ShopTypeDieVisual tv = _shopTypeDies[i];
                    if (tv == null) continue;
                    bool active = i < snap.TypeDieOffers.Count;
                    tv.root.SetActive(active);
                    if (!active) continue;

                    TypeDieOffer offer = snap.TypeDieOffers[i];
                    bool canBuy = !offer.Purchased && offer.CanAfford && !shopLocked;
                    tv.marker.itemId = offer.Id;
                    tv.faceRenderer.sharedMaterial = _textures.GetTypeDieFaceplateMaterial(ArchetypeToKey(offer.Archetype));
                    tv.statusPip.sharedMaterial = offer.Purchased ? _pipOffMat : (canBuy ? _pipAmberMat : _pipLockedMat);
                    string tag = offer.Purchased ? "OWNED" : (shopLocked ? "LOCKED" : offer.StampCost + " ST");
                    tv.label.text = offer.Name.ToUpperInvariant() + "\n" + ArchetypeShortTag(offer.Archetype) + " | " + tag;
                    tv.label.color = canBuy ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    tv.marker.hoverTitle = offer.Name.ToUpperInvariant() + " (" + tag + ")";
                    tv.marker.hoverDetail = offer.Description;
                }
            }

            // Next Edition Bell/Lever
            if (_advanceBeaconPip != null && _advanceNameplate != null && _advanceMarker != null)
            {
                _advanceBeaconPip.sharedMaterial = _editionClearedReady ? _pipAmberMat : _pipOffMat;
                _advanceNameplate.text = _editionClearedReady ? "NEXT EDITION\nDISPATCH" : "NEXT EDITION\nSTANDBY";
                _advanceNameplate.color = _editionClearedReady ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                _advanceMarker.hoverTitle = _editionClearedReady ? "NEXT EDITION BELL (READY)" : "EDITION DISPATCH BELL";
                _advanceMarker.hoverDetail = _editionClearedReady
                    ? "CLICK TO SEAL EDITION & ADVANCE"
                    : "CLEAR EDITION QUOTA TO RING DISPATCH";
            }
        }

        private static string ShortUpgradeName(UpgradeKind kind)
        {
            switch (kind)
            {
                case UpgradeKind.PressureRing: return "PRESS RING";
                case UpgradeKind.InkRail: return "INK RAIL";
                case UpgradeKind.BrassClamp: return "CLAMP";
                case UpgradeKind.ExtraPulls: return "+1 PULL";
                case UpgradeKind.BypassFuse: return "FUSE";
                default: return "UPGRADE";
            }
        }

        private static ProstheticOffer FindProstheticOffer(IReadOnlyList<ProstheticOffer> offers, ProstheticKind kind)
        {
            if (offers == null) return null;
            for (int i = 0; i < offers.Count; i++)
            {
                if (offers[i].Kind == kind) return offers[i];
            }
            return null;
        }

        private static DigitState FindDigit(IReadOnlyList<DigitState> digits, HandSide side, int idx)
        {
            if (digits != null)
            {
                for (int i = 0; i < digits.Count; i++)
                {
                    if (digits[i].Side == side && digits[i].Index == idx) return digits[i];
                }
            }
            return new DigitState(side, idx, DigitStatus.Intact, 0, 0);
        }

        private static SeverPenaltySummary ComputeSeverPreview(IReadOnlyList<DigitState> digits, HandSide targetSide, int targetIdx)
        {
            HandGuillotineState scratch = new HandGuillotineState();
            if (digits != null)
            {
                for (int i = 0; i < digits.Count; i++)
                {
                    DigitState d = digits[i];
                    if (d.Status == DigitStatus.BandagedStub)
                    {
                        scratch.SeverDigit(d.Side, d.Index, d.SeveredAtEdition, d.SeveredAtCycle);
                    }
                    else if (d.Status == DigitStatus.BrassSplint)
                    {
                        scratch.SeverDigit(d.Side, d.Index, d.SeveredAtEdition, d.SeveredAtCycle);
                        scratch.ApplyProsthetic(d.Side, d.Index, d.Prosthetic == ProstheticKind.None ? ProstheticKind.BrassThimble : d.Prosthetic);
                    }
                }
            }
            return scratch.SeverDigit(targetSide, targetIdx);
        }

        private static string FormatPenaltyKind(HandPenaltyKind kind)
        {
            switch (kind)
            {
                case HandPenaltyKind.StiffLever: return "STIFF LEVER";
                case HandPenaltyKind.SlipperyHold: return "SLIPPERY HOLD";
                case HandPenaltyKind.StickyClamp: return "STICKY CLAMP";
                case HandPenaltyKind.DeadTrigger: return "DEAD TRIGGER";
                case HandPenaltyKind.Unusable: return "UNUSABLE";
                default: return "NONE";
            }
        }

        private static int CountShadowCastingPlanes(HandVisual hand)
        {
            if (hand == null) return 0;
            int count = 0;
            if (hand.palmRenderer != null && hand.palmRenderer.shadowCastingMode == ShadowCastingMode.On) count += 1;
            if (hand.digits != null)
            {
                for (int i = 0; i < hand.digits.Length; i++)
                {
                    if (hand.digits[i] != null && hand.digits[i].renderer != null && hand.digits[i].renderer.shadowCastingMode == ShadowCastingMode.On)
                    {
                        count += 1;
                    }
                }
            }
            return count;
        }

        private void CreateAuxiliaryMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            _pipOffMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipOff", DeadpressPalette.CharcoalIron, DeadpressPalette.BunkerVoid, 0f, 0.25f, 0.35f);
            _pipAmberMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipAmber", DeadpressPalette.TarnishedBrass, DeadpressPalette.TungstenAmber, 0.95f, 0.65f, 0.55f);
            _pipRedMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipRed", DeadpressPalette.CensorRed, DeadpressPalette.CensorRed, 1.05f, 0.45f, 0.55f);
            _pipLockedMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipLocked", DeadpressPalette.BloodInk, DeadpressPalette.BloodInk, 0.50f, 0.1f, 0.3f);
            _dispatchCapArmedMat = CreateSolidEmissiveMaterial(litShader, "MAT_DispatchCapArmed", DeadpressPalette.TarnishedBrass, DeadpressPalette.TungstenAmber, 0.85f, 0.72f, 0.62f);
            _bulbEmissiveMat = CreateSolidEmissiveMaterial(litShader, "MAT_LampBulb", DeadpressPalette.LampHot, DeadpressPalette.LampHot, 2.4f, 0f, 0.9f);
            _frameAmberMat = CreateSolidEmissiveMaterial(litShader, "MAT_FrameAmber", DeadpressPalette.TarnishedBrass, DeadpressPalette.TungstenAmber, 1.05f, 0.45f, 0.55f);
            _frameRedMat = CreateSolidEmissiveMaterial(litShader, "MAT_FrameRed", DeadpressPalette.CensorRed, DeadpressPalette.CensorRed, 1.15f, 0.35f, 0.55f);
            _windowBackdropMat = CreateSolidEmissiveMaterial(litShader, "MAT_WindowVoid", DeadpressPalette.BunkerVoid, DeadpressPalette.BunkerVoid, 0f, 0.05f, 0.1f);

            _moltenInstanceMat = new Material(_textures.MoltenLeadEmissiveMaterial);
            _moltenInstanceMat.name = "MAT_MoltenLead_Instance";
            _ownedMaterials.Add(_moltenInstanceMat);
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

        private void ConfigureChiaroscuroLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.024f, 0.022f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = DeadpressPalette.BunkerVoid;
            RenderSettings.fogDensity = 0.072f;

            // Main overhead warm tungsten Spot Light (Center Press)
            _mainSpotLight = AddSpotLight(
                "TungstenMainSpot",
                _rigRoot,
                new Vector3(0f, 3.10f, -0.85f),
                new Vector3(0f, 1.00f, 0.42f),
                Color.Lerp(DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.45f),
                MainSpotBaseIntensity,
                10.5f,
                92f,
                48f,
                true);

            _rimSpotLight = AddSpotLight(
                "BrassBackRimSpot",
                _rigRoot,
                new Vector3(0.95f, 3.15f, 2.75f),
                new Vector3(0f, 1.15f, 0.55f),
                DeadpressPalette.TarnishedBrass,
                9.5f,
                8.5f,
                76f,
                40f,
                false);

            _deskBounceLight = AddSpotLight(
                "DeskBounceSpot",
                _rigRoot,
                new Vector3(0f, 0.42f, -1.35f),
                new Vector3(0f, 0.92f, 0.40f),
                DeadpressPalette.TungstenAmber,
                11.0f,
                4.4f,
                104f,
                58f,
                false);

            _guillotineLight = AddPointLight(
                "GuillotineLight",
                _rigRoot,
                new Vector3(-1.45f, 1.44f, -0.25f),
                DeadpressPalette.CensorRed,
                GuillotineIdleIntensity,
                4.8f);

            _bayFillLight = AddPointLight(
                "PressBayGlyphFill",
                _rigRoot,
                new Vector3(0f, 1.04f, -1.10f),
                DeadpressPalette.AgedNewsprint,
                3.6f,
                4.2f);

            _leverGrazeLight = AddPointLight(
                "LeverGrazeLight",
                _rigRoot,
                new Vector3(2.08f, 1.85f, -0.62f),
                DeadpressPalette.TarnishedBrass,
                4.6f,
                3.4f);

            _handRestFillLight = AddPointLight(
                "HandRestFillLight",
                _rigRoot,
                new Vector3(-0.30f, 1.25f, -1.15f),
                DeadpressPalette.TungstenAmber,
                3.6f,
                3.6f);

            _underChassisRedLight = AddPointLight(
                "UnderChassisRedLight",
                _rigRoot,
                new Vector3(0f, 0.14f, -0.35f),
                DeadpressPalette.CensorRed,
                0f,
                5.2f);

            _dispatchRimLight = AddPointLight(
                "EarlyDispatchRimLight",
                _rigRoot,
                new Vector3(1.78f, 0.56f, -0.52f),
                DeadpressPalette.TungstenAmber,
                0f,
                2.6f);

            _digitHoverLight = AddPointLight(
                "DigitHoverRimLight",
                _rigRoot,
                new Vector3(-0.30f, 0.35f, -0.58f),
                DeadpressPalette.CensorRed,
                0f,
                0.95f);
        }

        private Light AddSpotLight(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localLookAt,
            Color color,
            float intensity,
            float range,
            float spotAngle,
            float innerAngle,
            bool softShadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation((localLookAt - localPos).normalized, Vector3.up);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = spotAngle;
            l.innerSpotAngle = innerAngle;
            if (softShadows)
            {
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.88f;
                l.shadowBias = 0.04f;
                l.shadowNormalBias = 0.38f;
            }
            else
            {
                l.shadows = LightShadows.None;
            }
            return l;
        }

        private Light AddPointLight(string name, Transform parent, Vector3 localPos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private void BuildDeskAndWalls()
        {
            Transform env = NewGroup("Environment", _rigRoot);

            // Central stained oak tabletop (top Y = 0)
            AddBox("OakDeskTop", env, new Vector3(0f, -0.14f, 0.55f), new Vector3(7.6f, 0.28f, 4.8f), _textures.StainedOakMaterial);
            AddBox("DeskBrassEdge", env, new Vector3(0f, -0.05f, -1.86f), new Vector3(7.6f, 0.08f, 0.08f), _textures.DarkBrassMaterial);
            AddBox("DeskApron", env, new Vector3(0f, -0.55f, -1.55f), new Vector3(7.0f, 0.65f, 0.25f), _textures.CharcoalIronMaterial);
            AddBox("DeskLegLeft", env, new Vector3(-3.3f, -1.1f, -1.4f), new Vector3(0.32f, 1.8f, 0.32f), _textures.PittedIronMaterial);
            AddBox("DeskLegRight", env, new Vector3(3.3f, -1.1f, -1.4f), new Vector3(0.32f, 1.8f, 0.32f), _textures.PittedIronMaterial);

            // Widened bunker enclosure (zero blocking walls in front of left/right cameras)
            AddBox("RearWall", env, new Vector3(0f, 2.65f, 3.25f), new Vector3(21.0f, 6.4f, 0.36f), _textures.PittedIronMaterial);
            AddBox("OuterLeftWall", env, new Vector3(-10.2f, 2.65f, 0.80f), new Vector3(0.36f, 6.4f, 7.6f), _textures.PittedIronMaterial);
            AddBox("OuterRightWall", env, new Vector3(10.2f, 2.65f, 0.80f), new Vector3(0.36f, 6.4f, 7.6f), _textures.PittedIronMaterial);
            AddBox("CeilingSlab", env, new Vector3(0f, 4.95f, 0.8f), new Vector3(21.5f, 0.35f, 7.6f), _textures.CharcoalIronMaterial);

            // Subtle dark CharcoalIron wing baffles flanking CenterPress to block peripheral station bleed
            AddBox("WingBaffleLeft", env, new Vector3(-2.85f, 1.85f, 1.10f), new Vector3(0.22f, 4.20f, 2.90f), _textures.CharcoalIronMaterial);
            AddBox("WingBaffleRight", env, new Vector3(2.85f, 1.85f, 1.10f), new Vector3(0.22f, 4.20f, 2.90f), _textures.CharcoalIronMaterial);

            float[] ribXs = { -3.4f, -1.7f, 0f, 1.7f, 3.4f };
            for (int i = 0; i < ribXs.Length; i++)
            {
                AddBox("WallRib_" + i, env, new Vector3(ribXs[i], 2.5f, 2.98f), new Vector3(0.22f, 5.8f, 0.24f), _textures.CharcoalIronMaterial);
            }
            AddBox("WallCrossBeamLow", env, new Vector3(0f, 1.05f, 2.96f), new Vector3(16.0f, 0.16f, 0.20f), _textures.CharcoalIronMaterial);
            AddBox("WallCrossBeamHigh", env, new Vector3(0f, 2.82f, 2.96f), new Vector3(16.0f, 0.18f, 0.22f), _textures.CharcoalIronMaterial);

            AddCylinder("ConduitVertLeft", env, new Vector3(-2.65f, 2.4f, 2.88f), Vector3.zero, 0.045f, 5.2f, _textures.DarkBrassMaterial);
            AddCylinder("ConduitVertRight", env, new Vector3(2.65f, 2.4f, 2.88f), Vector3.zero, 0.045f, 5.2f, _textures.DarkBrassMaterial);
            AddCylinder("ConduitHoriz", env, new Vector3(0f, 2.52f, 2.86f), new Vector3(0f, 0f, 90f), 0.052f, 6.2f, _textures.TarnishedBrassMaterial);
            AddBox("ConduitJunctionL", env, new Vector3(-2.65f, 2.52f, 2.84f), new Vector3(0.22f, 0.22f, 0.16f), _textures.CharcoalIronMaterial);
            AddBox("ConduitJunctionR", env, new Vector3(2.65f, 2.52f, 2.84f), new Vector3(0.22f, 0.22f, 0.16f), _textures.CharcoalIronMaterial);
        }

        private void BuildOverheadLamp()
        {
            _overheadLampRoot = NewGroup("OverheadLamp", _rigRoot);
            _overheadLampRoot.localPosition = new Vector3(0f, 2.74f, 0.32f);

            AddCylinder("LampStem", _overheadLampRoot, new Vector3(0f, 1.35f, 0f), Vector3.zero, 0.032f, 2.4f, _textures.CharcoalIronMaterial);
            AddCylinder("LampSocket", _overheadLampRoot, new Vector3(0f, 0.22f, 0f), Vector3.zero, 0.11f, 0.22f, _textures.DarkBrassMaterial);

            Mesh shadeMesh = CreateHollowFrustumMesh(0.14f, 0.54f, 0.32f, 20);
            AddMeshObject("LampShade", _overheadLampRoot, new Vector3(0f, -0.02f, 0f), Vector3.zero, shadeMesh, _textures.CharcoalIronMaterial);

            Mesh rimMesh = CreateFrustumMesh(0.55f, 0.55f, 0.03f, 20, false);
            AddMeshObject("LampBrassRim", _overheadLampRoot, new Vector3(0f, -0.18f, 0f), Vector3.zero, rimMesh, _textures.TarnishedBrassMaterial);

            Mesh bulbMesh = CreateFrustumMesh(0.085f, 0.045f, 0.14f, 12, true);
            AddMeshObject("LampBulb", _overheadLampRoot, new Vector3(0f, -0.10f, 0f), Vector3.zero, bulbMesh, _bulbEmissiveMat);
        }

        private void BuildPressChassis()
        {
            Transform press = NewGroup("LinotypeChassis", _rigRoot);

            AddBox("PlinthBase", press, new Vector3(0f, 0.18f, 0.90f), new Vector3(3.62f, 0.36f, 1.92f), _textures.CharcoalIronMaterial);
            AddBox("PlinthBrassTrim", press, new Vector3(0f, 0.38f, 0.10f), new Vector3(3.48f, 0.06f, 0.36f), _textures.TarnishedBrassMaterial);

            // Bright AgedNewsprint proof catch-sheet lying cleanly in lower proof tray beneath 5 drums
            GameObject catchSheet = AddMeshGameObject(
                "LowerProofCatchSheet",
                press,
                new Vector3(0f, 0.425f, 0.11f),
                Quaternion.Euler(78f, 1.5f, 0f),
                CreateQuadMesh(2.58f, 0.24f),
                _textures.AgedNewsprintMaterial);
            MeshRenderer catchMr = catchSheet.GetComponent<MeshRenderer>();
            if (catchMr != null) catchMr.receiveShadows = true;

            AddBox("DrumBayBack", press, new Vector3(0f, 1.25f, 1.66f), new Vector3(3.04f, 1.66f, 0.16f), _windowBackdropMat);
            AddBox("RearHousing", press, new Vector3(0f, 1.28f, 1.92f), new Vector3(3.46f, 1.94f, 0.42f), _textures.PittedIronMaterial);

            AddBox("CheekLeft", press, new Vector3(-1.54f, 1.28f, 0.96f), new Vector3(0.20f, 1.94f, 1.60f), _textures.PittedIronMaterial);
            AddBox("CheekRight", press, new Vector3(1.54f, 1.28f, 0.96f), new Vector3(0.20f, 1.94f, 1.60f), _textures.PittedIronMaterial);

            // TarnishedBrass silhouette edge trims along cast-iron cheeks & hood edges
            AddBox("CheekEdgeTrimL", press, new Vector3(-1.65f, 1.28f, 0.17f), new Vector3(0.05f, 1.96f, 0.06f), _textures.TarnishedBrassMaterial);
            AddBox("CheekEdgeTrimR", press, new Vector3(1.65f, 1.28f, 0.17f), new Vector3(0.05f, 1.96f, 0.06f), _textures.TarnishedBrassMaterial);
            AddBox("HoodBrassLip", press, new Vector3(0f, 2.45f, 0.27f), new Vector3(3.58f, 0.05f, 0.06f), _textures.TarnishedBrassMaterial);
            AddBox("PlinthSideTrimL", press, new Vector3(-1.82f, 0.35f, 0.90f), new Vector3(0.04f, 0.05f, 1.94f), _textures.TarnishedBrassMaterial);
            AddBox("PlinthSideTrimR", press, new Vector3(1.82f, 0.35f, 0.90f), new Vector3(0.04f, 0.05f, 1.94f), _textures.TarnishedBrassMaterial);

            // Front bezel around 5x3 window
            AddBox("BezelLeft", press, new Vector3(-1.44f, 1.25f, 0.21f), new Vector3(0.14f, 1.54f, 0.14f), _textures.TarnishedBrassMaterial);
            AddBox("BezelRight", press, new Vector3(1.44f, 1.25f, 0.21f), new Vector3(0.14f, 1.54f, 0.14f), _textures.TarnishedBrassMaterial);
            AddBox("BezelTop", press, new Vector3(0f, 1.925f, 0.21f), new Vector3(3.02f, 0.18f, 0.16f), _textures.TarnishedBrassMaterial);
            AddBox("BezelBottom", press, new Vector3(0f, 0.575f, 0.21f), new Vector3(3.02f, 0.18f, 0.16f), _textures.TarnishedBrassMaterial);

            for (int d = 0; d < PressConstants.Cols - 1; d++)
            {
                float divX = -0.825f + d * ColSpacing;
                AddBox("BezelDivider_" + d, press, new Vector3(divX, 1.25f, 0.23f), new Vector3(0.036f, 1.38f, 0.08f), _textures.DarkBrassMaterial);
            }

            // Corner brass rivets along bezel and cheeks
            float[] rx = { -1.46f, 1.46f };
            float[] ry = { 0.54f, 1.00f, 1.50f, 1.96f };
            for (int ix = 0; ix < rx.Length; ix++)
            {
                for (int iy = 0; iy < ry.Length; iy++)
                {
                    AddCylinder("Rivet_" + ix + "_" + iy, press, new Vector3(rx[ix], ry[iy], 0.135f), new Vector3(90f, 0f, 0f), 0.030f, 0.04f, _textures.TarnishedBrassMaterial);
                }
            }
            for (int iy = 0; iy < 3; iy++)
            {
                float y = 0.65f + iy * 0.62f;
                AddCylinder("CheekRivetL_" + iy, press, new Vector3(-1.65f, y, 0.35f), new Vector3(0f, 0f, 90f), 0.028f, 0.04f, _textures.TarnishedBrassMaterial);
                AddCylinder("CheekRivetR_" + iy, press, new Vector3(1.65f, y, 0.35f), new Vector3(0f, 0f, 90f), 0.028f, 0.04f, _textures.TarnishedBrassMaterial);
            }

            AddBox("HoodCrown", press, new Vector3(0f, 2.28f, 1.06f), new Vector3(3.54f, 0.34f, 1.58f), _textures.CharcoalIronMaterial);
            AddBox("HoodTrimTop", press, new Vector3(0f, 2.46f, 0.96f), new Vector3(3.40f, 0.05f, 1.44f), _textures.DarkBrassMaterial);

            AddBox("MarqueeFrame", press, new Vector3(0f, 2.22f, 0.22f), new Vector3(3.34f, 0.26f, 0.12f), _textures.TarnishedBrassMaterial);
            AddBox("MarqueeInset", press, new Vector3(0f, 2.22f, 0.16f), new Vector3(3.16f, 0.18f, 0.04f), _textures.CharcoalIronMaterial);
            _marqueePressurePip = AddBox("MarqueePressurePip", press, new Vector3(0f, 2.32f, 0.13f), new Vector3(0.46f, 0.045f, 0.04f), _pipOffMat);
        }

        private void BuildCylindersAndProofPlates()
        {
            Transform drumsGroup = NewGroup("Cylinders", _rigRoot);
            _drums = new DrumVisual[PressConstants.Cols];
            _proofPlates = new ProofPlateVisual[PressConstants.Cols, PressConstants.Rows];
            _highlightFrames = new GameObject[PressConstants.Cols, PressConstants.Rows];
            _highlightFrameRenderers = new MeshRenderer[PressConstants.Cols, PressConstants.Rows][];

            Mesh drumBodyMesh = CreateCylinderMesh(DrumRadius - 0.01f, 0.46f, DrumSlots * 2);
            Mesh flangeMesh = CreateCylinderMesh(DrumRadius + 0.025f, 0.028f, DrumSlots * 2);
            Mesh glyphQuadMesh = CreateQuadMesh(0.40f, 0.40f);
            Mesh plateMesh = CreateQuadMesh(0.45f, 0.415f);
            Mesh proofPlateMesh = CreateQuadMesh(0.425f, 0.415f);

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                float colX = -1.10f + col * ColSpacing;
                Transform pivot = NewGroup("DrumPivot_" + col, drumsGroup);
                pivot.localPosition = new Vector3(colX, DrumCenterY, DrumCenterZ);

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

                    AddMeshGameObject("Plate_" + col + "_" + slot, pivot, backingPos, rot, plateMesh, _textures.CharcoalIronMaterial);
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

                // 3 crisp flat 2D proof-sheet plates + highlight frames per column
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int slot = RowToSlot(row);
                    float angle = slot * SlotAngleDeg;
                    Quaternion rot = Quaternion.Euler(angle, 0f, 0f);
                    Vector3 forwardDir = rot * Vector3.back;
                    Vector3 center = new Vector3(colX, DrumCenterY, DrumCenterZ);

                    Vector3 proofPos = center + forwardDir * (DrumRadius + 0.028f);
                    GameObject proofGo = AddMeshGameObject(
                        "ProofPlate_" + col + "_" + row,
                        drumsGroup,
                        proofPos,
                        rot,
                        proofPlateMesh,
                        _textures.GetProofPlateMaterial(ProceduralNoirTextures.GlyphFleuron, false));
                    MeshRenderer proofMr = proofGo.GetComponent<MeshRenderer>();
                    if (proofMr != null)
                    {
                        proofMr.shadowCastingMode = ShadowCastingMode.Off;
                        proofMr.receiveShadows = true;
                    }
                    _proofPlates[col, row] = new ProofPlateVisual
                    {
                        plateTransform = proofGo.transform,
                        renderer = proofMr,
                        restLocalPos = proofPos,
                        forwardLocalDir = forwardDir,
                        punchElapsed = 0f,
                        isPunching = false,
                        isActive = true
                    };

                    Vector3 framePos = center + forwardDir * (DrumRadius + 0.044f);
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

                BoxCollider bc = housing.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.08f, -0.05f);
                bc.size = new Vector3(0.44f, 0.36f, 0.36f);
                InteractableMarker marker = housing.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.Clamp;
                marker.columnIndex = col;
                marker.hoverTitle = "CLAMP C" + (col + 1);
                marker.hoverDetail = "CLICK OR [" + (col + 1) + "] TO HOLD";

                AddBox("SlotBase", housing.transform, new Vector3(0f, -0.02f, 0f), new Vector3(0.32f, 0.14f, 0.24f), _textures.PittedIronMaterial);
                AddBox("SlotBezel", housing.transform, new Vector3(0f, 0.05f, -0.02f), new Vector3(0.34f, 0.03f, 0.26f), _textures.DarkBrassMaterial);

                Transform pivot = NewGroup("TogglePivot", housing.transform);
                pivot.localPosition = new Vector3(0f, 0.04f, -0.02f);
                pivot.localRotation = Quaternion.Euler(-18f, 0f, 0f);

                AddBox("LeverStem", pivot, new Vector3(0f, 0.10f, 0f), new Vector3(0.08f, 0.20f, 0.05f), _textures.TarnishedBrassMaterial);
                MeshRenderer cap = AddBox("LeverCap", pivot, new Vector3(0f, 0.20f, 0f), new Vector3(0.18f, 0.07f, 0.09f), _textures.DarkBrassMaterial);
                MeshRenderer basePip = AddBox("BasePip", housing.transform, new Vector3(0f, 0.08f, -0.13f), new Vector3(0.14f, 0.045f, 0.035f), _pipOffMat);
                MeshRenderer marqueePip = AddBox("MarqueePip_" + col, clampGroup, new Vector3(colX, 2.22f, 0.12f), new Vector3(0.24f, 0.085f, 0.04f), _pipOffMat);

                _clamps[col] = new ClampVisual
                {
                    switchPivot = pivot,
                    switchCapRenderer = cap,
                    basePipRenderer = basePip,
                    marqueePipRenderer = marqueePip,
                    marker = marker,
                    currentAngle = -18f,
                    targetAngle = -18f
                };
            }
        }

        private void BuildCycleGearLever()
        {
            Transform gearRoot = NewGroup("CycleGearLever", _rigRoot);
            gearRoot.localPosition = new Vector3(-1.74f, 0.42f, -0.04f);

            AddBox("GearBox", gearRoot, new Vector3(0f, 0f, 0f), new Vector3(0.24f, 0.34f, 0.26f), _textures.CharcoalIronMaterial);
            AddBox("GearPlate", gearRoot, new Vector3(0f, 0.18f, -0.12f), new Vector3(0.32f, 0.08f, 0.06f), _textures.TarnishedBrassMaterial);
            _gearBeaconPip = AddBox("GearBeaconPip", gearRoot, new Vector3(0f, -0.12f, -0.14f), new Vector3(0.14f, 0.045f, 0.035f), _pipOffMat);

            _gearLeverPivot = NewGroup("GearLeverPivot", gearRoot);
            _gearLeverPivot.localPosition = new Vector3(0f, 0.06f, -0.10f);
            _gearLeverPivot.localRotation = Quaternion.Euler(0f, 0f, -28f);
            AddBox("GearStem", _gearLeverPivot, new Vector3(0f, 0.19f, 0f), new Vector3(0.05f, 0.38f, 0.05f), _textures.TarnishedBrassMaterial);
            AddCylinder("GearKnob", _gearLeverPivot, new Vector3(0f, 0.40f, 0f), new Vector3(90f, 0f, 0f), 0.06f, 0.11f, _textures.CensorRedMaterial);

            // Framed nameplate sign
            _gearNameplate = AddFramedWorldLabel(
                "GearNameplate",
                gearRoot,
                new Vector3(0f, 0.66f, -0.145f),
                Vector3.zero,
                new Vector2(0.50f, 0.23f),
                "FULL\n6P / +1 ST",
                0.60f,
                DeadpressPalette.AgedNewsprint,
                0.014f);

            GameObject hitGo = new GameObject("CycleGearHitVolume");
            hitGo.transform.SetParent(gearRoot, false);
            hitGo.transform.localPosition = new Vector3(0f, 0.28f, -0.06f);
            BoxCollider bc = hitGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.52f, 0.88f, 0.36f);
            _gearMarker = hitGo.AddComponent<InteractableMarker>();
            _gearMarker.kind = InteractableKind.CycleGearLever;
            _gearMarker.hoverTitle = "GEAR: FULL PRESS";
            _gearMarker.hoverDetail = "CLICK TO TOGGLE FULL / SHORT EDITION";
        }

        private void BuildEarlyDispatchPlunger()
        {
            Transform dispRoot = NewGroup("EarlyDispatchPlunger", _rigRoot);
            dispRoot.localPosition = new Vector3(1.78f, 0f, -0.32f);

            AddBox("PlungerPedestal", dispRoot, new Vector3(0f, 0.10f, 0f), new Vector3(0.42f, 0.20f, 0.36f), _textures.CharcoalIronMaterial);
            AddCylinder("PlungerCollar", dispRoot, new Vector3(0f, 0.21f, 0f), Vector3.zero, 0.15f, 0.06f, _textures.TarnishedBrassMaterial);

            _dispatchPlungerCap = NewGroup("PlungerCapAssembly", dispRoot);
            _dispatchPlungerCap.localPosition = new Vector3(0f, PlungerDepressedY, 0f);
            AddCylinder("PlungerStem", _dispatchPlungerCap, new Vector3(0f, -0.06f, 0f), Vector3.zero, 0.065f, 0.14f, _textures.DarkBrassMaterial);
            _dispatchCapRenderer = AddCylinder("PlungerCap", _dispatchPlungerCap, new Vector3(0f, 0.02f, 0f), Vector3.zero, 0.125f, 0.075f, _textures.PittedIronMaterial);

            _dispatchNameplate = AddFramedWorldLabel(
                "DispatchNameplate",
                dispRoot,
                new Vector3(0f, 0.14f, -0.222f),
                new Vector3(-10f, 0f, 0f),
                new Vector2(0.50f, 0.22f),
                "DISPATCH\nLOCKED",
                0.60f,
                DeadpressPalette.AgedNewsprint,
                0.014f);

            GameObject hitGo = new GameObject("EarlyDispatchHitVolume");
            hitGo.transform.SetParent(dispRoot, false);
            hitGo.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            BoxCollider bc = hitGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.48f, 0.50f, 0.42f);
            _dispatchMarker = hitGo.AddComponent<InteractableMarker>();
            _dispatchMarker.kind = InteractableKind.EarlyDispatchPlunger;
            _dispatchMarker.hoverTitle = "EARLY DISPATCH PLUNGER";
            _dispatchMarker.hoverDetail = "HIT PROOF TARGET WITH 1+ PULL LEFT TO ARM";
        }

        private void BuildThrowArmLever()
        {
            Transform leverRoot = NewGroup("ThrowArmLever", _rigRoot);
            leverRoot.localPosition = new Vector3(1.80f, 0.18f, 0.44f);

            AddBox("LeverBox", leverRoot, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.48f, 0.58f), _textures.CharcoalIronMaterial);
            AddCylinder("LeverAxle", leverRoot, new Vector3(-0.08f, 0.22f, 0f), new Vector3(0f, 0f, 90f), 0.10f, 0.36f, _textures.TarnishedBrassMaterial);

            _leverPivot = NewGroup("LeverPivot", leverRoot);
            _leverPivot.localPosition = new Vector3(0.08f, 0.22f, 0f);
            _leverPivot.localRotation = Quaternion.Euler(LeverIdleAngle, 0f, 0f);

            AddCylinder("ArmShaft", _leverPivot, new Vector3(0f, 0.72f, 0f), Vector3.zero, 0.048f, 1.44f, _textures.PittedIronMaterial);
            AddCylinder("ArmCollar", _leverPivot, new Vector3(0f, 1.24f, 0f), Vector3.zero, 0.072f, 0.12f, _textures.TarnishedBrassMaterial);
            AddCylinder("HandleGrip", _leverPivot, new Vector3(-0.14f, 1.44f, 0f), new Vector3(0f, 0f, 90f), 0.078f, 0.34f, _textures.CensorRedMaterial);
            AddCylinder("HandleEndCap", _leverPivot, new Vector3(-0.31f, 1.44f, 0f), new Vector3(0f, 0f, 90f), 0.084f, 0.04f, _textures.TarnishedBrassMaterial);

            GameObject hitGo = new GameObject("LeverHitVolume");
            hitGo.transform.SetParent(_leverPivot, false);
            hitGo.transform.localPosition = new Vector3(-0.10f, 0.96f, 0f);
            BoxCollider bc = hitGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.58f, 1.56f, 0.42f);
            InteractableMarker marker = hitGo.AddComponent<InteractableMarker>();
            marker.kind = InteractableKind.Lever;
            marker.hoverTitle = "THROW-ARM LEVER";
            marker.hoverDetail = "CLICK OR [SPACE] TO STAMP EDITION PULL";
        }

        private void BuildGuillotineProp()
        {
            // Permanent low-profile center-left oak hand-rest block
            Transform block = NewGroup("GuillotineHandRestBlock", _rigRoot);
            block.localPosition = new Vector3(-0.30f, 0f, -0.38f);
            AddBox("ChoppingBlock", block, new Vector3(0f, 0.10f, 0f), new Vector3(1.18f, 0.20f, 0.42f), _textures.StainedOakMaterial);
            AddBox("HandRestPlate", block, new Vector3(0f, 0.21f, 0.04f), new Vector3(1.06f, 0.03f, 0.30f), _textures.CharcoalIronMaterial);
            AddBox("InkTrough", block, new Vector3(0f, 0.22f, 0.08f), new Vector3(0.96f, 0.015f, 0.09f), _textures.BloodInkMaterial);
            AddBox("BlockTrimFront", block, new Vector3(0f, 0.10f, -0.215f), new Vector3(1.20f, 0.05f, 0.03f), _textures.TarnishedBrassMaterial);

            // Sliding TarnishedBrass Guillotine Frame (parks left during play, slides center during GuillotineChoice)
            _guillotineRoot = NewGroup("GuillotineFrame", _rigRoot);
            _guillotineRoot.localPosition = GuillotineParkPos;
            _guillotineRoot.localRotation = Quaternion.Euler(0f, 22f, 0f);

            AddBox("GuideLeft", _guillotineRoot, new Vector3(-0.52f, 1.08f, 0.04f), new Vector3(0.09f, 2.02f, 0.13f), _textures.TarnishedBrassMaterial);
            AddBox("GuideRight", _guillotineRoot, new Vector3(0.52f, 1.08f, 0.04f), new Vector3(0.09f, 2.02f, 0.13f), _textures.TarnishedBrassMaterial);
            AddBox("CrossbarTop", _guillotineRoot, new Vector3(0f, 2.08f, 0.04f), new Vector3(1.18f, 0.14f, 0.18f), _textures.DarkBrassMaterial);

            _guillotineBlade = NewGroup("BladeAssembly", _guillotineRoot);
            _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);

            Mesh bladeMesh = CreateAngledBladeMesh(0.96f, 0.44f, 0.28f, 0.032f);
            AddMeshObject("SteelBlade", _guillotineBlade, new Vector3(0f, 0f, 0.04f), Vector3.zero, bladeMesh, _textures.GuillotineSteelMaterial);
            AddBox("BladeSpine", _guillotineBlade, new Vector3(0f, 0.20f, 0.04f), new Vector3(0.98f, 0.07f, 0.06f), _textures.DarkBrassMaterial);
            for (int r = 0; r < 5; r++)
            {
                float rx = -0.36f + r * 0.18f;
                AddCylinder("BladeRivet_" + r, _guillotineBlade, new Vector3(rx, 0.20f, 0f), new Vector3(90f, 0f, 0f), 0.022f, 0.04f, _textures.TarnishedBrassMaterial);
            }
        }

        private void BuildRightApronOilProp()
        {
            Transform vat = NewGroup("CenterInkVat", _rigRoot);
            vat.localPosition = new Vector3(2.36f, 0f, 0.96f);
            AddCylinder("InkVatBody", vat, new Vector3(0f, 0.24f, 0f), Vector3.zero, 0.26f, 0.48f, _textures.PittedIronMaterial);
            AddCylinder("InkVatRim", vat, new Vector3(0f, 0.49f, 0f), Vector3.zero, 0.28f, 0.05f, _textures.TarnishedBrassMaterial);
            AddCylinder("InkSurface", vat, new Vector3(0f, 0.485f, 0f), Vector3.zero, 0.23f, 0.02f, _textures.BloodInkMaterial);
            AddCylinder("GaugeStem", vat, new Vector3(-0.20f, 0.65f, 0.05f), Vector3.zero, 0.03f, 0.34f, _textures.DarkBrassMaterial);
            AddCylinder("GaugeDial", vat, new Vector3(-0.20f, 0.84f, 0.05f), new Vector3(90f, 0f, 0f), 0.12f, 0.06f, _textures.TarnishedBrassMaterial);
        }

        private void BuildForegroundHands()
        {
            Transform handsGroup = NewGroup("WoodcutHandsRoot", _rigRoot);
            _leftHand = BuildSingleHand("LeftWoodcutHand", handsGroup, HandSide.Left, LeftHandDeskPos, LeftHandDeskEuler);
            _rightHand = BuildSingleHand("RightWoodcutHand", handsGroup, HandSide.Right, RightHandDeskPos, RightHandDeskEuler);
        }

        private HandVisual BuildSingleHand(string groupName, Transform parent, HandSide side, Vector3 startPos, Vector3 startEuler)
        {
            bool isLeft = side == HandSide.Left;
            Transform handRoot = NewGroup(groupName, parent);
            handRoot.localPosition = startPos;
            handRoot.localRotation = Quaternion.Euler(startEuler);
            handRoot.localScale = Vector3.one * 1.55f;

            Mesh palmQuad = CreateQuadMesh(0.24f, 0.24f);
            Mesh digitQuad = CreateQuadMesh(0.072f, 0.118f);

            Material palmMat = isLeft ? _textures.WoodcutLeftPalmMaterial : _textures.WoodcutRightPalmMaterial;
            GameObject palmGo = AddMeshGameObject("Palm", handRoot, Vector3.zero, Quaternion.identity, palmQuad, palmMat);
            MeshRenderer palmMr = palmGo.GetComponent<MeshRenderer>();
            if (palmMr != null)
            {
                palmMr.shadowCastingMode = ShadowCastingMode.On;
                palmMr.receiveShadows = true;
            }

            float sign = isLeft ? 1f : -1f;
            Vector3[] digitOffsets =
            {
                new Vector3(0.078f * sign, 0.020f, -0.008f),
                new Vector3(0.050f * sign, 0.088f, -0.006f),
                new Vector3(0.014f * sign, 0.098f, -0.004f),
                new Vector3(-0.022f * sign, 0.090f, -0.006f),
                new Vector3(-0.056f * sign, 0.072f, -0.008f)
            };
            float[] digitAngles = { -34f * sign, -10f * sign, -2f * sign, 7f * sign, 16f * sign };
            float[] digitScales = { 0.90f, 0.96f, 1.04f, 0.96f, 0.84f };

            DigitVisual[] digits = new DigitVisual[PressConstants.MaxDigitsPerHand];
            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                GameObject dg = AddMeshGameObject(
                    "Digit_" + i,
                    handRoot,
                    digitOffsets[i],
                    Quaternion.Euler(0f, 0f, digitAngles[i]),
                    digitQuad,
                    _textures.WoodcutFingerIntactMaterial);
                dg.transform.localScale = new Vector3(digitScales[i], digitScales[i], 1f);
                MeshRenderer mr = dg.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }

                BoxCollider bc = dg.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.068f, 0.118f, 0.055f);
                bc.enabled = false;

                InteractableMarker marker = dg.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.GuillotineFinger;
                marker.handSide = side;
                marker.digitIndex = i;
                marker.hoverTitle = (isLeft ? "LEFT L" : "RIGHT R") + (i + 1);
                marker.hoverDetail = "CLICK TO SEVER DIGIT";

                digits[i] = new DigitVisual
                {
                    renderer = mr,
                    collider = bc,
                    marker = marker,
                    woodcutKey = WoodcutPrintArt.HandFingerIntact,
                    status = DigitStatus.Intact,
                    prosthetic = ProstheticKind.None
                };
            }

            return new HandVisual
            {
                root = handRoot,
                currentPos = startPos,
                currentRot = Quaternion.Euler(startEuler),
                palmRenderer = palmMr,
                digits = digits
            };
        }

        private void BuildLeftCrucibleStation()
        {
            _leftStationRoot = NewGroup("LeftCrucibleStation", _rigRoot);
            _leftStationRoot.position = LeftStationOrigin;
            _leftStationRoot.rotation = Quaternion.LookRotation(new Vector3(-1.60f, 0f, 3.00f), Vector3.up);

            // Station lighting
            _crucibleStationSpot = AddSpotLight(
                "CrucibleStationSpot",
                _leftStationRoot,
                new Vector3(0.20f, 2.85f, -1.65f),
                new Vector3(0f, 0.65f, 0.15f),
                Color.Lerp(DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.35f),
                27f,
                7.6f,
                84f,
                46f,
                false);
            _moltenPointLight = AddPointLight(
                "MoltenEmberLight",
                _leftStationRoot,
                new Vector3(-1.55f, 0.96f, 0.14f),
                DeadpressPalette.TungstenAmber,
                5.8f,
                4.8f);
            _crucibleRimLight = AddPointLight(
                "CrucibleRimLight",
                _leftStationRoot,
                new Vector3(1.66f, 1.56f, -0.95f),
                DeadpressPalette.TarnishedBrass,
                6.8f,
                4.8f);
            AddPointLight(
                "MoldShelfFillLight",
                _leftStationRoot,
                new Vector3(1.66f, 0.96f, -0.35f),
                DeadpressPalette.LampHot,
                4.2f,
                2.8f);

            // Workbench & back iron wall panel
            AddBox("CrucibleBenchTop", _leftStationRoot, new Vector3(0f, -0.14f, 0.0f), new Vector3(4.8f, 0.28f, 2.0f), _textures.StainedOakMaterial);
            AddBox("CrucibleBenchLip", _leftStationRoot, new Vector3(0f, -0.04f, -1.01f), new Vector3(4.8f, 0.08f, 0.06f), _textures.TarnishedBrassMaterial);
            AddBox("CrucibleWallPanel", _leftStationRoot, new Vector3(0f, 1.95f, 1.05f), new Vector3(5.2f, 4.4f, 0.28f), _textures.PittedIronMaterial);
            AddBox("CrucibleWallRibL", _leftStationRoot, new Vector3(-2.1f, 1.95f, 0.90f), new Vector3(0.20f, 4.4f, 0.20f), _textures.CharcoalIronMaterial);
            AddBox("CrucibleWallRibR", _leftStationRoot, new Vector3(2.1f, 1.95f, 0.90f), new Vector3(0.20f, 4.4f, 0.20f), _textures.CharcoalIronMaterial);
            AddCylinder("CrucibleExhaustPipe", _leftStationRoot, new Vector3(-1.58f, 2.25f, 0.80f), Vector3.zero, 0.16f, 2.6f, _textures.CharcoalIronMaterial);

            // Hero Molten Lead Crucible cauldron
            Transform pot = NewGroup("MoltenLeadCrucible", _leftStationRoot);
            pot.localPosition = new Vector3(-1.58f, 0f, 0.20f);
            for (int i = 0; i < 3; i++)
            {
                float ang = (i * 120f + 25f) * Mathf.Deg2Rad;
                AddBox("Foot_" + i, pot, new Vector3(Mathf.Cos(ang) * 0.28f, 0.08f, Mathf.Sin(ang) * 0.28f), new Vector3(0.10f, 0.16f, 0.10f), _textures.CharcoalIronMaterial);
            }
            AddMeshObject("CauldronBody", pot, new Vector3(0f, 0.36f, 0f), Vector3.zero, CreateFrustumMesh(0.42f, 0.30f, 0.52f, 18, true), _textures.PittedIronMaterial);
            AddMeshObject("CauldronRim", pot, new Vector3(0f, 0.62f, 0f), Vector3.zero, CreateFrustumMesh(0.44f, 0.44f, 0.07f, 18, false), _textures.TarnishedBrassMaterial);
            AddMeshObject("MoltenSurface", pot, new Vector3(0f, 0.61f, 0f), Vector3.zero, CreateCylinderMesh(0.39f, 0.025f, 18), _moltenInstanceMat);
            AddCylinder("LadleHandle", pot, new Vector3(0.28f, 0.76f, -0.05f), new Vector3(0f, 0f, -50f), 0.028f, 0.72f, _textures.CharcoalIronMaterial);
            AddFramedWorldLabel("CrucibleTitle", _leftStationRoot, new Vector3(-1.80f, 1.48f, 0.46f), Vector3.zero, new Vector2(1.06f, 0.22f), "MOLTEN CRUCIBLE", 0.88f, DeadpressPalette.LampHot, 0.016f);

            // 5 Brass Drum Grafting Sockets (DRUM I..V)
            AddBox("SocketRail", _leftStationRoot, new Vector3(-0.30f, 1.30f, 0.74f), new Vector3(2.24f, 0.36f, 0.14f), _textures.CharcoalIronMaterial);
            _drumSockets = new DrumSocketVisual[PressConstants.Cols];
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                float sx = -1.18f + col * 0.44f;
                GameObject sockGo = new GameObject("DrumGraftSocket_" + col);
                sockGo.transform.SetParent(_leftStationRoot, false);
                sockGo.transform.localPosition = new Vector3(sx, 1.30f, 0.64f);

                BoxCollider bc = sockGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.38f, 0.38f, 0.24f);
                InteractableMarker marker = sockGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.DrumGraftSocket;
                marker.columnIndex = col;
                marker.hoverTitle = "DRUM " + RomanCols[col];
                marker.hoverDetail = "SELECT UNASSIGNED DIE TO GRAFT";

                AddCylinder("SocketBezel", sockGo.transform, Vector3.zero, new Vector3(90f, 0f, 0f), 0.12f, 0.06f, _textures.TarnishedBrassMaterial);
                MeshRenderer pip = AddBox("SocketPip", sockGo.transform, new Vector3(0f, 0.12f, -0.05f), new Vector3(0.14f, 0.045f, 0.03f), _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "SocketLabel",
                    sockGo.transform,
                    new Vector3(0f, -0.22f, -0.072f),
                    Vector3.zero,
                    new Vector2(0.41f, 0.22f),
                    "DRUM " + RomanCols[col] + "\n<color=" + HexAgedNewsprint + ">0 GRAFTED</color>",
                    0.60f,
                    DeadpressPalette.LampHot,
                    0.007f);

                _drumSockets[col] = new DrumSocketVisual { rimPip = pip, label = lbl, marker = marker };
            }

            // Slanted oak Die Rack holding up to 6 unassigned dies
            AddBox("DieRackBoard", _leftStationRoot, new Vector3(-0.30f, 0.48f, 0.30f), new Vector3(2.04f, 0.46f, 0.14f), _textures.StainedOakMaterial);
            AddBox("DieRackTrim", _leftStationRoot, new Vector3(-0.30f, 0.26f, 0.22f), new Vector3(2.06f, 0.05f, 0.16f), _textures.TarnishedBrassMaterial);
            AddFramedWorldLabel("DieRackTitle", _leftStationRoot, new Vector3(-0.30f, 0.81f, 0.44f), Vector3.zero, new Vector2(1.46f, 0.19f), "UNASSIGNED DIE RACK", 0.76f, DeadpressPalette.LampHot, 0.014f);

            _rackDies = new UnassignedDieVisual[MaxUnassignedDieRackSlots];
            Mesh faceQuad = CreateQuadMesh(0.24f, 0.24f);
            for (int i = 0; i < MaxUnassignedDieRackSlots; i++)
            {
                float dx = -1.125f + i * 0.33f;
                GameObject dieGo = new GameObject("UnassignedDieSlot_" + i);
                dieGo.transform.SetParent(_leftStationRoot, false);
                dieGo.transform.localPosition = new Vector3(dx, 0.48f, 0.18f);

                BoxCollider bc = dieGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.26f, 0.34f, 0.18f);
                InteractableMarker marker = dieGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.UnassignedDie;
                marker.slotIndex = i;

                AddBox("DieSlugBlock", dieGo.transform, Vector3.zero, new Vector3(0.24f, 0.24f, 0.10f), _textures.DarkBrassMaterial);
                GameObject faceGo = AddMeshGameObject("DieFaceplate", dieGo.transform, new Vector3(0f, 0f, -0.055f), Quaternion.identity, faceQuad, _textures.GetTypeDieFaceplateMaterial(WoodcutPrintArt.ArchetypePressure));
                MeshRenderer pip = AddBox("DieSelectPip", dieGo.transform, new Vector3(0f, 0.14f, -0.06f), new Vector3(0.16f, 0.04f, 0.03f), _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "DieLabel",
                    dieGo.transform,
                    new Vector3(0f, -0.17f, -0.08f),
                    Vector3.zero,
                    new Vector2(0.31f, 0.17f),
                    "DIE",
                    0.37f,
                    DeadpressPalette.AgedNewsprint,
                    0.008f);

                dieGo.SetActive(false);
                _rackDies[i] = new UnassignedDieVisual
                {
                    root = dieGo,
                    faceRenderer = faceGo.GetComponent<MeshRenderer>(),
                    selectPip = pip,
                    label = lbl,
                    marker = marker
                };
            }

            // 3 Physical Prosthetic Molds on right iron shelf
            AddBox("MoldShelf", _leftStationRoot, new Vector3(1.66f, 0.56f, 0.32f), new Vector3(1.28f, 0.08f, 0.54f), _textures.CharcoalIronMaterial);
            AddFramedWorldLabel("MoldShelfTitle", _leftStationRoot, new Vector3(1.66f, 1.04f, 0.56f), Vector3.zero, new Vector2(1.20f, 0.20f), "PROSTHETIC MOLDS (2 ST)", 0.64f, DeadpressPalette.LampHot, 0.014f);

            _moldVisuals = new ProstheticMoldVisual[OrderedMolds.Length];
            string[] moldNames =
            {
                "THIMBLE\n<color=" + HexAgedNewsprint + ">2 ST</color>",
                "SPLINT\n<color=" + HexAgedNewsprint + ">2 ST</color>",
                "BLOOD NIB\n<color=" + HexAgedNewsprint + ">2 ST</color>"
            };
            for (int m = 0; m < OrderedMolds.Length; m++)
            {
                ProstheticKind kind = OrderedMolds[m];
                float mx = 1.25f + m * 0.41f;
                GameObject moldGo = new GameObject("ProstheticMold_" + kind);
                moldGo.transform.SetParent(_leftStationRoot, false);
                moldGo.transform.localPosition = new Vector3(mx, 0.72f, 0.24f);

                BoxCollider bc = moldGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.32f, 0.38f, 0.28f);
                InteractableMarker marker = moldGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.ProstheticMold;
                marker.prostheticKind = kind;

                Material bodyMat = kind == ProstheticKind.BloodNib ? _textures.BloodInkMaterial
                    : (kind == ProstheticKind.IronKnuckleSplint ? _textures.PittedIronMaterial : _textures.TarnishedBrassMaterial);
                AddBox("MoldBase", moldGo.transform, new Vector3(0f, -0.09f, 0f), new Vector3(0.24f, 0.08f, 0.20f), _textures.DarkBrassMaterial);
                AddCylinder("MoldForm", moldGo.transform, new Vector3(0f, 0.05f, 0f), Vector3.zero, 0.085f, 0.22f, bodyMat);
                MeshRenderer pip = AddBox("MoldPip", moldGo.transform, new Vector3(0f, 0.19f, -0.04f), new Vector3(0.14f, 0.04f, 0.03f), _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "MoldLabel",
                    moldGo.transform,
                    new Vector3(0f, -0.19f, -0.225f),
                    new Vector3(-8f, 0f, 0f),
                    new Vector2(0.36f, 0.19f),
                    moldNames[m],
                    0.56f,
                    DeadpressPalette.LampHot,
                    0.010f);

                _moldVisuals[m] = new ProstheticMoldVisual { kind = kind, selectPip = pip, label = lbl, marker = marker };
            }

            // 10 Clickable Stump Anvil Targets (L1..L5 / R1..R5)
            AddBox("StumpAnvilMat", _leftStationRoot, new Vector3(0.11f, 0.02f, -0.46f), new Vector3(2.62f, 0.04f, 0.44f), _textures.CharcoalIronMaterial);
            _stumpTargets = new StumpTargetVisual[PressConstants.TotalDigits];
            int write = 0;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                HandSide side = sideIdx == 0 ? HandSide.Left : HandSide.Right;
                float startX = sideIdx == 0 ? -0.98f : 0.28f;
                for (int d = 0; d < PressConstants.MaxDigitsPerHand; d++)
                {
                    float tx = startX + d * 0.23f;
                    GameObject stGo = new GameObject("StumpTarget_" + side + "_" + d);
                    stGo.transform.SetParent(_leftStationRoot, false);
                    stGo.transform.localPosition = new Vector3(tx, 0.09f, -0.46f);

                    BoxCollider bc = stGo.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.20f, 0.22f, 0.34f);
                    InteractableMarker marker = stGo.AddComponent<InteractableMarker>();
                    marker.kind = InteractableKind.CrucibleStumpTarget;
                    marker.handSide = side;
                    marker.digitIndex = d;

                    AddCylinder("AnvilSocket", stGo.transform, new Vector3(0f, -0.02f, 0f), Vector3.zero, 0.068f, 0.08f, _textures.DarkBrassMaterial);
                    MeshRenderer pip = AddBox("StumpPip", stGo.transform, new Vector3(0f, 0.04f, -0.02f), new Vector3(0.10f, 0.045f, 0.08f), _pipOffMat);
                    TextMeshPro lbl = AddFramedWorldLabel(
                        "StumpLabel",
                        stGo.transform,
                        new Vector3(0f, 0.11f, -0.18f),
                        new Vector3(-10f, 0f, 0f),
                        new Vector2(0.21f, 0.17f),
                        (side == HandSide.Left ? "L" : "R") + (d + 1) + "\n<color=" + HexAgedNewsprint + ">OK</color>",
                        0.56f,
                        DeadpressPalette.LampHot,
                        0.006f);

                    _stumpTargets[write++] = new StumpTargetVisual
                    {
                        side = side,
                        digitIndex = d,
                        pipRenderer = pip,
                        label = lbl,
                        marker = marker
                    };
                }
            }
        }

        private void BuildRightDumbwaiterStation()
        {
            _rightStationRoot = NewGroup("RightDumbwaiterStation", _rigRoot);
            _rightStationRoot.position = RightStationOrigin;
            _rightStationRoot.rotation = Quaternion.LookRotation(new Vector3(1.60f, 0f, 3.00f), Vector3.up);

            // Station lighting
            _dumbwaiterStationSpot = AddSpotLight(
                "DumbwaiterStationSpot",
                _rightStationRoot,
                new Vector3(0.0f, 2.85f, -1.65f),
                new Vector3(0f, 0.78f, 0.12f),
                Color.Lerp(DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.42f),
                29f,
                7.8f,
                86f,
                48f,
                false);
            _decreePaperFill = AddPointLight(
                "DecreePaperFill",
                _rightStationRoot,
                new Vector3(-1.42f, 1.08f, -0.45f),
                DeadpressPalette.AgedNewsprint,
                2.7f,
                3.6f);
            _editionBellLight = AddPointLight(
                "EditionBellLight",
                _rightStationRoot,
                new Vector3(1.56f, 0.72f, -0.45f),
                DeadpressPalette.TungstenAmber,
                0.8f,
                3.4f);

            // Counter & back iron panel + pneumatic brass tubes
            AddBox("DumbwaiterBenchTop", _rightStationRoot, new Vector3(0f, -0.14f, 0.0f), new Vector3(4.8f, 0.28f, 2.0f), _textures.StainedOakMaterial);
            AddBox("DumbwaiterBenchLip", _rightStationRoot, new Vector3(0f, -0.04f, -1.01f), new Vector3(4.8f, 0.08f, 0.06f), _textures.TarnishedBrassMaterial);
            AddBox("DumbwaiterWallPanel", _rightStationRoot, new Vector3(0f, 1.95f, 1.05f), new Vector3(5.2f, 4.4f, 0.28f), _textures.PittedIronMaterial);
            AddBox("DumbwaiterWallRibL", _rightStationRoot, new Vector3(-2.1f, 1.95f, 0.90f), new Vector3(0.20f, 4.4f, 0.20f), _textures.CharcoalIronMaterial);
            AddBox("DumbwaiterWallRibR", _rightStationRoot, new Vector3(2.1f, 1.95f, 0.90f), new Vector3(0.20f, 4.4f, 0.20f), _textures.CharcoalIronMaterial);
            AddCylinder("PneumaticTubeL", _rightStationRoot, new Vector3(-0.62f, 2.35f, 0.72f), Vector3.zero, 0.11f, 2.4f, _textures.TarnishedBrassMaterial);
            AddCylinder("PneumaticTubeR", _rightStationRoot, new Vector3(0.94f, 2.35f, 0.72f), Vector3.zero, 0.11f, 2.4f, _textures.DarkBrassMaterial);

            // Pinned Censor Decree Order Slip
            Transform slipRoot = NewGroup("DecreeOrderSlip", _rightStationRoot);
            slipRoot.localPosition = new Vector3(-1.44f, 1.00f, 0.70f);
            slipRoot.localRotation = Quaternion.Euler(0f, 0f, -3.5f);
            AddMeshGameObject("DecreePaperQuad", slipRoot, Vector3.zero, Quaternion.identity, CreateQuadMesh(0.96f, 1.24f), _textures.DecreeOrderSlipMaterial);
            AddBox("DecreeRedHeader", slipRoot, new Vector3(0f, 0.44f, -0.015f), new Vector3(0.84f, 0.14f, 0.015f), _textures.CensorRedMaterial);
            AddCylinder("DecreeThumbtack", slipRoot, new Vector3(0f, 0.56f, -0.03f), new Vector3(90f, 0f, 0f), 0.045f, 0.03f, _textures.TarnishedBrassMaterial);

            AddWorldLabel("DecreeStampTag", slipRoot, new Vector3(0f, 0.44f, -0.035f), Vector3.zero, new Vector2(0.82f, 0.12f), "CENSOR DECREE", 0.66f, DeadpressPalette.AgedNewsprint, false);
            _decreeHeaderLabel = AddWorldLabel("DecreeTitleText", slipRoot, new Vector3(0f, 0.23f, -0.025f), Vector3.zero, new Vector2(0.88f, 0.24f), "DECREE PENDING", 0.68f, DeadpressPalette.BunkerVoid, true);
            _decreeBodyLabel = AddWorldLabel("DecreeBodyText", slipRoot, new Vector3(0f, -0.12f, -0.025f), Vector3.zero, new Vector2(0.78f, 0.56f), "OPEN RUN TO RECEIVE BUREAU ORDER.", 0.46f, DeadpressPalette.BunkerVoid, true);

            BoxCollider slipCol = slipRoot.gameObject.AddComponent<BoxCollider>();
            slipCol.size = new Vector3(0.98f, 1.26f, 0.14f);
            _decreeMarker = slipRoot.gameObject.AddComponent<InteractableMarker>();
            _decreeMarker.kind = InteractableKind.DecreeSlip;
            _decreeMarker.hoverTitle = "CENSOR DECREE";
            _decreeMarker.hoverDetail = "ACTIVE EDITION BUREAU RULE";

            // Dumbwaiter Chute + Requisition Shelf holding 5 Stamp Canisters
            AddBox("DumbwaiterFrame", _rightStationRoot, new Vector3(0.16f, 1.02f, 0.78f), new Vector3(2.26f, 1.12f, 0.24f), _textures.CharcoalIronMaterial);
            AddBox("DumbwaiterShelf", _rightStationRoot, new Vector3(0.16f, 0.68f, 0.34f), new Vector3(2.26f, 0.08f, 0.56f), _textures.StainedOakMaterial);
            AddBox("DumbwaiterBrassBar", _rightStationRoot, new Vector3(0.16f, 1.56f, 0.64f), new Vector3(2.30f, 0.08f, 0.08f), _textures.TarnishedBrassMaterial);
            AddFramedWorldLabel("ShelfHeader", _rightStationRoot, new Vector3(0.16f, 1.44f, 0.62f), Vector3.zero, new Vector2(1.98f, 0.22f), "STAMP REQUISITION", 0.78f, DeadpressPalette.LampHot, 0.014f);

            _shopUpgrades = new ShopUpgradeVisual[ShopUpgradeCount];
            for (int i = 0; i < ShopUpgradeCount; i++)
            {
                float ux = -0.72f + i * 0.44f;
                GameObject upGo = new GameObject("ShopUpgradeCanister_" + i);
                upGo.transform.SetParent(_rightStationRoot, false);
                upGo.transform.localPosition = new Vector3(ux, 0.90f, 0.32f);

                BoxCollider bc = upGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.36f, 0.46f, 0.28f);
                InteractableMarker marker = upGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.ShopUpgrade;
                marker.slotIndex = i;

                AddCylinder("CanisterBody", upGo.transform, new Vector3(0f, -0.02f, 0f), Vector3.zero, 0.11f, 0.30f, _textures.PittedIronMaterial);
                MeshRenderer valve = AddCylinder("CanisterValve", upGo.transform, new Vector3(0f, 0.16f, 0f), Vector3.zero, 0.13f, 0.05f, _textures.TarnishedBrassMaterial);
                MeshRenderer pip = AddBox("CanisterPip", upGo.transform, new Vector3(0f, 0.24f, -0.04f), new Vector3(0.14f, 0.04f, 0.03f), _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "CanisterLabel",
                    upGo.transform,
                    new Vector3(0f, -0.20f, -0.290f),
                    Vector3.zero,
                    new Vector2(0.40f, 0.20f),
                    "UPGRADE\n2 ST",
                    0.56f,
                    DeadpressPalette.AgedNewsprint,
                    0.010f);

                _shopUpgrades[i] = new ShopUpgradeVisual
                {
                    root = upGo,
                    valveRenderer = valve,
                    statusPip = pip,
                    label = lbl,
                    marker = marker
                };
            }

            // 3 Rolled Type-Die Brass Slugs on recessed front tray
            AddBox("TypeDieTray", _rightStationRoot, new Vector3(0.16f, 0.04f, -0.34f), new Vector3(2.22f, 0.08f, 0.56f), _textures.CharcoalIronMaterial);
            AddFramedWorldLabel("TypeDieTrayTitle", _rightStationRoot, new Vector3(0.16f, 0.46f, -0.06f), Vector3.zero, new Vector2(1.88f, 0.20f), "ROLLED TYPE-DIE SLUGS", 0.70f, DeadpressPalette.LampHot, 0.014f);

            _shopTypeDies = new ShopTypeDieVisual[ShopTypeDieCount];
            Mesh dieFaceMesh = CreateQuadMesh(0.28f, 0.28f);
            for (int i = 0; i < ShopTypeDieCount; i++)
            {
                float tx = -0.52f + i * 0.68f;
                GameObject tdGo = new GameObject("ShopTypeDie_" + i);
                tdGo.transform.SetParent(_rightStationRoot, false);
                tdGo.transform.localPosition = new Vector3(tx, 0.26f, -0.34f);

                BoxCollider bc = tdGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.54f, 0.42f, 0.34f);
                InteractableMarker marker = tdGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.ShopTypeDie;
                marker.slotIndex = i;

                AddBox("SlugBody", tdGo.transform, Vector3.zero, new Vector3(0.30f, 0.28f, 0.14f), _textures.DarkBrassMaterial);
                GameObject face = AddMeshGameObject("SlugFace", tdGo.transform, new Vector3(0f, 0f, -0.075f), Quaternion.identity, dieFaceMesh, _textures.GetTypeDieFaceplateMaterial(WoodcutPrintArt.ArchetypePressure));
                MeshRenderer pip = AddBox("SlugPip", tdGo.transform, new Vector3(0f, 0.18f, -0.07f), new Vector3(0.18f, 0.045f, 0.03f), _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "SlugLabel",
                    tdGo.transform,
                    new Vector3(0f, -0.15f, -0.18f),
                    new Vector3(-8f, 0f, 0f),
                    new Vector2(0.62f, 0.21f),
                    "TYPE-DIE\n2 ST",
                    0.56f,
                    DeadpressPalette.AgedNewsprint,
                    0.012f);

                _shopTypeDies[i] = new ShopTypeDieVisual
                {
                    root = tdGo,
                    faceRenderer = face.GetComponent<MeshRenderer>(),
                    statusPip = pip,
                    label = lbl,
                    marker = marker
                };
            }

            // Next Edition Dispatch Bell/Lever
            Transform bellRoot = NewGroup("AdvanceEditionBell", _rightStationRoot);
            bellRoot.localPosition = new Vector3(1.56f, 0f, -0.08f);
            AddBox("BellBase", bellRoot, new Vector3(0f, 0.18f, 0f), new Vector3(0.46f, 0.36f, 0.42f), _textures.CharcoalIronMaterial);
            _advanceBellPivot = NewGroup("BellLeverPivot", bellRoot);
            _advanceBellPivot.localPosition = new Vector3(0f, 0.38f, 0f);
            AddCylinder("BellDome", _advanceBellPivot, new Vector3(0f, 0.16f, 0f), Vector3.zero, 0.16f, 0.24f, _textures.TarnishedBrassMaterial);
            AddCylinder("BellRod", _advanceBellPivot, new Vector3(0f, 0.42f, 0f), Vector3.zero, 0.035f, 0.36f, _textures.PittedIronMaterial);
            _advanceBeaconPip = AddBox("BellBeacon", _advanceBellPivot, new Vector3(0f, 0.62f, 0f), new Vector3(0.16f, 0.10f, 0.16f), _pipOffMat);
            _advanceNameplate = AddFramedWorldLabel(
                "BellLabel",
                bellRoot,
                new Vector3(0f, 0.22f, -0.242f),
                new Vector3(-8f, 0f, 0f),
                new Vector2(0.52f, 0.22f),
                "NEXT EDITION\nSTANDBY",
                0.58f,
                DeadpressPalette.AgedNewsprint,
                0.012f);

            GameObject bellHit = new GameObject("AdvanceEditionHitVolume");
            bellHit.transform.SetParent(bellRoot, false);
            bellHit.transform.localPosition = new Vector3(0f, 0.48f, 0f);
            BoxCollider bbc = bellHit.AddComponent<BoxCollider>();
            bbc.size = new Vector3(0.56f, 0.96f, 0.50f);
            _advanceMarker = bellHit.AddComponent<InteractableMarker>();
            _advanceMarker.kind = InteractableKind.AdvanceEditionLever;
            _advanceMarker.hoverTitle = "NEXT EDITION BELL";
            _advanceMarker.hoverDetail = "CLEAR EDITION QUOTA TO DISPATCH";
        }

        private void AddPlaqueBacking(string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector2 size, float borderThickness = 0.016f)
        {
            Transform plaque = NewGroup(name, parent);
            plaque.localPosition = localPos;
            plaque.localRotation = Quaternion.Euler(localEuler);

            const float plateDepth = 0.018f;
            const float frameDepth = 0.014f;
            AddBox("Frame", plaque, new Vector3(0f, 0f, 0.004f), new Vector3(size.x + borderThickness * 2f, size.y + borderThickness * 2f, frameDepth), _textures.TarnishedBrassMaterial);
            AddBox("Plate", plaque, Vector3.zero, new Vector3(size.x, size.y, plateDepth), _textures.CharcoalIronMaterial);
        }

        private TextMeshPro AddFramedWorldLabel(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector2 rectSize,
            string text,
            float fontSize,
            Color color,
            float borderThickness = 0.016f)
        {
            Vector3 backingOffset = Quaternion.Euler(localEuler) * new Vector3(0f, 0f, 0.016f);
            AddPlaqueBacking(name + "Plaque", parent, localPos + backingOffset, localEuler, rectSize, borderThickness);
            return AddWorldLabel(name, parent, localPos, localEuler, rectSize, text, fontSize, color, false);
        }

        private TextMeshPro AddWorldLabel(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector2 rectSize,
            string text,
            float fontSize,
            Color color,
            bool isPaperInk = false)
        {
            GameObject go = new GameObject(name);
            go.layer = BunkerShellHUD.CrispWorldTextLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            if (_worldFont != null)
            {
                tmp.font = _worldFont;
            }
            Material sharedPreset = isPaperInk ? _worldPaperInkTmpMat : _worldPlaqueTmpMat;
            if (sharedPreset != null)
            {
                tmp.fontSharedMaterial = sharedPreset;
            }
            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = rectSize;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableAutoSizing = false;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Truncate;
            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (_activeLabelBucket != null)
            {
                _activeLabelBucket.Add(go);
            }
            return tmp;
        }

        private void CreateTmpMaterialPresets()
        {
            if (_worldFont == null || _worldFont.material == null)
            {
                return;
            }

            _worldPlaqueTmpMat = new Material(_worldFont.material);
            _worldPlaqueTmpMat.name = "MAT_TMP_WorldPlaque";
            if (_worldPlaqueTmpMat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                _worldPlaqueTmpMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
            }
            if (_worldPlaqueTmpMat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                _worldPlaqueTmpMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.14f);
            }
            if (_worldPlaqueTmpMat.HasProperty(ShaderUtilities.ID_OutlineColor))
            {
                _worldPlaqueTmpMat.SetColor(ShaderUtilities.ID_OutlineColor, DeadpressPalette.BunkerVoid);
            }
            _worldPlaqueTmpMat.EnableKeyword("OUTLINE_ON");
            _ownedMaterials.Add(_worldPlaqueTmpMat);

            _worldPaperInkTmpMat = new Material(_worldFont.material);
            _worldPaperInkTmpMat.name = "MAT_TMP_WorldPaperInk";
            if (_worldPaperInkTmpMat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                _worldPaperInkTmpMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.09f);
            }
            if (_worldPaperInkTmpMat.HasProperty(ShaderUtilities.ID_OutlineWidth))
            {
                _worldPaperInkTmpMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.0f);
            }
            _worldPaperInkTmpMat.DisableKeyword("OUTLINE_ON");
            _ownedMaterials.Add(_worldPaperInkTmpMat);
        }

        private void ResolveWorldFont()
        {
            _worldFont = TMP_Settings.defaultFontAsset;
            if (_worldFont == null)
            {
                _worldFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }
            if (_worldFont != null && !Mathf.Approximately(_worldFont.faceInfo.scale, 1.0f))
            {
                Debug.LogWarning("[DEADPRESS] World TMP_FontAsset faceInfo.scale is " + _worldFont.faceInfo.scale + " (expected 1.0).");
            }
        }

        private void TeardownRig()
        {
            StopAllCoroutines();
            _activeSequence = null;
            ClearBloodStains();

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
            _boostedHoverMats.Clear();
            _centerWorldLabels.Clear();
            _leftWorldLabels.Clear();
            _rightWorldLabels.Clear();
            _activeLabelBucket = null;
            _worldPlaqueTmpMat = null;
            _worldPaperInkTmpMat = null;

            _drums = null;
            _proofPlates = null;
            _clamps = null;
            _highlightFrames = null;
            _highlightFrameRenderers = null;
            _leftHand = null;
            _rightHand = null;
            _rackDies = null;
            _drumSockets = null;
            _moldVisuals = null;
            _stumpTargets = null;
            _shopUpgrades = null;
            _shopTypeDies = null;
            _leftStationRoot = null;
            _rightStationRoot = null;
            _overheadLampRoot = null;
            _guillotineRoot = null;
            _guillotineBlade = null;
            _leverPivot = null;
            _gearLeverPivot = null;
            _dispatchPlungerCap = null;
            _advanceBellPivot = null;
            _hoveredDigit = null;
            _hoveredMarker = null;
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
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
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
                new Vector3(-x, -y, -z), new Vector3( x, -y, -z), new Vector3(-x,  y, -z), new Vector3( x,  y, -z),
                new Vector3( x, -y,  z), new Vector3(-x, -y,  z), new Vector3( x,  y,  z), new Vector3(-x,  y,  z),
                new Vector3(-x, -y,  z), new Vector3(-x, -y, -z), new Vector3(-x,  y,  z), new Vector3(-x,  y, -z),
                new Vector3( x, -y, -z), new Vector3( x, -y,  z), new Vector3( x,  y, -z), new Vector3( x,  y,  z),
                new Vector3(-x,  y, -z), new Vector3( x,  y, -z), new Vector3(-x,  y,  z), new Vector3( x,  y,  z),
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
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 3;
                tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 1;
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
                tris.Add(b0); tris.Add(b0 + 1); tris.Add(b0 + 3);
                tris.Add(b0); tris.Add(b0 + 3); tris.Add(b0 + 2);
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
                    tris.Add(topCenterIdx); tris.Add(v1); tris.Add(v0);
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
                    tris.Add(botCenterIdx); tris.Add(v0); tris.Add(v1);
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
                tris.Add(b0); tris.Add(b0 + 1); tris.Add(b0 + 3);
                tris.Add(b0); tris.Add(b0 + 3); tris.Add(b0 + 2);
            }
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
                tris.Add(b0); tris.Add(b0 + 3); tris.Add(b0 + 1);
                tris.Add(b0); tris.Add(b0 + 2); tris.Add(b0 + 3);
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
                new Vector3(-hx, leftBotY, -hz), new Vector3(hx, rightBotY, -hz),
                new Vector3(-hx, topY, -hz),     new Vector3(hx, topY, -hz),
                new Vector3(hx, rightBotY, hz),  new Vector3(-hx, leftBotY, hz),
                new Vector3(hx, topY, hz),       new Vector3(-hx, topY, hz),
                new Vector3(-hx, leftBotY, hz),  new Vector3(-hx, leftBotY, -hz),
                new Vector3(-hx, topY, hz),      new Vector3(-hx, topY, -hz),
                new Vector3(hx, rightBotY, -hz), new Vector3(hx, rightBotY, hz),
                new Vector3(hx, topY, -hz),      new Vector3(hx, topY, hz),
                new Vector3(-hx, leftBotY, hz),  new Vector3(hx, rightBotY, hz),
                new Vector3(-hx, leftBotY, -hz), new Vector3(hx, rightBotY, -hz),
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
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 3;
                tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 1;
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
