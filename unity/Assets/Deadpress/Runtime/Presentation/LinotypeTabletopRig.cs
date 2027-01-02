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
        RightDumbwaiter = 2,
        RearBreakerPanel = 3
    }

    /// <summary>
    /// Procedural 4-station chiaroscuro print-bunker diorama, diegetic 3D controls,
    /// 5x3 flat proof-sheet plates, sculpted 3D articulated printer hands, sliding guillotine,
    /// pooled VFX hookup, and heat-driven tungsten lighting rig. Built strictly from DeadpressPalette.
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

        public static readonly Vector3 RearBreakerCameraPosition = new Vector3(0f, 1.50f, -4.45f);
        public static readonly Vector3 RearBreakerCameraTarget = new Vector3(0f, 1.28f, -8.50f);

        public static readonly Vector3 GuillotineFocusCameraPosition = new Vector3(-0.42f, 1.56f, -2.42f);
        public static readonly Vector3 GuillotineFocusCameraTarget = new Vector3(-0.30f, 0.54f, -0.28f);

        private static readonly Vector3 LeftStationOrigin = new Vector3(-6.20f, 0f, 0.45f);
        private static readonly Vector3 RightStationOrigin = new Vector3(6.20f, 0f, 0.45f);
        private static readonly Vector3 RearStationOrigin = new Vector3(0f, 0f, -8.50f);

        private const int DrumSlots = 12;
        private const int MaxUnassignedDieRackSlots = 6;
        private const int ShopUpgradeCount = 5;
        private const int ShopTypeDieCount = PressConstants.TypeDieOffersPerEdition;
        private const int ShopSundryCount = PressConstants.SundryOffersPerEdition;
        private const int DispatchLaneCount = 3;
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
        private const float GuillotineIdleIntensity = 1.6f;
        private const float GuillotineFlareIntensity = 4.6f;
        private const float HandRestFillIdleIntensity = 3.6f;
        private const float HandRestFillGuillotineIntensity = 1.4f;
        private const float DigitHoverLightIntensity = 2.6f;
        private const float GuillotineIdleRange = 3.2f;
        private const float GuillotineFlareRange = 5.2f;
        private const float StationTurnDuration = 0.38f;
        private const float PlungerDepressedY = 0.20f;
        private const float PlungerPoppedY = 0.39f;

        private static readonly Vector3 GuillotineParkPos = new Vector3(-3.35f, 0f, 0.04f);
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
            public Transform root;
            public GameObject intactGroup;
            public Transform[] phalanxPivots;
            public MeshRenderer[] intactRenderers;
            public GameObject stubOrProstheticGo;
            public MeshFilter stubOrProstheticFilter;
            public MeshRenderer stubOrProstheticRenderer;
            public GameObject forgedStumpGo;
            public GameObject forgedThimbleGo;
            public GameObject forgedSplintGo;
            public GameObject forgedNibGo;
            public RendererMaterialBackup[] allMaterialBackups;
            public BoxCollider collider;
            public InteractableMarker marker;
            public string woodcutKey;
            public DigitStatus status;
            public ProstheticKind prosthetic;
            public bool isThumb;
            public float[] currentCurls;
        }

        private sealed class RendererMaterialBackup
        {
            public MeshRenderer renderer;
            public Material[] baseMaterials;
        }

        private sealed class HandVisual
        {
            public Transform root;
            public Vector3 currentPos;
            public Quaternion currentRot;
            public MeshRenderer sleeveRenderer;
            public MeshRenderer cuffRenderer;
            public MeshRenderer palmRenderer;
            public DigitVisual[] digits;
        }

        private sealed class SundrySlotVisual
        {
            public Transform propAnchor;
            public MeshFilter propFilter;
            public MeshRenderer propRenderer;
            public Dictionary<string, GameObject> forgedPrefabs;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class ShopSundryVisual
        {
            public GameObject root;
            public Transform propAnchor;
            public MeshFilter propFilter;
            public MeshRenderer propRenderer;
            public Dictionary<string, GameObject> forgedPrefabs;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class DispatchLaneVisual
        {
            public GameObject root;
            public MeshRenderer doorPanel;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
            public Vector3 restLocalPos;
            public Vector3 dropLocalPos;
        }

        private sealed class BreakerFuseVisual
        {
            public GameObject seatedFuseGo;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class LoadoutPlaqueVisual
        {
            public ShiftLoadoutId loadoutId;
            public MeshRenderer statusPip;
            public MeshRenderer frameRenderer;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class DualGraftButtonVisual
        {
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
        }

        private sealed class ColumnBlessingButtonVisual
        {
            public ColumnBlessingKind kind;
            public MeshRenderer statusPip;
            public TextMeshPro label;
            public InteractableMarker marker;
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
        private readonly List<GameObject> _centerWorldLabels = new List<GameObject>(16);
        private readonly List<GameObject> _leftWorldLabels = new List<GameObject>(48);
        private readonly List<GameObject> _rightWorldLabels = new List<GameObject>(32);
        private readonly List<GameObject> _dispatchWorldLabels = new List<GameObject>(8);
        private readonly List<GameObject> _rearWorldLabels = new List<GameObject>(24);
        private readonly Dictionary<string, Mesh> _sundryPropMeshes = new Dictionary<string, Mesh>(10);
        private readonly GlyphId[] _lastDisplayedGrid = new GlyphId[PressConstants.CellCount];
        private readonly bool[] _lastDisplayedDieActive = new bool[PressConstants.CellCount];

        private static readonly string HexAgedNewsprint = "#" + ColorUtility.ToHtmlStringRGB(DeadpressPalette.AgedNewsprint);
        private static readonly string HexCensorRed = "#" + ColorUtility.ToHtmlStringRGB(DeadpressPalette.CensorRed);
        private static readonly string HexTungstenAmber = "#" + ColorUtility.ToHtmlStringRGB(DeadpressPalette.TungstenAmber);

        private ProceduralNoirTextures _textures;
        private ProceduralBunkerAudio _audio;
        private PressLineHitFxController _lineHitFx;
        private PrinterHandMeshBuilder.HandMeshSet _leftHandMeshSet;
        private PrinterHandMeshBuilder.HandMeshSet _rightHandMeshSet;
        private Mesh _lensBezelMesh;
        private Mesh _lensDomeMesh;
        private TMP_FontAsset _worldFont;
        private Material _worldPlaqueTmpMat;
        private Material _worldPaperInkTmpMat;
        private List<GameObject> _activeLabelBucket;
        private Camera _targetCamera;
        private Transform _rigRoot;
        private Transform _leftStationRoot;
        private Transform _rightStationRoot;
        private Transform _rearStationRoot;
        private Transform _overheadLampRoot;
        private Transform _guillotineRoot;
        private Transform _guillotineBlade;
        private Transform _leverPivot;
        private Transform _gearLeverPivot;
        private Transform _dispatchPlungerCap;
        private Transform _advanceBellPivot;
        private Transform _dispatchManifoldRoot;
        private GameObject _shelfHeaderLabelGo;
        private GameObject _shelfHeaderPlaqueGo;
        private Transform _breakerOverridePivot;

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
        private Material _loadoutLensOffMat;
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
        private DualGraftButtonVisual[] _dualGraftButtons;
        private ColumnBlessingButtonVisual[] _blessingButtons;
        private ProstheticMoldVisual[] _moldVisuals;
        private StumpTargetVisual[] _stumpTargets;
        private ShopUpgradeVisual[] _shopUpgrades;
        private ShopTypeDieVisual[] _shopTypeDies;
        private ShopSundryVisual[] _shopSundries;
        private DispatchLaneVisual[] _dispatchLanes;
        private SundrySlotVisual[] _centerSundrySlots;
        private TextMeshPro _tickerTapeLabel;
        private BreakerFuseVisual[] _breakerFuses;
        private MeshRenderer _breakerOverridePip;
        private TextMeshPro _breakerOverrideLabel;
        private InteractableMarker _breakerOverrideMarker;
        private TextMeshPro _breakerStatusLabel;
        private LoadoutPlaqueVisual[] _loadoutPlaques;
        private MeshRenderer[] _sightGlassPips;
        private MeshRenderer[] _ratchetPins;
        private InteractableMarker[] _ratchetMarkers;
        private InteractableMarker _leverMarker;
        private MeshRenderer _matrixFilePip;
        private TextMeshPro _matrixFileLabel;
        private InteractableMarker _matrixFileMarker;
        private MeshRenderer[] _temperPips;
        private TextMeshPro[] _temperLabels;
        private InteractableMarker[] _temperMarkers;
        private TextMeshPro _wireSlipTitleLabel;
        private TextMeshPro _wireSlipBodyLabel;
        private InteractableMarker _wireSlipMarker;
        private MeshRenderer _endlessLeverPip;
        private TextMeshPro _endlessLeverLabel;
        private InteractableMarker _endlessLeverMarker;
        private Light _breakerStationSpot;
        private Light _breakerOverrideLight;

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
        private float _guillotineTargetRange = GuillotineIdleRange;
        private float _guillotineCurrentRange = GuillotineIdleRange;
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
        private float _breakerOverrideCurrentAngle = -32f;
        private float _breakerOverrideTargetAngle = -32f;

        private CycleMode _previewCycleMode = CycleMode.FullPress;
        private string _selectedUnassignedDieId = string.Empty;
        private ProstheticKind _selectedMold = ProstheticKind.None;
        private int _selectedCrucibleColumn;
        private bool _canLockInEarly;
        private bool _editionClearedReady;
        private bool _dispatchBoardActive;
        private bool _cycleSelectActive;
        private bool _breakerOverrideReady;
        private bool _breakerOverrideTriggered;
        private DigitVisual _hoveredDigit;
        private InteractableMarker _hoveredMarker;
        private uint _visualRng = 192411u;

        public bool RigBuilt { get { return _rigBuilt; } }
        public bool IsAnimating { get { return _isAnimating; } }
        public Vector3 CameraBasePosition { get { return _camBasePos; } }
        public Light MainSpotLight { get { return _mainSpotLight; } }
        public Light GuillotineLight { get { return _guillotineLight; } }
        public PressLineHitFxController LineHitFx { get { return _lineHitFx; } }
        public BunkerStation CurrentStation { get { return _currentStation; } }
        public bool IsGuillotineFocusActive { get { return _isGuillotineFocusActive; } }
        public CycleMode SelectedCycleModePreview { get { return _previewCycleMode; } }
        public InteractableMarker HoveredMarker { get { return _hoveredMarker; } }
        public int DrumCount { get { return _drums != null ? _drums.Length : 0; } }
        public int ClampCount { get { return _clamps != null ? _clamps.Length : 0; } }
        public int BloodStainDecalCount { get { return _spawnedBloodStains.Count; } }
        public int SculptedHandMeshCount { get { return CountSculptedHandMeshes(_leftHand) + CountSculptedHandMeshes(_rightHand); } }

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

        public void SetSelectedCrucibleColumn(int col)
        {
            if (col >= 0 && col < PressConstants.Cols)
            {
                _selectedCrucibleColumn = col;
            }
        }

        public void AddShake(float amplitude)
        {
            TriggerShake(amplitude);
        }

        public void AddLampSwingImpulse(float velocityDelta)
        {
            _lampSwingVelocity += velocityDelta;
        }

        public Vector3 GetProofPlateWorldCenter(int col, int row)
        {
            if (_proofPlates != null && col >= 0 && col < PressConstants.Cols && row >= 0 && row < PressConstants.Rows)
            {
                ProofPlateVisual pv = _proofPlates[col, row];
                if (pv != null && pv.plateTransform != null)
                {
                    Vector3 worldForward = pv.plateTransform.parent != null
                        ? pv.plateTransform.parent.TransformDirection(pv.forwardLocalDir)
                        : pv.forwardLocalDir;
                    return pv.plateTransform.position + worldForward * 0.055f;
                }
            }
            float x = -1.10f + col * ColSpacing;
            float y = 1.65f - row * 0.40f;
            return new Vector3(x, y, 0.16f);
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

            BuildSharedIndicatorMeshes();
            PrebuildSundryPropMeshes();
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
            BuildCenterSundriesTray();
            BuildTickerTapeDispenser();
            BuildSightGlassesAndIndexingRatchets();
            _activeLabelBucket = null;
            BuildThrowArmLever();
            BuildGuillotineProp();
            BuildRightApronOilProp();
            BuildForegroundHands();
            _activeLabelBucket = _leftWorldLabels;
            BuildLeftCrucibleStation();
            _activeLabelBucket = _rightWorldLabels;
            BuildRightDumbwaiterStation();
            _activeLabelBucket = _rearWorldLabels;
            BuildRearBreakerStation();
            _activeLabelBucket = null;

            _lineHitFx = GetComponent<PressLineHitFxController>();
            if (_lineHitFx == null)
            {
                _lineHitFx = gameObject.AddComponent<PressLineHitFxController>();
            }
            _lineHitFx.Initialize(_rigRoot, _textures, _worldFont, _worldPlaqueTmpMat);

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
            int next = ((int)_currentStation + (delta > 0 ? 1 : -1) + 4) % 4;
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
            bool showRear = _currentStation == BunkerStation.RearBreakerPanel && !_isGuillotineFocusActive;

            SetLabelBucketActive(_centerWorldLabels, showCenter);
            SetLabelBucketActive(_leftWorldLabels, showLeft);
            SetLabelBucketActive(_rightWorldLabels, showRight);
            SetLabelBucketActive(_dispatchWorldLabels, showRight && _dispatchBoardActive);
            SetLabelBucketActive(_rearWorldLabels, showRear);
            SyncDispatchManifoldVisibility();
        }

        private void SyncDispatchManifoldVisibility()
        {
            bool showManifold = _dispatchBoardActive && !_isGuillotineFocusActive;
            if (_dispatchManifoldRoot != null && _dispatchManifoldRoot.gameObject.activeSelf != showManifold)
            {
                _dispatchManifoldRoot.gameObject.SetActive(showManifold);
            }
            bool showDispatchLabels = _currentStation == BunkerStation.RightDumbwaiter && showManifold;
            SetLabelBucketActive(_dispatchWorldLabels, showDispatchLabels);
            bool showShelfHeader = _currentStation == BunkerStation.RightDumbwaiter && !showManifold && !_isGuillotineFocusActive;
            if (_shelfHeaderLabelGo != null && _shelfHeaderLabelGo.activeSelf != showShelfHeader)
            {
                _shelfHeaderLabelGo.SetActive(showShelfHeader);
            }
            if (_shelfHeaderPlaqueGo != null && _shelfHeaderPlaqueGo.activeSelf != showShelfHeader)
            {
                _shelfHeaderPlaqueGo.SetActive(showShelfHeader);
            }
            if (_dispatchLanes != null)
            {
                for (int i = 0; i < _dispatchLanes.Length; i++)
                {
                    DispatchLaneVisual lv = _dispatchLanes[i];
                    if (lv != null && lv.label != null && lv.label.gameObject.activeSelf != showDispatchLabels)
                    {
                        lv.label.gameObject.SetActive(showDispatchLabels);
                    }
                }
            }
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
            else if (station == BunkerStation.RearBreakerPanel && _rearStationRoot != null)
            {
                scope = _rearStationRoot;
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
                    if (_rearStationRoot != null && m.transform.IsChildOf(_rearStationRoot)) continue;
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

            // Right-station 3-lane Dispatch Manifold drop-down animation
            if (_dispatchLanes != null)
            {
                float dBlend = 1f - Mathf.Exp(-9f * dt);
                for (int i = 0; i < _dispatchLanes.Length; i++)
                {
                    DispatchLaneVisual lv = _dispatchLanes[i];
                    if (lv == null || lv.root == null) continue;
                    Vector3 dst = _dispatchBoardActive ? lv.dropLocalPos : lv.restLocalPos;
                    lv.root.transform.localPosition = Vector3.Lerp(lv.root.transform.localPosition, dst, dBlend);
                }
            }

            // Rear-station Breaker Override Knife-Switch pivot & pulse
            if (_breakerOverridePivot != null)
            {
                _breakerOverrideCurrentAngle = Mathf.Lerp(_breakerOverrideCurrentAngle, _breakerOverrideTargetAngle, 1f - Mathf.Exp(-10f * dt));
                _breakerOverridePivot.localRotation = Quaternion.Euler(_breakerOverrideCurrentAngle, 0f, 0f);
            }
            if (_breakerOverrideLight != null)
            {
                float target = _breakerOverrideTriggered
                    ? 6.0f
                    : (_breakerOverrideReady ? (5.2f + 2.2f * Mathf.Sin(_animClock * 6.0f)) : 0.6f);
                _breakerOverrideLight.intensity = Mathf.Lerp(_breakerOverrideLight.intensity, target, 1f - Mathf.Exp(-8f * dt));
            }
        }

        private void UpdateHandsAndGuillotine(float dt)
        {
            float blend = 1f - Mathf.Exp(-8.5f * dt);

            Vector3 targetGuillPos = _isGuillotineFocusActive ? GuillotineActivePos : GuillotineParkPos;
            Quaternion targetGuillRot = _isGuillotineFocusActive ? Quaternion.identity : Quaternion.Euler(0f, 26f, 0f);
            if (_guillotineRoot != null)
            {
                _guillotineRoot.localPosition = Vector3.Lerp(_guillotineRoot.localPosition, targetGuillPos, blend);
                _guillotineRoot.localRotation = Quaternion.Slerp(_guillotineRoot.localRotation, targetGuillRot, blend);
            }

            if (_handRestFillLight != null)
            {
                float targetHandFill = _isGuillotineFocusActive ? HandRestFillGuillotineIntensity : HandRestFillIdleIntensity;
                _handRestFillLight.intensity = Mathf.Lerp(_handRestFillLight.intensity, targetHandFill, 1f - Mathf.Exp(-8f * dt));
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
                _guillotineCurrentRange = Mathf.Lerp(
                    _guillotineCurrentRange,
                    _guillotineTargetRange,
                    1f - Mathf.Exp(-8f * dt));
                _guillotineLight.intensity = _guillotineCurrentIntensity;
                _guillotineLight.range = _guillotineCurrentRange;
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
                UpdateHandFingerCurls(_leftHand, _isGuillotineFocusActive, blend);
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
                UpdateHandFingerCurls(_rightHand, _isGuillotineFocusActive, blend);
            }
        }

        private static void UpdateHandFingerCurls(HandVisual hand, bool flatten, float blend)
        {
            if (hand == null || hand.digits == null) return;
            for (int i = 0; i < hand.digits.Length; i++)
            {
                DigitVisual dv = hand.digits[i];
                if (dv == null || dv.phalanxPivots == null || dv.currentCurls == null) continue;
                for (int p = 0; p < dv.phalanxPivots.Length; p++)
                {
                    if (dv.phalanxPivots[p] == null) continue;
                    float targetCurl = flatten
                        ? (p == 0 ? 0f : 2f)
                        : (dv.isThumb ? (p == 0 ? 14f : 18f) : (p == 0 ? 22f : (p == 1 ? 26f : 18f)));
                    dv.currentCurls[p] = Mathf.Lerp(dv.currentCurls[p], targetCurl, blend);
                    Vector3 e = dv.phalanxPivots[p].localEulerAngles;
                    if (e.z > 180f) e.z -= 360f;
                    dv.phalanxPivots[p].localRotation = Quaternion.Euler(dv.currentCurls[p], 0f, e.z);
                }
            }
        }

        private void UpdateHeatAtmosphere(float dt)
        {
            // Damped overhead lamp-shade swing aligned to -7% hold-jam curve (0.27 -> 0.48 -> 0.79)
            float springK = 14.0f;
            float damp = 2.6f;
            float accel = -springK * _lampSwingAngle - damp * _lampSwingVelocity;
            _lampSwingVelocity += accel * dt;
            _lampSwingAngle += _lampSwingVelocity * dt;

            if (_heatLevel01 >= 0.27f && Mathf.Abs(_lampSwingAngle) < 0.05f && Mathf.Abs(_lampSwingVelocity) < 0.05f)
            {
                float gentleSway = Mathf.Sin(_animClock * 1.45f) * Mathf.Lerp(0.8f, 2.2f, Mathf.InverseLerp(0.27f, 0.79f, _heatLevel01));
                if (_overheadLampRoot != null)
                {
                    _overheadLampRoot.localRotation = Quaternion.Euler(0f, 0f, gentleSway);
                }
            }
            else if (_overheadLampRoot != null)
            {
                _overheadLampRoot.localRotation = Quaternion.Euler(0f, 0f, _lampSwingAngle);
            }

            // Tungsten filament flicker at heat >= 0.48
            float flickerMul = 1f;
            if (_heatLevel01 >= 0.48f)
            {
                float tHigh = Mathf.InverseLerp(0.48f, 0.79f, _heatLevel01);
                float fWave = Mathf.Sin(_animClock * 23.0f) * Mathf.Sin(_animClock * 9.7f + 0.6f);
                float dip = fWave > 0.58f ? Mathf.Lerp(0.18f, 0.42f, tHigh) : 0f;
                flickerMul = 1f - dip;
            }

            if (_mainSpotLight != null)
            {
                float heatBright = 1f + Mathf.InverseLerp(0.11f, 0.48f, _heatLevel01) * 0.14f;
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

            // Pulsing under-chassis CensorRed rim light at heat >= 0.48
            if (_underChassisRedLight != null)
            {
                float targetRed = 0f;
                if (_heatLevel01 >= 0.48f)
                {
                    float tHigh = Mathf.InverseLerp(0.48f, 0.79f, _heatLevel01);
                    float pulse = 0.5f + 0.5f * Mathf.Sin(_animClock * Mathf.Lerp(3.2f, 6.4f, tHigh));
                    targetRed = Mathf.Lerp(3.8f, 12.5f, tHigh) * (0.45f + 0.55f * pulse);
                }
                _underChassisRedLight.intensity = Mathf.Lerp(_underChassisRedLight.intensity, targetRed, 1f - Mathf.Exp(-8f * dt));
            }

            // Molten lead crucible glow rises smoothly with heat
            float emberBoost = Mathf.Lerp(1.0f, 1.65f, Mathf.InverseLerp(0.27f, 0.79f, _heatLevel01));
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
            _guillotineTargetRange = GuillotineIdleRange;
            _guillotineCurrentRange = GuillotineIdleRange;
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
            _dispatchBoardActive = false;
            _cycleSelectActive = false;
            _breakerOverrideReady = false;
            _breakerOverrideTriggered = false;
            _breakerOverrideCurrentAngle = -32f;
            _breakerOverrideTargetAngle = -32f;
            _selectedCrucibleColumn = 0;
            _hoveredDigit = null;
            _hoveredMarker = null;

            ClearBloodStains();
            if (_lineHitFx != null)
            {
                _lineHitFx.ResetAllFx();
            }

            if (_leverPivot != null) _leverPivot.localRotation = Quaternion.Euler(_leverCurrentAngle, 0f, 0f);
            if (_guillotineBlade != null) _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);
            if (_guillotineRoot != null)
            {
                _guillotineRoot.localPosition = GuillotineParkPos;
                _guillotineRoot.localRotation = Quaternion.Euler(0f, 26f, 0f);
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
            SyncDispatchManifoldVisibility();
            if (_dispatchLanes != null)
            {
                for (int i = 0; i < _dispatchLanes.Length; i++)
                {
                    DispatchLaneVisual lv = _dispatchLanes[i];
                    if (lv != null && lv.root != null)
                    {
                        lv.root.transform.localPosition = _dispatchBoardActive ? lv.dropLocalPos : lv.restLocalPos;
                    }
                }
            }
            if (_handRestFillLight != null)
            {
                _handRestFillLight.intensity = snapshot.Phase == RunPhase.GuillotineChoice
                    ? HandRestFillGuillotineIntensity
                    : HandRestFillIdleIntensity;
            }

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
            _dispatchBoardActive = snapshot.Phase == RunPhase.DispatchBoard;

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
                        : (held ? ((snapshot.CurrentJamChance >= 0.27f || heldCount >= 3) ? _pipRedMat : _pipAmberMat) : _pipOffMat);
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
            RefreshCenterProps(snapshot);
            RefreshSightGlassesAndRatchets(snapshot);
            RefreshHandDigitsAndColliders(snapshot.Digits, snapshot.Phase == RunPhase.GuillotineChoice);
            RefreshLeftStation(snapshot);
            RefreshRightStation(snapshot);
            RefreshRearBreakerStation(snapshot);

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
            _guillotineTargetRange = redAlert ? GuillotineFlareRange : GuillotineIdleRange;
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
                        Material hoverMat = GetBoostedCensorRedHoverMaterial(dv.woodcutKey);
                        ApplyDigitMaterial(dv, hoverMat);
                        if (_digitHoverLight != null)
                        {
                            Vector3 hoverPos = dv.root != null ? dv.root.position : transform.position;
                            _digitHoverLight.transform.position = hoverPos + new Vector3(0f, 0.08f, -0.14f);
                            _digitHoverLight.intensity = DigitHoverLightIntensity;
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
            if (_hoveredDigit != null && _textures != null)
            {
                if (_hoveredDigit.allMaterialBackups != null && _hoveredDigit.allMaterialBackups.Length > 0)
                {
                    RestoreDigitBaseMaterials(_hoveredDigit);
                }
                else
                {
                    ApplyDigitMaterial(_hoveredDigit, _textures.GetWoodcutHandMaterial(_hoveredDigit.woodcutKey));
                }
            }
            if (_digitHoverLight != null)
            {
                _digitHoverLight.intensity = 0f;
            }
            _hoveredDigit = null;
        }

        private static void ApplyDigitMaterial(DigitVisual dv, Material mat)
        {
            if (dv == null || mat == null) return;
            if (dv.allMaterialBackups != null && dv.allMaterialBackups.Length > 0)
            {
                for (int i = 0; i < dv.allMaterialBackups.Length; i++)
                {
                    MeshRenderer r = dv.allMaterialBackups[i].renderer;
                    if (r == null) continue;
                    int len = dv.allMaterialBackups[i].baseMaterials != null ? dv.allMaterialBackups[i].baseMaterials.Length : 1;
                    Material[] fill = new Material[Mathf.Max(1, len)];
                    for (int m = 0; m < fill.Length; m++) fill[m] = mat;
                    r.sharedMaterials = fill;
                }
                return;
            }
            if (dv.intactRenderers != null)
            {
                for (int i = 0; i < dv.intactRenderers.Length; i++)
                {
                    if (dv.intactRenderers[i] != null) dv.intactRenderers[i].sharedMaterial = mat;
                }
            }
            if (dv.stubOrProstheticRenderer != null)
            {
                dv.stubOrProstheticRenderer.sharedMaterial = mat;
            }
        }

        private static void RestoreDigitBaseMaterials(DigitVisual dv)
        {
            if (dv == null || dv.allMaterialBackups == null) return;
            for (int i = 0; i < dv.allMaterialBackups.Length; i++)
            {
                RendererMaterialBackup b = dv.allMaterialBackups[i];
                if (b != null && b.renderer != null && b.baseMaterials != null && b.baseMaterials.Length > 0)
                {
                    b.renderer.sharedMaterials = b.baseMaterials;
                }
            }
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
            if (_lineHitFx != null)
            {
                _lineHitFx.ClearPullFx();
            }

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
                int comboTier = Mathf.Max(1, result.ComboTier);
                yield return new WaitForSeconds(0.10f);
                for (int i = 0; i < result.PatternHits.Count; i++)
                {
                    PatternHit hit = result.PatternHits[i];
                    ClearAllHighlights();
                    ShowPatternHitFrames(hit, false);
                    if (_audio != null)
                    {
                        _audio.PlayPatternChime(i);
                        _audio.PlayLineHitRuleSweep(i);
                    }
                    if (_lineHitFx != null && hit.Cells != null && hit.Cells.Count > 0)
                    {
                        Vector3[] centers = new Vector3[hit.Cells.Count];
                        for (int cIdx = 0; cIdx < hit.Cells.Count; cIdx++)
                        {
                            GridCoord gc = hit.Cells[cIdx];
                            centers[cIdx] = GetProofPlateWorldCenter(gc.Col, gc.Row);
                        }
                        _lineHitFx.TriggerPatternHitFx(hit, centers, i, comboTier, TriggerShake, AddLampSwingImpulse);
                    }
                    else
                    {
                        TriggerShake(0.016f + Mathf.Min(0.025f, i * 0.004f));
                    }

                    float stepDuration = Mathf.Max(0.11f, 0.34f - i * 0.045f);
                    yield return StartCoroutine(PunchHitCellsRoutine(hit.Cells, stepDuration));
                }

                if (comboTier >= 2)
                {
                    if (_lineHitFx != null)
                    {
                        _lineHitFx.TriggerComboEruption(
                            comboTier,
                            result.PatternHits.Count,
                            result.ImpressionsEarned,
                            (uint)(result.SeedStep + result.PullIndex * 17 + 1924),
                            TriggerShake,
                            AddLampSwingImpulse);
                    }
                    if (_audio != null)
                    {
                        _audio.PlayInkSplatter(comboTier);
                        if (comboTier >= 4)
                        {
                            _audio.PlayPressHornChord();
                        }
                    }
                }

                yield return new WaitForSeconds(comboTier >= 3 ? 0.36f : 0.24f);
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
            else if (station == BunkerStation.RearBreakerPanel)
            {
                pos = RearBreakerCameraPosition;
                target = RearBreakerCameraTarget;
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
            if (dv == null) return;

            dv.status = status;
            dv.prosthetic = prosthetic;
            dv.woodcutKey = ResolveWoodcutDigitKey(status, prosthetic);

            bool intact = status == DigitStatus.Intact;
            if (dv.intactGroup != null) dv.intactGroup.SetActive(intact);
            bool hasForgedAlts = dv.forgedStumpGo != null || dv.forgedThimbleGo != null || dv.forgedSplintGo != null || dv.forgedNibGo != null;
            if (hasForgedAlts)
            {
                if (dv.stubOrProstheticGo != null) dv.stubOrProstheticGo.SetActive(false);
                if (dv.forgedStumpGo != null) dv.forgedStumpGo.SetActive(!intact && status == DigitStatus.BandagedStub);
                if (dv.forgedSplintGo != null) dv.forgedSplintGo.SetActive(!intact && status != DigitStatus.BandagedStub && prosthetic == ProstheticKind.IronKnuckleSplint);
                if (dv.forgedNibGo != null) dv.forgedNibGo.SetActive(!intact && status != DigitStatus.BandagedStub && prosthetic == ProstheticKind.BloodNib);
                if (dv.forgedThimbleGo != null) dv.forgedThimbleGo.SetActive(!intact && status != DigitStatus.BandagedStub && prosthetic != ProstheticKind.IronKnuckleSplint && prosthetic != ProstheticKind.BloodNib);
            }
            else if (dv.stubOrProstheticGo != null)
            {
                dv.stubOrProstheticGo.SetActive(!intact);
                if (!intact && dv.stubOrProstheticFilter != null)
                {
                    PrinterHandMeshBuilder.HandMeshSet meshSet = side == HandSide.Left ? _leftHandMeshSet : _rightHandMeshSet;
                    if (meshSet != null)
                    {
                        if (status == DigitStatus.BandagedStub)
                        {
                            dv.stubOrProstheticFilter.sharedMesh = meshSet.GauzeStumpMesh;
                        }
                        else if (prosthetic == ProstheticKind.IronKnuckleSplint)
                        {
                            dv.stubOrProstheticFilter.sharedMesh = meshSet.IronKnuckleSplintMesh;
                        }
                        else if (prosthetic == ProstheticKind.BloodNib)
                        {
                            dv.stubOrProstheticFilter.sharedMesh = meshSet.BloodNibMesh;
                        }
                        else
                        {
                            dv.stubOrProstheticFilter.sharedMesh = meshSet.BrassThimbleMesh;
                        }
                    }
                }
            }

            if (_hoveredDigit != dv)
            {
                if (dv.allMaterialBackups != null && dv.allMaterialBackups.Length > 0)
                {
                    RestoreDigitBaseMaterials(dv);
                }
                else
                {
                    ApplyDigitMaterial(dv, _textures.GetWoodcutHandMaterial(dv.woodcutKey));
                }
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
            if (_dispatchNameplate == null) return;
            bool armed = snap != null && snap.CanLockInEarly;
            int bonus = snap != null ? snap.EarlyLockInBonusStamps : 0;
            if (_dispatchCapRenderer != null)
            {
                _dispatchCapRenderer.sharedMaterial = armed ? _dispatchCapArmedMat : _textures.PittedIronMaterial;
            }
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

        private void RefreshCenterProps(SliceSnapshot snap)
        {
            if (snap == null) return;

            if (_centerSundrySlots != null)
            {
                int owned = snap.OwnedSundries != null ? snap.OwnedSundries.Count : 0;
                for (int i = 0; i < _centerSundrySlots.Length; i++)
                {
                    SundrySlotVisual sv = _centerSundrySlots[i];
                    if (sv == null) continue;
                    bool hasItem = i < owned;
                    if (sv.propAnchor != null) sv.propAnchor.gameObject.SetActive(hasItem);
                    if (hasItem)
                    {
                        SundryDef def = snap.OwnedSundries[i];
                        bool shownForged = ActivateForgedSundryVisual(sv.forgedPrefabs, def.Key);
                        if (!shownForged)
                        {
                            Mesh propMesh;
                            if (_sundryPropMeshes.TryGetValue(def.Key, out propMesh) && sv.propFilter != null)
                            {
                                sv.propFilter.sharedMesh = propMesh;
                            }
                            if (sv.propRenderer != null && _textures != null)
                            {
                                sv.propRenderer.sharedMaterial = _textures.GetSundryMaterial(def.Key);
                                sv.propRenderer.enabled = true;
                            }
                        }
                        else if (sv.propRenderer != null)
                        {
                            sv.propRenderer.enabled = false;
                        }
                        if (sv.statusPip != null) sv.statusPip.sharedMaterial = _pipAmberMat;
                        if (sv.label != null)
                        {
                            sv.label.text = ShortSundryName(def.Id);
                            sv.label.color = DeadpressPalette.LampHot;
                        }
                        if (sv.marker != null)
                        {
                            sv.marker.sundryId = def.Id;
                            sv.marker.itemId = def.Key;
                            sv.marker.hoverTitle = def.Name.ToUpperInvariant();
                            sv.marker.hoverDetail = "CLICK TO USE -- " + def.Description;
                        }
                    }
                    else
                    {
                        if (sv.statusPip != null) sv.statusPip.sharedMaterial = _pipOffMat;
                        if (sv.label != null)
                        {
                            sv.label.text = "SLOT " + (i + 1);
                            sv.label.color = DeadpressPalette.AgedNewsprint;
                        }
                        if (sv.marker != null)
                        {
                            sv.marker.itemId = string.Empty;
                            sv.marker.hoverTitle = "SUNDRIES TRAY " + (i + 1);
                            sv.marker.hoverDetail = "EMPTY -- REQUISITION SUNDRIES AT DUMBWAITER [E]";
                        }
                    }
                }
            }

            if (_tickerTapeLabel != null)
            {
                if (!string.IsNullOrEmpty(snap.LastTickerLine))
                {
                    _tickerTapeLabel.text = snap.LastTickerLine.ToUpperInvariant();
                    _tickerTapeLabel.color = DeadpressPalette.LampHot;
                }
                else if (snap.ActiveSlugs != null && snap.ActiveSlugs.Count > 0)
                {
                    _tickerTapeLabel.text = "SLUG ACTIVE: " + snap.ActiveSlugs[0].Name.ToUpperInvariant() + " -- STANDBY";
                    _tickerTapeLabel.color = DeadpressPalette.AgedNewsprint;
                }
                else
                {
                    _tickerTapeLabel.text = "TICKER WIRE CLEAR  --  " + snap.ActTitle.ToUpperInvariant();
                    _tickerTapeLabel.color = DeadpressPalette.AgedNewsprint;
                }
            }
        }

        private static string ShortSundryName(SundryId id)
        {
            switch (id)
            {
                case SundryId.KeroseneFlask: return "FLASK";
                case SundryId.BenzineRag: return "RAG";
                case SundryId.LeadRation: return "RATION";
                case SundryId.BoneBurnisher: return "BURNISH";
                case SundryId.SmuggledRagPaper: return "PAPER";
                case SundryId.PneumaticBribe: return "BRIBE";
                case SundryId.BloodTallowTaper: return "TAPER";
                case SundryId.RosinChalk: return "CHALK";
                default: return "ITEM";
            }
        }

        private void RefreshLeftStation(SliceSnapshot snap)
        {
            if (snap == null) return;

            // Unassigned Type-Die rack (up to 6, locked slots dim visually with Left-Hand penalties)
            if (_rackDies != null)
            {
                int count = snap.UnassignedDies != null ? snap.UnassignedDies.Count : 0;
                int maxRackSlots = snap.MaxActiveUnassignedDieSlots > 0 ? snap.MaxActiveUnassignedDieSlots : PressConstants.MaxUnassignedDieSlots;
                for (int i = 0; i < _rackDies.Length; i++)
                {
                    UnassignedDieVisual dv = _rackDies[i];
                    if (dv == null || dv.root == null) continue;
                    bool hasDie = i < count;
                    bool slotLocked = i >= maxRackSlots;
                    dv.root.SetActive(hasDie);
                    if (!hasDie) continue;

                    TypeDieDef def = snap.UnassignedDies[i];
                    bool selected = string.Equals(def.Id, _selectedUnassignedDieId, StringComparison.OrdinalIgnoreCase);
                    dv.faceRenderer.sharedMaterial = _textures.GetTypeDieFaceplateMaterial(ArchetypeToKey(def.Archetype));
                    dv.selectPip.sharedMaterial = selected ? _pipAmberMat : (slotLocked ? _pipLockedMat : _pipOffMat);
                    dv.label.text = FormatCompactDieRackLabel(def.Name) + (slotLocked ? "\n<color=" + HexCensorRed + ">LCK</color>" : string.Empty);
                    dv.label.color = selected ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    dv.marker.itemId = def.Id;
                    dv.marker.hoverTitle = def.Name.ToUpperInvariant() + " [" + ArchetypeShortTag(def.Archetype) + "]";
                    dv.marker.hoverDetail = (selected ? "SELECTED -- " : "CLICK TO SELECT -- ") + def.Description;
                }
            }

            // Metallurgy Bar (Matrix File & 3 Drum Cell Tempers for selected column)
            if (_matrixFilePip != null && _matrixFileLabel != null && _matrixFileMarker != null)
            {
                int shaves = (snap.ColumnShaveStacks != null && _selectedCrucibleColumn < snap.ColumnShaveStacks.Count)
                    ? snap.ColumnShaveStacks[_selectedCrucibleColumn]
                    : 0;
                bool canShave = shaves < PressConstants.MaxMatrixShavesPerCol
                    && (snap.FreeCrucibleActionArmed || snap.BrassStamps >= PressConstants.CrucibleGraftStampCost);
                _matrixFilePip.sharedMaterial = canShave ? _pipAmberMat : (shaves >= PressConstants.MaxMatrixShavesPerCol ? _pipLockedMat : _pipOffMat);
                _matrixFileLabel.text = "FILE D" + RomanCols[_selectedCrucibleColumn] + "\n" + shaves + "/3";
                _matrixFileLabel.color = canShave ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                _matrixFileMarker.hoverTitle = "MATRIX FILE -- DRUM " + RomanCols[_selectedCrucibleColumn] + " (" + shaves + "/3)";
                _matrixFileMarker.hoverDetail = "1 ST: SHAVE LOW-TIER FLEURON/SECTION WEIGHTS ON DRUM " + RomanCols[_selectedCrucibleColumn];
            }
            if (_temperPips != null && _temperLabels != null && _temperMarkers != null)
            {
                DrumCellTemperKind[] tKinds = { DrumCellTemperKind.WetProof, DrumCellTemperKind.GildedFoil, DrumCellTemperKind.AcidEtch };
                string[] tShort = { "WET-PRF", "GILDED", "ACID 1.8" };
                string[] tDesc =
                {
                    "1 ST: BLEEDS +50% BASE VALUE TO CELL BELOW",
                    "1 ST: MINTS +1 ST ON 4+ CELL HITS (2-PULL COOL)",
                    "1 ST: x1.8 PATTERN BURST, THEN CORRODES (+0.30 RED)"
                };
                bool canAffordTemper = snap.FreeCrucibleActionArmed || snap.BrassStamps >= PressConstants.CrucibleGraftStampCost;
                for (int i = 0; i < tKinds.Length && i < _temperPips.Length; i++)
                {
                    _temperPips[i].sharedMaterial = canAffordTemper ? _pipAmberMat : _pipOffMat;
                    _temperLabels[i].text = tShort[i] + "\n1 ST";
                    _temperLabels[i].color = canAffordTemper ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    _temperMarkers[i].hoverTitle = "TEMPER " + tShort[i] + " -- DRUM " + RomanCols[_selectedCrucibleColumn];
                    _temperMarkers[i].hoverDetail = tDesc[i];
                }
            }

            // 5 Brass Drum Grafting Sockets (with dual 2/2 count & blessings)
            if (_drumSockets != null)
            {
                for (int col = 0; col < _drumSockets.Length; col++)
                {
                    DrumSocketVisual sv = _drumSockets[col];
                    if (sv == null) continue;
                    int count = 0;
                    int dualCount = 0;
                    bool hasSingleEtched = false;
                    string topName = "EMPTY";
                    if (snap.GraftedDies != null)
                    {
                        for (int g = 0; g < snap.GraftedDies.Count; g++)
                        {
                            GraftedDieSlot gd = snap.GraftedDies[g];
                            if (gd.Col == col)
                            {
                                count += 1;
                                topName = gd.Name;
                                if (gd.IsDualEtched) dualCount += 1;
                                else hasSingleEtched = true;
                            }
                        }
                    }
                    ColumnBlessingKind blessing = (snap.ColumnBlessings != null && col < snap.ColumnBlessings.Count)
                        ? snap.ColumnBlessings[col]
                        : ColumnBlessingKind.None;
                    string blessTag = blessing == ColumnBlessingKind.BaseValuePlusOne
                        ? " +1V"
                        : (blessing == ColumnBlessingKind.HoldHeatMinusFour ? " -4J" : string.Empty);

                    bool readyToGraft = !string.IsNullOrEmpty(_selectedUnassignedDieId);
                    bool isSelCol = col == _selectedCrucibleColumn;
                    sv.rimPip.sharedMaterial = readyToGraft ? _pipAmberMat : (isSelCol && count > 0 ? _pipAmberMat : (count > 0 ? _pipLockedMat : _pipOffMat));
                    sv.label.text = "DRUM " + RomanCols[col] + blessTag + "\n<color=" + HexAgedNewsprint + ">"
                        + count + " G | " + dualCount + " 2/2</color>";
                    sv.label.color = isSelCol ? DeadpressPalette.TungstenAmber : DeadpressPalette.LampHot;
                    sv.marker.hoverTitle = "DRUM " + RomanCols[col] + " (" + count + "/12, " + dualCount + " DUAL 2/2)";
                    sv.marker.hoverDetail = readyToGraft
                        ? "CLICK TO GRAFT SELECTED DIE ONTO DRUM " + RomanCols[col]
                        : (count > 0 ? "TOP DIE: " + topName + blessTag : "BUY & SELECT A TYPE-DIE TO GRAFT");

                    if (_dualGraftButtons != null && col < _dualGraftButtons.Length && _dualGraftButtons[col] != null)
                    {
                        DualGraftButtonVisual db = _dualGraftButtons[col];
                        bool canDual = readyToGraft && hasSingleEtched && (snap.FreeCrucibleActionArmed || snap.BrassStamps >= PressConstants.CrucibleGraftStampCost);
                        db.statusPip.sharedMaterial = canDual ? _pipAmberMat : (dualCount > 0 ? _pipLockedMat : _pipOffMat);
                        db.label.color = canDual ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                        db.marker.hoverTitle = "2/2 ETCH -- DRUM " + RomanCols[col];
                        db.marker.hoverDetail = canDual
                            ? "CLICK TO DUAL-ETCH SELECTED DIE (1 ST OR RATION)"
                            : (hasSingleEtched ? "SELECT AN UNASSIGNED DIE FIRST" : "GRAFT A BASE DIE ON DRUM " + RomanCols[col] + " FIRST");
                    }
                }
            }

            if (_blessingButtons != null)
            {
                bool hasDie = !string.IsNullOrEmpty(_selectedUnassignedDieId);
                bool canAfford = hasDie && (snap.FreeCrucibleActionArmed || snap.BrassStamps >= PressConstants.CrucibleGraftStampCost);
                ColumnBlessingKind curBless = (snap.ColumnBlessings != null && _selectedCrucibleColumn < snap.ColumnBlessings.Count)
                    ? snap.ColumnBlessings[_selectedCrucibleColumn]
                    : ColumnBlessingKind.None;
                for (int i = 0; i < _blessingButtons.Length; i++)
                {
                    ColumnBlessingButtonVisual bv = _blessingButtons[i];
                    if (bv == null) continue;
                    bool activeBless = curBless == bv.kind;
                    bv.statusPip.sharedMaterial = canAfford ? _pipAmberMat : (activeBless ? _pipLockedMat : _pipOffMat);
                    bv.label.color = canAfford ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    bv.marker.hoverTitle = bv.kind == ColumnBlessingKind.BaseValuePlusOne
                        ? "BLESSING: +1 GLYPH VAL (DRUM " + RomanCols[_selectedCrucibleColumn] + ")"
                        : "BLESSING: -4% HOLD HEAT (DRUM " + RomanCols[_selectedCrucibleColumn] + ")";
                    bv.marker.hoverDetail = canAfford
                        ? "CLICK TO SMELT SELECTED DIE INTO DRUM " + RomanCols[_selectedCrucibleColumn]
                        : "SELECT AN UNASSIGNED DIE + CLICK A DRUM FIRST";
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

            // Sub-Desk Wire Directive Slip (Dual-Clause Bureau vs. Underground)
            if (_wireSlipTitleLabel != null && _wireSlipBodyLabel != null && _wireSlipMarker != null && snap.ActiveDirective != null)
            {
                SubDeskDirectiveDef wd = snap.ActiveDirective;
                bool claimed = wd.ClaimedSide != SubDeskClauseSide.None;
                _wireSlipTitleLabel.text = claimed
                    ? "WIRE [" + wd.ClaimedSide.ToString().ToUpperInvariant() + " OK]"
                    : "SUB-DESK WIRE";
                _wireSlipBodyLabel.text =
                    "<color=" + HexTungstenAmber + ">B:</color> " + wd.BureauRule + "\n"
                    + "<color=" + HexCensorRed + ">U:</color> " + wd.UndergroundRule;
                _wireSlipMarker.hoverTitle = claimed ? "WIRE DIRECTIVE CLAIMED (" + wd.ClaimedSide.ToString().ToUpperInvariant() + ")" : "SUB-DESK WIRE DIRECTIVES";
                _wireSlipMarker.hoverDetail = "BUREAU: " + wd.BureauRewardText + " | UNDERGROUND: " + wd.UndergroundRewardText;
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
                    if (uv.valveRenderer != null)
                    {
                        uv.valveRenderer.sharedMaterial = canBuy ? _textures.TarnishedBrassMaterial : _textures.DarkBrassMaterial;
                    }
                    string tag = offer.Purchased ? "FITTED" : (shopLocked ? "LOCKED" : offer.StampCost + " ST");
                    uv.label.text = ShortUpgradeName(offer.Kind) + "\n" + tag;
                    uv.label.color = canBuy ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    uv.marker.hoverTitle = offer.Name.ToUpperInvariant() + " (" + tag + ")";
                    uv.marker.hoverDetail = shopLocked ? "LEFT HAND UNUSABLE -- REQUISITION LOCKED" : offer.Description;
                }
            }

            // 4 Rolled Type-Die Slugs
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

            // 3 Sundry Requisition Slots
            if (_shopSundries != null)
            {
                int offerCount = snap.SundryOffers != null ? snap.SundryOffers.Count : 0;
                for (int i = 0; i < _shopSundries.Length; i++)
                {
                    ShopSundryVisual sv = _shopSundries[i];
                    if (sv == null || sv.root == null) continue;
                    bool active = i < offerCount;
                    sv.root.SetActive(active);
                    if (!active) continue;

                    SundryOffer offer = snap.SundryOffers[i];
                    bool canBuy = !offer.Purchased && offer.CanAfford && !shopLocked;
                    sv.marker.sundryId = offer.Id;
                    sv.marker.itemId = offer.Key;
                    bool shownForged = ActivateForgedSundryVisual(sv.forgedPrefabs, offer.Key);
                    if (!shownForged)
                    {
                        Mesh propMesh;
                        if (_sundryPropMeshes.TryGetValue(offer.Key, out propMesh) && sv.propFilter != null)
                        {
                            sv.propFilter.sharedMesh = propMesh;
                        }
                        if (sv.propRenderer != null && _textures != null)
                        {
                            sv.propRenderer.sharedMaterial = _textures.GetSundryMaterial(offer.Key);
                            sv.propRenderer.enabled = true;
                        }
                    }
                    else if (sv.propRenderer != null)
                    {
                        sv.propRenderer.enabled = false;
                    }
                    sv.statusPip.sharedMaterial = offer.Purchased ? _pipOffMat : (canBuy ? _pipAmberMat : _pipLockedMat);
                    string tag = offer.Purchased ? "BOUGHT" : (shopLocked ? "LOCKED" : offer.StampCost + " ST");
                    sv.label.text = ShortSundryName(offer.Id) + "\n" + tag;
                    sv.label.color = canBuy ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    sv.marker.hoverTitle = offer.Name.ToUpperInvariant() + " (" + tag + ")";
                    sv.marker.hoverDetail = shopLocked ? "LEFT HAND UNUSABLE" : offer.Description;
                }
            }

            // 3-Lane Brass Pneumatic Dispatch Manifold (hidden unless DispatchBoard is active)
            bool dispatchMode = snap.Phase == RunPhase.DispatchBoard
                && snap.DispatchOffers != null
                && snap.DispatchOffers.Count > 0;
            _dispatchBoardActive = dispatchMode;
            SyncDispatchManifoldVisibility();
            if (_dispatchLanes != null)
            {
                for (int i = 0; i < _dispatchLanes.Length; i++)
                {
                    DispatchLaneVisual lv = _dispatchLanes[i];
                    if (lv == null || lv.root == null) continue;
                    bool hasOffer = dispatchMode && i < snap.DispatchOffers.Count;
                    lv.root.SetActive(hasOffer);
                    if (hasOffer)
                    {
                        DispatchNodeOffer offer = snap.DispatchOffers[i];
                        bool isCipher = offer.GrantsArchiveFuse;
                        lv.marker.itemId = offer.NodeId;
                        lv.statusPip.sharedMaterial = isCipher ? _pipRedMat : _pipAmberMat;
                        string titleHex = isCipher ? HexCensorRed : HexTungstenAmber;
                        string header = isCipher ? "<color=" + HexCensorRed + ">[ARCHIVE CIPHER]</color>\n" : string.Empty;
                        lv.label.text = header
                            + "<color=" + titleHex + ">" + offer.Title.ToUpperInvariant() + "</color>\n"
                            + "<color=" + HexAgedNewsprint + ">" + offer.RewardSummary.ToUpperInvariant() + "</color>";
                        lv.label.color = DeadpressPalette.LampHot;
                        lv.marker.hoverTitle = (isCipher ? "[ARCHIVE CIPHER] " : "") + offer.Title.ToUpperInvariant();
                        lv.marker.hoverDetail = "CLICK TO DISPATCH -- " + offer.RewardSummary;
                    }
                    else
                    {
                        lv.marker.itemId = string.Empty;
                        lv.statusPip.sharedMaterial = _pipOffMat;
                        lv.label.text = string.Empty;
                    }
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

        private void RefreshRearBreakerStation(SliceSnapshot snap)
        {
            if (snap == null || _rearStationRoot == null) return;

            BreakerPuzzleState bs = snap.BreakerState;
            int recovered = bs != null ? bs.FusesRecovered : 0;
            int req = bs != null ? bs.TotalFusesRequired : PressConstants.TotalFusesForEscape;
            int slottedCount = (bs != null && bs.SlottedOrder != null) ? bs.SlottedOrder.Count : 0;
            _breakerOverrideReady = bs != null && bs.OverrideReady;
            _breakerOverrideTriggered = bs != null && bs.OverrideTriggered;
            _breakerOverrideTargetAngle = _breakerOverrideTriggered ? 36f : (_breakerOverrideReady ? -6f : -32f);

            if (_breakerFuses != null)
            {
                for (int i = 0; i < _breakerFuses.Length; i++)
                {
                    BreakerFuseVisual fv = _breakerFuses[i];
                    if (fv == null) continue;
                    bool slotted = bs != null && bs.SlottedFuses != null && i < bs.SlottedFuses.Count && bs.SlottedFuses[i];
                    bool canSlot = !slotted && slottedCount < recovered && !_breakerOverrideTriggered;
                    if (fv.seatedFuseGo != null) fv.seatedFuseGo.SetActive(slotted);
                    fv.statusPip.sharedMaterial = slotted ? _pipAmberMat : (canSlot ? _pipRedMat : _pipOffMat);
                    fv.label.text = "FUSE " + RomanCols[i] + "\n" + (slotted ? "SEATED" : (canSlot ? "READY" : "OPEN"));
                    fv.label.color = slotted ? DeadpressPalette.LampHot : (canSlot ? DeadpressPalette.CensorRed : DeadpressPalette.AgedNewsprint);
                    fv.marker.hoverTitle = "ARCHIVE FUSE " + RomanCols[i];
                    fv.marker.hoverDetail = slotted
                        ? "SEATED IN BREAKER SOCKET"
                        : (canSlot ? "CLICK TO SEAT RECOVERED ARCHIVE CIPHER" : "RECOVER CIPHER VIA DISPATCH [E]");
                }
            }

            if (_breakerOverridePip != null)
            {
                _breakerOverridePip.sharedMaterial = _breakerOverrideTriggered
                    ? _pipAmberMat
                    : (_breakerOverrideReady ? _pipRedMat : _pipOffMat);
            }
            if (_breakerOverrideLabel != null)
            {
                _breakerOverrideLabel.text = _breakerOverrideTriggered
                    ? "OVERRIDE\nENGAGED"
                    : (_breakerOverrideReady ? "OVERRIDE\nARMED!" : "OVERRIDE\nLOCKED");
                _breakerOverrideLabel.color = (_breakerOverrideReady || _breakerOverrideTriggered)
                    ? DeadpressPalette.LampHot
                    : DeadpressPalette.AgedNewsprint;
            }
            if (_breakerOverrideMarker != null)
            {
                _breakerOverrideMarker.hoverTitle = "MASTER OVERRIDE SWITCH";
                _breakerOverrideMarker.hoverDetail = _breakerOverrideTriggered
                    ? "TRUE ENDING TRANSMITTED"
                    : (_breakerOverrideReady ? "CLICK TO TRIGGER UNREDACTED EDITION!" : "SEAT 3/3 ARCHIVE FUSES TO ARM");
            }
            if (_breakerStatusLabel != null)
            {
                string lockNote = (bs != null && bs.SequenceCorrect && slottedCount >= req)
                    ? "\nCLEAN CIPHER LOCK"
                    : string.Empty;
                _breakerStatusLabel.text = "FUSES: " + recovered + "/" + req + " FOUND | " + slottedCount + "/" + req + " SEATED" + lockNote;
            }

            if (_loadoutPlaques != null)
            {
                bool canChangeLoadout = snap.Phase == RunPhase.Title
                    || (snap.Phase == RunPhase.CycleSelect && snap.TotalPullsThisRun == 0 && snap.EditionNumber == 1 && snap.CycleNumber == 1);
                for (int i = 0; i < _loadoutPlaques.Length; i++)
                {
                    LoadoutPlaqueVisual lv = _loadoutPlaques[i];
                    if (lv == null) continue;
                    bool active = snap.SelectedLoadout == lv.loadoutId;
                    lv.statusPip.sharedMaterial = active ? _pipAmberMat : _loadoutLensOffMat;
                    if (lv.frameRenderer != null)
                    {
                        lv.frameRenderer.sharedMaterial = active ? _frameAmberMat : _textures.DarkBrassMaterial;
                    }
                    lv.label.color = active ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    ShiftLoadoutDef def = CampaignCatalog.GetShiftLoadout(lv.loadoutId);
                    lv.marker.hoverTitle = def.Name.ToUpperInvariant() + (active ? " [ACTIVE]" : "");
                    lv.marker.hoverDetail = canChangeLoadout
                        ? "CLICK TO EQUIP -- " + def.Description
                        : "LOCKED AFTER FIRST PULL -- " + def.Description;
                }
            }

            bool endlessReady = snap.Phase == RunPhase.Victory || snap.Phase == RunPhase.TrueVictory;
            if (_endlessLeverPip != null)
            {
                _endlessLeverPip.sharedMaterial = snap.IsEndlessOvertime
                    ? _pipAmberMat
                    : (endlessReady ? _pipRedMat : _loadoutLensOffMat);
            }
            if (_endlessLeverLabel != null)
            {
                _endlessLeverLabel.text = snap.IsEndlessOvertime
                    ? "ENDLESS\nACTIVE"
                    : (endlessReady ? "ENDLESS\nENGAGE" : "ENDLESS\nSTANDBY");
                _endlessLeverLabel.color = (snap.IsEndlessOvertime || endlessReady)
                    ? DeadpressPalette.LampHot
                    : DeadpressPalette.AgedNewsprint;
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
            if (hand == null || hand.root == null) return 0;
            MeshRenderer[] renderers = hand.root.GetComponentsInChildren<MeshRenderer>(false);
            int count = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && renderers[i].enabled && renderers[i].shadowCastingMode == ShadowCastingMode.On)
                {
                    count += 1;
                }
            }
            return count;
        }

        private static int CountSculptedHandMeshes(HandVisual hand)
        {
            if (hand == null || hand.root == null) return 0;
            MeshFilter[] mfs = hand.root.GetComponentsInChildren<MeshFilter>(false);
            int count = 0;
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i] != null && mfs[i].sharedMesh != null) count += 1;
            }
            return count;
        }

        private void BuildSharedIndicatorMeshes()
        {
            _lensBezelMesh = CreateCylinderMesh(0.056f, 0.022f, 12);
            _lensDomeMesh = CreateDomeMesh(0.044f, 0.032f, 12);
        }

        private void PrebuildSundryPropMeshes()
        {
            IReadOnlyList<string> keys = ProceduralNoirTextures.SundryKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                if (!_sundryPropMeshes.ContainsKey(key))
                {
                    Mesh m = PrinterHandMeshBuilder.BuildSundryPropMesh(key);
                    _sundryPropMeshes[key] = m;
                    _ownedMeshes.Add(m);
                }
            }
        }

        private void CreateAuxiliaryMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            _pipOffMat = CreateSolidEmissiveMaterial(litShader, "MAT_PipOff", DeadpressPalette.CharcoalIron, DeadpressPalette.BunkerVoid, 0f, 0.25f, 0.35f);
            _loadoutLensOffMat = CreateSolidEmissiveMaterial(litShader, "MAT_LoadoutLensOff", DeadpressPalette.DarkBrass, DeadpressPalette.BunkerVoid, 0f, 0.52f, 0.68f);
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
                new Vector3(-3.35f, 1.38f, -0.28f),
                DeadpressPalette.CensorRed,
                GuillotineIdleIntensity,
                GuillotineIdleRange);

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

            // Widened bunker enclosure (full 4-wall coverage, zero blocking walls in front of cameras)
            AddBox("RearWall", env, new Vector3(0f, 2.65f, 3.25f), new Vector3(21.0f, 6.4f, 0.36f), _textures.PittedIronMaterial);
            AddBox("OuterLeftWall", env, new Vector3(-10.2f, 2.65f, -2.10f), new Vector3(0.36f, 6.4f, 14.2f), _textures.PittedIronMaterial);
            AddBox("OuterRightWall", env, new Vector3(10.2f, 2.65f, -2.10f), new Vector3(0.36f, 6.4f, 14.2f), _textures.PittedIronMaterial);
            AddBox("CeilingSlab", env, new Vector3(0f, 4.95f, -2.10f), new Vector3(21.5f, 0.35f, 14.2f), _textures.CharcoalIronMaterial);
            AddBox("BunkerFloorSlab", env, new Vector3(0f, -1.95f, -2.10f), new Vector3(21.5f, 0.30f, 14.2f), _textures.CharcoalIronMaterial);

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
            if (InstantiateForgedProp("OverheadCageLamp", "OverheadCageLampMesh", _overheadLampRoot, new Vector3(0f, -0.02f, 0f), Vector3.zero, Vector3.one) == null)
            {
                AddCylinder("LampSocket", _overheadLampRoot, new Vector3(0f, 0.22f, 0f), Vector3.zero, 0.11f, 0.22f, _textures.DarkBrassMaterial);

                Mesh shadeMesh = CreateHollowFrustumMesh(0.14f, 0.54f, 0.32f, 20);
                AddMeshObject("LampShade", _overheadLampRoot, new Vector3(0f, -0.02f, 0f), Vector3.zero, shadeMesh, _textures.CharcoalIronMaterial);

                Mesh rimMesh = CreateFrustumMesh(0.55f, 0.55f, 0.03f, 20, false);
                AddMeshObject("LampBrassRim", _overheadLampRoot, new Vector3(0f, -0.18f, 0f), Vector3.zero, rimMesh, _textures.TarnishedBrassMaterial);
            }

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

            bool hasCheekL = InstantiateForgedProp("PressChassisCheek_L", "CheekLeftForged", press, new Vector3(-1.54f, 0.31f, 0.96f), Vector3.zero, Vector3.one) != null;
            bool hasCheekR = InstantiateForgedProp("PressChassisCheek_R", "CheekRightForged", press, new Vector3(1.54f, 0.31f, 0.96f), Vector3.zero, Vector3.one) != null;
            if (!hasCheekL)
            {
                AddBox("CheekLeft", press, new Vector3(-1.54f, 1.28f, 0.96f), new Vector3(0.20f, 1.94f, 1.60f), _textures.PittedIronMaterial);
                AddBox("CheekEdgeTrimL", press, new Vector3(-1.65f, 1.28f, 0.17f), new Vector3(0.05f, 1.96f, 0.06f), _textures.TarnishedBrassMaterial);
                for (int iy = 0; iy < 3; iy++)
                {
                    float y = 0.65f + iy * 0.62f;
                    AddCylinder("CheekRivetL_" + iy, press, new Vector3(-1.65f, y, 0.35f), new Vector3(0f, 0f, 90f), 0.028f, 0.04f, _textures.TarnishedBrassMaterial);
                }
            }
            if (!hasCheekR)
            {
                AddBox("CheekRight", press, new Vector3(1.54f, 1.28f, 0.96f), new Vector3(0.20f, 1.94f, 1.60f), _textures.PittedIronMaterial);
                AddBox("CheekEdgeTrimR", press, new Vector3(1.65f, 1.28f, 0.17f), new Vector3(0.05f, 1.96f, 0.06f), _textures.TarnishedBrassMaterial);
                for (int iy = 0; iy < 3; iy++)
                {
                    float y = 0.65f + iy * 0.62f;
                    AddCylinder("CheekRivetR_" + iy, press, new Vector3(1.65f, y, 0.35f), new Vector3(0f, 0f, 90f), 0.028f, 0.04f, _textures.TarnishedBrassMaterial);
                }
            }

            // TarnishedBrass silhouette edge trims along plinth & hood edges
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

            // Corner brass rivets along bezel
            float[] rx = { -1.46f, 1.46f };
            float[] ry = { 0.54f, 1.00f, 1.50f, 1.96f };
            for (int ix = 0; ix < rx.Length; ix++)
            {
                for (int iy = 0; iy < ry.Length; iy++)
                {
                    AddCylinder("Rivet_" + ix + "_" + iy, press, new Vector3(rx[ix], ry[iy], 0.135f), new Vector3(90f, 0f, 0f), 0.030f, 0.04f, _textures.TarnishedBrassMaterial);
                }
            }

            if (InstantiateForgedProp("PressCrownCornice", "HoodCrownForged", press, new Vector3(0f, 2.11f, 1.06f), Vector3.zero, Vector3.one) == null)
            {
                AddBox("HoodCrown", press, new Vector3(0f, 2.28f, 1.06f), new Vector3(3.54f, 0.34f, 1.58f), _textures.CharcoalIronMaterial);
                AddBox("HoodTrimTop", press, new Vector3(0f, 2.46f, 0.96f), new Vector3(3.40f, 0.05f, 1.44f), _textures.DarkBrassMaterial);
            }
            InstantiateForgedProp("PressCrestMedallion", "PressCrownCrest", press, new Vector3(0f, 2.33f, 0.14f), Vector3.zero, Vector3.one * 0.68f);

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

                if (InstantiateForgedProp("ClampSwitchBase", "SlotBaseForged", housing.transform, new Vector3(0f, -0.09f, 0f), Vector3.zero, Vector3.one) == null)
                {
                    AddBox("SlotBase", housing.transform, new Vector3(0f, -0.02f, 0f), new Vector3(0.32f, 0.14f, 0.24f), _textures.PittedIronMaterial);
                    AddBox("SlotBezel", housing.transform, new Vector3(0f, 0.05f, -0.02f), new Vector3(0.34f, 0.03f, 0.26f), _textures.DarkBrassMaterial);
                }

                Transform pivot = NewGroup("TogglePivot", housing.transform);
                pivot.localPosition = new Vector3(0f, 0.04f, -0.02f);
                pivot.localRotation = Quaternion.Euler(-18f, 0f, 0f);

                MeshRenderer cap = null;
                GameObject forgedToggle = InstantiateForgedProp("ClampSwitchToggle", "ToggleForged", pivot, Vector3.zero, Vector3.zero, Vector3.one);
                if (forgedToggle != null)
                {
                    cap = forgedToggle.GetComponentInChildren<MeshRenderer>();
                }
                else
                {
                    AddBox("LeverStem", pivot, new Vector3(0f, 0.10f, 0f), new Vector3(0.08f, 0.20f, 0.05f), _textures.TarnishedBrassMaterial);
                    cap = AddBox("LeverCap", pivot, new Vector3(0f, 0.20f, 0f), new Vector3(0.18f, 0.07f, 0.09f), _textures.DarkBrassMaterial);
                }
                MeshRenderer basePip = AddDomedIndicatorLens("BasePip", housing.transform, new Vector3(0f, 0.08f, -0.135f), new Vector3(-90f, 0f, 0f), 0.72f, _pipOffMat);
                MeshRenderer marqueePip = AddDomedIndicatorLens("MarqueePip_" + col, clampGroup, new Vector3(colX, 2.22f, 0.125f), new Vector3(-90f, 0f, 0f), 0.96f, _pipOffMat);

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

            if (InstantiateForgedProp("CycleGearBase", "GearBoxForged", gearRoot, new Vector3(0f, -0.17f, 0f), Vector3.zero, Vector3.one) == null)
            {
                AddBox("GearBox", gearRoot, new Vector3(0f, 0f, 0f), new Vector3(0.24f, 0.34f, 0.26f), _textures.CharcoalIronMaterial);
                AddBox("GearPlate", gearRoot, new Vector3(0f, 0.18f, -0.12f), new Vector3(0.32f, 0.08f, 0.06f), _textures.TarnishedBrassMaterial);
            }
            _gearBeaconPip = AddDomedIndicatorLens("GearBeaconPip", gearRoot, new Vector3(0f, -0.12f, -0.14f), new Vector3(-90f, 0f, 0f), 0.72f, _pipOffMat);

            _gearLeverPivot = NewGroup("GearLeverPivot", gearRoot);
            _gearLeverPivot.localPosition = new Vector3(0f, 0.06f, -0.10f);
            _gearLeverPivot.localRotation = Quaternion.Euler(0f, 0f, -28f);
            if (InstantiateForgedProp("CycleGearArm", "GearArmForged", _gearLeverPivot, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddBox("GearStem", _gearLeverPivot, new Vector3(0f, 0.19f, 0f), new Vector3(0.05f, 0.38f, 0.05f), _textures.TarnishedBrassMaterial);
                AddCylinder("GearKnob", _gearLeverPivot, new Vector3(0f, 0.40f, 0f), new Vector3(90f, 0f, 0f), 0.06f, 0.11f, _textures.CensorRedMaterial);
            }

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

            if (InstantiateForgedProp("DispatchPlungerBase", "PlungerBaseForged", dispRoot, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddBox("PlungerPedestal", dispRoot, new Vector3(0f, 0.10f, 0f), new Vector3(0.42f, 0.20f, 0.36f), _textures.CharcoalIronMaterial);
                AddCylinder("PlungerCollar", dispRoot, new Vector3(0f, 0.21f, 0f), Vector3.zero, 0.15f, 0.06f, _textures.TarnishedBrassMaterial);
            }

            _dispatchPlungerCap = NewGroup("PlungerCapAssembly", dispRoot);
            _dispatchPlungerCap.localPosition = new Vector3(0f, PlungerDepressedY, 0f);
            if (InstantiateForgedProp("DispatchPlungerCap", "PlungerCapForged", _dispatchPlungerCap, Vector3.zero, Vector3.zero, Vector3.one) != null)
            {
                _dispatchCapRenderer = null;
            }
            else
            {
                AddCylinder("PlungerStem", _dispatchPlungerCap, new Vector3(0f, -0.06f, 0f), Vector3.zero, 0.065f, 0.14f, _textures.DarkBrassMaterial);
                _dispatchCapRenderer = AddCylinder("PlungerCap", _dispatchPlungerCap, new Vector3(0f, 0.02f, 0f), Vector3.zero, 0.125f, 0.075f, _textures.PittedIronMaterial);
            }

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

        private void BuildCenterSundriesTray()
        {
            Transform trayRoot = NewGroup("CenterSundriesTray", _rigRoot);
            trayRoot.localPosition = new Vector3(-1.90f, 0.04f, -0.44f);
            trayRoot.localRotation = Quaternion.Euler(0f, 18f, 0f);

            AddBox("TrayPedestal", trayRoot, new Vector3(0f, -0.02f, 0f), new Vector3(0.96f, 0.06f, 0.40f), _textures.CharcoalIronMaterial);
            AddBox("TrayBase", trayRoot, new Vector3(0f, 0.03f, 0f), new Vector3(0.98f, 0.06f, 0.42f), _textures.StainedOakMaterial);
            AddBox("TrayRimFront", trayRoot, new Vector3(0f, 0.065f, -0.20f), new Vector3(1.00f, 0.04f, 0.03f), _textures.TarnishedBrassMaterial);
            AddBox("TrayRimBack", trayRoot, new Vector3(0f, 0.065f, 0.20f), new Vector3(1.00f, 0.04f, 0.03f), _textures.TarnishedBrassMaterial);
            AddBox("TrayRimL", trayRoot, new Vector3(-0.49f, 0.065f, 0f), new Vector3(0.03f, 0.04f, 0.42f), _textures.TarnishedBrassMaterial);
            AddBox("TrayRimR", trayRoot, new Vector3(0.49f, 0.065f, 0f), new Vector3(0.03f, 0.04f, 0.42f), _textures.TarnishedBrassMaterial);

            AddPointLight("SundryTrayWarmLight", trayRoot, new Vector3(0f, 0.72f, -0.26f), DeadpressPalette.LampHot, 2.8f, 2.2f);
            AddFramedWorldLabel(
                "SundryTrayTitle",
                trayRoot,
                new Vector3(0f, 0.34f, 0.22f),
                Vector3.zero,
                new Vector2(0.84f, 0.14f),
                "SUNDRIES TRAY",
                0.44f,
                DeadpressPalette.LampHot,
                0.008f);

            _centerSundrySlots = new SundrySlotVisual[PressConstants.MaxSundrySlots];
            Mesh fallbackMesh = null;
            _sundryPropMeshes.TryGetValue(WoodcutPrintArt.SundryKeroseneFlask, out fallbackMesh);

            for (int i = 0; i < PressConstants.MaxSundrySlots; i++)
            {
                float sx = -0.30f + i * 0.30f;
                GameObject slotGo = new GameObject("SundrySlot_" + i);
                slotGo.transform.SetParent(trayRoot, false);
                slotGo.transform.localPosition = new Vector3(sx, 0.06f, 0f);

                BoxCollider bc = slotGo.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.10f, 0f);
                bc.size = new Vector3(0.28f, 0.28f, 0.36f);
                InteractableMarker marker = slotGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.SundrySlot;
                marker.sundrySlotIndex = i;
                marker.hoverTitle = "SUNDRIES TRAY " + (i + 1);
                marker.hoverDetail = "EMPTY";

                AddCylinder("SlotDish", slotGo.transform, new Vector3(0f, 0.008f, 0f), Vector3.zero, 0.105f, 0.016f, _textures.DarkBrassMaterial);
                MeshRenderer pip = AddDomedIndicatorLens("SlotLens", slotGo.transform, new Vector3(0f, 0.024f, -0.145f), Vector3.zero, 0.42f, _pipOffMat);

                Transform propAnchor = NewGroup("SundryProp", slotGo.transform);
                propAnchor.localPosition = new Vector3(0f, 0.016f, 0.02f);
                propAnchor.localScale = Vector3.one * 1.45f;
                Dictionary<string, GameObject> forgedSundries = PreinstantiateForgedSundries(propAnchor);
                MeshFilter mf = propAnchor.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = fallbackMesh;
                MeshRenderer mr = propAnchor.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _textures.GetSundryMaterial(WoodcutPrintArt.SundryKeroseneFlask);
                mr.enabled = forgedSundries == null || forgedSundries.Count == 0;
                propAnchor.gameObject.SetActive(false);

                TextMeshPro lbl = AddFramedWorldLabel(
                    "SundrySlotLabel",
                    slotGo.transform,
                    new Vector3(0f, 0.08f, -0.24f),
                    new Vector3(-18f, 0f, 0f),
                    new Vector2(0.27f, 0.12f),
                    "SLOT " + (i + 1),
                    0.34f,
                    DeadpressPalette.AgedNewsprint,
                    0.006f);

                _centerSundrySlots[i] = new SundrySlotVisual
                {
                    propAnchor = propAnchor,
                    propFilter = mf,
                    propRenderer = mr,
                    forgedPrefabs = forgedSundries,
                    statusPip = pip,
                    label = lbl,
                    marker = marker
                };
            }
        }

        private void BuildTickerTapeDispenser()
        {
            Transform tickerRoot = NewGroup("TickerTapeDispenser", _rigRoot);
            tickerRoot.localPosition = new Vector3(0f, 2.06f, 0.08f);

            if (InstantiateForgedProp("TickerTapeUnit", "TickerUnitForged", tickerRoot, new Vector3(0f, -0.105f, 0.04f), Vector3.zero, Vector3.one) == null)
            {
                AddBox("TickerHousing", tickerRoot, new Vector3(0f, 0f, 0.04f), new Vector3(1.54f, 0.19f, 0.10f), _textures.CharcoalIronMaterial);
                AddBox("TickerSpoolL", tickerRoot, new Vector3(-0.80f, 0f, 0.03f), new Vector3(0.08f, 0.22f, 0.14f), _textures.TarnishedBrassMaterial);
                AddBox("TickerSpoolR", tickerRoot, new Vector3(0.80f, 0f, 0.03f), new Vector3(0.08f, 0.22f, 0.14f), _textures.TarnishedBrassMaterial);
            }
            AddDomedIndicatorLens("TickerLampL", tickerRoot, new Vector3(-0.71f, 0f, -0.02f), new Vector3(-90f, 0f, 0f), 0.44f, _pipAmberMat);
            AddDomedIndicatorLens("TickerLampR", tickerRoot, new Vector3(0.71f, 0f, -0.02f), new Vector3(-90f, 0f, 0f), 0.44f, _pipAmberMat);

            _tickerTapeLabel = AddFramedWorldLabel(
                "TickerTapeStrip",
                tickerRoot,
                new Vector3(0f, 0f, -0.055f),
                Vector3.zero,
                new Vector2(1.28f, 0.155f),
                "TICKER WIRE CLEAR  --  MORNING DESK",
                0.34f,
                DeadpressPalette.AgedNewsprint,
                0.012f);
        }

        private void BuildSightGlassesAndIndexingRatchets()
        {
            Transform sgRoot = NewGroup("SightGlassesAndRatchets", _rigRoot);
            _sightGlassPips = new MeshRenderer[PressConstants.Cols];
            _ratchetPins = new MeshRenderer[PressConstants.Cols];
            _ratchetMarkers = new InteractableMarker[PressConstants.Cols];

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                float colX = -1.10f + col * ColSpacing;

                // Upper brass Sight-Glass bezel indicating grafted/tempered slot 1 notch from reading window
                AddBox("SightGlassHousing_" + col, sgRoot, new Vector3(colX, 1.92f, 0.14f), new Vector3(0.22f, 0.08f, 0.06f), _textures.DarkBrassMaterial);
                _sightGlassPips[col] = AddDomedIndicatorLens("SightGlassLens_" + col, sgRoot, new Vector3(colX, 1.92f, 0.105f), new Vector3(-90f, 0f, 0f), 0.56f, _pipOffMat);

                // Indexing Ratchet thumb-pin behind each Clamp housing (once per cycle +1 notch nudge)
                GameObject pinGo = new GameObject("IndexingRatchetPin_" + col);
                pinGo.transform.SetParent(sgRoot, false);
                pinGo.transform.localPosition = new Vector3(colX, 0.45f, 0.08f);

                BoxCollider bc = pinGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.22f, 0.18f, 0.16f);
                InteractableMarker rm = pinGo.AddComponent<InteractableMarker>();
                rm.kind = InteractableKind.IndexingRatchetPin;
                rm.columnIndex = col;
                rm.hoverTitle = "RATCHET C" + (col + 1);
                rm.hoverDetail = "ONCE/CYCLE: NUDGE +1 NOTCH (+14% NEXT JAM HEAT)";

                AddCylinder("RatchetStem", pinGo.transform, new Vector3(0f, 0f, 0f), Vector3.zero, 0.036f, 0.12f, _textures.TarnishedBrassMaterial);
                _ratchetPins[col] = AddDomedIndicatorLens("RatchetPip", pinGo.transform, new Vector3(0f, 0.075f, -0.02f), new Vector3(-90f, 0f, 0f), 0.54f, _pipOffMat);
                _ratchetMarkers[col] = rm;
            }
        }

        private void RefreshSightGlassesAndRatchets(SliceSnapshot snap)
        {
            if (snap == null) return;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                if (_sightGlassPips != null && col < _sightGlassPips.Length && _sightGlassPips[col] != null)
                {
                    bool hot = snap.SightGlassHotColumns != null && col < snap.SightGlassHotColumns.Count && snap.SightGlassHotColumns[col];
                    _sightGlassPips[col].sharedMaterial = hot ? _pipAmberMat : _pipOffMat;
                }
                if (_ratchetPins != null && col < _ratchetPins.Length && _ratchetPins[col] != null)
                {
                    bool ready = snap.CanUseIndexingRatchet;
                    _ratchetPins[col].sharedMaterial = ready ? _pipAmberMat : _pipOffMat;
                }
                if (_ratchetMarkers != null && col < _ratchetMarkers.Length && _ratchetMarkers[col] != null)
                {
                    _ratchetMarkers[col].hoverTitle = snap.CanUseIndexingRatchet
                        ? "RATCHET C" + (col + 1) + " [READY]"
                        : "RATCHET C" + (col + 1) + " [SPENT/IDLE]";
                    _ratchetMarkers[col].hoverDetail = snap.CanUseIndexingRatchet
                        ? "CLICK TO NUDGE +1 DRUM NOTCH (+14% NEXT JAM HEAT)"
                        : "AVAILABLE ONCE PER CYCLE AFTER A NON-JAMMED PULL";
                }
            }

            if (_leverMarker != null)
            {
                int jamPct = Mathf.RoundToInt(snap.CurrentJamChance * 100f);
                int boPct = snap.RunLedger != null ? Mathf.RoundToInt(snap.RunLedger.NextPullBlackoutChance * 100f) : 0;
                _leverMarker.hoverTitle = "THROW-ARM LEVER [P=" + snap.Pressure + "]";
                _leverMarker.hoverDetail = "JAM " + jamPct + "% | BLACKOUT " + boPct + "% | CLICK OR [SPACE]";
            }
        }

        private void BuildThrowArmLever()
        {
            Transform leverRoot = NewGroup("ThrowArmLever", _rigRoot);
            leverRoot.localPosition = new Vector3(1.80f, 0.18f, 0.44f);

            if (InstantiateForgedProp("ThrowLeverBase", "LeverBaseForged", leverRoot, new Vector3(0f, -0.16f, 0f), Vector3.zero, Vector3.one) == null)
            {
                AddBox("LeverBox", leverRoot, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.48f, 0.58f), _textures.CharcoalIronMaterial);
                AddCylinder("LeverAxle", leverRoot, new Vector3(-0.08f, 0.22f, 0f), new Vector3(0f, 0f, 90f), 0.10f, 0.36f, _textures.TarnishedBrassMaterial);
            }

            _leverPivot = NewGroup("LeverPivot", leverRoot);
            _leverPivot.localPosition = new Vector3(0.08f, 0.22f, 0f);
            _leverPivot.localRotation = Quaternion.Euler(LeverIdleAngle, 0f, 0f);

            if (InstantiateForgedProp("ThrowLeverArm", "LeverArmForged", _leverPivot, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddCylinder("ArmShaft", _leverPivot, new Vector3(0f, 0.72f, 0f), Vector3.zero, 0.048f, 1.44f, _textures.PittedIronMaterial);
                AddCylinder("ArmCollar", _leverPivot, new Vector3(0f, 1.24f, 0f), Vector3.zero, 0.072f, 0.12f, _textures.TarnishedBrassMaterial);
                AddCylinder("HandleGrip", _leverPivot, new Vector3(-0.14f, 1.44f, 0f), new Vector3(0f, 0f, 90f), 0.078f, 0.34f, _textures.CensorRedMaterial);
                AddCylinder("HandleEndCap", _leverPivot, new Vector3(-0.31f, 1.44f, 0f), new Vector3(0f, 0f, 90f), 0.084f, 0.04f, _textures.TarnishedBrassMaterial);
            }

            GameObject hitGo = new GameObject("LeverHitVolume");
            hitGo.transform.SetParent(_leverPivot, false);
            hitGo.transform.localPosition = new Vector3(-0.10f, 0.96f, 0f);
            BoxCollider bc = hitGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.58f, 1.56f, 0.42f);
            InteractableMarker marker = hitGo.AddComponent<InteractableMarker>();
            marker.kind = InteractableKind.Lever;
            marker.hoverTitle = "THROW-ARM LEVER";
            marker.hoverDetail = "CLICK OR [SPACE] TO STAMP EDITION PULL";
            _leverMarker = marker;
        }

        private void BuildGuillotineProp()
        {
            // Permanent low-profile center-left oak hand-rest block
            Transform block = NewGroup("GuillotineHandRestBlock", _rigRoot);
            block.localPosition = new Vector3(-0.30f, 0f, -0.38f);
            if (InstantiateForgedProp("GuillotineBlock", "GuillotineBlockForged", block, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddBox("ChoppingBlock", block, new Vector3(0f, 0.10f, 0f), new Vector3(1.18f, 0.20f, 0.42f), _textures.StainedOakMaterial);
                AddBox("HandRestPlate", block, new Vector3(0f, 0.21f, 0.04f), new Vector3(1.06f, 0.03f, 0.30f), _textures.CharcoalIronMaterial);
                AddBox("InkTrough", block, new Vector3(0f, 0.22f, 0.08f), new Vector3(0.96f, 0.015f, 0.09f), _textures.BloodInkMaterial);
                AddBox("BlockTrimFront", block, new Vector3(0f, 0.10f, -0.215f), new Vector3(1.20f, 0.05f, 0.03f), _textures.TarnishedBrassMaterial);
            }

            // Sliding TarnishedBrass Guillotine Frame (parks left during play, slides center during GuillotineChoice)
            _guillotineRoot = NewGroup("GuillotineFrame", _rigRoot);
            _guillotineRoot.localPosition = GuillotineParkPos;
            _guillotineRoot.localRotation = Quaternion.Euler(0f, 26f, 0f);

            if (InstantiateForgedProp("GuillotineFrame", "GuillotineFrameForged", _guillotineRoot, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddBox("GuideLeft", _guillotineRoot, new Vector3(-0.52f, 1.08f, 0.04f), new Vector3(0.09f, 2.02f, 0.13f), _textures.TarnishedBrassMaterial);
                AddBox("GuideRight", _guillotineRoot, new Vector3(0.52f, 1.08f, 0.04f), new Vector3(0.09f, 2.02f, 0.13f), _textures.TarnishedBrassMaterial);
                AddBox("CrossbarTop", _guillotineRoot, new Vector3(0f, 2.08f, 0.04f), new Vector3(1.18f, 0.14f, 0.18f), _textures.DarkBrassMaterial);
            }

            _guillotineBlade = NewGroup("BladeAssembly", _guillotineRoot);
            _guillotineBlade.localPosition = new Vector3(0f, BladeIdleY, 0f);

            if (InstantiateForgedProp("GuillotineBlade", "GuillotineBladeForged", _guillotineBlade, new Vector3(0f, 0f, 0.04f), Vector3.zero, Vector3.one) == null)
            {
                Mesh bladeMesh = CreateAngledBladeMesh(0.96f, 0.44f, 0.28f, 0.032f);
                AddMeshObject("SteelBlade", _guillotineBlade, new Vector3(0f, 0f, 0.04f), Vector3.zero, bladeMesh, _textures.GuillotineSteelMaterial);
                AddBox("BladeSpine", _guillotineBlade, new Vector3(0f, 0.20f, 0.04f), new Vector3(0.98f, 0.07f, 0.06f), _textures.DarkBrassMaterial);
                for (int r = 0; r < 5; r++)
                {
                    float rx = -0.36f + r * 0.18f;
                    AddCylinder("BladeRivet_" + r, _guillotineBlade, new Vector3(rx, 0.20f, 0f), new Vector3(90f, 0f, 0f), 0.022f, 0.04f, _textures.TarnishedBrassMaterial);
                }
            }
        }

        private void BuildRightApronOilProp()
        {
            Transform vat = NewGroup("CenterInkVat", _rigRoot);
            vat.localPosition = new Vector3(2.36f, 0f, 0.96f);
            if (InstantiateForgedProp("InkVatGauge", "InkVatForged", vat, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddCylinder("InkVatBody", vat, new Vector3(0f, 0.24f, 0f), Vector3.zero, 0.26f, 0.48f, _textures.PittedIronMaterial);
                AddCylinder("InkVatRim", vat, new Vector3(0f, 0.49f, 0f), Vector3.zero, 0.28f, 0.05f, _textures.TarnishedBrassMaterial);
                AddCylinder("InkSurface", vat, new Vector3(0f, 0.485f, 0f), Vector3.zero, 0.23f, 0.02f, _textures.BloodInkMaterial);
                AddCylinder("GaugeStem", vat, new Vector3(-0.20f, 0.65f, 0.05f), Vector3.zero, 0.03f, 0.34f, _textures.DarkBrassMaterial);
                AddCylinder("GaugeDial", vat, new Vector3(-0.20f, 0.84f, 0.05f), new Vector3(90f, 0f, 0f), 0.12f, 0.06f, _textures.TarnishedBrassMaterial);
            }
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
            PrinterHandMeshBuilder.HandMeshSet meshSet = PrinterHandMeshBuilder.BuildHandMeshSet(isLeft);
            if (isLeft) _leftHandMeshSet = meshSet;
            else _rightHandMeshSet = meshSet;

            Transform handRoot = NewGroup(groupName, parent);
            handRoot.localPosition = startPos;
            handRoot.localRotation = Quaternion.Euler(startEuler);
            handRoot.localScale = Vector3.one * 2.45f;

            Material palmMat = isLeft ? _textures.WoodcutLeftPalmMaterial : _textures.WoodcutRightPalmMaterial;
            string sideTag = isLeft ? "L" : "R";

            MeshRenderer sleeveMr = null;
            MeshRenderer cuffMr = null;
            GameObject forgedCuff = InstantiateForgedProp("HandForearmCuff_" + sideTag, "ForearmCuffForged", handRoot, Vector3.zero, Vector3.zero, Vector3.one);
            if (forgedCuff != null)
            {
                sleeveMr = forgedCuff.GetComponentInChildren<MeshRenderer>();
            }
            else
            {
                GameObject sleeveGo = AddMeshGameObject("ForearmSleeve", handRoot, Vector3.zero, Quaternion.identity, meshSet.ForearmSleeveMesh, _textures.CharcoalIronMaterial);
                sleeveMr = sleeveGo.GetComponent<MeshRenderer>();
                SetHandShadowFlags(sleeveMr);

                GameObject cuffGo = AddMeshGameObject("ShirtCuff", handRoot, Vector3.zero, Quaternion.identity, meshSet.ShirtCuffMesh, _textures.AgedNewsprintMaterial);
                cuffMr = cuffGo.GetComponent<MeshRenderer>();
                SetHandShadowFlags(cuffMr);
            }

            MeshRenderer palmMr = null;
            GameObject forgedPalm = InstantiateForgedProp("HandPalm_" + sideTag, "PalmForged", handRoot, Vector3.zero, Vector3.zero, Vector3.one);
            if (forgedPalm != null)
            {
                palmMr = forgedPalm.GetComponentInChildren<MeshRenderer>();
            }
            else
            {
                GameObject palmGo = AddMeshGameObject("Palm", handRoot, Vector3.zero, Quaternion.identity, meshSet.PalmMesh, palmMat);
                palmMr = palmGo.GetComponent<MeshRenderer>();
                SetHandShadowFlags(palmMr);
            }

            float sign = isLeft ? 1f : -1f;
            Vector3[] digitOffsets =
            {
                new Vector3(0.052f * sign, 0.018f, 0.002f),
                new Vector3(0.036f * sign, 0.078f, -0.002f),
                new Vector3(0.012f * sign, 0.085f, -0.003f),
                new Vector3(-0.013f * sign, 0.080f, -0.002f),
                new Vector3(-0.036f * sign, 0.066f, 0.000f)
            };
            float[] digitAnglesZ = { -38f * sign, -6f * sign, 0f, 5f * sign, 13f * sign };
            float[] digitScales = { 1.00f, 0.95f, 1.05f, 0.96f, 0.80f };

            DigitVisual[] digits = new DigitVisual[PressConstants.MaxDigitsPerHand];
            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                bool isThumb = i == 0;
                GameObject digitRootGo = new GameObject("Digit_" + i);
                digitRootGo.transform.SetParent(handRoot, false);
                digitRootGo.transform.localPosition = digitOffsets[i];
                digitRootGo.transform.localRotation = Quaternion.Euler(0f, 0f, digitAnglesZ[i]);
                digitRootGo.transform.localScale = new Vector3(digitScales[i], digitScales[i], digitScales[i]);

                BoxCollider bc = digitRootGo.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, isThumb ? 0.036f : 0.052f, 0f);
                bc.size = new Vector3(0.032f, isThumb ? 0.078f : 0.114f, 0.038f);
                bc.enabled = false;

                InteractableMarker marker = digitRootGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.GuillotineFinger;
                marker.handSide = side;
                marker.digitIndex = i;
                marker.hoverTitle = (isLeft ? "LEFT L" : "RIGHT R") + (i + 1);
                marker.hoverDetail = "CLICK TO SEVER DIGIT";

                GameObject intactGroup = new GameObject("IntactChain");
                intactGroup.transform.SetParent(digitRootGo.transform, false);

                Transform[] pivots;
                MeshRenderer[] renderers;
                float[] curls;

                if (isThumb)
                {
                    pivots = new Transform[2];
                    renderers = new MeshRenderer[2];
                    curls = new[] { 14f, 18f };

                    GameObject tBase = InstantiateForgedProp("ThumbBase", "ThumbBase", intactGroup.transform, Vector3.zero, new Vector3(curls[0], 0f, 0f), Vector3.one);
                    if (tBase == null)
                    {
                        tBase = AddMeshGameObject("ThumbBase", intactGroup.transform, Vector3.zero, Quaternion.Euler(curls[0], 0f, 0f), meshSet.ThumbBaseMesh, _textures.WoodcutFingerIntactMaterial);
                        SetHandShadowFlags(tBase.GetComponent<MeshRenderer>());
                    }
                    pivots[0] = tBase.transform;
                    renderers[0] = tBase.GetComponentInChildren<MeshRenderer>();

                    GameObject tTip = InstantiateForgedProp("ThumbTip", "ThumbTip", tBase.transform, new Vector3(0f, 0.034f, 0f), new Vector3(curls[1], 0f, 0f), Vector3.one);
                    if (tTip == null)
                    {
                        tTip = AddMeshGameObject("ThumbTip", tBase.transform, new Vector3(0f, 0.034f, 0f), Quaternion.Euler(curls[1], 0f, 0f), meshSet.ThumbTipMesh, _textures.WoodcutFingerIntactMaterial);
                        SetHandShadowFlags(tTip.GetComponent<MeshRenderer>());
                    }
                    pivots[1] = tTip.transform;
                    renderers[1] = tTip.GetComponentInChildren<MeshRenderer>();
                }
                else
                {
                    pivots = new Transform[3];
                    renderers = new MeshRenderer[3];
                    curls = new[] { 22f, 26f, 18f };

                    GameObject prox = InstantiateForgedProp("FingerProximal", "ProximalPhalanx", intactGroup.transform, Vector3.zero, new Vector3(curls[0], 0f, 0f), Vector3.one);
                    if (prox == null)
                    {
                        prox = AddMeshGameObject("ProximalPhalanx", intactGroup.transform, Vector3.zero, Quaternion.Euler(curls[0], 0f, 0f), meshSet.ProximalPhalanxMesh, _textures.WoodcutFingerIntactMaterial);
                        SetHandShadowFlags(prox.GetComponent<MeshRenderer>());
                    }
                    pivots[0] = prox.transform;
                    renderers[0] = prox.GetComponentInChildren<MeshRenderer>();

                    GameObject mid = InstantiateForgedProp("FingerMiddle", "MiddlePhalanx", prox.transform, new Vector3(0f, 0.043f, 0f), new Vector3(curls[1], 0f, 0f), Vector3.one);
                    if (mid == null)
                    {
                        mid = AddMeshGameObject("MiddlePhalanx", prox.transform, new Vector3(0f, 0.043f, 0f), Quaternion.Euler(curls[1], 0f, 0f), meshSet.MiddlePhalanxMesh, _textures.WoodcutFingerIntactMaterial);
                        SetHandShadowFlags(mid.GetComponent<MeshRenderer>());
                    }
                    pivots[1] = mid.transform;
                    renderers[1] = mid.GetComponentInChildren<MeshRenderer>();

                    GameObject dist = InstantiateForgedProp("FingerDistal", "DistalPhalanx", mid.transform, new Vector3(0f, 0.030f, 0f), new Vector3(curls[2], 0f, 0f), Vector3.one);
                    if (dist == null)
                    {
                        dist = AddMeshGameObject("DistalPhalanx", mid.transform, new Vector3(0f, 0.030f, 0f), Quaternion.Euler(curls[2], 0f, 0f), meshSet.DistalPhalanxMesh, _textures.WoodcutFingerIntactMaterial);
                        SetHandShadowFlags(dist.GetComponent<MeshRenderer>());
                    }
                    pivots[2] = dist.transform;
                    renderers[2] = dist.GetComponentInChildren<MeshRenderer>();
                }

                GameObject forgedStump = InstantiateForgedProp("DigitGauzeStump", "ForgedStump", digitRootGo.transform, Vector3.zero, Vector3.zero, Vector3.one);
                if (forgedStump != null) forgedStump.SetActive(false);
                GameObject forgedThimble = InstantiateForgedProp("DigitBrassThimble", "ForgedThimble", digitRootGo.transform, Vector3.zero, Vector3.zero, Vector3.one);
                if (forgedThimble != null) forgedThimble.SetActive(false);
                GameObject forgedSplint = InstantiateForgedProp("DigitIronSplint", "ForgedSplint", digitRootGo.transform, Vector3.zero, Vector3.zero, Vector3.one);
                if (forgedSplint != null) forgedSplint.SetActive(false);
                GameObject forgedNib = InstantiateForgedProp("DigitBloodNib", "ForgedNib", digitRootGo.transform, Vector3.zero, Vector3.zero, Vector3.one);
                if (forgedNib != null) forgedNib.SetActive(false);

                GameObject stubOrProstheticGo = AddMeshGameObject(
                    "StubOrProsthetic",
                    digitRootGo.transform,
                    Vector3.zero,
                    Quaternion.identity,
                    meshSet.GauzeStumpMesh,
                    _textures.WoodcutBandagedStubMaterial);
                MeshFilter spFilter = stubOrProstheticGo.GetComponent<MeshFilter>();
                MeshRenderer spRenderer = stubOrProstheticGo.GetComponent<MeshRenderer>();
                SetHandShadowFlags(spRenderer);
                stubOrProstheticGo.SetActive(false);

                RendererMaterialBackup[] backups = (forgedPalm != null)
                    ? CaptureMaterialBackups(digitRootGo.transform)
                    : null;

                digits[i] = new DigitVisual
                {
                    root = digitRootGo.transform,
                    intactGroup = intactGroup,
                    phalanxPivots = pivots,
                    intactRenderers = renderers,
                    stubOrProstheticGo = stubOrProstheticGo,
                    stubOrProstheticFilter = spFilter,
                    stubOrProstheticRenderer = spRenderer,
                    forgedStumpGo = forgedStump,
                    forgedThimbleGo = forgedThimble,
                    forgedSplintGo = forgedSplint,
                    forgedNibGo = forgedNib,
                    allMaterialBackups = backups,
                    collider = bc,
                    marker = marker,
                    woodcutKey = WoodcutPrintArt.HandFingerIntact,
                    status = DigitStatus.Intact,
                    prosthetic = ProstheticKind.None,
                    isThumb = isThumb,
                    currentCurls = curls
                };
            }

            return new HandVisual
            {
                root = handRoot,
                currentPos = startPos,
                currentRot = Quaternion.Euler(startEuler),
                sleeveRenderer = sleeveMr,
                cuffRenderer = cuffMr,
                palmRenderer = palmMr,
                digits = digits
            };
        }

        private static void SetHandShadowFlags(MeshRenderer mr)
        {
            if (mr == null) return;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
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
                new Vector3(1.66f, 0.92f, -0.18f),
                DeadpressPalette.LampHot,
                5.4f,
                2.5f);
            AddPointLight(
                "MoldShelfRimBackLight",
                _leftStationRoot,
                new Vector3(1.66f, 1.06f, 0.62f),
                DeadpressPalette.TungstenAmber,
                3.8f,
                2.4f);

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
            pot.localRotation = Quaternion.Euler(0f, -34f, 0f);
            if (InstantiateForgedProp("MoltenCruciblePot", "CruciblePotForged", pot, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                for (int i = 0; i < 3; i++)
                {
                    float ang = (i * 120f + 25f) * Mathf.Deg2Rad;
                    AddBox("Foot_" + i, pot, new Vector3(Mathf.Cos(ang) * 0.28f, 0.08f, Mathf.Sin(ang) * 0.28f), new Vector3(0.10f, 0.16f, 0.10f), _textures.CharcoalIronMaterial);
                }
                AddMeshObject("CauldronBody", pot, new Vector3(0f, 0.36f, 0f), Vector3.zero, CreateFrustumMesh(0.42f, 0.30f, 0.52f, 18, true), _textures.PittedIronMaterial);
                AddMeshObject("CauldronRim", pot, new Vector3(0f, 0.62f, 0f), Vector3.zero, CreateFrustumMesh(0.44f, 0.44f, 0.07f, 18, false), _textures.TarnishedBrassMaterial);
                AddCylinder("LadleHandle", pot, new Vector3(0.28f, 0.76f, -0.05f), new Vector3(0f, 0f, -50f), 0.028f, 0.72f, _textures.CharcoalIronMaterial);
            }
            AddMeshObject("MoltenSurface", pot, new Vector3(0f, 0.61f, 0f), Vector3.zero, CreateCylinderMesh(0.39f, 0.025f, 18), _moltenInstanceMat);
            AddFramedWorldLabel("CrucibleTitle", _leftStationRoot, new Vector3(-1.80f, 1.48f, 0.46f), Vector3.zero, new Vector2(1.06f, 0.22f), "MOLTEN CRUCIBLE", 0.88f, DeadpressPalette.LampHot, 0.016f);

            // 5 Brass Drum Grafting Sockets (DRUM I..V) + 2/2 Etch buttons + Column Blessing selectors
            AddBox("SocketRail", _leftStationRoot, new Vector3(-0.30f, 1.30f, 0.74f), new Vector3(2.24f, 0.36f, 0.14f), _textures.CharcoalIronMaterial);
            _drumSockets = new DrumSocketVisual[PressConstants.Cols];
            _dualGraftButtons = new DualGraftButtonVisual[PressConstants.Cols];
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

                if (InstantiateForgedProp("DrumColletSocket", "ColletForged", sockGo.transform, Vector3.zero, Vector3.zero, Vector3.one) == null)
                {
                    AddCylinder("SocketBezel", sockGo.transform, Vector3.zero, new Vector3(90f, 0f, 0f), 0.12f, 0.06f, _textures.TarnishedBrassMaterial);
                }
                MeshRenderer pip = AddDomedIndicatorLens("SocketPip", sockGo.transform, new Vector3(0f, 0.13f, -0.055f), new Vector3(-90f, 0f, 0f), 0.78f, _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "SocketLabel",
                    sockGo.transform,
                    new Vector3(0f, -0.22f, -0.072f),
                    Vector3.zero,
                    new Vector2(0.41f, 0.22f),
                    "DRUM " + RomanCols[col] + "\n<color=" + HexAgedNewsprint + ">0 G | 0 2/2</color>",
                    0.50f,
                    DeadpressPalette.LampHot,
                    0.007f);

                _drumSockets[col] = new DrumSocketVisual { rimPip = pip, label = lbl, marker = marker };

                // Compact 2/2 Dual-Etch trigger plaque right beneath each drum socket
                GameObject dualGo = new GameObject("DualGraftTarget_" + col);
                dualGo.transform.SetParent(_leftStationRoot, false);
                dualGo.transform.localPosition = new Vector3(sx, 0.94f, 0.56f);

                BoxCollider dbc = dualGo.AddComponent<BoxCollider>();
                dbc.size = new Vector3(0.36f, 0.14f, 0.14f);
                InteractableMarker dMarker = dualGo.AddComponent<InteractableMarker>();
                dMarker.kind = InteractableKind.DualGraftTarget;
                dMarker.columnIndex = col;

                MeshRenderer dPip = AddDomedIndicatorLens("DualPip", dualGo.transform, new Vector3(-0.12f, 0f, -0.025f), new Vector3(-90f, 0f, 0f), 0.42f, _pipOffMat);
                TextMeshPro dLbl = AddFramedWorldLabel(
                    "DualLabel",
                    dualGo.transform,
                    new Vector3(0.02f, 0f, -0.022f),
                    Vector3.zero,
                    new Vector2(0.30f, 0.10f),
                    "2/2 ETCH",
                    0.32f,
                    DeadpressPalette.AgedNewsprint,
                    0.006f);
                _dualGraftButtons[col] = new DualGraftButtonVisual { statusPip = dPip, label = dLbl, marker = dMarker };
            }

            // 2 Column Blessing Selector plaques beside the Socket Rail
            _blessingButtons = new ColumnBlessingButtonVisual[2];
            ColumnBlessingKind[] blessKinds = { ColumnBlessingKind.BaseValuePlusOne, ColumnBlessingKind.HoldHeatMinusFour };
            string[] blessLabels = { "+1 GLYPH\nVAL", "-4% HOLD\nHEAT" };
            for (int b = 0; b < 2; b++)
            {
                float bx = 1.24f + b * 0.56f;
                GameObject bGo = new GameObject("ColumnBlessing_" + blessKinds[b]);
                bGo.transform.SetParent(_leftStationRoot, false);
                bGo.transform.localPosition = new Vector3(bx, 1.32f, 0.62f);

                BoxCollider bbc = bGo.AddComponent<BoxCollider>();
                bbc.size = new Vector3(0.50f, 0.28f, 0.16f);
                InteractableMarker bm = bGo.AddComponent<InteractableMarker>();
                bm.kind = InteractableKind.ColumnBlessingButton;
                bm.blessingKind = blessKinds[b];

                MeshRenderer bPip = AddDomedIndicatorLens("BlessPip", bGo.transform, new Vector3(0f, 0.12f, -0.03f), new Vector3(-90f, 0f, 0f), 0.62f, _pipOffMat);
                TextMeshPro bLbl = AddFramedWorldLabel(
                    "BlessLabel",
                    bGo.transform,
                    new Vector3(0f, -0.02f, -0.025f),
                    Vector3.zero,
                    new Vector2(0.46f, 0.19f),
                    blessLabels[b],
                    0.38f,
                    DeadpressPalette.AgedNewsprint,
                    0.008f);
                _blessingButtons[b] = new ColumnBlessingButtonVisual { kind = blessKinds[b], statusPip = bPip, label = bLbl, marker = bm };
            }

            // Metallurgy Bar: Matrix File & 3 Drum Cell Tempers (Wet-Proof, Gilded Foil, Acid-Etch)
            // Centered in the clean window between TopLeftStatus and TopRightStatus HUD panels.
            Transform metBar = NewGroup("MetallurgyBar", _leftStationRoot);
            metBar.localPosition = new Vector3(0.08f, 1.66f, 0.72f);
            AddBox("MetallurgyRail", metBar, new Vector3(0f, 0f, 0.04f), new Vector3(2.04f, 0.28f, 0.10f), _textures.CharcoalIronMaterial);

            GameObject fileGo = new GameObject("CrucibleMatrixFile");
            fileGo.transform.SetParent(metBar, false);
            fileGo.transform.localPosition = new Vector3(-0.72f, 0f, -0.05f);
            BoxCollider fbc = fileGo.AddComponent<BoxCollider>();
            fbc.size = new Vector3(0.45f, 0.24f, 0.16f);
            _matrixFileMarker = fileGo.AddComponent<InteractableMarker>();
            _matrixFileMarker.kind = InteractableKind.CrucibleMatrixFile;
            _matrixFilePip = AddDomedIndicatorLens("FilePip", fileGo.transform, new Vector3(-0.16f, 0f, -0.025f), new Vector3(-90f, 0f, 0f), 0.42f, _pipOffMat);
            _matrixFileLabel = AddFramedWorldLabel("FileLabel", fileGo.transform, new Vector3(0.02f, 0f, -0.02f), Vector3.zero, new Vector2(0.38f, 0.18f), "FILE DI\n0/3", 0.32f, DeadpressPalette.AgedNewsprint, 0.006f);

            DrumCellTemperKind[] tKinds = { DrumCellTemperKind.WetProof, DrumCellTemperKind.GildedFoil, DrumCellTemperKind.AcidEtch };
            string[] tNames = { "WET-PRF\n1 ST", "GILDED\n1 ST", "ACID 1.8\n1 ST" };
            _temperPips = new MeshRenderer[3];
            _temperLabels = new TextMeshPro[3];
            _temperMarkers = new InteractableMarker[3];
            for (int t = 0; t < 3; t++)
            {
                GameObject tGo = new GameObject("CrucibleTemper_" + tKinds[t]);
                tGo.transform.SetParent(metBar, false);
                tGo.transform.localPosition = new Vector3(-0.24f + t * 0.48f, 0f, -0.05f);
                BoxCollider tbc = tGo.AddComponent<BoxCollider>();
                tbc.size = new Vector3(0.45f, 0.24f, 0.16f);
                InteractableMarker tm = tGo.AddComponent<InteractableMarker>();
                tm.kind = InteractableKind.CrucibleTemperButton;
                tm.temperKind = tKinds[t];
                _temperMarkers[t] = tm;
                _temperPips[t] = AddDomedIndicatorLens("TemperPip", tGo.transform, new Vector3(-0.16f, 0f, -0.025f), new Vector3(-90f, 0f, 0f), 0.42f, _pipOffMat);
                _temperLabels[t] = AddFramedWorldLabel("TemperLabel", tGo.transform, new Vector3(0.02f, 0f, -0.02f), Vector3.zero, new Vector2(0.38f, 0.18f), tNames[t], 0.30f, DeadpressPalette.AgedNewsprint, 0.006f);
            }

            // Slanted oak Die Rack holding up to 6 unassigned dies (wider spacing for crisp non-splitting labels)
            AddBox("DieRackBoard", _leftStationRoot, new Vector3(-0.30f, 0.48f, 0.30f), new Vector3(2.26f, 0.48f, 0.14f), _textures.StainedOakMaterial);
            AddBox("DieRackTrim", _leftStationRoot, new Vector3(-0.30f, 0.24f, 0.22f), new Vector3(2.28f, 0.05f, 0.16f), _textures.TarnishedBrassMaterial);
            AddFramedWorldLabel("DieRackTitle", _leftStationRoot, new Vector3(-0.30f, 0.80f, 0.44f), Vector3.zero, new Vector2(1.46f, 0.16f), "UNASSIGNED DIE RACK", 0.62f, DeadpressPalette.LampHot, 0.012f);

            _rackDies = new UnassignedDieVisual[MaxUnassignedDieRackSlots];
            Mesh faceQuad = CreateQuadMesh(0.24f, 0.24f);
            for (int i = 0; i < MaxUnassignedDieRackSlots; i++)
            {
                float dx = -1.20f + i * 0.36f;
                GameObject dieGo = new GameObject("UnassignedDieSlot_" + i);
                dieGo.transform.SetParent(_leftStationRoot, false);
                dieGo.transform.localPosition = new Vector3(dx, 0.48f, 0.18f);

                BoxCollider bc = dieGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.30f, 0.36f, 0.18f);
                InteractableMarker marker = dieGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.UnassignedDie;
                marker.slotIndex = i;

                AddBox("DieSlugBlock", dieGo.transform, Vector3.zero, new Vector3(0.24f, 0.24f, 0.10f), _textures.DarkBrassMaterial);
                GameObject faceGo = AddMeshGameObject("DieFaceplate", dieGo.transform, new Vector3(0f, 0f, -0.055f), Quaternion.identity, faceQuad, _textures.GetTypeDieFaceplateMaterial(WoodcutPrintArt.ArchetypePressure));
                MeshRenderer pip = AddDomedIndicatorLens("DieSelectPip", dieGo.transform, new Vector3(0f, 0.145f, -0.06f), new Vector3(-90f, 0f, 0f), 0.62f, _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "DieLabel",
                    dieGo.transform,
                    new Vector3(0f, -0.24f, -0.09f),
                    Vector3.zero,
                    new Vector2(0.34f, 0.23f),
                    "DIE",
                    0.44f,
                    DeadpressPalette.AgedNewsprint,
                    0.006f);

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

                string moldPrefabKey = kind == ProstheticKind.BloodNib ? "MoldStandBloodNib"
                    : (kind == ProstheticKind.IronKnuckleSplint ? "MoldStandIronSplint" : "MoldStandBrassThimble");
                if (InstantiateForgedProp(moldPrefabKey, "MoldForged", moldGo.transform, new Vector3(0f, -0.13f, 0f), Vector3.zero, Vector3.one) == null)
                {
                    Material bodyMat = kind == ProstheticKind.BloodNib ? _textures.BloodInkMaterial
                        : (kind == ProstheticKind.IronKnuckleSplint ? _textures.PittedIronMaterial : _textures.TarnishedBrassMaterial);
                    AddBox("MoldBase", moldGo.transform, new Vector3(0f, -0.09f, 0f), new Vector3(0.24f, 0.08f, 0.20f), _textures.DarkBrassMaterial);
                    AddCylinder("MoldForm", moldGo.transform, new Vector3(0f, 0.05f, 0f), Vector3.zero, 0.085f, 0.22f, bodyMat);
                }
                MeshRenderer pip = AddDomedIndicatorLens("MoldPip", moldGo.transform, new Vector3(0f, 0.19f, -0.04f), new Vector3(-90f, 0f, 0f), 0.72f, _pipOffMat);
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
                    MeshRenderer pip = AddDomedIndicatorLens("StumpPip", stGo.transform, new Vector3(0f, 0.025f, -0.015f), Vector3.zero, 0.68f, _pipOffMat);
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
            slipRoot.localPosition = new Vector3(-1.54f, 1.00f, 0.70f);
            slipRoot.localRotation = Quaternion.Euler(0f, 0f, -3.5f);
            AddMeshGameObject("DecreePaperQuad", slipRoot, Vector3.zero, Quaternion.identity, CreateQuadMesh(0.96f, 1.24f), _textures.DecreeOrderSlipMaterial);
            AddBox("DecreeRedHeader", slipRoot, new Vector3(0f, 0.44f, -0.015f), new Vector3(0.84f, 0.14f, 0.015f), _textures.CensorRedMaterial);
            AddCylinder("DecreeThumbtack", slipRoot, new Vector3(0f, 0.56f, -0.03f), new Vector3(90f, 0f, 0f), 0.045f, 0.03f, _textures.TarnishedBrassMaterial);

            AddWorldLabel("DecreeStampTag", slipRoot, new Vector3(0f, 0.44f, -0.035f), Vector3.zero, new Vector2(0.82f, 0.12f), "CENSOR DECREE", 0.66f, DeadpressPalette.AgedNewsprint, false);
            _decreeHeaderLabel = AddWorldLabel("DecreeTitleText", slipRoot, new Vector3(0f, 0.25f, -0.025f), Vector3.zero, new Vector2(0.86f, 0.20f), "DECREE PENDING", 0.62f, DeadpressPalette.BunkerVoid, true);
            _decreeBodyLabel = AddWorldLabel("DecreeBodyText", slipRoot, new Vector3(-0.06f, 0.00f, -0.025f), Vector3.zero, new Vector2(0.74f, 0.34f), "OPEN RUN TO RECEIVE BUREAU ORDER.", 0.38f, DeadpressPalette.BunkerVoid, true);

            BoxCollider slipCol = slipRoot.gameObject.AddComponent<BoxCollider>();
            slipCol.size = new Vector3(0.98f, 1.26f, 0.14f);
            _decreeMarker = slipRoot.gameObject.AddComponent<InteractableMarker>();
            _decreeMarker.kind = InteractableKind.DecreeSlip;
            _decreeMarker.hoverTitle = "CENSOR DECREE";
            _decreeMarker.hoverDetail = "ACTIVE EDITION BUREAU RULE";

            // Pinned Sub-Desk Wire Directive Slip centered above Stamp Requisition (clear of top HUD panels)
            Transform wireRoot = NewGroup("SubDeskWireSlip", _rightStationRoot);
            wireRoot.localPosition = new Vector3(0.16f, 1.84f, 0.66f);
            wireRoot.localRotation = Quaternion.identity;
            AddBox("WireBackplate", wireRoot, Vector3.zero, new Vector3(1.88f, 0.40f, 0.03f), _textures.CharcoalIronMaterial);
            AddBox("WireTrim", wireRoot, new Vector3(0f, 0.185f, -0.015f), new Vector3(1.86f, 0.035f, 0.02f), _textures.TarnishedBrassMaterial);
            _wireSlipTitleLabel = AddWorldLabel("WireTitleText", wireRoot, new Vector3(0f, 0.105f, -0.025f), Vector3.zero, new Vector2(1.78f, 0.12f), "SUB-DESK WIRE", 0.42f, DeadpressPalette.LampHot, false);
            _wireSlipBodyLabel = AddWorldLabel("WireBodyText", wireRoot, new Vector3(0f, -0.06f, -0.025f), Vector3.zero, new Vector2(1.78f, 0.22f), "B: CLEAN HIT\nU: DEFIANCE", 0.30f, DeadpressPalette.AgedNewsprint, false);
            BoxCollider wbc = wireRoot.gameObject.AddComponent<BoxCollider>();
            wbc.size = new Vector3(1.90f, 0.42f, 0.14f);
            _wireSlipMarker = wireRoot.gameObject.AddComponent<InteractableMarker>();
            _wireSlipMarker.kind = InteractableKind.SubDeskWireSlip;
            _wireSlipMarker.hoverTitle = "SUB-DESK WIRE DIRECTIVES";
            _wireSlipMarker.hoverDetail = "AUTO-CLAIMS ON MATCHING PULL";

            // Dumbwaiter Chute + Requisition Shelf holding 5 Stamp Canisters
            AddBox("DumbwaiterFrame", _rightStationRoot, new Vector3(0.16f, 1.02f, 0.78f), new Vector3(2.26f, 1.12f, 0.24f), _textures.CharcoalIronMaterial);
            AddBox("DumbwaiterShelf", _rightStationRoot, new Vector3(0.16f, 0.68f, 0.34f), new Vector3(2.26f, 0.08f, 0.56f), _textures.StainedOakMaterial);
            AddBox("DumbwaiterBrassBar", _rightStationRoot, new Vector3(0.16f, 1.56f, 0.64f), new Vector3(2.30f, 0.08f, 0.08f), _textures.TarnishedBrassMaterial);
            MeshRenderer shelfHeaderPlaque;
            TextMeshPro shelfHeaderTmp = AddFramedWorldLabelWithFrame("ShelfHeader", _rightStationRoot, new Vector3(0.16f, 1.44f, 0.62f), Vector3.zero, new Vector2(1.98f, 0.22f), "STAMP REQUISITION", 0.78f, DeadpressPalette.LampHot, 0.014f, out shelfHeaderPlaque);
            _shelfHeaderLabelGo = shelfHeaderTmp != null ? shelfHeaderTmp.gameObject : null;
            _shelfHeaderPlaqueGo = shelfHeaderPlaque != null ? shelfHeaderPlaque.gameObject : null;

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

                MeshRenderer valve = null;
                if (InstantiateForgedProp("PneumaticCanister", "CanisterForged", upGo.transform, new Vector3(0f, -0.17f, 0f), Vector3.zero, Vector3.one) == null)
                {
                    AddCylinder("CanisterBody", upGo.transform, new Vector3(0f, -0.02f, 0f), Vector3.zero, 0.11f, 0.30f, _textures.PittedIronMaterial);
                    valve = AddCylinder("CanisterValve", upGo.transform, new Vector3(0f, 0.16f, 0f), Vector3.zero, 0.13f, 0.05f, _textures.TarnishedBrassMaterial);
                }
                MeshRenderer pip = AddDomedIndicatorLens("CanisterPip", upGo.transform, new Vector3(0f, 0.25f, -0.10f), new Vector3(-90f, 0f, 0f), 0.72f, _pipOffMat);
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

            // 4 Rolled Type-Die Brass Slugs on recessed front tray
            AddBox("TypeDieTray", _rightStationRoot, new Vector3(0.24f, 0.04f, -0.34f), new Vector3(2.44f, 0.08f, 0.56f), _textures.CharcoalIronMaterial);
            AddFramedWorldLabel("TypeDieTrayTitle", _rightStationRoot, new Vector3(0.24f, 0.46f, -0.06f), Vector3.zero, new Vector2(1.94f, 0.18f), "ROLLED TYPE-DIE SLUGS", 0.64f, DeadpressPalette.LampHot, 0.012f);

            _shopTypeDies = new ShopTypeDieVisual[ShopTypeDieCount];
            Mesh dieFaceMesh = CreateQuadMesh(0.26f, 0.26f);
            for (int i = 0; i < ShopTypeDieCount; i++)
            {
                float tx = -0.60f + i * 0.56f;
                GameObject tdGo = new GameObject("ShopTypeDie_" + i);
                tdGo.transform.SetParent(_rightStationRoot, false);
                tdGo.transform.localPosition = new Vector3(tx, 0.26f, -0.34f);

                BoxCollider bc = tdGo.AddComponent<BoxCollider>();
                bc.size = new Vector3(0.48f, 0.42f, 0.34f);
                InteractableMarker marker = tdGo.AddComponent<InteractableMarker>();
                marker.kind = InteractableKind.ShopTypeDie;
                marker.slotIndex = i;

                AddBox("SlugBody", tdGo.transform, Vector3.zero, new Vector3(0.28f, 0.26f, 0.14f), _textures.DarkBrassMaterial);
                GameObject face = AddMeshGameObject("SlugFace", tdGo.transform, new Vector3(0f, 0f, -0.075f), Quaternion.identity, dieFaceMesh, _textures.GetTypeDieFaceplateMaterial(WoodcutPrintArt.ArchetypePressure));
                MeshRenderer pip = AddDomedIndicatorLens("SlugPip", tdGo.transform, new Vector3(0f, 0.17f, -0.07f), new Vector3(-90f, 0f, 0f), 0.72f, _pipOffMat);
                TextMeshPro lbl = AddFramedWorldLabel(
                    "SlugLabel",
                    tdGo.transform,
                    new Vector3(0f, -0.15f, -0.18f),
                    new Vector3(-8f, 0f, 0f),
                    new Vector2(0.51f, 0.20f),
                    "TYPE-DIE\n2 ST",
                    0.42f,
                    DeadpressPalette.AgedNewsprint,
                    0.010f);

                _shopTypeDies[i] = new ShopTypeDieVisual
                {
                    root = tdGo,
                    faceRenderer = face.GetComponent<MeshRenderer>(),
                    statusPip = pip,
                    label = lbl,
                    marker = marker
                };
            }

            // 4 Sundry Requisition Slots on oak tray beneath Decree slip
            AddBox("SundryShopTray", _rightStationRoot, new Vector3(-1.54f, 0.04f, -0.34f), new Vector3(1.38f, 0.08f, 0.56f), _textures.StainedOakMaterial);
            AddFramedWorldLabel("SundryShopTitle", _rightStationRoot, new Vector3(-1.54f, 0.44f, -0.08f), Vector3.zero, new Vector2(1.16f, 0.15f), "SUNDRIES (TRAY)", 0.44f, DeadpressPalette.LampHot, 0.009f);

            _shopSundries = new ShopSundryVisual[ShopSundryCount];
            Mesh shopSundryFallback = null;
            _sundryPropMeshes.TryGetValue(WoodcutPrintArt.SundryKeroseneFlask, out shopSundryFallback);
            for (int i = 0; i < ShopSundryCount; i++)
            {
                float sx = -2.02f + i * 0.32f;
                GameObject sGo = new GameObject("ShopSundry_" + i);
                sGo.transform.SetParent(_rightStationRoot, false);
                sGo.transform.localPosition = new Vector3(sx, 0.08f, -0.34f);

                BoxCollider sbc = sGo.AddComponent<BoxCollider>();
                sbc.center = new Vector3(0f, 0.12f, 0f);
                sbc.size = new Vector3(0.32f, 0.34f, 0.36f);
                InteractableMarker sm = sGo.AddComponent<InteractableMarker>();
                sm.kind = InteractableKind.ShopSundry;
                sm.slotIndex = i;

                AddCylinder("SundryPedestal", sGo.transform, new Vector3(0f, 0.015f, 0f), Vector3.zero, 0.11f, 0.03f, _textures.DarkBrassMaterial);
                GameObject propGo = new GameObject("SundryPropMesh");
                propGo.transform.SetParent(sGo.transform, false);
                propGo.transform.localPosition = new Vector3(0f, 0.03f, 0.02f);
                propGo.transform.localScale = Vector3.one * 1.45f;
                Dictionary<string, GameObject> forgedShopSundries = PreinstantiateForgedSundries(propGo.transform);
                MeshFilter pmf = propGo.AddComponent<MeshFilter>();
                pmf.sharedMesh = shopSundryFallback;
                MeshRenderer pmr = propGo.AddComponent<MeshRenderer>();
                pmr.sharedMaterial = _textures.GetSundryMaterial(WoodcutPrintArt.SundryKeroseneFlask);
                pmr.enabled = forgedShopSundries == null || forgedShopSundries.Count == 0;

                MeshRenderer sPip = AddDomedIndicatorLens("ShopSundryPip", sGo.transform, new Vector3(0f, 0.03f, -0.145f), Vector3.zero, 0.50f, _pipOffMat);
                TextMeshPro sLbl = AddFramedWorldLabel(
                    "ShopSundryLabel",
                    sGo.transform,
                    new Vector3(0f, 0.09f, -0.24f),
                    new Vector3(-14f, 0f, 0f),
                    new Vector2(0.31f, 0.15f),
                    "ITEM\n1 ST",
                    0.34f,
                    DeadpressPalette.AgedNewsprint,
                    0.007f);

                _shopSundries[i] = new ShopSundryVisual
                {
                    root = sGo,
                    propAnchor = propGo.transform,
                    propFilter = pmf,
                    propRenderer = pmr,
                    forgedPrefabs = forgedShopSundries,
                    statusPip = sPip,
                    label = sLbl,
                    marker = sm
                };
            }

            // Drop-Down 3-Lane Brass Pneumatic Dispatch Manifold (shown only when DispatchBoard active)
            _activeLabelBucket = _dispatchWorldLabels;
            _dispatchManifoldRoot = NewGroup("PneumaticDispatchManifold", _rightStationRoot);
            _dispatchManifoldRoot.localPosition = new Vector3(0.22f, 1.38f, 0.12f);
            AddPointLight("DispatchManifoldFillLight", _dispatchManifoldRoot, new Vector3(0f, -0.04f, -0.90f), DeadpressPalette.TungstenAmber, 3.8f, 3.6f);
            AddBox("ManifoldHeaderBeam", _dispatchManifoldRoot, new Vector3(0f, 0.22f, 0.04f), new Vector3(2.36f, 0.11f, 0.14f), _textures.TarnishedBrassMaterial);
            AddFramedWorldLabel("ManifoldTitle", _dispatchManifoldRoot, new Vector3(0f, 0.22f, -0.048f), Vector3.zero, new Vector2(1.44f, 0.13f), "PNEUMATIC DISPATCH MANIFOLD", 0.42f, DeadpressPalette.LampHot, 0.010f);

            _dispatchLanes = new DispatchLaneVisual[DispatchLaneCount];
            for (int i = 0; i < DispatchLaneCount; i++)
            {
                float lx = -0.76f + i * 0.76f;
                Vector3 restPos = new Vector3(lx, 0.02f, 0.04f);
                Vector3 dropPos = new Vector3(lx, -0.10f, -0.12f);

                GameObject laneGo = new GameObject("DispatchLane_" + i);
                laneGo.transform.SetParent(_dispatchManifoldRoot, false);
                laneGo.transform.localPosition = restPos;

                BoxCollider lbc = laneGo.AddComponent<BoxCollider>();
                lbc.size = new Vector3(0.72f, 0.48f, 0.18f);
                InteractableMarker lm = laneGo.AddComponent<InteractableMarker>();
                lm.kind = InteractableKind.DispatchLane;
                lm.slotIndex = i;

                MeshRenderer panel = AddBox("LaneDoor", laneGo.transform, Vector3.zero, new Vector3(0.70f, 0.46f, 0.08f), _textures.CharcoalIronMaterial);
                AddBox("LaneFrameTop", laneGo.transform, new Vector3(0f, 0.235f, -0.01f), new Vector3(0.73f, 0.026f, 0.10f), _textures.TarnishedBrassMaterial);
                AddBox("LaneFrameBot", laneGo.transform, new Vector3(0f, -0.235f, -0.01f), new Vector3(0.73f, 0.026f, 0.10f), _textures.TarnishedBrassMaterial);
                AddBox("LaneFrameL", laneGo.transform, new Vector3(-0.355f, 0f, -0.01f), new Vector3(0.026f, 0.49f, 0.10f), _textures.TarnishedBrassMaterial);
                AddBox("LaneFrameR", laneGo.transform, new Vector3(0.355f, 0f, -0.01f), new Vector3(0.026f, 0.49f, 0.10f), _textures.TarnishedBrassMaterial);
                MeshRenderer lPip = AddDomedIndicatorLens("LanePip", laneGo.transform, new Vector3(0f, 0.185f, -0.052f), new Vector3(-90f, 0f, 0f), 0.78f, _pipOffMat);
                TextMeshPro lLbl = AddWorldLabel(
                    "LaneLabel",
                    laneGo.transform,
                    new Vector3(0f, -0.025f, -0.052f),
                    Vector3.zero,
                    new Vector2(0.66f, 0.36f),
                    string.Empty,
                    0.40f,
                    DeadpressPalette.LampHot,
                    false);

                _dispatchLanes[i] = new DispatchLaneVisual
                {
                    root = laneGo,
                    doorPanel = panel,
                    statusPip = lPip,
                    label = lLbl,
                    marker = lm,
                    restLocalPos = restPos,
                    dropLocalPos = dropPos
                };
            }
            _dispatchManifoldRoot.gameObject.SetActive(false);
            _activeLabelBucket = _rightWorldLabels;

            // Next Edition Dispatch Bell/Lever
            Transform bellRoot = NewGroup("AdvanceEditionBell", _rightStationRoot);
            bellRoot.localPosition = new Vector3(1.56f, 0f, -0.08f);
            _advanceBellPivot = NewGroup("BellLeverPivot", bellRoot);
            _advanceBellPivot.localPosition = new Vector3(0f, 0f, 0f);
            if (InstantiateForgedProp("DispatchCallBell", "CallBellForged", _advanceBellPivot, Vector3.zero, Vector3.zero, Vector3.one) == null)
            {
                AddBox("BellBase", bellRoot, new Vector3(0f, 0.18f, 0f), new Vector3(0.46f, 0.36f, 0.42f), _textures.CharcoalIronMaterial);
                _advanceBellPivot.localPosition = new Vector3(0f, 0.38f, 0f);
                AddCylinder("BellDome", _advanceBellPivot, new Vector3(0f, 0.16f, 0f), Vector3.zero, 0.16f, 0.24f, _textures.TarnishedBrassMaterial);
                AddCylinder("BellRod", _advanceBellPivot, new Vector3(0f, 0.42f, 0f), Vector3.zero, 0.035f, 0.36f, _textures.PittedIronMaterial);
                _advanceBeaconPip = AddBox("BellBeacon", _advanceBellPivot, new Vector3(0f, 0.62f, 0f), new Vector3(0.16f, 0.10f, 0.16f), _pipOffMat);
            }
            else
            {
                _advanceBeaconPip = AddBox("BellBeacon", _advanceBellPivot, new Vector3(0f, 0.90f, 0f), new Vector3(0.14f, 0.08f, 0.14f), _pipOffMat);
            }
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

        private void BuildRearBreakerStation()
        {
            _rearStationRoot = NewGroup("RearBreakerPanelStation", _rigRoot);
            _rearStationRoot.position = RearStationOrigin;
            _rearStationRoot.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Overhead amber bulkhead cage lamp
            _breakerStationSpot = AddSpotLight(
                "BreakerStationSpot",
                _rearStationRoot,
                new Vector3(0f, 2.75f, -1.65f),
                new Vector3(0f, 1.25f, 0.15f),
                Color.Lerp(DeadpressPalette.TungstenAmber, DeadpressPalette.LampHot, 0.35f),
                24f,
                7.5f,
                84f,
                46f,
                false);
            _breakerOverrideLight = AddPointLight(
                "BreakerOverrideGlow",
                _rearStationRoot,
                new Vector3(1.36f, 1.56f, -0.45f),
                DeadpressPalette.CensorRed,
                0.6f,
                3.2f);

            // Heavy cast-iron rear bulkhead wall & utility shelf
            AddBox("BreakerBulkheadWall", _rearStationRoot, new Vector3(0f, 1.95f, 0.35f), new Vector3(6.2f, 4.6f, 0.32f), _textures.PittedIronMaterial);
            AddBox("BreakerWallRibL", _rearStationRoot, new Vector3(-2.3f, 1.95f, 0.18f), new Vector3(0.24f, 4.6f, 0.24f), _textures.CharcoalIronMaterial);
            AddBox("BreakerWallRibR", _rearStationRoot, new Vector3(2.3f, 1.95f, 0.18f), new Vector3(0.24f, 4.6f, 0.24f), _textures.CharcoalIronMaterial);
            AddBox("BreakerUtilityShelf", _rearStationRoot, new Vector3(0f, 0.28f, -0.25f), new Vector3(4.8f, 0.14f, 0.90f), _textures.StainedOakMaterial);
            AddBox("BreakerPanelCabinet", _rearStationRoot, new Vector3(0f, 1.48f, 0.12f), new Vector3(3.96f, 1.24f, 0.24f), _textures.CharcoalIronMaterial);
            AddBox("BreakerCabinetFrameTop", _rearStationRoot, new Vector3(0f, 2.12f, 0.04f), new Vector3(4.06f, 0.08f, 0.30f), _textures.TarnishedBrassMaterial);
            AddBox("BreakerCabinetFrameBot", _rearStationRoot, new Vector3(0f, 0.84f, 0.04f), new Vector3(4.06f, 0.08f, 0.30f), _textures.TarnishedBrassMaterial);

            // Cage lamp fixture & Station 4 Press crest medallion
            if (InstantiateForgedProp("BulkheadCageLamp", "BulkheadLampForged", _rearStationRoot, new Vector3(0f, 2.52f, -0.05f), Vector3.zero, Vector3.one) == null)
            {
                AddCylinder("BulkheadCageBase", _rearStationRoot, new Vector3(0f, 2.52f, -0.05f), new Vector3(90f, 0f, 0f), 0.22f, 0.14f, _textures.DarkBrassMaterial);
                AddCylinder("BulkheadCageBulb", _rearStationRoot, new Vector3(0f, 2.52f, -0.14f), new Vector3(90f, 0f, 0f), 0.11f, 0.14f, _bulbEmissiveMat);
            }
            InstantiateForgedProp("PressCrestMedallion", "BulkheadCrestMedallion", _rearStationRoot, new Vector3(-1.76f, 1.48f, -0.01f), Vector3.zero, Vector3.one * 0.92f);

            _breakerStatusLabel = AddFramedWorldLabel(
                "BreakerStatusStrip",
                _rearStationRoot,
                new Vector3(0f, 2.08f, -0.06f),
                Vector3.zero,
                new Vector2(1.84f, 0.22f),
                "FUSES: 0/3 FOUND | 0/3 SEATED",
                0.38f,
                DeadpressPalette.LampHot,
                0.012f);

            // 3 Archive Fuse Sockets
            _breakerFuses = new BreakerFuseVisual[PressConstants.TotalFusesForEscape];
            for (int i = 0; i < PressConstants.TotalFusesForEscape; i++)
            {
                float fx = -1.18f + i * 0.78f;
                GameObject fGo = new GameObject("BreakerFuseSocket_" + i);
                fGo.transform.SetParent(_rearStationRoot, false);
                fGo.transform.localPosition = new Vector3(fx, 1.48f, -0.02f);

                BoxCollider fbc = fGo.AddComponent<BoxCollider>();
                fbc.size = new Vector3(0.56f, 0.72f, 0.26f);
                InteractableMarker fm = fGo.AddComponent<InteractableMarker>();
                fm.kind = InteractableKind.BreakerFuseSocket;
                fm.fuseSlotIndex = i;

                if (InstantiateForgedProp("FuseCradleSocket", "FuseCradleForged", fGo.transform, new Vector3(0f, 0.02f, -0.02f), Vector3.zero, Vector3.one * 0.56f) == null)
                {
                    AddBox("FuseClipTop", fGo.transform, new Vector3(0f, 0.22f, -0.02f), new Vector3(0.24f, 0.08f, 0.14f), _textures.TarnishedBrassMaterial);
                    AddBox("FuseClipBot", fGo.transform, new Vector3(0f, -0.18f, -0.02f), new Vector3(0.24f, 0.08f, 0.14f), _textures.TarnishedBrassMaterial);
                }

                GameObject seated = new GameObject("SeatedFuseCartridge");
                seated.transform.SetParent(fGo.transform, false);
                if (InstantiateForgedProp("ArchiveFuseCartridge", "FuseCartridgeForged", seated.transform, new Vector3(0f, 0.02f, -0.05f), Vector3.zero, Vector3.one * 0.56f) == null)
                {
                    AddCylinder("FuseGlass", seated.transform, new Vector3(0f, 0.02f, -0.05f), Vector3.zero, 0.075f, 0.34f, _pipAmberMat);
                    AddCylinder("FuseCapT", seated.transform, new Vector3(0f, 0.18f, -0.05f), Vector3.zero, 0.092f, 0.08f, _textures.TarnishedBrassMaterial);
                    AddCylinder("FuseCapB", seated.transform, new Vector3(0f, -0.14f, -0.05f), Vector3.zero, 0.092f, 0.08f, _textures.TarnishedBrassMaterial);
                }
                seated.SetActive(false);

                MeshRenderer fPip = AddDomedIndicatorLens("FuseLens", fGo.transform, new Vector3(0f, 0.34f, -0.05f), new Vector3(-90f, 0f, 0f), 0.85f, _pipOffMat);
                TextMeshPro fLbl = AddFramedWorldLabel(
                    "FuseLabel",
                    fGo.transform,
                    new Vector3(0f, -0.36f, -0.06f),
                    Vector3.zero,
                    new Vector2(0.50f, 0.18f),
                    "FUSE " + RomanCols[i] + "\nOPEN",
                    0.42f,
                    DeadpressPalette.AgedNewsprint,
                    0.009f);

                _breakerFuses[i] = new BreakerFuseVisual
                {
                    seatedFuseGo = seated,
                    statusPip = fPip,
                    label = fLbl,
                    marker = fm
                };
            }

            // Master Override Knife-Switch
            GameObject ovGo = new GameObject("BreakerOverrideSwitch");
            ovGo.transform.SetParent(_rearStationRoot, false);
            ovGo.transform.localPosition = new Vector3(1.36f, 1.48f, -0.02f);

            BoxCollider obc = ovGo.AddComponent<BoxCollider>();
            obc.size = new Vector3(0.68f, 0.86f, 0.38f);
            _breakerOverrideMarker = ovGo.AddComponent<InteractableMarker>();
            _breakerOverrideMarker.kind = InteractableKind.BreakerOverrideSwitch;

            if (InstantiateForgedProp("MasterKnifeSwitchBase", "OverridePlateForged", ovGo.transform, new Vector3(0f, -0.35f, 0f), Vector3.zero, new Vector3(0.84f, 0.72f, 0.84f)) == null)
            {
                AddBox("OverridePlate", ovGo.transform, Vector3.zero, new Vector3(0.56f, 0.68f, 0.08f), _textures.DarkBrassMaterial);
            }
            _breakerOverridePivot = NewGroup("OverrideKnifePivot", ovGo.transform);
            _breakerOverridePivot.localPosition = new Vector3(0f, -0.177f, -0.076f);
            _breakerOverridePivot.localRotation = Quaternion.Euler(_breakerOverrideCurrentAngle, 0f, 0f);
            if (InstantiateForgedProp("MasterKnifeSwitchArm", "OverrideArmForged", _breakerOverridePivot, Vector3.zero, Vector3.zero, new Vector3(0.84f, 0.72f, 0.84f)) == null)
            {
                AddBox("KnifeArmL", _breakerOverridePivot, new Vector3(-0.11f, 0.18f, -0.06f), new Vector3(0.04f, 0.38f, 0.06f), _textures.TarnishedBrassMaterial);
                AddBox("KnifeArmR", _breakerOverridePivot, new Vector3(0.11f, 0.18f, -0.06f), new Vector3(0.04f, 0.38f, 0.06f), _textures.TarnishedBrassMaterial);
                AddCylinder("KnifeHandle", _breakerOverridePivot, new Vector3(0f, 0.36f, -0.08f), new Vector3(0f, 0f, 90f), 0.055f, 0.36f, _textures.CensorRedMaterial);
            }

            _breakerOverridePip = AddDomedIndicatorLens("OverrideBeacon", ovGo.transform, new Vector3(0f, 0.36f, -0.06f), new Vector3(-90f, 0f, 0f), 1.05f, _pipOffMat);
            _breakerOverrideLabel = AddFramedWorldLabel(
                "OverrideLabel",
                ovGo.transform,
                new Vector3(0f, -0.40f, -0.06f),
                Vector3.zero,
                new Vector2(0.60f, 0.20f),
                "OVERRIDE\nLOCKED",
                0.42f,
                DeadpressPalette.AgedNewsprint,
                0.009f);

            // 3 Starting Shift Loadout Plaques + Endless Overtime Lever along lower shelf
            AddPointLight(
                "LoadoutShelfWarmFill",
                _rearStationRoot,
                new Vector3(-0.15f, 0.72f, -0.78f),
                DeadpressPalette.TungstenAmber,
                2.6f,
                3.6f);
            AddFramedWorldLabel(
                "LoadoutShelfTitle",
                _rearStationRoot,
                new Vector3(-0.36f, 0.96f, -0.06f),
                Vector3.zero,
                new Vector2(2.60f, 0.15f),
                "STARTING SHIFT LOADOUTS",
                0.44f,
                DeadpressPalette.LampHot,
                0.008f);

            ShiftLoadoutId[] loadoutIds =
            {
                ShiftLoadoutId.NightDeskStandard,
                ShiftLoadoutId.IronHandVeteran,
                ShiftLoadoutId.UndergroundSaboteur
            };
            string[] loadoutNames = { "NIGHT-DESK\nSTANDARD", "IRON-HAND\nVETERAN", "UNDERGROUND\nSABOTEUR" };
            _loadoutPlaques = new LoadoutPlaqueVisual[3];
            for (int i = 0; i < 3; i++)
            {
                float lx = -1.32f + i * 0.96f;
                GameObject lGo = new GameObject("ShiftLoadoutPlaque_" + loadoutIds[i]);
                lGo.transform.SetParent(_rearStationRoot, false);
                lGo.transform.localPosition = new Vector3(lx, 0.60f, -0.10f);

                BoxCollider lbc = lGo.AddComponent<BoxCollider>();
                lbc.size = new Vector3(0.82f, 0.36f, 0.22f);
                InteractableMarker lm = lGo.AddComponent<InteractableMarker>();
                lm.kind = InteractableKind.ShiftLoadoutPlaque;
                lm.loadoutId = loadoutIds[i];

                AddCylinder("LoadoutLensCollar", lGo.transform, new Vector3(0f, 0.19f, -0.025f), new Vector3(90f, 0f, 0f), 0.074f, 0.024f, _textures.TarnishedBrassMaterial);
                MeshRenderer lPip = AddDomedIndicatorLens("LoadoutLens", lGo.transform, new Vector3(0f, 0.19f, -0.04f), new Vector3(-90f, 0f, 0f), 0.90f, _loadoutLensOffMat);
                MeshRenderer lFrame;
                TextMeshPro lLbl = AddFramedWorldLabelWithFrame(
                    "LoadoutLabel",
                    lGo.transform,
                    new Vector3(0f, -0.02f, -0.03f),
                    Vector3.zero,
                    new Vector2(0.76f, 0.22f),
                    loadoutNames[i],
                    0.38f,
                    DeadpressPalette.AgedNewsprint,
                    0.011f,
                    out lFrame);

                _loadoutPlaques[i] = new LoadoutPlaqueVisual
                {
                    loadoutId = loadoutIds[i],
                    statusPip = lPip,
                    frameRenderer = lFrame,
                    label = lLbl,
                    marker = lm
                };
            }

            // Endless Overtime Lever
            GameObject endGo = new GameObject("EndlessOvertimeLever");
            endGo.transform.SetParent(_rearStationRoot, false);
            endGo.transform.localPosition = new Vector3(1.52f, 0.60f, -0.10f);

            BoxCollider ebc = endGo.AddComponent<BoxCollider>();
            ebc.size = new Vector3(0.68f, 0.38f, 0.26f);
            _endlessLeverMarker = endGo.AddComponent<InteractableMarker>();
            _endlessLeverMarker.kind = InteractableKind.EndlessOvertimeLever;
            _endlessLeverMarker.hoverTitle = "ENDLESS OVERTIME";
            _endlessLeverMarker.hoverDetail = "ENGAGE AFTER CLEARING EDITION 8";

            AddCylinder("EndlessLensCollar", endGo.transform, new Vector3(0f, 0.19f, -0.025f), new Vector3(90f, 0f, 0f), 0.074f, 0.024f, _textures.TarnishedBrassMaterial);
            _endlessLeverPip = AddDomedIndicatorLens("EndlessLens", endGo.transform, new Vector3(0f, 0.19f, -0.04f), new Vector3(-90f, 0f, 0f), 0.90f, _loadoutLensOffMat);
            _endlessLeverLabel = AddFramedWorldLabel(
                "EndlessLabel",
                endGo.transform,
                new Vector3(0f, -0.02f, -0.03f),
                Vector3.zero,
                new Vector2(0.60f, 0.22f),
                "ENDLESS\nSTANDBY",
                0.38f,
                DeadpressPalette.AgedNewsprint,
                0.009f);
        }

        private MeshRenderer AddPlaqueBacking(string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector2 size, float borderThickness = 0.016f)
        {
            Transform plaque = NewGroup(name, parent);
            plaque.localPosition = localPos;
            plaque.localRotation = Quaternion.Euler(localEuler);

            const float plateDepth = 0.018f;
            const float frameDepth = 0.014f;
            MeshRenderer frameMr = AddBox("Frame", plaque, new Vector3(0f, 0f, 0.004f), new Vector3(size.x + borderThickness * 2f, size.y + borderThickness * 2f, frameDepth), _textures.TarnishedBrassMaterial);
            AddBox("Plate", plaque, Vector3.zero, new Vector3(size.x, size.y, plateDepth), _textures.CharcoalIronMaterial);
            return frameMr;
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
            MeshRenderer unusedFrame;
            return AddFramedWorldLabelWithFrame(name, parent, localPos, localEuler, rectSize, text, fontSize, color, borderThickness, out unusedFrame);
        }

        private TextMeshPro AddFramedWorldLabelWithFrame(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector2 rectSize,
            string text,
            float fontSize,
            Color color,
            float borderThickness,
            out MeshRenderer frameRenderer)
        {
            Vector3 backingOffset = Quaternion.Euler(localEuler) * new Vector3(0f, 0f, 0.016f);
            frameRenderer = AddPlaqueBacking(name + "Plaque", parent, localPos + backingOffset, localEuler, rectSize, borderThickness);
            return AddWorldLabel(name, parent, localPos, localEuler, rectSize, text, fontSize, color, false);
        }

        private static string FormatCompactDieRackLabel(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "DIE";
            string upper = rawName.Trim().ToUpperInvariant();
            switch (upper)
            {
                case "PNEUMATIC ACCUMULATOR": return "PNEUMATIC\nACCUM.";
                case "GILDED MASTHEAD BLOCK": return "GILDED\nMASTHEAD";
                case "SMUGGLER'S CHASE": return "SMUGGLER'S\nCHASE";
                case "UNDERGROUND PAMPHLET": return "UNDERGND\nPAMPHLET";
                case "SEDITIONIST'S QUOIN": return "SEDITION.\nQUOIN";
                case "DOUBLE-STRIKE ROLLER": return "DOUBLE-\nSTRIKE";
                case "PROOFREADER'S LOUPE": return "PROOF.\nLOUPE";
                case "BLACKOUT CONDENSER": return "BLACKOUT\nCONDENS.";
                case "CARBON-PAPER MATRIX": return "CARBON\nMATRIX";
                case "IRON KNUCKLE BLOCK": return "IRON\nKNUCKLE";
                case "TOURNIQUET CLAMP": return "TOURNIQ.\nCLAMP";
                case "REDACTOR'S PRISM": return "REDACTOR\nPRISM";
                case "STEAM REGULATOR": return "STEAM\nREGUL.";
                case "BOILER GOVERNOR": return "BOILER\nGOVERN.";
                case "CRIMSON FOUNTAIN": return "CRIMSON\nFOUNT.";
                case "HALFTONE SCREEN": return "HALFTONE\nSCREEN";
                case "LEAD TYPE-CASE": return "LEAD\nTYPE-CASE";
                case "ROTARY CAMSHAFT": return "ROTARY\nCAMSHAFT";
                case "HEAVY FLYWHEEL": return "HEAVY\nFLYWHEEL";
                case "BRASS CALIPER": return "BRASS\nCALIPER";
                case "HOT-LEAD MOLD": return "HOT-LEAD\nMOLD";
                case "BONE-SAW GAUGE": return "BONE-SAW\nGAUGE";
                case "CENSOR'S RAZOR": return "CENSOR'S\nRAZOR";
                case "SLAG LADLE": return "SLAG\nLADLE";
                default:
                    int sp = upper.IndexOf(' ');
                    if (sp > 0)
                    {
                        string w1 = upper.Substring(0, sp);
                        string w2 = upper.Substring(sp + 1);
                        int sp2 = w2.IndexOf(' ');
                        if (sp2 > 0) w2 = w2.Substring(0, sp2);
                        if (w1.Length > 10) w1 = w1.Substring(0, 9) + ".";
                        if (w2.Length > 10) w2 = w2.Substring(0, 9) + ".";
                        return w1 + "\n" + w2;
                    }
                    return upper.Length > 10 ? upper.Substring(0, 9) + "." : upper;
            }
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
            if (_lineHitFx != null)
            {
                _lineHitFx.ResetAllFx();
            }
            if (_leftHandMeshSet != null)
            {
                _leftHandMeshSet.Dispose();
                _leftHandMeshSet = null;
            }
            if (_rightHandMeshSet != null)
            {
                _rightHandMeshSet.Dispose();
                _rightHandMeshSet = null;
            }
            _sundryPropMeshes.Clear();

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
            _dispatchWorldLabels.Clear();
            _rearWorldLabels.Clear();
            _activeLabelBucket = null;
            _worldPlaqueTmpMat = null;
            _worldPaperInkTmpMat = null;
            _loadoutLensOffMat = null;
            _lensBezelMesh = null;
            _lensDomeMesh = null;

            _drums = null;
            _proofPlates = null;
            _clamps = null;
            _highlightFrames = null;
            _highlightFrameRenderers = null;
            _leftHand = null;
            _rightHand = null;
            _rackDies = null;
            _drumSockets = null;
            _dualGraftButtons = null;
            _blessingButtons = null;
            _moldVisuals = null;
            _stumpTargets = null;
            _shopUpgrades = null;
            _shopTypeDies = null;
            _shopSundries = null;
            _dispatchLanes = null;
            _centerSundrySlots = null;
            _tickerTapeLabel = null;
            _breakerFuses = null;
            _breakerOverridePip = null;
            _breakerOverrideLabel = null;
            _breakerOverrideMarker = null;
            _breakerStatusLabel = null;
            _loadoutPlaques = null;
            _endlessLeverPip = null;
            _endlessLeverLabel = null;
            _endlessLeverMarker = null;
            _leftStationRoot = null;
            _rightStationRoot = null;
            _rearStationRoot = null;
            _dispatchManifoldRoot = null;
            _shelfHeaderLabelGo = null;
            _shelfHeaderPlaqueGo = null;
            _breakerOverridePivot = null;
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

        private GameObject InstantiateForgedProp(
            string key,
            string instanceName,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            bool castShadows = true,
            bool receiveShadows = true)
        {
            if (_textures == null || _textures.ForgeCatalog == null || string.IsNullOrEmpty(key))
            {
                return null;
            }
            GameObject prefab;
            if (!_textures.ForgeCatalog.TryGetPrefab(key, out prefab) || prefab == null)
            {
                return null;
            }

            GameObject go = Instantiate(prefab, parent, false);
            go.name = instanceName;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            ShadowCastingMode mode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].shadowCastingMode = mode;
                    renderers[i].receiveShadows = receiveShadows;
                }
            }
            return go;
        }

        private static string ResolveForgedSundryKey(string sundryKey)
        {
            switch (sundryKey)
            {
                case WoodcutPrintArt.SundryKeroseneFlask: return "SundryKeroseneFlask";
                case WoodcutPrintArt.SundryBenzineRag: return "SundryBenzineRag";
                case WoodcutPrintArt.SundryLeadRation: return "SundryLeadRation";
                case WoodcutPrintArt.SundryBoneBurnisher: return "SundryBoneBurnisher";
                case WoodcutPrintArt.SundrySmuggledRagPaper: return "SundryRagPaper";
                case WoodcutPrintArt.SundryPneumaticBribe: return "SundryPneumaticBribe";
                case WoodcutPrintArt.SundryBloodTallowTaper: return "SundryBloodTaper";
                case WoodcutPrintArt.SundryRosinChalk: return "SundryRosinChalk";
                default: return "SundryKeroseneFlask";
            }
        }

        private Dictionary<string, GameObject> PreinstantiateForgedSundries(Transform anchor)
        {
            if (_textures == null || _textures.ForgeCatalog == null || anchor == null)
            {
                return null;
            }
            IReadOnlyList<string> keys = ProceduralNoirTextures.SundryKeys;
            Dictionary<string, GameObject> map = new Dictionary<string, GameObject>(keys.Count);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                string prefabName = ResolveForgedSundryKey(key);
                GameObject inst = InstantiateForgedProp(prefabName, "Forged_" + prefabName, anchor, Vector3.zero, Vector3.zero, Vector3.one);
                if (inst != null)
                {
                    inst.SetActive(false);
                    map[key] = inst;
                }
            }
            return map;
        }

        private static bool ActivateForgedSundryVisual(Dictionary<string, GameObject> map, string sundryKey)
        {
            if (map == null || map.Count == 0)
            {
                return false;
            }
            bool matched = false;
            foreach (KeyValuePair<string, GameObject> kv in map)
            {
                bool active = kv.Key == sundryKey;
                if (kv.Value != null)
                {
                    kv.Value.SetActive(active);
                    if (active) matched = true;
                }
            }
            return matched;
        }

        private static RendererMaterialBackup[] CaptureMaterialBackups(Transform root)
        {
            if (root == null) return Array.Empty<RendererMaterialBackup>();
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            RendererMaterialBackup[] backups = new RendererMaterialBackup[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                backups[i] = new RendererMaterialBackup
                {
                    renderer = renderers[i],
                    baseMaterials = renderers[i] != null ? renderers[i].sharedMaterials : null
                };
            }
            return backups;
        }

        private MeshRenderer AddDomedIndicatorLens(
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localEuler,
            float uniformScale,
            Material lensMat)
        {
            Transform grp = NewGroup(name, parent);
            grp.localPosition = localPos;
            grp.localRotation = Quaternion.Euler(localEuler);
            grp.localScale = Vector3.one * uniformScale;

            if (InstantiateForgedProp("BrassIndicatorLens", "BezelForged", grp, new Vector3(0f, -0.011f, 0f), Vector3.zero, Vector3.one) == null)
            {
                AddMeshGameObject("Bezel", grp, Vector3.zero, Quaternion.identity, _lensBezelMesh, _textures.TarnishedBrassMaterial);
            }
            GameObject domeGo = AddMeshGameObject("Dome", grp, new Vector3(0f, 0.008f, 0f), Quaternion.identity, _lensDomeMesh, lensMat);
            return domeGo.GetComponent<MeshRenderer>();
        }

        private Mesh CreateDomeMesh(float radius, float height, int segments)
        {
            int segs = Mathf.Max(8, segments);
            const int rings = 4;
            List<Vector3> verts = new List<Vector3>((rings + 1) * (segs + 1));
            List<Vector2> uvs = new List<Vector2>((rings + 1) * (segs + 1));
            List<int> tris = new List<int>(rings * segs * 6);

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * (Mathf.PI * 0.5f);
                float ringR = Mathf.Cos(phi) * radius;
                float y = Mathf.Sin(phi) * height;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(theta) * ringR, y, Mathf.Sin(theta) * ringR));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + stride;
                    int c = b + 1;
                    int d = a + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(a); tris.Add(c); tris.Add(d);
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "ProcIndicatorDome";
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);
            return mesh;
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
