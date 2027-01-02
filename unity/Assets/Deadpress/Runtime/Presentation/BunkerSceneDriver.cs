using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Deadpress.Presentation
{
    /// <summary>
    /// Root scene coordinator wiring Core simulation, procedural art/audio, 3D rig,
    /// Input System bindings, and 4-state shell HUD.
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
            }

            _controller.StartNewRun(seed);
            if (hud != null)
            {
                hud.SetScreen(ShellScreen.Playing, true);
            }
            ForceSyncVisuals();
        }

        public void ForceSyncVisuals()
        {
            if (_controller == null)
            {
                return;
            }

            SliceSnapshot snap = _controller.GetSnapshot();
            if (rig != null)
            {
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
                hud.ApplySnapshot(snap, false);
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

            _textures = new ProceduralNoirTextures((int)defaultSeed);
            _controller = new VerticalSliceRunController();

            if (bunkerAudio != null)
            {
                bunkerAudio.EnsureInitialized();
                _savedMusicVol = bunkerAudio.MusicVolume;
                _savedSfxVol = bunkerAudio.SfxVolume;
                bunkerAudio.SetPausedDuck(false);
            }

            if (rig != null)
            {
                rig.SetAudio(bunkerAudio);
                rig.BuildRig(_textures);
                rig.ResetVisuals();
            }

            if (hud != null)
            {
                hud.BuildHud(uiCamera, _textures);
                hud.SetScreen(ShellScreen.Title, true);
                hud.SetMuteState(_isMuted);
                hud.SetAudioSliderValues(_savedMusicVol, _savedSfxVol);
                hud.SetDitherToggleValue(BunkerDitherRendererFeature.EffectEnabled);
                hud.ApplySnapshot(_controller.GetSnapshot(), false);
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
                _controller.RunEnded += OnRunEnded;
            }

            if (inputController != null)
            {
                inputController.PullPressed += OnPullRequested;
                inputController.ClampKeyPressed += OnClampRequested;
                inputController.PausePressed += OnPauseToggleRequested;
                inputController.ToggleCycleLeftPressed += OnToggleCycleLeft;
                inputController.ToggleCycleRightPressed += OnToggleCycleRight;
                inputController.PointerClickedWorld += OnPointerClickedWorld;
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
                hud.ClampClicked += OnClampRequested;
                hud.CycleModeClicked += OnCycleModeSelectedFromHud;
                hud.GuillotineDigitClicked += OnGuillotineDigitChosen;
                hud.BuyUpgradeClicked += OnBuyUpgradeClicked;
                hud.NextEditionClicked += OnNextEditionClicked;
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
                _controller.RunEnded -= OnRunEnded;
            }

            if (inputController != null)
            {
                inputController.PullPressed -= OnPullRequested;
                inputController.ClampKeyPressed -= OnClampRequested;
                inputController.PausePressed -= OnPauseToggleRequested;
                inputController.ToggleCycleLeftPressed -= OnToggleCycleLeft;
                inputController.ToggleCycleRightPressed -= OnToggleCycleRight;
                inputController.PointerClickedWorld -= OnPointerClickedWorld;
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
                hud.ClampClicked -= OnClampRequested;
                hud.CycleModeClicked -= OnCycleModeSelectedFromHud;
                hud.GuillotineDigitClicked -= OnGuillotineDigitChosen;
                hud.BuyUpgradeClicked -= OnBuyUpgradeClicked;
                hud.NextEditionClicked -= OnNextEditionClicked;
                hud.MusicVolumeChanged -= OnMusicVolumeChanged;
                hud.SfxVolumeChanged -= OnSfxVolumeChanged;
                hud.DitherToggled -= OnDitherToggled;
            }
        }

        private bool IsBusy()
        {
            return _chopInFlight || (rig != null && rig.IsAnimating);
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
            if (bunkerAudio != null)
            {
                bunkerAudio.SetPausedDuck(false);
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
            if (bunkerAudio != null)
            {
                bunkerAudio.SetPausedDuck(false);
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
                _controller.ContinueAfterProofCheck();
                return;
            }

            PullResult result = _controller.PullPress();
            if (result == null)
            {
                return;
            }

            if (rig != null)
            {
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

        private void OnClampRequested(int col)
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            _controller.ToggleClamp(col);
        }

        private void OnToggleCycleLeft()
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.CycleSelect)
            {
                _controller.SelectCycleMode(CycleMode.FullPress);
            }
        }

        private void OnToggleCycleRight()
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            if (_controller.Phase == RunPhase.CycleSelect)
            {
                _controller.SelectCycleMode(CycleMode.ShortEdition);
            }
        }

        private void OnCycleModeSelectedFromHud(CycleMode mode)
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            _controller.SelectCycleMode(mode);
        }

        private void OnPointerClickedWorld(Vector2 screenPos)
        {
            if (_isPaused || IsBusy() || _controller == null || rig == null)
            {
                return;
            }
            if (_controller.Phase != RunPhase.ReadyToPull && _controller.Phase != RunPhase.Overtime)
            {
                return;
            }

            int clampCol;
            bool hitLever;
            if (!rig.TryRaycastInteractable(screenPos, out clampCol, out hitLever))
            {
                return;
            }

            if (hitLever)
            {
                OnPullRequested();
            }
            else if (clampCol >= 0)
            {
                _controller.ToggleClamp(clampCol);
            }
        }

        private void OnGuillotineDigitChosen(HandSide side, int digitIndex)
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            if (_controller.Phase != RunPhase.GuillotineChoice)
            {
                return;
            }

            _chopInFlight = true;
            if (hud != null)
            {
                hud.SetModalInteractable(false);
                hud.ApplySnapshot(_controller.GetSnapshot(), true);
            }

            if (rig != null)
            {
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

        private void OnBuyUpgradeClicked(string upgradeId)
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            _controller.BuyStampUpgrade(upgradeId);
        }

        private void OnNextEditionClicked()
        {
            if (_isPaused || IsBusy() || _controller == null)
            {
                return;
            }
            _controller.ContinueAfterProofCheck();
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
        }

        private void OnControllerStateChanged(SliceSnapshot snap)
        {
            if (rig != null)
            {
                rig.UpdateFromSnapshot(snap);
            }
            if (hud != null)
            {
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
            if (rig != null)
            {
                rig.UpdateFromSnapshot(snap);
            }
            if (hud != null)
            {
                hud.ApplySnapshot(snap, IsBusy());
            }
        }
    }
}
