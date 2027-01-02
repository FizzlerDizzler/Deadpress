using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Deadpress.Presentation
{
    /// <summary>
    /// Root scene coordinator wiring Core simulation, procedural art/audio, 3-station 3D rig,
    /// Input System bindings, heat-driven lighting/audio, and modal-free slim HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public class BunkerSceneDriver : MonoBehaviour
    {
        [SerializeField] private LinotypeTabletopRig rig;
        [SerializeField] private BunkerInputController inputController;
        [SerializeField] private BunkerShellHUD hud;
        [SerializeField] private ProceduralBunkerAudio bunkerAudio;
        [SerializeField] private Camera uiCamera;
        [SerializeField] private uint defaultSeed = 1924u;

        private ProceduralNoirTextures _textures;
        private VerticalSliceRunController _controller;

        private bool _isPaused;
        private bool _chopInFlight;
        private bool _isMuted;
        private float _savedMusicVol = 0.55f;
        private float _savedSfxVol = 0.85f;
        private float _effectiveHeat01;
        private CycleMode _pendingCycleMode = CycleMode.FullPress;
        private string _selectedUnassignedDieId = string.Empty;
        private ProstheticKind _selectedProstheticMold = ProstheticKind.None;
        private bool _initialized;

        public VerticalSliceRunController Controller
        {
            get { return _controller; }
        }

        public LinotypeTabletopRig Rig
        {
            get { return rig; }
        }

        public BunkerShellHUD Hud
        {
            get { return hud; }
        }

        public ProceduralBunkerAudio Audio
        {
            get { return bunkerAudio; }
        }

        public ProceduralNoirTextures Textures
        {
            get { return _textures; }
        }

        public bool IsPaused
        {
            get { return _isPaused; }
        }

        public float EffectiveHeat01
        {
            get { return _effectiveHeat01; }
        }

        public CycleMode PendingCycleMode
        {
            get { return _pendingCycleMode; }
        }

        public string SelectedUnassignedDieId
        {
            get { return _selectedUnassignedDieId; }
        }

        public ProstheticKind SelectedProstheticMold
        {
            get { return _selectedProstheticMold; }
        }

        public BunkerStation CurrentStation
        {
            get { return rig != null ? rig.CurrentStation : BunkerStation.CenterPress; }
        }

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void Start()
        {
            if (bunkerAudio != null)
            {
                bunkerAudio.SetAmbientPlaying(true);
            }
        }

        private void Update()
        {
            if (BunkerDitherRendererFeature.RedFlash > 0f)
            {
                BunkerDitherRendererFeature.RedFlash = Mathf.MoveTowards(
                    BunkerDitherRendererFeature.RedFlash,
                    0f,
                    Time.unscaledDeltaTime * 2.1f);
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            Time.timeScale = 1f;
            BunkerDitherRendererFeature.RedFlash = 0f;
            BunkerDitherRendererFeature.HeatLevel = 0f;

            if (bunkerAudio != null)
            {
                bunkerAudio.SetConduitHeatHum(0f);
            }

            if (_textures != null)
            {
                _textures.Dispose();
                _textures = null;
            }
        }

        public void StartRunImmediate(uint seed)
        {
            InitializeIfNeeded();
            _isPaused = false;
            _chopInFlight = false;
            _pendingCycleMode = CycleMode.FullPress;
            _selectedUnassignedDieId = string.Empty;
            _selectedProstheticMold = ProstheticKind.None;
            Time.timeScale = 1f;
            BunkerDitherRendererFeature.RedFlash = 0f;

            if (bunkerAudio != null)
            {
                bunkerAudio.SetPausedDuck(false);
                bunkerAudio.SetAmbientPlaying(true);
                bunkerAudio.PlayStampConfirm();
            }

            if (rig != null)
            {
                rig.ResetVisuals();
                rig.SetCycleModePreview(_pendingCycleMode);
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
                rig.SnapToStation(BunkerStation.CenterPress, true);
            }

            _controller.StartNewRun(seed);
            if (hud != null)
            {
                hud.SetScreen(ShellScreen.Playing, true);
                hud.ClearHoverTooltip();
                hud.SetStationContext(BunkerStation.CenterPress, false);
            }
            ForceSyncVisuals();
        }

        public void SnapToStation(BunkerStation station, bool immediate = false)
        {
            InitializeIfNeeded();
            if (rig != null)
            {
                rig.SnapToStation(station, immediate);
            }
            if (hud != null)
            {
                bool guil = _controller != null && _controller.Phase == RunPhase.GuillotineChoice;
                hud.SetStationContext(station, guil);
            }
            if (immediate)
            {
                RenderCrispUiNow();
            }
        }

        public void TurnStation(int delta)
        {
            if (_isPaused || _chopInFlight || _controller == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.Title
                || _controller.Phase == RunPhase.Victory
                || _controller.Phase == RunPhase.GameOver
                || _controller.Phase == RunPhase.GuillotineChoice)
            {
                return;
            }
            if (rig != null)
            {
                rig.TurnStation(delta);
                if (hud != null)
                {
                    hud.ClearHoverTooltip();
                    hud.SetStationContext(rig.CurrentStation, false);
                }
            }
        }

        public void RenderCrispUiNow()
        {
            if (hud != null)
            {
                hud.RenderCrispUiNow();
            }
        }

        public void ForceSyncVisuals()
        {
            if (_controller == null)
            {
                return;
            }

            SliceSnapshot snap = _controller.GetSnapshot();
            PushHeatAtmosphere(snap);
            ValidateSelectionsAgainstSnapshot(snap);

            if (rig != null)
            {
                rig.SetCycleModePreview(_pendingCycleMode);
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
                rig.ShowGridImmediate(snap);
            }
            if (hud != null)
            {
                if (snap.Phase == RunPhase.Victory || snap.Phase == RunPhase.GameOver)
                {
                    hud.SetScreen(ShellScreen.Ended, true);
                }
                else if (snap.Phase == RunPhase.Title)
                {
                    hud.SetScreen(ShellScreen.Title, true);
                }
                else if (_isPaused)
                {
                    hud.SetScreen(ShellScreen.Paused, true);
                }
                else
                {
                    hud.SetScreen(ShellScreen.Playing, true);
                }
                hud.SetStationContext(
                    rig != null ? rig.CurrentStation : BunkerStation.CenterPress,
                    snap.Phase == RunPhase.GuillotineChoice);
                hud.ApplySnapshot(snap, false);
                hud.RenderCrispUiNow();
            }
        }

        private void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;

            if (rig == null) rig = GetComponent<LinotypeTabletopRig>();
            if (inputController == null) inputController = GetComponent<BunkerInputController>();
            if (hud == null) hud = GetComponent<BunkerShellHUD>();
            if (bunkerAudio == null) bunkerAudio = GetComponent<ProceduralBunkerAudio>();
            if (uiCamera == null) uiCamera = Camera.main;

            Time.timeScale = 1f;
            BunkerDitherRendererFeature.RedFlash = 0f;
            BunkerDitherRendererFeature.HeatLevel = 0f;

            _textures = new ProceduralNoirTextures((int)defaultSeed);
            _controller = new VerticalSliceRunController();

            if (bunkerAudio != null)
            {
                bunkerAudio.EnsureInitialized();
                _savedMusicVol = bunkerAudio.MusicVolume;
                _savedSfxVol = bunkerAudio.SfxVolume;
                bunkerAudio.SetPausedDuck(false);
                bunkerAudio.SetConduitHeatHum(0f);
            }

            if (rig != null)
            {
                rig.SetAudio(bunkerAudio);
                rig.BuildRig(_textures);
                rig.ResetVisuals();
                rig.SetCycleModePreview(_pendingCycleMode);
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
            }

            if (hud != null)
            {
                hud.BuildHud(uiCamera, _textures);
                hud.SetScreen(ShellScreen.Title, true);
                hud.SetMuteState(_isMuted);
                hud.SetAudioSliderValues(_savedMusicVol, _savedSfxVol);
                hud.SetDitherToggleValue(BunkerDitherRendererFeature.EffectEnabled);
                hud.SetStationContext(BunkerStation.CenterPress, false);
                hud.ApplySnapshot(_controller.GetSnapshot(), false);
                hud.RenderCrispUiNow();
            }

            SubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_controller != null)
            {
                _controller.StateChanged += OnControllerStateChanged;
                _controller.ClampToggled += OnClampToggled;
                _controller.CycleModeSelected += OnCycleModeSelected;
                _controller.UpgradePurchased += OnUpgradePurchased;
                _controller.TypeDiePurchased += OnTypeDiePurchased;
                _controller.TypeDieGrafted += OnTypeDieGrafted;
                _controller.ProstheticCrafted += OnProstheticCrafted;
                _controller.EarlyDispatchLockedIn += OnEarlyDispatchLockedIn;
                _controller.RunEnded += OnRunEnded;
            }

            if (inputController != null)
            {
                inputController.PullPressed += OnPullRequested;
                inputController.EarlyDispatchPressed += OnEarlyDispatchRequested;
                inputController.ClampKeyPressed += OnClampRequested;
                inputController.PausePressed += OnPauseToggleRequested;
                inputController.TurnLeftPressed += OnTurnLeftRequested;
                inputController.TurnRightPressed += OnTurnRightRequested;
                inputController.PointerClickedWorld += OnPointerClickedWorld;
                inputController.PointerHoveredWorld += OnPointerHoveredWorld;
                inputController.PointerHoverCleared += OnPointerHoverCleared;
            }

            if (hud != null)
            {
                hud.BeginShiftClicked += OnBeginShiftClicked;
                hud.MuteClicked += OnMuteClicked;
                hud.PauseClicked += OnPauseToggleRequested;
                hud.ResumeClicked += OnResumeRequested;
                hud.RestartClicked += OnRestartScene;
                hud.QuitClicked += OnQuitRequested;
                hud.PlayAgainClicked += OnRestartScene;
                hud.PullClicked += OnPullRequested;
                hud.EarlyDispatchClicked += OnEarlyDispatchRequested;
                hud.ClampClicked += OnClampRequested;
                hud.StationTurnClicked += OnStationTurnClicked;
                hud.MusicVolumeChanged += OnMusicVolumeChanged;
                hud.SfxVolumeChanged += OnSfxVolumeChanged;
                hud.DitherToggled += OnDitherToggled;
            }
        }

        private void UnsubscribeEvents()
        {
            if (_controller != null)
            {
                _controller.StateChanged -= OnControllerStateChanged;
                _controller.ClampToggled -= OnClampToggled;
                _controller.CycleModeSelected -= OnCycleModeSelected;
                _controller.UpgradePurchased -= OnUpgradePurchased;
                _controller.TypeDiePurchased -= OnTypeDiePurchased;
                _controller.TypeDieGrafted -= OnTypeDieGrafted;
                _controller.ProstheticCrafted -= OnProstheticCrafted;
                _controller.EarlyDispatchLockedIn -= OnEarlyDispatchLockedIn;
                _controller.RunEnded -= OnRunEnded;
            }

            if (inputController != null)
            {
                inputController.PullPressed -= OnPullRequested;
                inputController.EarlyDispatchPressed -= OnEarlyDispatchRequested;
                inputController.ClampKeyPressed -= OnClampRequested;
                inputController.PausePressed -= OnPauseToggleRequested;
                inputController.TurnLeftPressed -= OnTurnLeftRequested;
                inputController.TurnRightPressed -= OnTurnRightRequested;
                inputController.PointerClickedWorld -= OnPointerClickedWorld;
                inputController.PointerHoveredWorld -= OnPointerHoveredWorld;
                inputController.PointerHoverCleared -= OnPointerHoverCleared;
            }

            if (hud != null)
            {
                hud.BeginShiftClicked -= OnBeginShiftClicked;
                hud.MuteClicked -= OnMuteClicked;
                hud.PauseClicked -= OnPauseToggleRequested;
                hud.ResumeClicked -= OnResumeRequested;
                hud.RestartClicked -= OnRestartScene;
                hud.QuitClicked -= OnQuitRequested;
                hud.PlayAgainClicked -= OnRestartScene;
                hud.PullClicked -= OnPullRequested;
                hud.EarlyDispatchClicked -= OnEarlyDispatchRequested;
                hud.ClampClicked -= OnClampRequested;
                hud.StationTurnClicked -= OnStationTurnClicked;
                hud.MusicVolumeChanged -= OnMusicVolumeChanged;
                hud.SfxVolumeChanged -= OnSfxVolumeChanged;
                hud.DitherToggled -= OnDitherToggled;
            }
        }

        private bool IsBusy()
        {
            return _chopInFlight || (rig != null && rig.IsAnimating);
        }

        private void PushHeatAtmosphere(SliceSnapshot snap)
        {
            if (snap == null || snap.Phase == RunPhase.Title)
            {
                _effectiveHeat01 = 0f;
            }
            else
            {
                _effectiveHeat01 = Mathf.Clamp01(snap.CurrentJamChance);
            }

            BunkerDitherRendererFeature.HeatLevel = _effectiveHeat01;
            if (bunkerAudio != null)
            {
                bunkerAudio.SetConduitHeatHum(_effectiveHeat01);
            }
            if (rig != null)
            {
                rig.SetHeatLevel(_effectiveHeat01);
            }
        }

        private void ValidateSelectionsAgainstSnapshot(SliceSnapshot snap)
        {
            if (snap == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_selectedUnassignedDieId))
            {
                bool found = false;
                if (snap.UnassignedDies != null)
                {
                    for (int i = 0; i < snap.UnassignedDies.Count; i++)
                    {
                        if (string.Equals(snap.UnassignedDies[i].Id, _selectedUnassignedDieId, System.StringComparison.OrdinalIgnoreCase))
                        {
                            found = true;
                            break;
                        }
                    }
                }
                if (!found)
                {
                    _selectedUnassignedDieId = string.Empty;
                }
            }
        }

        private void OnBeginShiftClicked()
        {
            StartRunImmediate(defaultSeed);
        }

        private void OnMuteClicked()
        {
            _isMuted = !_isMuted;
            if (bunkerAudio != null)
            {
                if (_isMuted)
                {
                    _savedMusicVol = bunkerAudio.MusicVolume;
                    _savedSfxVol = bunkerAudio.SfxVolume;
                    bunkerAudio.MusicVolume = 0f;
                    bunkerAudio.SfxVolume = 0f;
                }
                else
                {
                    bunkerAudio.MusicVolume = _savedMusicVol;
                    bunkerAudio.SfxVolume = _savedSfxVol;
                }
            }

            if (hud != null)
            {
                hud.SetMuteState(_isMuted);
                float m = bunkerAudio != null ? bunkerAudio.MusicVolume : 0f;
                float s = bunkerAudio != null ? bunkerAudio.SfxVolume : 0f;
                hud.SetAudioSliderValues(m, s);
            }
        }

        private void OnPauseToggleRequested()
        {
            if (_controller == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.Title
                || _controller.Phase == RunPhase.Victory
                || _controller.Phase == RunPhase.GameOver)
            {
                return;
            }

            SetPaused(!_isPaused);
        }

        private void OnResumeRequested()
        {
            SetPaused(false);
        }

        private void SetPaused(bool paused)
        {
            _isPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            if (bunkerAudio != null)
            {
                bunkerAudio.SetPausedDuck(paused);
            }
            if (hud != null)
            {
                hud.SetScreen(paused ? ShellScreen.Paused : ShellScreen.Playing, false);
            }
        }

        private void OnRestartScene()
        {
            Time.timeScale = 1f;
            BunkerDitherRendererFeature.RedFlash = 0f;
            BunkerDitherRendererFeature.HeatLevel = 0f;
            if (bunkerAudio != null)
            {
                bunkerAudio.SetPausedDuck(false);
                bunkerAudio.SetConduitHeatHum(0f);
            }

            int idx = SceneManager.GetActiveScene().buildIndex;
            if (idx >= 0)
            {
                SceneManager.LoadScene(idx);
            }
            else
            {
                SceneManager.LoadScene("PrintBunkerSlice");
            }
        }

        private void OnQuitRequested()
        {
            Time.timeScale = 1f;
            BunkerDitherRendererFeature.RedFlash = 0f;
            BunkerDitherRendererFeature.HeatLevel = 0f;
            if (bunkerAudio != null)
            {
                bunkerAudio.SetPausedDuck(false);
                bunkerAudio.SetConduitHeatHum(0f);
            }
#if UNITY_WEBGL
            int idx = SceneManager.GetActiveScene().buildIndex;
            if (idx >= 0)
            {
                SceneManager.LoadScene(idx);
            }
            else
            {
                SceneManager.LoadScene("PrintBunkerSlice");
            }
#else
            Application.Quit();
#endif
        }

        private void OnTurnLeftRequested()
        {
            TurnStation(-1);
        }

        private void OnTurnRightRequested()
        {
            TurnStation(1);
        }

        private void OnStationTurnClicked(int delta)
        {
            TurnStation(delta);
        }

        private void OnPullRequested()
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.Title)
            {
                StartRunImmediate(defaultSeed);
                return;
            }
            if (_controller.Phase == RunPhase.EditionCleared)
            {
                TriggerAdvanceEdition();
                return;
            }
            if (_controller.Phase == RunPhase.CycleSelect)
            {
                if (!_controller.SelectCycleMode(_pendingCycleMode))
                {
                    return;
                }
            }

            PullResult result = _controller.PullPress();
            if (result == null)
            {
                return;
            }

            if (rig != null)
            {
                if (rig.CurrentStation != BunkerStation.CenterPress)
                {
                    rig.SnapToStation(BunkerStation.CenterPress, false);
                    if (hud != null)
                    {
                        hud.SetStationContext(BunkerStation.CenterPress, false);
                    }
                }
                if (hud != null)
                {
                    hud.ApplySnapshot(_controller.GetSnapshot(), true);
                }
                rig.PlayPullSequence(result, () =>
                {
                    if (_controller != null)
                    {
                        _controller.CompletePullAnimation();
                    }
                    RefreshHudAndRig();
                });
            }
            else
            {
                _controller.CompletePullAnimation();
                RefreshHudAndRig();
            }
        }

        private void OnEarlyDispatchRequested()
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            if (!_controller.CanLockInEarly)
            {
                return;
            }

            if (rig != null)
            {
                rig.TriggerEarlyDispatchPlunger();
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayEarlyDispatchWhoosh();
            }
            _controller.LockInDispatchEarly();
        }

        private void OnClampRequested(int col)
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            _controller.ToggleClamp(col);
        }

        private void OnPointerHoveredWorld(Vector2 screenPos)
        {
            if (_isPaused || IsBusy() || _controller == null || rig == null || hud == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.Title
                || _controller.Phase == RunPhase.Victory
                || _controller.Phase == RunPhase.GameOver)
            {
                rig.SetHoveredMarker(null, null);
                hud.ClearHoverTooltip();
                return;
            }

            SliceSnapshot snap = _controller.GetSnapshot();
            InteractableMarker marker;
            rig.TryRaycastInteractable(screenPos, out marker);

            string title;
            string detail;
            bool alert;
            rig.SetHoveredMarker(marker, snap, out title, out detail, out alert);

            if (marker != null && (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(detail)))
            {
                hud.SetHoverTooltip(title, detail, alert);
            }
            else
            {
                hud.ClearHoverTooltip();
            }
        }

        private void OnPointerHoverCleared()
        {
            if (rig != null)
            {
                rig.SetHoveredMarker(null, null);
            }
            if (hud != null)
            {
                hud.ClearHoverTooltip();
            }
        }

        private void OnPointerClickedWorld(Vector2 screenPos)
        {
            if (_isPaused || IsBusy() || _controller == null || rig == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.Title
                || _controller.Phase == RunPhase.Victory
                || _controller.Phase == RunPhase.GameOver)
            {
                return;
            }

            InteractableMarker marker;
            if (!rig.TryRaycastInteractable(screenPos, out marker) || marker == null)
            {
                return;
            }

            switch (marker.kind)
            {
                case InteractableKind.Clamp:
                    _controller.ToggleClamp(marker.columnIndex);
                    break;

                case InteractableKind.Lever:
                    OnPullRequested();
                    break;

                case InteractableKind.CycleGearLever:
                    ToggleCycleGearMode();
                    break;

                case InteractableKind.EarlyDispatchPlunger:
                    OnEarlyDispatchRequested();
                    break;

                case InteractableKind.GuillotineFinger:
                    TriggerGuillotineChopOnDigit(marker.handSide, marker.digitIndex);
                    break;

                case InteractableKind.ShopUpgrade:
                    if (!string.IsNullOrEmpty(marker.itemId))
                    {
                        _controller.BuyStampUpgrade(marker.itemId);
                    }
                    break;

                case InteractableKind.ShopTypeDie:
                    if (!string.IsNullOrEmpty(marker.itemId))
                    {
                        _controller.BuyTypeDie(marker.itemId);
                    }
                    break;

                case InteractableKind.AdvanceEditionLever:
                    TriggerAdvanceEdition();
                    break;

                case InteractableKind.UnassignedDie:
                    SelectUnassignedDie(marker.itemId);
                    break;

                case InteractableKind.DrumGraftSocket:
                    TryGraftSelectedDie(marker.columnIndex);
                    break;

                case InteractableKind.ProstheticMold:
                    SelectProstheticMold(marker.prostheticKind);
                    break;

                case InteractableKind.CrucibleStumpTarget:
                    TryCraftProstheticOnStump(marker.handSide, marker.digitIndex);
                    break;

                case InteractableKind.DecreeSlip:
                    if (bunkerAudio != null)
                    {
                        bunkerAudio.PlayStampConfirm();
                    }
                    break;
            }
        }

        private void ToggleCycleGearMode()
        {
            if (_controller.Phase != RunPhase.CycleSelect)
            {
                if (hud != null)
                {
                    hud.SetHoverTooltip("GEAR LEVER", "Available between cycles to switch Full/Short edition.", false);
                }
                return;
            }

            _pendingCycleMode = _pendingCycleMode == CycleMode.FullPress
                ? CycleMode.ShortEdition
                : CycleMode.FullPress;

            if (rig != null)
            {
                rig.SetCycleModePreview(_pendingCycleMode);
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayGearCycleClunk(_pendingCycleMode == CycleMode.ShortEdition);
            }
            RefreshHudAndRig();
        }

        private void TriggerAdvanceEdition()
        {
            if (_controller.Phase != RunPhase.EditionCleared)
            {
                return;
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayEarlyDispatchWhoosh();
            }
            if (_controller.ContinueAfterProofCheck())
            {
                if (rig != null)
                {
                    rig.SnapToStation(BunkerStation.CenterPress, false);
                }
                if (hud != null)
                {
                    hud.SetStationContext(BunkerStation.CenterPress, false);
                }
            }
        }

        private void SelectUnassignedDie(string dieId)
        {
            if (string.IsNullOrEmpty(dieId))
            {
                return;
            }
            _selectedUnassignedDieId = string.Equals(_selectedUnassignedDieId, dieId, System.StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : dieId;
            if (rig != null)
            {
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayClampClick(!string.IsNullOrEmpty(_selectedUnassignedDieId));
            }
            RefreshHudAndRig();
        }

        private void TryGraftSelectedDie(int col)
        {
            if (string.IsNullOrEmpty(_selectedUnassignedDieId))
            {
                if (hud != null)
                {
                    hud.SetHoverTooltip("DRUM SOCKET", "Select an unassigned Type-Die from the oak rack first.", false);
                }
                return;
            }
            _controller.GraftTypeDieToColumn(_selectedUnassignedDieId, col);
        }

        private void SelectProstheticMold(ProstheticKind kind)
        {
            if (kind == ProstheticKind.None)
            {
                return;
            }
            _selectedProstheticMold = _selectedProstheticMold == kind ? ProstheticKind.None : kind;
            if (rig != null)
            {
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayClampClick(_selectedProstheticMold != ProstheticKind.None);
            }
            RefreshHudAndRig();
        }

        private void TryCraftProstheticOnStump(HandSide side, int digitIndex)
        {
            if (_selectedProstheticMold == ProstheticKind.None)
            {
                if (hud != null)
                {
                    hud.SetHoverTooltip("STUMP ANVIL", "Select a Prosthetic Mold (2 ST) beside the crucible first.", false);
                }
                return;
            }
            _controller.CraftCrucibleProsthetic(side, digitIndex, _selectedProstheticMold);
        }

        private void TriggerGuillotineChopOnDigit(HandSide side, int digitIndex)
        {
            if (_controller.Phase != RunPhase.GuillotineChoice)
            {
                return;
            }

            DigitState digit = _controller.Hands.GetDigit(side, digitIndex);
            if (!digit.IsFunctional)
            {
                return;
            }

            _chopInFlight = true;
            if (rig != null)
            {
                rig.SetHoveredMarker(null, null);
                rig.TriggerGuillotineChop(side, digitIndex, () =>
                {
                    _chopInFlight = false;
                    if (_controller != null)
                    {
                        _controller.ChooseGuillotineSever(side, digitIndex);
                    }
                    RefreshHudAndRig();
                });
            }
            else
            {
                _chopInFlight = false;
                _controller.ChooseGuillotineSever(side, digitIndex);
                RefreshHudAndRig();
            }
        }

        private void OnMusicVolumeChanged(float v)
        {
            _savedMusicVol = v;
            _isMuted = v <= 0.001f && _savedSfxVol <= 0.001f;
            if (bunkerAudio != null)
            {
                bunkerAudio.MusicVolume = v;
            }
            if (hud != null)
            {
                hud.SetMuteState(_isMuted);
            }
        }

        private void OnSfxVolumeChanged(float v)
        {
            _savedSfxVol = v;
            _isMuted = _savedMusicVol <= 0.001f && v <= 0.001f;
            if (bunkerAudio != null)
            {
                bunkerAudio.SfxVolume = v;
            }
            if (hud != null)
            {
                hud.SetMuteState(_isMuted);
            }
        }

        private void OnDitherToggled(bool enabled)
        {
            BunkerDitherRendererFeature.EffectEnabled = enabled;
            if (hud != null)
            {
                hud.SyncOverlayCameraMode(enabled);
            }
        }

        private void OnControllerStateChanged(SliceSnapshot snap)
        {
            PushHeatAtmosphere(snap);
            ValidateSelectionsAgainstSnapshot(snap);

            if (rig != null)
            {
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
                rig.UpdateFromSnapshot(snap);
            }
            if (hud != null)
            {
                hud.SetStationContext(
                    rig != null ? rig.CurrentStation : BunkerStation.CenterPress,
                    snap.Phase == RunPhase.GuillotineChoice);
                hud.ApplySnapshot(snap, IsBusy());
            }
        }

        private void OnClampToggled(int col, bool held, float jamChance)
        {
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayClampClick(held);
            }
        }

        private void OnCycleModeSelected(CycleMode mode)
        {
            _pendingCycleMode = mode;
            if (rig != null)
            {
                rig.SetCycleModePreview(mode);
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayStampConfirm();
            }
        }

        private void OnUpgradePurchased(UpgradeOffer offer)
        {
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayStampConfirm();
            }
        }

        private void OnTypeDiePurchased(TypeDieOffer offer)
        {
            if (offer != null)
            {
                _selectedUnassignedDieId = offer.Id;
                if (rig != null)
                {
                    rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
                }
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayStampConfirm();
            }
        }

        private void OnTypeDieGrafted(GraftedDieSlot slot)
        {
            _selectedUnassignedDieId = string.Empty;
            if (rig != null)
            {
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
            }
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayCrucibleProstheticSmelt();
            }
        }

        private void OnProstheticCrafted(HandSide side, int digitIndex, ProstheticKind kind)
        {
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayCrucibleProstheticSmelt();
            }
        }

        private void OnEarlyDispatchLockedIn(int bonusStamps)
        {
            if (bunkerAudio != null)
            {
                bunkerAudio.PlayStampConfirm();
            }
        }

        private void OnRunEnded(RunPhase endPhase)
        {
            if (bunkerAudio != null)
            {
                if (endPhase == RunPhase.Victory)
                {
                    bunkerAudio.PlayVictoryChord();
                }
                else
                {
                    bunkerAudio.PlayGameOverDrone();
                }
            }
            if (hud != null)
            {
                hud.SetScreen(ShellScreen.Ended, false);
            }
        }

        private void RefreshHudAndRig()
        {
            if (_controller == null)
            {
                return;
            }
            SliceSnapshot snap = _controller.GetSnapshot();
            PushHeatAtmosphere(snap);
            ValidateSelectionsAgainstSnapshot(snap);

            if (rig != null)
            {
                rig.SetSelectedDieAndMold(_selectedUnassignedDieId, _selectedProstheticMold);
                rig.UpdateFromSnapshot(snap);
            }
            if (hud != null)
            {
                hud.SetStationContext(
                    rig != null ? rig.CurrentStation : BunkerStation.CenterPress,
                    snap.Phase == RunPhase.GuillotineChoice);
                hud.ApplySnapshot(snap, IsBusy());
            }
        }
    }
}
