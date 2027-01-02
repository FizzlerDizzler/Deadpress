using System;
using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Deadpress.Presentation
{
    public enum ShellScreen
    {
        Title = 0,
        Playing = 1,
        Paused = 2,
        Ended = 3
    }

    /// <summary>
    /// Slim modal-free HUD rendered by dedicated Layer-5 orthographic and Layer-30 perspective
    /// Base overlay cameras into native-res RenderTextures composited by BunkerDitherRendererFeature
    /// after pixel snap and dither. Styled strictly from DeadpressPalette.
    /// </summary>
    [DisallowMultipleComponent]
    public class BunkerShellHUD : MonoBehaviour
    {
        public const int CrispWorldTextLayer = 30;
        private const int UiLayer = 5;
        private const float OverlayCanvasPlaneDistance = 1.0f;
        private const float FallbackCanvasPlaneDistance = 0.42f;
        private const float OverlayFadeDuration = 0.30f;

        private Camera _mainCamera;
        private int _mainCameraBaseMask = -1;
        private Camera _worldTextCamera;
        private RenderTexture _worldTextRT;
        private Camera _uiOverlayCamera;
        private RenderTexture _uiOverlayRT;
        private bool _lastDitherEnabled = true;

        private Canvas _canvas;
        private SafeAreaFitter _safeArea;
        private TMP_FontAsset _font;
        private Texture2D _solidTex;
        private Sprite _solidSprite;

        private ShellScreen _screen = ShellScreen.Title;
        private SliceSnapshot _lastSnapshot;
        private BunkerStation _currentStation = BunkerStation.CenterPress;
        private bool _hideNavArrows;

        private bool _hasHoverTooltip;
        private string _hoverTitle = string.Empty;
        private string _hoverDetail = string.Empty;
        private bool _hoverAlert;

        // Top-level screen groups
        private GameObject _titleGroup;
        private GameObject _playingGroup;
        private GameObject _pausedGroup;
        private CanvasGroup _pausedCanvasGroup;
        private float _pausedAlpha;
        private GameObject _endedGroup;
        private CanvasGroup _endedCanvasGroup;
        private float _endedAlpha;

        // Title controls
        private TextMeshProUGUI _titleMuteLabel;
        private TextMeshProUGUI _titleSeedLabel;
        private Button[] _titleLoadoutButtons;
        private Image[] _titleLoadoutFills;
        private TextMeshProUGUI[] _titleLoadoutLabels;

        // Playing slim perimeter HUD
        private TextMeshProUGUI _editionCycleText;
        private TextMeshProUGUI _fusePipsText;
        private TextMeshProUGUI _overtimeTagText;
        private TextMeshProUGUI _impressionsText;
        private RectTransform _progressFillRect;
        private GameObject _decreePillGo;
        private TextMeshProUGUI _decreePillText;

        private Button[] _sundryButtons;
        private Image[] _sundryFills;
        private TextMeshProUGUI[] _sundryLabels;

        private TextMeshProUGUI _pullsAndMultText;
        private TextMeshProUGUI _jamAndStampsText;
        private TextMeshProUGUI _handsSummaryText;
        private GameObject _overdriveBadgeGo;
        private TextMeshProUGUI _overdriveBadgeText;

        private Button _navLeftButton;
        private TextMeshProUGUI _navLeftLabel;
        private Button _navRightButton;
        private TextMeshProUGUI _navRightLabel;

        private TextMeshProUGUI _statusText;
        private Image _statusBg;
        private Button _pullButton;
        private Image _pullButtonFill;
        private TextMeshProUGUI _pullButtonLabel;
        private Button _dispatchButton;
        private Image _dispatchButtonFill;
        private Image[] _dispatchBorders;
        private TextMeshProUGUI _dispatchButtonLabel;
        private Button[] _clampButtons;
        private Image[] _clampFills;
        private TextMeshProUGUI[] _clampLabels;

        // Paused controls
        private Slider _musicSlider;
        private TextMeshProUGUI _musicValueText;
        private Slider _sfxSlider;
        private TextMeshProUGUI _sfxValueText;
        private Toggle _ditherToggle;
        private TextMeshProUGUI _ditherLabelText;

        // Ended controls
        private TextMeshProUGUI _endedHeaderText;
        private TextMeshProUGUI _endedStatsText;
        private Button _playAgainButton;
        private Button _endlessOvertimeButton;

        private bool _built;

        public event Action BeginShiftClicked;
        public event Action MuteClicked;
        public event Action SeedModeToggled;
        public event Action PauseClicked;
        public event Action ResumeClicked;
        public event Action RestartClicked;
        public event Action QuitClicked;
        public event Action PlayAgainClicked;
        public event Action EndlessOvertimeClicked;
        public event Action PullClicked;
        public event Action EarlyDispatchClicked;
        public event Action<int> ClampClicked;
        public event Action<int> StationTurnClicked;
        public event Action<int> SundryClicked;
        public event Action<ShiftLoadoutId> LoadoutSelected;
        public event Action<float> MusicVolumeChanged;
        public event Action<float> SfxVolumeChanged;
        public event Action<bool> DitherToggled;

        public ShellScreen CurrentScreen
        {
            get { return _screen; }
        }

        public Canvas CanvasComponent
        {
            get { return _canvas; }
        }

        public SafeAreaFitter SafeArea
        {
            get { return _safeArea; }
        }

        public Camera WorldTextCamera
        {
            get { return _worldTextCamera; }
        }

        public Camera UiOverlayCamera
        {
            get { return _uiOverlayCamera; }
        }

        public RenderTexture UiOverlayTexture
        {
            get { return _uiOverlayRT; }
        }

        public RenderTexture WorldTextOverlayTexture
        {
            get { return _worldTextRT; }
        }

        public void BuildHud(Camera uiCamera, ProceduralNoirTextures tex)
        {
            TeardownHud();
            ResolveFont();
            CreateSolidSprite();

            _mainCamera = uiCamera != null ? uiCamera : Camera.main;
            if (_mainCamera != null)
            {
                _mainCameraBaseMask = _mainCamera.cullingMask | (1 << UiLayer) | (1 << CrispWorldTextLayer);
            }

            CreateUiOverlayCameraAndTarget();

            GameObject canvasGo = new GameObject("BunkerCanvas");
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _uiOverlayCamera != null ? _uiOverlayCamera : _mainCamera;
            _canvas.planeDistance = _uiOverlayCamera != null ? OverlayCanvasPlaneDistance : FallbackCanvasPlaneDistance;
            _canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            RectTransform safeRt = safeGo.AddComponent<RectTransform>();
            StretchFull(safeRt);
            _safeArea = safeGo.AddComponent<SafeAreaFitter>();
            _safeArea.RefreshFromScreen();

            BuildTitleOverlay(safeRt);
            BuildPlayingHud(safeRt);
            BuildPausedOverlay(safeRt);
            BuildEndedOverlay(safeRt);

            SetLayerRecursively(canvasGo, UiLayer);

            _built = true;
            _lastDitherEnabled = !BunkerDitherRendererFeature.EffectEnabled;
            SyncOverlayCameraMode(BunkerDitherRendererFeature.EffectEnabled);
            UpdateStationNavButtons();
            SetScreen(ShellScreen.Title, true);
            RenderCrispUiNow();
        }

        private void OnDestroy()
        {
            TeardownHud();
        }

        private void Update()
        {
            if (!_built)
            {
                return;
            }

            if (BunkerDitherRendererFeature.EffectEnabled != _lastDitherEnabled)
            {
                SyncOverlayCameraMode(BunkerDitherRendererFeature.EffectEnabled);
            }
            EnsureOverlayTargetMatchesScreen();

            float dt = Time.unscaledDeltaTime;
            float fadeRate = dt / OverlayFadeDuration;

            if (_pausedGroup != null && _pausedCanvasGroup != null)
            {
                float target = _screen == ShellScreen.Paused ? 1f : 0f;
                if (!Mathf.Approximately(_pausedAlpha, target))
                {
                    _pausedAlpha = Mathf.MoveTowards(_pausedAlpha, target, fadeRate);
                    _pausedCanvasGroup.alpha = Ease.OutCubic(_pausedAlpha);
                    if (_pausedAlpha <= 0.001f && _screen != ShellScreen.Paused)
                    {
                        _pausedGroup.SetActive(false);
                    }
                }
            }

            if (_endedGroup != null && _endedCanvasGroup != null)
            {
                float target = _screen == ShellScreen.Ended ? 1f : 0f;
                if (!Mathf.Approximately(_endedAlpha, target))
                {
                    _endedAlpha = Mathf.MoveTowards(_endedAlpha, target, fadeRate);
                    _endedCanvasGroup.alpha = Ease.OutCubic(_endedAlpha);
                    if (_endedAlpha <= 0.001f && _screen != ShellScreen.Ended)
                    {
                        _endedGroup.SetActive(false);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (!_built)
            {
                return;
            }
            SyncWorldTextCameraPose();
        }

        public void SyncWorldTextCameraPose()
        {
            if (_worldTextCamera == null)
            {
                return;
            }
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }
            if (_mainCamera == null)
            {
                return;
            }

            _worldTextCamera.transform.position = _mainCamera.transform.position;
            _worldTextCamera.transform.rotation = _mainCamera.transform.rotation;
            _worldTextCamera.fieldOfView = _mainCamera.fieldOfView;
            _worldTextCamera.nearClipPlane = _mainCamera.nearClipPlane;
            _worldTextCamera.farClipPlane = _mainCamera.farClipPlane;
            _worldTextCamera.aspect = _mainCamera.aspect;
        }

        public void SyncOverlayCameraMode(bool ditherEnabled)
        {
            _lastDitherEnabled = ditherEnabled;
            if (!_built)
            {
                return;
            }

            int overlayMask = (1 << UiLayer) | (1 << CrispWorldTextLayer);
            if (ditherEnabled && _uiOverlayCamera != null && _uiOverlayRT != null)
            {
                EnsureOverlayTargetMatchesScreen();
                BunkerDitherRendererFeature.CrispUiOverlayPremultiplied = true;
                BunkerDitherRendererFeature.CrispUiOverlayTexture = _uiOverlayRT;
                _uiOverlayCamera.targetTexture = _uiOverlayRT;
                _uiOverlayCamera.enabled = true;

                if (_worldTextCamera != null && _worldTextRT != null)
                {
                    SyncWorldTextCameraPose();
                    _worldTextCamera.cullingMask = 1 << CrispWorldTextLayer;
                    _worldTextCamera.targetTexture = _worldTextRT;
                    bool worldTextActive = _screen == ShellScreen.Playing;
                    _worldTextCamera.enabled = worldTextActive;
                    BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = worldTextActive ? _worldTextRT : null;
                }
                else
                {
                    if (_worldTextCamera != null)
                    {
                        _worldTextCamera.enabled = false;
                    }
                    BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;
                }

                if (_canvas != null)
                {
                    _canvas.worldCamera = _uiOverlayCamera;
                    _canvas.planeDistance = OverlayCanvasPlaneDistance;
                }
                if (_mainCamera != null)
                {
                    _mainCamera.cullingMask = _mainCameraBaseMask & ~overlayMask;
                }
            }
            else
            {
                BunkerDitherRendererFeature.CrispUiOverlayTexture = null;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;
                if (_worldTextCamera != null)
                {
                    _worldTextCamera.enabled = false;
                }
                if (_uiOverlayCamera != null)
                {
                    _uiOverlayCamera.enabled = false;
                }
                if (_mainCamera != null)
                {
                    _mainCamera.cullingMask = _mainCameraBaseMask | overlayMask;
                    if (_canvas != null)
                    {
                        _canvas.worldCamera = _mainCamera;
                        _canvas.planeDistance = FallbackCanvasPlaneDistance;
                    }
                }
            }
        }

        public void RenderCrispUiNow()
        {
            if (!_built)
            {
                return;
            }

            EnsureOverlayTargetMatchesScreen();
            SyncWorldTextCameraPose();
            Canvas.ForceUpdateCanvases();

            bool ditherEnabled = BunkerDitherRendererFeature.EffectEnabled;
            if (ditherEnabled)
            {
                BunkerDitherRendererFeature.CrispUiOverlayPremultiplied = true;
                bool worldTextActive = _worldTextCamera != null && _worldTextRT != null && _worldTextCamera.enabled;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = worldTextActive ? _worldTextRT : null;
                BunkerDitherRendererFeature.CrispUiOverlayTexture = (_uiOverlayCamera != null && _uiOverlayRT != null) ? _uiOverlayRT : null;

                if (worldTextActive)
                {
                    _worldTextCamera.targetTexture = _worldTextRT;
                    _worldTextCamera.Render();
                }
                if (_uiOverlayCamera != null && _uiOverlayRT != null && _uiOverlayCamera.enabled)
                {
                    _uiOverlayCamera.targetTexture = _uiOverlayRT;
                    _uiOverlayCamera.Render();
                }
            }
        }

        public void SetScreen(ShellScreen screen, bool immediate = false)
        {
            _screen = screen;
            if (!_built)
            {
                return;
            }

            _titleGroup.SetActive(screen == ShellScreen.Title);
            _playingGroup.SetActive(screen == ShellScreen.Playing || screen == ShellScreen.Paused);

            if (screen == ShellScreen.Paused)
            {
                _pausedGroup.SetActive(true);
                _pausedCanvasGroup.blocksRaycasts = true;
                _pausedCanvasGroup.interactable = true;
                if (immediate)
                {
                    _pausedAlpha = 1f;
                    _pausedCanvasGroup.alpha = 1f;
                }
            }
            else
            {
                _pausedCanvasGroup.blocksRaycasts = false;
                _pausedCanvasGroup.interactable = false;
                if (immediate)
                {
                    _pausedAlpha = 0f;
                    _pausedCanvasGroup.alpha = 0f;
                    _pausedGroup.SetActive(false);
                }
            }

            if (screen == ShellScreen.Ended)
            {
                _endedGroup.SetActive(true);
                _endedCanvasGroup.blocksRaycasts = true;
                _endedCanvasGroup.interactable = true;
                if (immediate)
                {
                    _endedAlpha = 1f;
                    _endedCanvasGroup.alpha = 1f;
                }
            }
            else
            {
                _endedCanvasGroup.blocksRaycasts = false;
                _endedCanvasGroup.interactable = false;
                if (immediate)
                {
                    _endedAlpha = 0f;
                    _endedCanvasGroup.alpha = 0f;
                    _endedGroup.SetActive(false);
                }
            }

            if (_worldTextCamera != null)
            {
                bool worldTextActive = _lastDitherEnabled && _screen == ShellScreen.Playing && _worldTextRT != null;
                _worldTextCamera.enabled = worldTextActive;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = worldTextActive ? _worldTextRT : null;
            }

            UpdateStationNavButtons();
        }

        public void SetStationContext(BunkerStation station, bool hideNavArrows)
        {
            _currentStation = station;
            _hideNavArrows = hideNavArrows;
            if (_built)
            {
                UpdateStationNavButtons();
            }
        }

        public void SetHoverTooltip(string title, string detail, bool alert = false)
        {
            _hasHoverTooltip = !string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(detail);
            _hoverTitle = title ?? string.Empty;
            _hoverDetail = detail ?? string.Empty;
            _hoverAlert = alert;
            if (_built)
            {
                RefreshStatusBarText();
            }
        }

        public void ClearHoverTooltip()
        {
            if (!_hasHoverTooltip)
            {
                return;
            }
            _hasHoverTooltip = false;
            _hoverTitle = string.Empty;
            _hoverDetail = string.Empty;
            _hoverAlert = false;
            if (_built)
            {
                RefreshStatusBarText();
            }
        }

        public void SetMuteState(bool muted)
        {
            if (_titleMuteLabel != null)
            {
                _titleMuteLabel.text = muted ? "SOUND: OFF" : "SOUND: ON";
            }
        }

        public void SetSeedToggleState(bool fixedSeed, uint defaultSeed)
        {
            if (_titleSeedLabel != null)
            {
                _titleSeedLabel.text = fixedSeed ? ("SEED: #" + defaultSeed) : "SEED: RANDOM";
            }
        }

        public void SetAudioSliderValues(float musicVol, float sfxVol)
        {
            if (_musicSlider != null)
            {
                _musicSlider.SetValueWithoutNotify(Mathf.Clamp01(musicVol));
            }
            if (_musicValueText != null)
            {
                _musicValueText.text = Mathf.RoundToInt(Mathf.Clamp01(musicVol) * 100f) + "%";
            }
            if (_sfxSlider != null)
            {
                _sfxSlider.SetValueWithoutNotify(Mathf.Clamp01(sfxVol));
            }
            if (_sfxValueText != null)
            {
                _sfxValueText.text = Mathf.RoundToInt(Mathf.Clamp01(sfxVol) * 100f) + "%";
            }
        }

        public void SetDitherToggleValue(bool enabled)
        {
            if (_ditherToggle != null)
            {
                _ditherToggle.SetIsOnWithoutNotify(enabled);
            }
            if (_ditherLabelText != null)
            {
                _ditherLabelText.text = enabled ? "ON" : "OFF";
                _ditherLabelText.color = enabled ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
            }
        }

        public void ApplySnapshot(SliceSnapshot snap, bool isBusyAnimating = false)
        {
            _lastSnapshot = snap;
            if (!_built || snap == null)
            {
                return;
            }

            // Top-left panel: Act / Edition / Cycle / Fuses / Impressions / Decree PenaltyTag pill
            string actRoman = snap.ActNumber == 3 ? "III" : (snap.ActNumber == 2 ? "II" : "I");
            _editionCycleText.text = "ACT " + actRoman + "/III - ED " + snap.EditionNumber + "/" + snap.TotalEditions + " - CYC " + snap.CycleNumber;
            int fRec = snap.BreakerState != null ? snap.BreakerState.FusesRecovered : 0;
            int fReq = snap.BreakerState != null ? snap.BreakerState.TotalFusesRequired : PressConstants.TotalFusesForEscape;
            if (_fusePipsText != null)
            {
                _fusePipsText.text = "FUSES " + fRec + "/" + fReq + (fRec >= fReq ? "!" : "");
                _fusePipsText.color = fRec >= fReq ? DeadpressPalette.CensorRed : (fRec > 0 ? DeadpressPalette.TungstenAmber : DeadpressPalette.AgedNewsprint);
            }
            _overtimeTagText.gameObject.SetActive(snap.IsOvertime || snap.Phase == RunPhase.Overtime);

            int target = Mathf.Max(1, snap.CurrentCheckpointTarget);
            int curImp = snap.TotalCurrentImpressions;
            _impressionsText.text = "IMP " + curImp + " / " + target;

            float ratio = Mathf.Clamp01(curImp / (float)target);
            _progressFillRect.anchorMin = Vector2.zero;
            _progressFillRect.anchorMax = new Vector2(ratio, 1f);
            _progressFillRect.offsetMin = Vector2.zero;
            _progressFillRect.offsetMax = Vector2.zero;

            if (snap.ActiveDecree != null)
            {
                _decreePillGo.SetActive(true);
                _decreePillText.text = snap.ActiveDecree.PenaltyTag.ToUpperInvariant();
            }
            else
            {
                _decreePillGo.SetActive(false);
            }

            // Top-right panel: Pulls / Blood-Ink / Overdrive / Jam / Stamps / Hands
            _pullsAndMultText.text = "PULLS " + snap.PullsRemaining + "/" + snap.PullsTotal
                + "  BI x" + snap.BloodInkMult.ToString("0.00");
            int jamPct = Mathf.RoundToInt(snap.CurrentJamChance * 100f);
            _jamAndStampsText.text = "JAM " + jamPct + "%   STAMPS " + snap.BrassStamps;
            _handsSummaryText.text = "L:" + snap.LeftFunctionalDigits + "  R:" + snap.RightFunctionalDigits
                + "  HOLD:" + snap.ClampsOwned;

            bool overdrive = snap.IsBloodInkOverdrive;
            _overdriveBadgeGo.SetActive(overdrive);
            if (overdrive)
            {
                _overdriveBadgeText.text = "OVERDRIVE +" + snap.BloodInkOverdriveBonus.ToString("0.00") + "x";
            }

            // Status / tooltip bar
            RefreshStatusBarText();

            // Title Loadout button highlight
            if (_titleLoadoutFills != null)
            {
                ShiftLoadoutId[] ids =
                {
                    ShiftLoadoutId.NightDeskStandard,
                    ShiftLoadoutId.IronHandVeteran,
                    ShiftLoadoutId.UndergroundSaboteur
                };
                for (int i = 0; i < _titleLoadoutFills.Length; i++)
                {
                    bool active = snap.SelectedLoadout == ids[i];
                    _titleLoadoutFills[i].color = active ? DeadpressPalette.TungstenAmber : DeadpressPalette.PittedIron;
                    _titleLoadoutLabels[i].color = active ? DeadpressPalette.BunkerVoid : DeadpressPalette.AgedNewsprint;
                }
            }

            // Compact 3-slot Sundries strip
            if (_sundryButtons != null)
            {
                int ownedCount = snap.OwnedSundries != null ? snap.OwnedSundries.Count : 0;
                for (int i = 0; i < _sundryButtons.Length; i++)
                {
                    bool has = i < ownedCount;
                    _sundryButtons[i].interactable = has && !isBusyAnimating;
                    if (has)
                    {
                        SundryDef sd = snap.OwnedSundries[i];
                        _sundryFills[i].color = DeadpressPalette.DarkBrass;
                        _sundryLabels[i].color = DeadpressPalette.LampHot;
                        _sundryLabels[i].text = "S" + (i + 1) + ": " + HudShortSundryName(sd.Id);
                    }
                    else
                    {
                        _sundryFills[i].color = DeadpressPalette.CharcoalIron;
                        _sundryLabels[i].color = DeadpressPalette.DarkBrass;
                        _sundryLabels[i].text = "S" + (i + 1) + ": EMPTY";
                    }
                }
            }

            // Pull button
            bool cycleSelect = snap.Phase == RunPhase.CycleSelect;
            bool editionCleared = snap.Phase == RunPhase.EditionCleared;
            bool dispatchBoard = snap.Phase == RunPhase.DispatchBoard;
            bool pullReady = (snap.CanPull || cycleSelect || editionCleared) && !dispatchBoard && !isBusyAnimating;
            _pullButton.interactable = pullReady;
            _pullButtonFill.color = pullReady ? DeadpressPalette.TarnishedBrass : DeadpressPalette.CharcoalIron;
            _pullButtonLabel.color = pullReady ? DeadpressPalette.BunkerVoid : DeadpressPalette.AgedNewsprint;
            if (isBusyAnimating)
            {
                _pullButtonLabel.text = "STAMPING...";
            }
            else if (dispatchBoard)
            {
                _pullButtonLabel.text = "DISPATCH LANE";
            }
            else if (cycleSelect)
            {
                _pullButtonLabel.text = "ARM & PULL [SPC]";
            }
            else if (editionCleared)
            {
                _pullButtonLabel.text = "NEXT ED [SPC]";
            }
            else
            {
                _pullButtonLabel.text = "PULL [SPACE]";
            }

            // Early Dispatch button (mirrors 3D plunger for keyboard/touch accessibility)
            bool canDispatch = snap.CanLockInEarly && !isBusyAnimating;
            _dispatchButton.interactable = canDispatch;
            _dispatchButtonFill.color = canDispatch ? DeadpressPalette.TungstenAmber : DeadpressPalette.CharcoalIron;
            _dispatchButtonLabel.color = canDispatch ? DeadpressPalette.BunkerVoid : DeadpressPalette.DarkBrass;
            _dispatchButtonLabel.text = canDispatch
                ? "DISPATCH +" + snap.EarlyLockInBonusStamps + " ST"
                : "DISPATCH [RET]";
            Color dispBorder = canDispatch ? DeadpressPalette.LampHot : DeadpressPalette.DarkBrass;
            for (int b = 0; b < _dispatchBorders.Length; b++)
            {
                _dispatchBorders[b].color = dispBorder;
            }

            // 5 compact clamp toggles
            bool lockClamps = snap.HandPenalties != null && snap.HandPenalties.ColumnHoldDisabled;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                bool held = snap.HeldColumns != null && col < snap.HeldColumns.Count && snap.HeldColumns[col];
                bool canToggle = snap.CanToggleClamp && !isBusyAnimating;
                _clampButtons[col].interactable = canToggle;
                if (lockClamps)
                {
                    _clampFills[col].color = DeadpressPalette.BloodInk;
                    _clampLabels[col].color = DeadpressPalette.AgedNewsprint;
                    _clampLabels[col].text = "C" + (col + 1) + " X";
                }
                else if (held)
                {
                    _clampFills[col].color = snap.CurrentJamChance >= 0.27f
                        ? DeadpressPalette.CensorRed
                        : DeadpressPalette.TungstenAmber;
                    _clampLabels[col].color = DeadpressPalette.BunkerVoid;
                    _clampLabels[col].text = "C" + (col + 1) + " ON";
                }
                else
                {
                    _clampFills[col].color = DeadpressPalette.PittedIron;
                    _clampLabels[col].color = canToggle ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    _clampLabels[col].text = "C" + (col + 1) + " [" + (col + 1) + "]";
                }
            }

            // Hide nav arrows automatically during GuillotineChoice
            UpdateStationNavButtons();

            // Ended stats ledger
            if (snap.Phase == RunPhase.Victory || snap.Phase == RunPhase.TrueVictory || snap.Phase == RunPhase.GameOver)
            {
                bool trueWin = snap.Phase == RunPhase.TrueVictory;
                bool victory = snap.Phase == RunPhase.Victory || trueWin;
                if (trueWin)
                {
                    _endedHeaderText.text = "TRUE ENDING -- UNREDACTED EDITION";
                    _endedHeaderText.color = DeadpressPalette.TungstenAmber;
                }
                else if (victory)
                {
                    _endedHeaderText.text = "FINAL PROOF CLEARED";
                    _endedHeaderText.color = DeadpressPalette.LampHot;
                }
                else
                {
                    _endedHeaderText.text = "PRESS INCAPACITATED";
                    _endedHeaderText.color = DeadpressPalette.CensorRed;
                }

                int fRecEnd = snap.BreakerState != null ? snap.BreakerState.FusesRecovered : 0;
                int slugCount = snap.ActiveSlugs != null ? snap.ActiveSlugs.Count : 0;
                RunLedgerSummary l = snap.RunLedger;
                int dieBonus = l != null ? l.DieAndTemperBonusImpressions : 0;
                int boBurned = l != null ? l.ImpressionsBurnedByBlackouts : 0;
                int jams = l != null ? l.PullsLostToJams : 0;
                int nudges = l != null ? l.IndexingNudgesUsed : 0;
                int shaves = l != null ? l.MatrixShavesApplied : 0;
                int tempers = l != null ? l.CellsTempered : 0;
                int dirs = l != null ? (l.BureauDirectivesClaimed + l.UndergroundDirectivesClaimed) : 0;
                string topContrib = l != null ? l.TopContributorSummary : "Standard Press Lines";
                _endedStatsText.text =
                    "SEED #" + snap.Seed + "  |  ACT " + snap.ActNumber + "  |  ED " + snap.EditionNumber + "/" + snap.TotalEditions + "  |  FUSES " + fRecEnd + "/3\n"
                    + "IMPRESSIONS: " + snap.TotalCurrentImpressions + "  (BEST " + snap.BestPullScore + ", DIE/TEMP +" + dieBonus + ")\n"
                    + "HAZARDS: " + boBurned + " BURNED  |  " + jams + " JAMS  |  " + nudges + " RATCHETS\n"
                    + "CRAFT: " + shaves + " SHAVES  |  " + tempers + " TEMPERS  |  " + dirs + " WIRES  |  " + slugCount + " SLUGS\n"
                    + "FLESH: " + snap.TotalSeveredDigits + "/" + PressConstants.TotalDigits + " LOST  |  PEAK BI x" + snap.BloodInkMult.ToString("0.00") + "\n"
                    + "TOP HIT: " + topContrib.ToUpperInvariant();

                if (_endlessOvertimeButton != null)
                {
                    _endlessOvertimeButton.gameObject.SetActive(victory);
                }
                if (_playAgainButton != null)
                {
                    RectTransform paRt = _playAgainButton.GetComponent<RectTransform>();
                    paRt.anchoredPosition = victory ? new Vector2(-148f, -176f) : new Vector2(0f, -176f);
                    paRt.sizeDelta = victory ? new Vector2(268f, 56f) : new Vector2(360f, 56f);
                }
            }
        }

        private static string HudShortSundryName(SundryId id)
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

        private static string StationNavName(BunkerStation station)
        {
            switch (station)
            {
                case BunkerStation.LeftCrucible: return "CRUCIBLE";
                case BunkerStation.RightDumbwaiter: return "DUMBWAITER";
                case BunkerStation.RearBreakerPanel: return "BREAKER";
                default: return "PRESS";
            }
        }

        private void UpdateStationNavButtons()
        {
            if (_navLeftButton == null || _navRightButton == null)
            {
                return;
            }

            bool guilActive = _lastSnapshot != null && _lastSnapshot.Phase == RunPhase.GuillotineChoice;
            bool showNav = _screen == ShellScreen.Playing && !_hideNavArrows && !guilActive;

            _navLeftButton.gameObject.SetActive(showNav);
            _navRightButton.gameObject.SetActive(showNav);

            if (showNav)
            {
                BunkerStation prev = (BunkerStation)(((int)_currentStation + 3) % 4);
                BunkerStation next = (BunkerStation)(((int)_currentStation + 1) % 4);
                _navLeftLabel.text = "< " + StationNavName(prev) + " [Q]";
                _navRightLabel.text = StationNavName(next) + " [E] >";
            }
        }

        private void RefreshStatusBarText()
        {
            if (_statusText == null || _statusBg == null)
            {
                return;
            }

            if (_hasHoverTooltip)
            {
                string combined = string.IsNullOrEmpty(_hoverDetail)
                    ? _hoverTitle
                    : _hoverTitle + " -- " + _hoverDetail;
                _statusText.text = combined.ToUpperInvariant();
                _statusText.color = _hoverAlert ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                _statusBg.color = _hoverAlert ? DeadpressPalette.BloodInk : DeadpressPalette.PittedIron;
                return;
            }

            if (_lastSnapshot == null)
            {
                _statusText.text = "PRESS AWAITS OPERATOR.";
                _statusText.color = DeadpressPalette.AgedNewsprint;
                _statusBg.color = DeadpressPalette.BunkerVoid;
                return;
            }

            bool alert = _lastSnapshot.Phase == RunPhase.GuillotineChoice
                || _lastSnapshot.IsOvertime
                || (_lastSnapshot.LastPull != null
                    && _lastSnapshot.LastPull.TriggeredBlackout
                    && !_lastSnapshot.LastPull.BlackoutBypassed);

            string msg = BuildStatusSummary(_lastSnapshot);
            _statusText.text = msg.ToUpperInvariant();
            _statusText.color = alert ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
            _statusBg.color = alert ? DeadpressPalette.BloodInk : DeadpressPalette.BunkerVoid;
        }

        private static string BuildStatusSummary(SliceSnapshot snap)
        {
            if (snap.Phase == RunPhase.GuillotineChoice)
            {
                return "GUILLOTINE: HOVER AND CLICK " + snap.PendingGuillotineChops
                    + " DIGIT" + (snap.PendingGuillotineChops == 1 ? "" : "S") + " UNDER THE BLADE.";
            }
            if (snap.Phase == RunPhase.CycleSelect)
            {
                return "FLIP LEFT GEAR LEVER (FULL / SHORT), THEN PULL RIGHT ARM [SPACE].";
            }
            if (snap.Phase == RunPhase.EditionCleared)
            {
                return "EDITION CLEARED -- VISIT DUMBWAITER [E] TO REQUISITION & DISPATCH NEXT EDITION.";
            }
            if (snap.Phase == RunPhase.DispatchBoard)
            {
                return "EDITION CLEARED -- SELECT 1 OF 3 PNEUMATIC DISPATCH LANES ON DUMBWAITER [E].";
            }
            if (snap.Phase == RunPhase.TrueVictory)
            {
                return "TRUE ENDING -- UNREDACTED EDITION TRANSMITTED.";
            }
            if (snap.LastPull != null && snap.LastPull.PatternHits != null && snap.LastPull.PatternHits.Count > 0)
            {
                PatternHit best = snap.LastPull.PatternHits[snap.LastPull.PatternHits.Count - 1];
                string extra = snap.LastPull.IsCol5NearMiss ? " | COL 5 NEAR-MISS" : string.Empty;
                return snap.LastStatusMessage + " [" + best.PatternName.ToUpperInvariant() + " +" + best.Score + "]" + extra;
            }
            if (snap.LastPull != null && snap.LastPull.IsCol5NearMiss && snap.Phase == RunPhase.ReadyToPull)
            {
                return snap.LastStatusMessage + " | COL 5 NEAR-MISS!";
            }
            return snap.LastStatusMessage;
        }

        private static RenderTexture CreateOverlayRenderTexture(string name, int w, int h)
        {
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.name = name;
            rt.filterMode = FilterMode.Bilinear;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            rt.Create();
            return rt;
        }

        private void CreateUiOverlayCameraAndTarget()
        {
            int w = Mathf.Max(64, Screen.width);
            int h = Mathf.Max(64, Screen.height);
            _worldTextRT = CreateOverlayRenderTexture("RT_CrispWorldTextOverlay", w, h);
            _uiOverlayRT = CreateOverlayRenderTexture("RT_CrispUiOverlay", w, h);

            GameObject worldTextCamGo = new GameObject("CrispWorldTextOverlayCamera");
            worldTextCamGo.layer = CrispWorldTextLayer;
            worldTextCamGo.transform.SetParent(transform, false);

            _worldTextCamera = worldTextCamGo.AddComponent<Camera>();
            _worldTextCamera.orthographic = false;
            _worldTextCamera.cullingMask = 1 << CrispWorldTextLayer;
            _worldTextCamera.clearFlags = CameraClearFlags.SolidColor;
            _worldTextCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _worldTextCamera.allowHDR = false;
            _worldTextCamera.depth = -11f;
            _worldTextCamera.targetTexture = _worldTextRT;
            _worldTextCamera.enabled = false;

            UniversalAdditionalCameraData worldTextData = worldTextCamGo.AddComponent<UniversalAdditionalCameraData>();
            worldTextData.renderType = CameraRenderType.Base;
            worldTextData.renderPostProcessing = false;
            worldTextData.renderShadows = false;
            SyncWorldTextCameraPose();

            GameObject camGo = new GameObject("CrispUiOverlayCamera");
            camGo.layer = UiLayer;
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            camGo.transform.localRotation = Quaternion.identity;

            _uiOverlayCamera = camGo.AddComponent<Camera>();
            _uiOverlayCamera.orthographic = true;
            _uiOverlayCamera.orthographicSize = 5f;
            _uiOverlayCamera.nearClipPlane = 0.1f;
            _uiOverlayCamera.farClipPlane = 20f;
            _uiOverlayCamera.cullingMask = 1 << UiLayer;
            _uiOverlayCamera.clearFlags = CameraClearFlags.SolidColor;
            _uiOverlayCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _uiOverlayCamera.allowHDR = false;
            _uiOverlayCamera.depth = -10f;
            _uiOverlayCamera.targetTexture = _uiOverlayRT;
            _uiOverlayCamera.enabled = false;

            UniversalAdditionalCameraData data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            data.renderShadows = false;
        }

        private static bool EnsureSingleOverlayTarget(
            ref RenderTexture rt,
            string name,
            Camera cam,
            int w,
            int h)
        {
            if (rt != null && rt.width == w && rt.height == h && rt.IsCreated())
            {
                if (cam != null)
                {
                    cam.targetTexture = rt;
                }
                return false;
            }

            if (cam != null)
            {
                cam.targetTexture = null;
            }
            if (rt != null)
            {
                rt.Release();
                SafeDestroy(rt);
            }

            rt = CreateOverlayRenderTexture(name, w, h);
            if (cam != null)
            {
                cam.targetTexture = rt;
            }
            return true;
        }

        private void EnsureOverlayTargetMatchesScreen()
        {
            if (_worldTextCamera == null && _uiOverlayCamera == null)
            {
                return;
            }
            int w = Mathf.Max(64, Screen.width);
            int h = Mathf.Max(64, Screen.height);
            bool recreatedWorld = EnsureSingleOverlayTarget(ref _worldTextRT, "RT_CrispWorldTextOverlay", _worldTextCamera, w, h);
            bool recreatedUi = EnsureSingleOverlayTarget(ref _uiOverlayRT, "RT_CrispUiOverlay", _uiOverlayCamera, w, h);

            if ((recreatedWorld || recreatedUi) && BunkerDitherRendererFeature.EffectEnabled)
            {
                BunkerDitherRendererFeature.CrispUiOverlayPremultiplied = true;
                BunkerDitherRendererFeature.CrispUiOverlayTexture = _uiOverlayRT;
                BunkerDitherRendererFeature.CrispWorldTextOverlayTexture =
                    (_worldTextCamera != null && _worldTextCamera.enabled) ? _worldTextRT : null;
            }
        }

        private void BuildTitleOverlay(RectTransform parent)
        {
            _titleGroup = CreateStretchPanel("TitleOverlay", parent, new Color(0f, 0f, 0f, 0f), false);

            // Top masthead banner (keeps full center 3D press window clear)
            RectTransform topBand = CreatePanel(
                "TitleMasthead",
                _titleGroup.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -18f),
                new Vector2(680f, 130f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            AddText(topBand, "MastheadTitle", "DEADPRESS", 66f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, new Vector2(0f, 16f), new Vector2(640f, 76f));
            AddBar(topBand, "MastheadAccent", new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(440f, 5f), DeadpressPalette.CensorRed);
            AddText(topBand, "MastheadSub", "1924 PRINT BUNKER  --  3-ACT CAMPAIGN", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, -45f), new Vector2(630f, 30f));

            // Bottom action strip with 3 Shift Loadout buttons
            RectTransform bottomBand = CreatePanel(
                "TitleActionBar",
                _titleGroup.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 18f),
                new Vector2(1060f, 152f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            ShiftLoadoutId[] loadoutIds =
            {
                ShiftLoadoutId.NightDeskStandard,
                ShiftLoadoutId.IronHandVeteran,
                ShiftLoadoutId.UndergroundSaboteur
            };
            string[] loadoutLabels = { "NIGHT-DESK", "IRON-HAND", "SABOTEUR" };
            _titleLoadoutButtons = new Button[3];
            _titleLoadoutFills = new Image[3];
            _titleLoadoutLabels = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                ShiftLoadoutId capturedId = loadoutIds[i];
                float lx = -220f + i * 220f;
                Button lb = CreateStyledButton(
                    bottomBand,
                    "LoadoutBtn_" + capturedId,
                    loadoutLabels[i],
                    18f,
                    new Vector2(lx, 44f),
                    new Vector2(204f, 34f),
                    i == 0 ? DeadpressPalette.TungstenAmber : DeadpressPalette.PittedIron,
                    i == 0 ? DeadpressPalette.BunkerVoid : DeadpressPalette.AgedNewsprint,
                    DeadpressPalette.TarnishedBrass,
                    2f,
                    out _titleLoadoutLabels[i],
                    out _titleLoadoutFills[i]);
                lb.onClick.AddListener(() => { LoadoutSelected?.Invoke(capturedId); });
                _titleLoadoutButtons[i] = lb;
            }

            Button beginBtn = CreateStyledButton(
                bottomBand,
                "BeginShiftButton",
                "BEGIN SHIFT",
                28f,
                new Vector2(-205f, -6f),
                new Vector2(310f, 52f),
                DeadpressPalette.DarkBrass,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass,
                4f);
            beginBtn.onClick.AddListener(() => { BeginShiftClicked?.Invoke(); });

            Button seedBtn = CreateStyledButton(
                bottomBand,
                "TitleSeedButton",
                "SEED: RANDOM",
                20f,
                new Vector2(68f, -6f),
                new Vector2(204f, 52f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.AgedNewsprint,
                DeadpressPalette.TarnishedBrass,
                4f,
                out _titleSeedLabel);
            seedBtn.onClick.AddListener(() => { SeedModeToggled?.Invoke(); });

            Button muteBtn = CreateStyledButton(
                bottomBand,
                "TitleMuteButton",
                "SOUND: ON",
                20f,
                new Vector2(288f, -6f),
                new Vector2(196f, 52f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.AgedNewsprint,
                DeadpressPalette.TarnishedBrass,
                4f,
                out _titleMuteLabel);
            muteBtn.onClick.AddListener(() => { MuteClicked?.Invoke(); });

            AddText(
                bottomBand,
                "ControlKeyline",
                "[Q/E] 4 WALLS   [SPACE] PULL   [1-5] CLAMPS   [ENTER/L] DISPATCH   [ESC] PAUSE",
                19f,
                FontStyles.Bold,
                DeadpressPalette.AgedNewsprint,
                TextAlignmentOptions.Center,
                new Vector2(0f, -52f),
                new Vector2(1020f, 28f));
        }

        private void BuildPlayingHud(RectTransform parent)
        {
            _playingGroup = CreateStretchPanel("PlayingOverlay", parent, new Color(0f, 0f, 0f, 0f), false);

            // Top-Left compact status plate (opaque for crisp palette parity under CrispUiOverlayPremultiplied=true)
            RectTransform topLeft = CreatePanel(
                "TopLeftStatus",
                _playingGroup.transform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(14f, -10f),
                new Vector2(448f, 126f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            _editionCycleText = AddText(topLeft, "EditionCycleText", "ACT I/III - ED 1/8 - CYC 1", 19f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Left, new Vector2(-50f, 39f), new Vector2(320f, 26f));
            _fusePipsText = AddText(topLeft, "FusePipsText", "FUSES 0/3", 17f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Right, new Vector2(150f, 39f), new Vector2(118f, 24f));
            _overtimeTagText = AddText(topLeft, "OvertimeTag", "OVERTIME", 17f, FontStyles.Bold, DeadpressPalette.CensorRed, TextAlignmentOptions.Right, new Vector2(150f, 11f), new Vector2(118f, 24f));
            _overtimeTagText.gameObject.SetActive(false);

            _impressionsText = AddText(topLeft, "ImpressionsText", "IMP 0 / 60", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-58f, 10f), new Vector2(298f, 28f));

            RectTransform barTrack = CreatePanel(
                "ProofProgressTrack",
                topLeft,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -16f),
                new Vector2(414f, 14f),
                DeadpressPalette.BunkerVoid,
                DeadpressPalette.DarkBrass,
                2f);
            GameObject fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barTrack, false);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = _solidSprite;
            fillImg.color = DeadpressPalette.TungstenAmber;
            fillImg.raycastTarget = false;
            _progressFillRect = fillGo.GetComponent<RectTransform>();
            _progressFillRect.anchorMin = Vector2.zero;
            _progressFillRect.anchorMax = Vector2.zero;
            _progressFillRect.offsetMin = Vector2.zero;
            _progressFillRect.offsetMax = Vector2.zero;

            RectTransform decreePill = CreatePanel(
                "DecreePenaltyPill",
                topLeft,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -42f),
                new Vector2(414f, 28f),
                DeadpressPalette.BloodInk,
                DeadpressPalette.CensorRed,
                2f);
            _decreePillGo = decreePill.gameObject;
            _decreePillText = AddText(decreePill, "DecreePenaltyText", "DECREE ACTIVE", 18f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, Vector2.zero, new Vector2(400f, 24f));

            // Top-Right compact status + Overdrive + Pause plate
            RectTransform topRight = CreatePanel(
                "TopRightStatus",
                _playingGroup.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-14f, -10f),
                new Vector2(480f, 118f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            _pullsAndMultText = AddText(topRight, "PullsMultText", "PULLS 6/6  BI x1.00", 24f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Left, new Vector2(-62f, 35f), new Vector2(324f, 30f));
            _jamAndStampsText = AddText(topRight, "JamStampsText", "JAM 0%   STAMPS 0", 24f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-62f, 2f), new Vector2(324f, 30f));
            _handsSummaryText = AddText(topRight, "HandsSummaryText", "L:5  R:5  HOLD:2", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-112f, -34f), new Vector2(224f, 30f));

            Button pauseBtn = CreateStyledButton(
                topRight,
                "PauseButton",
                "PAUSE",
                22f,
                new Vector2(170f, 30f),
                new Vector2(110f, 42f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass,
                3f);
            pauseBtn.onClick.AddListener(() => { PauseClicked?.Invoke(); });

            RectTransform overdrivePill = CreatePanel(
                "OverdriveBadge",
                topRight,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(116f, -34f),
                new Vector2(216f, 28f),
                DeadpressPalette.CensorRed,
                DeadpressPalette.LampHot,
                2f);
            _overdriveBadgeGo = overdrivePill.gameObject;
            _overdriveBadgeText = AddText(overdrivePill, "OverdriveText", "OVERDRIVE", 18f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, Vector2.zero, new Vector2(204f, 24f));
            _overdriveBadgeGo.SetActive(false);

            // Compact outer-margin brass station navigation arrows (clear of Decree slip and 3rd mold)
            _navLeftButton = CreateAnchoredButton(
                _playingGroup.transform,
                "NavLeftButton",
                "< CRUCIBLE [Q]",
                16f,
                new Vector2(0f, 0.5f),
                new Vector2(8f, -58f),
                new Vector2(178f, 46f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass,
                3f,
                out _navLeftLabel);
            _navLeftLabel.enableWordWrapping = false;
            _navLeftLabel.enableAutoSizing = false;
            _navLeftButton.onClick.AddListener(() => { StationTurnClicked?.Invoke(-1); });

            _navRightButton = CreateAnchoredButton(
                _playingGroup.transform,
                "NavRightButton",
                "DUMBWAITER [E] >",
                16f,
                new Vector2(1f, 0.5f),
                new Vector2(-8f, -58f),
                new Vector2(184f, 46f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass,
                3f,
                out _navRightLabel);
            _navRightLabel.enableWordWrapping = false;
            _navRightLabel.enableAutoSizing = false;
            _navRightButton.onClick.AddListener(() => { StationTurnClicked?.Invoke(1); });

            // Compact 3-slot Sundries strip flush right-aligned above bottom bar (keeps left 3D Sundries Tray clear)
            RectTransform sundryStrip = CreatePanel(
                "SundriesStrip",
                _playingGroup.transform,
                new Vector2(1f, 0f),
                new Vector2(1f, 0f),
                new Vector2(-16f, 108f),
                new Vector2(414f, 34f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                2f);
            _sundryButtons = new Button[PressConstants.MaxSundrySlots];
            _sundryFills = new Image[PressConstants.MaxSundrySlots];
            _sundryLabels = new TextMeshProUGUI[PressConstants.MaxSundrySlots];
            for (int i = 0; i < PressConstants.MaxSundrySlots; i++)
            {
                int capSlot = i;
                float sx = -134f + i * 134f;
                Button sb = CreateStyledButton(
                    sundryStrip,
                    "SundrySlotBtn_" + i,
                    "S" + (i + 1) + ": EMPTY",
                    15f,
                    new Vector2(sx, 0f),
                    new Vector2(128f, 26f),
                    DeadpressPalette.CharcoalIron,
                    DeadpressPalette.DarkBrass,
                    DeadpressPalette.DarkBrass,
                    2f,
                    out _sundryLabels[i],
                    out _sundryFills[i]);
                sb.onClick.AddListener(() => { SundryClicked?.Invoke(capSlot); });
                sb.interactable = false;
                _sundryButtons[i] = sb;
            }

            // Bottom compact chunky bar (>= 22pt labels on 1280x720, zero thin hairlines)
            RectTransform bottomBar = CreatePanel(
                "BottomControlBar",
                _playingGroup.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 8f),
                new Vector2(1248f, 102f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            GameObject statusBgGo = new GameObject("StatusTooltipStrip");
            statusBgGo.transform.SetParent(bottomBar, false);
            RectTransform sbgRt = statusBgGo.AddComponent<RectTransform>();
            sbgRt.anchorMin = new Vector2(0.5f, 0.5f);
            sbgRt.anchorMax = new Vector2(0.5f, 0.5f);
            sbgRt.anchoredPosition = new Vector2(0f, 25f);
            sbgRt.sizeDelta = new Vector2(1232f, 36f);
            _statusBg = statusBgGo.AddComponent<Image>();
            _statusBg.sprite = _solidSprite;
            _statusBg.color = DeadpressPalette.BunkerVoid;
            _statusBg.raycastTarget = false;

            _statusText = AddText(
                bottomBar,
                "StatusTooltipText",
                "PRESS AWAITS OPERATOR.",
                22f,
                FontStyles.Bold,
                DeadpressPalette.AgedNewsprint,
                TextAlignmentOptions.Center,
                new Vector2(0f, 25f),
                new Vector2(1214f, 34f));

            _clampButtons = new Button[PressConstants.Cols];
            _clampFills = new Image[PressConstants.Cols];
            _clampLabels = new TextMeshProUGUI[PressConstants.Cols];

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                int capturedCol = col;
                float xPos = -542f + col * 136f;
                Button cb = CreateStyledButton(
                    bottomBar,
                    "ClampBtn_" + col,
                    "C" + (col + 1) + " [" + (col + 1) + "]",
                    24f,
                    new Vector2(xPos, -21f),
                    new Vector2(126f, 46f),
                    DeadpressPalette.PittedIron,
                    DeadpressPalette.LampHot,
                    DeadpressPalette.TarnishedBrass,
                    3f,
                    out _clampLabels[col],
                    out _clampFills[col]);
                cb.onClick.AddListener(() => { ClampClicked?.Invoke(capturedCol); });
                _clampButtons[col] = cb;
            }

            _pullButton = CreateStyledButton(
                bottomBar,
                "PullButton",
                "PULL [SPACE]",
                22f,
                new Vector2(214f, -21f),
                new Vector2(266f, 46f),
                DeadpressPalette.TarnishedBrass,
                DeadpressPalette.BunkerVoid,
                DeadpressPalette.LampHot,
                4f,
                out _pullButtonLabel,
                out _pullButtonFill);
            _pullButton.onClick.AddListener(() => { PullClicked?.Invoke(); });

            _dispatchButton = CreateStyledButtonWithBorders(
                bottomBar,
                "DispatchButton",
                "DISPATCH [RET]",
                22f,
                new Vector2(488f, -21f),
                new Vector2(248f, 46f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.DarkBrass,
                DeadpressPalette.DarkBrass,
                4f,
                out _dispatchButtonLabel,
                out _dispatchButtonFill,
                out _dispatchBorders);
            _dispatchButton.onClick.AddListener(() => { EarlyDispatchClicked?.Invoke(); });
        }

        private void BuildPausedOverlay(RectTransform parent)
        {
            _pausedGroup = CreateStretchPanel("PausedOverlay", parent, WithAlpha(DeadpressPalette.BunkerVoid, 0.85f), true);
            _pausedCanvasGroup = _pausedGroup.AddComponent<CanvasGroup>();
            _pausedCanvasGroup.alpha = 0f;

            RectTransform panel = CreatePanel(
                "PausePanel",
                _pausedGroup.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(560f, 470f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            AddText(panel, "PauseTitle", "SHIFT PAUSED", 34f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 186f), new Vector2(480f, 48f));

            Button resumeBtn = CreateStyledButton(
                panel,
                "ResumeButton",
                "RESUME",
                24f,
                new Vector2(0f, 118f),
                new Vector2(360f, 52f),
                DeadpressPalette.DarkBrass,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass,
                4f);
            resumeBtn.onClick.AddListener(() => { ResumeClicked?.Invoke(); });

            AddText(panel, "MusicLabel", "MUSIC", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-175f, 48f), new Vector2(130f, 30f));
            _musicSlider = CreateStyledSlider(panel, "MusicSlider", new Vector2(15f, 48f), new Vector2(230f, 26f));
            _musicValueText = AddText(panel, "MusicValue", "55%", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Right, new Vector2(180f, 48f), new Vector2(78f, 30f));
            _musicSlider.onValueChanged.AddListener(v =>
            {
                _musicValueText.text = Mathf.RoundToInt(v * 100f) + "%";
                MusicVolumeChanged?.Invoke(v);
            });

            AddText(panel, "SfxLabel", "SFX", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-175f, -4f), new Vector2(130f, 30f));
            _sfxSlider = CreateStyledSlider(panel, "SfxSlider", new Vector2(15f, -4f), new Vector2(230f, 26f));
            _sfxValueText = AddText(panel, "SfxValue", "85%", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Right, new Vector2(180f, -4f), new Vector2(78f, 30f));
            _sfxSlider.onValueChanged.AddListener(v =>
            {
                _sfxValueText.text = Mathf.RoundToInt(v * 100f) + "%";
                SfxVolumeChanged?.Invoke(v);
            });

            AddText(panel, "DitherTitle", "DITHER POST", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-132f, -60f), new Vector2(215f, 32f));
            _ditherToggle = CreateStyledToggle(panel, "DitherToggle", new Vector2(115f, -60f), new Vector2(150f, 42f), out _ditherLabelText);
            _ditherToggle.onValueChanged.AddListener(on =>
            {
                SetDitherToggleValue(on);
                SyncOverlayCameraMode(on);
                DitherToggled?.Invoke(on);
            });

            Button restartBtn = CreateStyledButton(
                panel,
                "RestartButton",
                "RESTART RUN",
                22f,
                new Vector2(-108f, -148f),
                new Vector2(216f, 52f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.AgedNewsprint,
                DeadpressPalette.TarnishedBrass,
                4f);
            restartBtn.onClick.AddListener(() => { RestartClicked?.Invoke(); });

            Button quitBtn = CreateStyledButton(
                panel,
                "QuitButton",
                "QUIT",
                22f,
                new Vector2(124f, -148f),
                new Vector2(188f, 52f),
                DeadpressPalette.BloodInk,
                DeadpressPalette.AgedNewsprint,
                DeadpressPalette.CensorRed,
                4f);
            quitBtn.onClick.AddListener(() => { QuitClicked?.Invoke(); });

            _pausedGroup.SetActive(false);
        }

        private void BuildEndedOverlay(RectTransform parent)
        {
            _endedGroup = CreateStretchPanel("EndedOverlay", parent, WithAlpha(DeadpressPalette.BunkerVoid, 0.88f), true);
            _endedCanvasGroup = _endedGroup.AddComponent<CanvasGroup>();
            _endedCanvasGroup.alpha = 0f;

            RectTransform panel = CreatePanel(
                "EndedPanel",
                _endedGroup.transform,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(780f, 480f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass,
                4f);

            _endedHeaderText = AddText(panel, "EndedHeader", "GALLEY PROOF LEDGER", 36f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 182f), new Vector2(720f, 50f));
            AddBar(panel, "EndedRule", new Vector2(0.5f, 0.5f), new Vector2(0f, 146f), new Vector2(560f, 4f), DeadpressPalette.CensorRed);
            _endedStatsText = AddText(panel, "EndedStats", "", 21f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(720f, 260f));

            _playAgainButton = CreateStyledButton(
                panel,
                "PlayAgainButton",
                "PLAY AGAIN",
                24f,
                new Vector2(0f, -176f),
                new Vector2(360f, 56f),
                DeadpressPalette.DarkBrass,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass,
                4f);
            _playAgainButton.onClick.AddListener(() => { PlayAgainClicked?.Invoke(); });

            _endlessOvertimeButton = CreateStyledButton(
                panel,
                "EndlessOvertimeButton",
                "ENDLESS OVERTIME",
                22f,
                new Vector2(148f, -176f),
                new Vector2(288f, 56f),
                DeadpressPalette.CensorRed,
                DeadpressPalette.LampHot,
                DeadpressPalette.TungstenAmber,
                4f);
            _endlessOvertimeButton.onClick.AddListener(() => { EndlessOvertimeClicked?.Invoke(); });
            _endlessOvertimeButton.gameObject.SetActive(false);

            _endedGroup.SetActive(false);
        }

        private GameObject CreateStretchPanel(string name, Transform parent, Color bgColor, bool blockRaycasts)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            StretchFull(rt);
            Image img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = bgColor;
            img.raycastTarget = blockRaycasts;
            return go;
        }

        private RectTransform CreatePanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 size,
            Color fillColor,
            Color borderColor,
            float borderThickness)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(
                anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f,
                anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.sprite = _solidSprite;
            bg.color = fillColor;
            bg.raycastTarget = false;

            AddBorderFrame(rt, borderColor, borderThickness);
            return rt;
        }

        private Image[] AddBorderFrame(RectTransform parent, Color color, float thickness)
        {
            Image[] edges = new Image[4];
            edges[0] = AddStretchEdge(parent, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero, color);
            edges[1] = AddStretchEdge(parent, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness), color);
            edges[2] = AddStretchEdge(parent, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f), color);
            edges[3] = AddStretchEdge(parent, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero, color);
            return edges;
        }

        private Image AddStretchEdge(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            Image img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private void AddBar(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = color;
            img.raycastTarget = false;
        }

        private TextMeshProUGUI AddText(
            RectTransform parent,
            string name,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null)
            {
                tmp.font = _font;
            }
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.characterSpacing = 1.5f;
            tmp.enableAutoSizing = false;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Button CreateAnchoredButton(
            Transform parent,
            string name,
            string label,
            float fontSize,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            Color borderColor,
            float borderThickness,
            out TextMeshProUGUI labelOut)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = bgColor;

            AddBorderFrame(rt, borderColor, borderThickness);

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.12f, 1.05f, 1f);
            cb.pressedColor = new Color(0.82f, 0.78f, 0.72f, 1f);
            cb.disabledColor = new Color(0.55f, 0.52f, 0.50f, 0.85f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.targetGraphic = img;

            labelOut = AddText(rt, "Label", label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(8f, 6f));
            return btn;
        }

        private Button CreateStyledButton(
            RectTransform parent,
            string name,
            string label,
            float fontSize,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            Color borderColor,
            float borderThickness)
        {
            TextMeshProUGUI dummyLabel;
            Image dummyFill;
            Image[] dummyBorders;
            return CreateStyledButtonWithBorders(parent, name, label, fontSize, anchoredPos, size, bgColor, textColor, borderColor, borderThickness, out dummyLabel, out dummyFill, out dummyBorders);
        }

        private Button CreateStyledButton(
            RectTransform parent,
            string name,
            string label,
            float fontSize,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            Color borderColor,
            float borderThickness,
            out TextMeshProUGUI labelOut)
        {
            Image dummyFill;
            Image[] dummyBorders;
            return CreateStyledButtonWithBorders(parent, name, label, fontSize, anchoredPos, size, bgColor, textColor, borderColor, borderThickness, out labelOut, out dummyFill, out dummyBorders);
        }

        private Button CreateStyledButton(
            RectTransform parent,
            string name,
            string label,
            float fontSize,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            Color borderColor,
            float borderThickness,
            out TextMeshProUGUI labelOut,
            out Image fillOut)
        {
            Image[] dummyBorders;
            return CreateStyledButtonWithBorders(parent, name, label, fontSize, anchoredPos, size, bgColor, textColor, borderColor, borderThickness, out labelOut, out fillOut, out dummyBorders);
        }

        private Button CreateStyledButtonWithBorders(
            RectTransform parent,
            string name,
            string label,
            float fontSize,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor,
            Color textColor,
            Color borderColor,
            float borderThickness,
            out TextMeshProUGUI labelOut,
            out Image fillOut,
            out Image[] bordersOut)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.sprite = _solidSprite;
            img.color = bgColor;
            fillOut = img;

            bordersOut = AddBorderFrame(rt, borderColor, borderThickness);

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.12f, 1.05f, 1f);
            cb.pressedColor = new Color(0.82f, 0.78f, 0.72f, 1f);
            cb.disabledColor = new Color(0.55f, 0.52f, 0.50f, 0.85f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.targetGraphic = img;

            labelOut = AddText(rt, "Label", label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(10f, 6f));
            return btn;
        }

        private Slider CreateStyledSlider(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.sprite = _solidSprite;
            bg.color = DeadpressPalette.BunkerVoid;
            AddBorderFrame(rt, DeadpressPalette.DarkBrass, 2f);

            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(rt, false);
            RectTransform faRt = fillArea.AddComponent<RectTransform>();
            StretchFull(faRt);
            faRt.offsetMin = new Vector2(4f, 4f);
            faRt.offsetMax = new Vector2(-4f, -4f);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(faRt, false);
            RectTransform fRt = fill.AddComponent<RectTransform>();
            StretchFull(fRt);
            Image fillImg = fill.AddComponent<Image>();
            fillImg.sprite = _solidSprite;
            fillImg.color = DeadpressPalette.TungstenAmber;
            fillImg.raycastTarget = false;

            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(rt, false);
            RectTransform haRt = handleArea.AddComponent<RectTransform>();
            StretchFull(haRt);

            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(haRt, false);
            RectTransform hRt = handle.AddComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(16f, size.y + 8f);
            Image handleImg = handle.AddComponent<Image>();
            handleImg.sprite = _solidSprite;
            handleImg.color = DeadpressPalette.LampHot;

            Slider slider = go.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private Toggle CreateStyledToggle(RectTransform parent, string name, Vector2 pos, Vector2 size, out TextMeshProUGUI stateText)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.sprite = _solidSprite;
            bg.color = DeadpressPalette.PittedIron;
            AddBorderFrame(rt, DeadpressPalette.TarnishedBrass, 3f);

            GameObject checkGo = new GameObject("Checkmark");
            checkGo.transform.SetParent(rt, false);
            RectTransform cRt = checkGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0.5f);
            cRt.anchorMax = new Vector2(0f, 0.5f);
            cRt.anchoredPosition = new Vector2(22f, 0f);
            cRt.sizeDelta = new Vector2(22f, 22f);
            Image checkImg = checkGo.AddComponent<Image>();
            checkImg.sprite = _solidSprite;
            checkImg.color = DeadpressPalette.TungstenAmber;
            checkImg.raycastTarget = false;

            stateText = AddText(rt, "ToggleStateText", "ON", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(16f, 0f), new Vector2(96f, 32f));

            Toggle toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = bg;
            toggle.graphic = checkImg;
            toggle.isOn = true;
            return toggle;
        }

        private void ResolveFont()
        {
            _font = TMP_Settings.defaultFontAsset;
            if (_font == null)
            {
                _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }
        }

        private void CreateSolidSprite()
        {
            _solidTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _solidTex.name = "TEX_HUD_Solid";
            _solidTex.filterMode = FilterMode.Point;
            _solidTex.SetPixel(0, 0, Color.white);
            _solidTex.Apply(false, false);
            _solidSprite = Sprite.Create(_solidTex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            _solidSprite.name = "SPR_HUD_Solid";
        }

        private void TeardownHud()
        {
            BunkerDitherRendererFeature.CrispUiOverlayTexture = null;
            BunkerDitherRendererFeature.CrispWorldTextOverlayTexture = null;

            if (_mainCamera != null && _mainCameraBaseMask != -1)
            {
                _mainCamera.cullingMask = _mainCameraBaseMask;
            }

            if (_canvas != null)
            {
                SafeDestroy(_canvas.gameObject);
                _canvas = null;
            }
            if (_worldTextCamera != null)
            {
                _worldTextCamera.targetTexture = null;
                SafeDestroy(_worldTextCamera.gameObject);
                _worldTextCamera = null;
            }
            if (_uiOverlayCamera != null)
            {
                _uiOverlayCamera.targetTexture = null;
                SafeDestroy(_uiOverlayCamera.gameObject);
                _uiOverlayCamera = null;
            }
            if (_worldTextRT != null)
            {
                _worldTextRT.Release();
                SafeDestroy(_worldTextRT);
                _worldTextRT = null;
            }
            if (_uiOverlayRT != null)
            {
                _uiOverlayRT.Release();
                SafeDestroy(_uiOverlayRT);
                _uiOverlayRT = null;
            }
            if (_solidSprite != null)
            {
                SafeDestroy(_solidSprite);
                _solidSprite = null;
            }
            if (_solidTex != null)
            {
                SafeDestroy(_solidTex);
                _solidTex = null;
            }
            _built = false;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null)
            {
                return;
            }
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
            }
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Color WithAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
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
