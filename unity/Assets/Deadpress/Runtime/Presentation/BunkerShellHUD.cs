using System;
using System.Collections.Generic;
using Deadpress.ArtAudio;
using Deadpress.Core;
using Deadpress.Rendering;
using TMPro;
using UnityEngine;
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
    /// ScreenSpaceCamera 4-state shell HUD (Title, Playing, Paused, Ended) styled strictly
    /// from DeadpressPalette with bold high-contrast TMP sizing legible through 640x360 dither.
    /// </summary>
    [DisallowMultipleComponent]
    public class BunkerShellHUD : MonoBehaviour
    {
        private const float CanvasPlaneDistance = 0.42f;
        private const float OverlayFadeDuration = 0.30f;

        private Canvas _canvas;
        private SafeAreaFitter _safeArea;
        private TMP_FontAsset _font;
        private Texture2D _solidTex;
        private Sprite _solidSprite;

        private ShellScreen _screen = ShellScreen.Title;
        private SliceSnapshot _lastSnapshot;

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

        // Playing perimeter HUD
        private TextMeshProUGUI _editionCycleText;
        private TextMeshProUGUI _overtimeTagText;
        private TextMeshProUGUI _impressionsText;
        private RectTransform _progressFillRect;
        private TextMeshProUGUI _pullsAndMultText;
        private TextMeshProUGUI _stampsAndHandsText;
        private TextMeshProUGUI _tickerText;
        private Image _tickerBg;
        private Image _tickerRule;
        private Button _pullButton;
        private Image _pullButtonFill;
        private TextMeshProUGUI _pullButtonLabel;
        private Button[] _clampButtons;
        private Image[] _clampFills;
        private TextMeshProUGUI[] _clampLabels;

        // Modal drawers under Playing
        private GameObject _overtimeBanner;
        private GameObject _cycleModal;
        private TextMeshProUGUI _cycleHeaderText;
        private GameObject _guillotineModal;
        private TextMeshProUGUI _guillotineHeaderText;
        private TextMeshProUGUI _guillotinePreviewText;
        private Button[] _leftDigitButtons;
        private TextMeshProUGUI[] _leftDigitLabels;
        private Image[] _leftDigitFills;
        private Button[] _rightDigitButtons;
        private TextMeshProUGUI[] _rightDigitLabels;
        private Image[] _rightDigitFills;
        private GameObject _editionClearedModal;
        private TextMeshProUGUI _editionClearedHeader;
        private TextMeshProUGUI _editionStampsText;
        private GameObject[] _upgradeCardRoots;
        private TextMeshProUGUI[] _upgradeTitles;
        private TextMeshProUGUI[] _upgradeDescs;
        private Button[] _upgradeButtons;
        private TextMeshProUGUI[] _upgradeButtonLabels;
        private string[] _upgradeIds;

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

        private bool _built;

        public event Action BeginShiftClicked;
        public event Action MuteClicked;
        public event Action PauseClicked;
        public event Action ResumeClicked;
        public event Action RestartClicked;
        public event Action QuitClicked;
        public event Action PlayAgainClicked;
        public event Action PullClicked;
        public event Action<int> ClampClicked;
        public event Action<CycleMode> CycleModeClicked;
        public event Action<HandSide, int> GuillotineDigitClicked;
        public event Action<string> BuyUpgradeClicked;
        public event Action NextEditionClicked;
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

        public void BuildHud(Camera uiCamera, ProceduralNoirTextures tex)
        {
            TeardownHud();
            ResolveFont();
            CreateSolidSprite();

            GameObject canvasGo = new GameObject("BunkerCanvas");
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = uiCamera != null ? uiCamera : Camera.main;
            _canvas.planeDistance = CanvasPlaneDistance;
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

            _built = true;
            SetScreen(ShellScreen.Title, true);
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
        }

        public void SetMuteState(bool muted)
        {
            if (_titleMuteLabel != null)
            {
                _titleMuteLabel.text = muted ? "SOUND: OFF" : "SOUND: ON";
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

        public void SetTickerText(string text, bool alert = false)
        {
            if (_tickerText == null) return;
            _tickerText.text = string.IsNullOrEmpty(text) ? string.Empty : text.ToUpperInvariant();
            _tickerText.color = alert ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
            if (_tickerBg != null)
            {
                _tickerBg.color = alert
                    ? WithAlpha(DeadpressPalette.BloodInk, 0.92f)
                    : WithAlpha(DeadpressPalette.BunkerVoid, 0.0f);
            }
            if (_tickerRule != null)
            {
                _tickerRule.color = alert ? DeadpressPalette.CensorRed : DeadpressPalette.TarnishedBrass;
            }
        }

        public void SetModalInteractable(bool interactable)
        {
            if (_guillotineModal != null)
            {
                for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
                {
                    if (!interactable)
                    {
                        _leftDigitButtons[i].interactable = false;
                        _rightDigitButtons[i].interactable = false;
                    }
                }
            }
        }

        public void ApplySnapshot(SliceSnapshot snap, bool isBusyAnimating = false)
        {
            _lastSnapshot = snap;
            if (!_built || snap == null)
            {
                return;
            }

            // Top-left panel
            _editionCycleText.text = "ED " + snap.EditionNumber + "/" + snap.TotalEditions + "   CYC " + snap.CycleNumber;
            _overtimeTagText.gameObject.SetActive(snap.IsOvertime || snap.Phase == RunPhase.Overtime);

            int target = Mathf.Max(1, snap.CurrentCheckpointTarget);
            int curImp = snap.TotalCurrentImpressions;
            _impressionsText.text = "IMP " + curImp + " / " + target;

            float ratio = Mathf.Clamp01(curImp / (float)target);
            _progressFillRect.anchorMin = Vector2.zero;
            _progressFillRect.anchorMax = new Vector2(ratio, 1f);
            _progressFillRect.offsetMin = Vector2.zero;
            _progressFillRect.offsetMax = Vector2.zero;

            // Top-right panel
            _pullsAndMultText.text = "PULLS " + snap.PullsRemaining + "/" + snap.PullsTotal
                + "   BI x" + snap.BloodInkMult.ToString("0.00");
            int jamPct = Mathf.RoundToInt(snap.CurrentJamChance * 100f);
            _stampsAndHandsText.text = "STAMPS " + snap.BrassStamps
                + "   JAM " + jamPct + "%   L:" + snap.LeftFunctionalDigits + " R:" + snap.RightFunctionalDigits;

            // Ticker message
            bool alertTicker = snap.Phase == RunPhase.GuillotineChoice
                || snap.IsOvertime
                || (snap.LastPull != null && snap.LastPull.TriggeredBlackout && !snap.LastPull.BlackoutBypassed);
            SetTickerText(BuildTickerSummary(snap), alertTicker);

            // Pull button
            bool pullReady = snap.CanPull && !isBusyAnimating;
            _pullButton.interactable = pullReady;
            _pullButtonFill.color = pullReady ? DeadpressPalette.TarnishedBrass : DeadpressPalette.CharcoalIron;
            _pullButtonLabel.color = pullReady ? DeadpressPalette.BunkerVoid : DeadpressPalette.AgedNewsprint;
            _pullButtonLabel.text = isBusyAnimating ? "STAMPING..." : "PULL [SPACE]";

            // 5 Clamp chips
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
                    _clampFills[col].color = snap.CurrentJamChance >= 0.34f
                        ? DeadpressPalette.CensorRed
                        : DeadpressPalette.TungstenAmber;
                    _clampLabels[col].color = DeadpressPalette.BunkerVoid;
                    _clampLabels[col].text = "C" + (col + 1) + " HOLD";
                }
                else
                {
                    _clampFills[col].color = DeadpressPalette.PittedIron;
                    _clampLabels[col].color = canToggle ? DeadpressPalette.LampHot : DeadpressPalette.AgedNewsprint;
                    _clampLabels[col].text = "C" + (col + 1) + " [" + (col + 1) + "]";
                }
            }

            // Contextual modal drawers
            _overtimeBanner.SetActive((snap.IsOvertime || snap.Phase == RunPhase.Overtime) && _screen == ShellScreen.Playing);
            _cycleModal.SetActive(snap.Phase == RunPhase.CycleSelect && !isBusyAnimating);
            if (_cycleModal.activeSelf)
            {
                _cycleHeaderText.text = "EDITION " + snap.EditionNumber + "  --  CYCLE " + snap.CycleNumber
                    + "  (TARGET " + snap.CurrentCheckpointTarget + " IMP)";
            }

            _guillotineModal.SetActive(snap.Phase == RunPhase.GuillotineChoice && !isBusyAnimating);
            if (_guillotineModal.activeSelf)
            {
                PopulateGuillotineModal(snap);
            }

            _editionClearedModal.SetActive(snap.Phase == RunPhase.EditionCleared && !isBusyAnimating);
            if (_editionClearedModal.activeSelf)
            {
                PopulateEditionClearedModal(snap);
            }

            // Ended stats
            if (snap.Phase == RunPhase.Victory || snap.Phase == RunPhase.GameOver)
            {
                bool victory = snap.Phase == RunPhase.Victory;
                _endedHeaderText.text = victory ? "FINAL PROOF CLEARED" : "PRESS INCAPACITATED";
                _endedHeaderText.color = victory ? DeadpressPalette.LampHot : DeadpressPalette.CensorRed;
                _endedStatsText.text =
                    "EDITION:        " + snap.EditionNumber + " / " + snap.TotalEditions + "\n"
                    + "CYCLE:          " + snap.CycleNumber + "\n"
                    + "IMPRESSIONS:    " + snap.TotalCurrentImpressions + "  (BEST PULL " + snap.BestPullScore + ")\n"
                    + "FINGERS LOST:   " + snap.TotalSeveredDigits + " / " + PressConstants.TotalDigits + "\n"
                    + "PEAK BLOOD-INK: x" + snap.BloodInkMult.ToString("0.00");
            }
        }

        private string BuildTickerSummary(SliceSnapshot snap)
        {
            if (snap.LastPull != null && snap.LastPull.PatternHits != null && snap.LastPull.PatternHits.Count > 0
                && snap.Phase != RunPhase.CycleSelect && snap.Phase != RunPhase.GuillotineChoice)
            {
                PatternHit best = snap.LastPull.PatternHits[snap.LastPull.PatternHits.Count - 1];
                string extra = snap.LastPull.IsCol5NearMiss ? "  |  COL 5 NEAR-MISS" : string.Empty;
                return snap.LastStatusMessage + "  [" + best.PatternName.ToUpperInvariant()
                    + " +" + best.Score + "]" + extra;
            }
            if (snap.LastPull != null && snap.LastPull.IsCol5NearMiss && snap.Phase == RunPhase.ReadyToPull)
            {
                return snap.LastStatusMessage + "  |  COL 5 NEAR-MISS!";
            }
            return snap.LastStatusMessage;
        }

        private void PopulateGuillotineModal(SliceSnapshot snap)
        {
            _guillotineHeaderText.text = "GUILLOTINE  --  SEVER " + snap.PendingGuillotineChops
                + " DIGIT" + (snap.PendingGuillotineChops == 1 ? "" : "S");

            bool shownLeft = false;
            bool shownRight = false;
            string leftPreview = string.Empty;
            string rightPreview = string.Empty;

            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                DigitState left = FindDigit(snap.Digits, HandSide.Left, i);
                DigitState right = FindDigit(snap.Digits, HandSide.Right, i);

                bool leftOk = left.IsFunctional;
                _leftDigitButtons[i].interactable = leftOk;
                _leftDigitFills[i].color = leftOk ? DeadpressPalette.CharcoalIron : DeadpressPalette.BunkerVoid;
                _leftDigitLabels[i].color = leftOk ? DeadpressPalette.AgedNewsprint : DeadpressPalette.BloodInk;
                _leftDigitLabels[i].text = leftOk ? "L" + (i + 1) : "L" + (i + 1) + " X";

                bool rightOk = right.IsFunctional;
                _rightDigitButtons[i].interactable = rightOk;
                _rightDigitFills[i].color = rightOk ? DeadpressPalette.CharcoalIron : DeadpressPalette.BunkerVoid;
                _rightDigitLabels[i].color = rightOk ? DeadpressPalette.AgedNewsprint : DeadpressPalette.BloodInk;
                _rightDigitLabels[i].text = rightOk ? "R" + (i + 1) : "R" + (i + 1) + " X";

                if (!shownLeft && leftOk)
                {
                    shownLeft = true;
                    SeverPenaltySummary lPrev = ComputeSeverPreview(snap.Digits, HandSide.Left, i);
                    leftPreview = "LEFT L" + (i + 1) + ": " + FormatPenaltyKind(lPrev.HandPenalty)
                        + " (BI x" + lPrev.BloodInkMult.ToString("0.00") + ")";
                }
                if (!shownRight && rightOk)
                {
                    shownRight = true;
                    SeverPenaltySummary rPrev = ComputeSeverPreview(snap.Digits, HandSide.Right, i);
                    rightPreview = "RIGHT R" + (i + 1) + ": " + FormatPenaltyKind(rPrev.HandPenalty)
                        + " (BI x" + rPrev.BloodInkMult.ToString("0.00") + ")";
                }
            }

            if (shownLeft && shownRight)
            {
                _guillotinePreviewText.text = leftPreview + "  |  " + rightPreview;
            }
            else if (shownLeft)
            {
                _guillotinePreviewText.text = leftPreview;
            }
            else if (shownRight)
            {
                _guillotinePreviewText.text = rightPreview;
            }
            else
            {
                _guillotinePreviewText.text = "SELECT AN INTACT DIGIT. BLOOD-INK +0.15x PER LOSS.";
            }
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

        private static DigitState FindDigit(IReadOnlyList<DigitState> digits, HandSide side, int idx)
        {
            if (digits != null)
            {
                for (int i = 0; i < digits.Count; i++)
                {
                    if (digits[i].Side == side && digits[i].Index == idx)
                    {
                        return digits[i];
                    }
                }
            }
            return new DigitState(side, idx, DigitStatus.Intact, 0, 0);
        }

        private static SeverPenaltySummary ComputeSeverPreview(IReadOnlyList<DigitState> digits, HandSide targetSide, int targetIdx)
        {
            // Clone digit state into a scratch HandGuillotineState so penalty text comes strictly from Core rules.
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
                        scratch.ApplyBrassSplint(d.Side, d.Index);
                    }
                }
            }
            return scratch.SeverDigit(targetSide, targetIdx);
        }

        private void PopulateEditionClearedModal(SliceSnapshot snap)
        {
            _editionClearedHeader.text = "EDITION " + snap.EditionNumber + " CLEARED";
            _editionStampsText.text = "BRASS STAMPS: " + snap.BrassStamps;

            List<UpgradeOffer> picked = new List<UpgradeOffer>(3);
            if (snap.Upgrades != null)
            {
                for (int i = 0; i < snap.Upgrades.Count && picked.Count < 3; i++)
                {
                    if (snap.Upgrades[i].Available) picked.Add(snap.Upgrades[i]);
                }
                for (int i = 0; i < snap.Upgrades.Count && picked.Count < 3; i++)
                {
                    if (!picked.Contains(snap.Upgrades[i])) picked.Add(snap.Upgrades[i]);
                }
            }

            bool shopLocked = snap.HandPenalties != null && snap.HandPenalties.ShopDisabled;
            for (int c = 0; c < 3; c++)
            {
                bool active = c < picked.Count;
                _upgradeCardRoots[c].SetActive(active);
                if (!active) continue;

                UpgradeOffer offer = picked[c];
                _upgradeIds[c] = offer.Id;
                _upgradeTitles[c].text = offer.Name.ToUpperInvariant();
                _upgradeDescs[c].text = offer.Description.ToUpperInvariant();
                bool canBuy = offer.Available && offer.CanAfford && !shopLocked;
                _upgradeButtons[c].interactable = canBuy;
                if (offer.Purchased)
                {
                    _upgradeButtonLabels[c].text = "FITTED";
                }
                else if (shopLocked)
                {
                    _upgradeButtonLabels[c].text = "LOCKED";
                }
                else
                {
                    _upgradeButtonLabels[c].text = "BUY  (" + offer.StampCost + " STAMP" + (offer.StampCost == 1 ? "" : "S") + ")";
                }
            }
        }

        private void BuildTitleOverlay(RectTransform parent)
        {
            _titleGroup = CreateStretchPanel("TitleOverlay", parent, new Color(0f, 0f, 0f, 0f), false);

            // Top masthead banner (leaves full center 3D press window completely unobstructed)
            RectTransform topBand = CreatePanel(
                "TitleMasthead",
                _titleGroup.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -20f),
                new Vector2(680f, 128f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.88f),
                DeadpressPalette.TarnishedBrass);

            AddText(topBand, "MastheadTitle", "DEADPRESS", 66f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, new Vector2(0f, 16f), new Vector2(640f, 76f));
            AddBar(topBand, "MastheadAccent", new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(420f, 4f), DeadpressPalette.CensorRed);
            AddText(topBand, "MastheadSub", "1924 PRINT BUNKER  --  VERTICAL SLICE", 20f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, -45f), new Vector2(620f, 30f));

            // Bottom action strip
            RectTransform bottomBand = CreatePanel(
                "TitleActionBar",
                _titleGroup.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 22f),
                new Vector2(860f, 118f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.90f),
                DeadpressPalette.TarnishedBrass);

            Button beginBtn = CreateStyledButton(
                bottomBand,
                "BeginShiftButton",
                "BEGIN SHIFT",
                28f,
                new Vector2(-95f, 16f),
                new Vector2(360f, 56f),
                DeadpressPalette.DarkBrass,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass);
            beginBtn.onClick.AddListener(() => { BeginShiftClicked?.Invoke(); });

            Button muteBtn = CreateStyledButton(
                bottomBand,
                "TitleMuteButton",
                "SOUND: ON",
                20f,
                new Vector2(220f, 16f),
                new Vector2(180f, 56f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.AgedNewsprint,
                DeadpressPalette.TarnishedBrass,
                out _titleMuteLabel);
            muteBtn.onClick.AddListener(() => { MuteClicked?.Invoke(); });

            AddText(
                bottomBand,
                "ControlKeyline",
                "[SPACE] PULL   [1-5] CLAMPS   [A/D] CYCLE MODE   [ESC] PAUSE",
                19f,
                FontStyles.Bold,
                DeadpressPalette.AgedNewsprint,
                TextAlignmentOptions.Center,
                new Vector2(0f, -34f),
                new Vector2(820f, 28f));
        }

        private void BuildPlayingHud(RectTransform parent)
        {
            _playingGroup = CreateStretchPanel("PlayingOverlay", parent, new Color(0f, 0f, 0f, 0f), false);

            // Top-Left compact status plate
            RectTransform topLeft = CreatePanel(
                "TopLeftStatus",
                _playingGroup.transform,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(14f, -12f),
                new Vector2(380f, 102f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.94f),
                DeadpressPalette.TarnishedBrass);

            _editionCycleText = AddText(topLeft, "EditionCycleText", "ED 1/3   CYC 1", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Left, new Vector2(-58f, 26f), new Vector2(224f, 30f));
            _overtimeTagText = AddText(topLeft, "OvertimeTag", "OVERTIME", 19f, FontStyles.Bold, DeadpressPalette.CensorRed, TextAlignmentOptions.Right, new Vector2(120f, 26f), new Vector2(116f, 30f));
            _overtimeTagText.gameObject.SetActive(false);

            _impressionsText = AddText(topLeft, "ImpressionsText", "IMP 0 / 65", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(0f, -2f), new Vector2(344f, 28f));

            RectTransform barTrack = CreatePanel(
                "ProofProgressTrack",
                topLeft,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -30f),
                new Vector2(344f, 18f),
                DeadpressPalette.BunkerVoid,
                DeadpressPalette.DarkBrass);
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

            // Top-Right compact status + Pause plate
            RectTransform topRight = CreatePanel(
                "TopRightStatus",
                _playingGroup.transform,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-14f, -12f),
                new Vector2(440f, 102f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.94f),
                DeadpressPalette.TarnishedBrass);

            _pullsAndMultText = AddText(topRight, "PullsMultText", "PULLS 6/6   BI x1.00", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Left, new Vector2(-58f, 24f), new Vector2(292f, 32f));
            _stampsAndHandsText = AddText(topRight, "StampsHandsText", "STAMPS 0   JAM 0%   L:5 R:5", 19f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-28f, -24f), new Vector2(352f, 30f));

            Button pauseBtn = CreateStyledButton(
                topRight,
                "PauseButton",
                "PAUSE",
                19f,
                new Vector2(154f, 18f),
                new Vector2(104f, 44f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass);
            pauseBtn.onClick.AddListener(() => { PauseClicked?.Invoke(); });

            // Overtime slim alert banner directly below top plates
            RectTransform otBanner = CreatePanel(
                "OvertimeBanner",
                _playingGroup.transform,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -122f),
                new Vector2(560f, 40f),
                WithAlpha(DeadpressPalette.BloodInk, 0.92f),
                DeadpressPalette.CensorRed);
            AddText(otBanner, "OvertimeBannerText", "OVERTIME  --  HIT PROOF TARGET OR FALL", 20f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, Vector2.zero, new Vector2(536f, 32f));
            _overtimeBanner = otBanner.gameObject;
            _overtimeBanner.SetActive(false);

            // Slim bottom newsprint ticker + compact Clamp & Pull strip (88px so 2.5D hands clear cleanly)
            RectTransform bottomBar = CreatePanel(
                "BottomControlBar",
                _playingGroup.transform,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 6f),
                new Vector2(1248f, 88f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.95f),
                DeadpressPalette.TarnishedBrass);

            GameObject tickerBgGo = new GameObject("TickerAlertStrip");
            tickerBgGo.transform.SetParent(bottomBar, false);
            RectTransform tbgRt = tickerBgGo.AddComponent<RectTransform>();
            tbgRt.anchorMin = new Vector2(0.5f, 0.5f);
            tbgRt.anchorMax = new Vector2(0.5f, 0.5f);
            tbgRt.anchoredPosition = new Vector2(0f, 23f);
            tbgRt.sizeDelta = new Vector2(1236f, 32f);
            _tickerBg = tickerBgGo.AddComponent<Image>();
            _tickerBg.sprite = _solidSprite;
            _tickerBg.color = WithAlpha(DeadpressPalette.BunkerVoid, 0f);
            _tickerBg.raycastTarget = false;

            _tickerText = AddText(
                bottomBar,
                "NewsprintTicker",
                "PRESS AWAITS OPERATOR.",
                20f,
                FontStyles.Bold,
                DeadpressPalette.AgedNewsprint,
                TextAlignmentOptions.Center,
                new Vector2(0f, 23f),
                new Vector2(1210f, 30f));

            GameObject ruleGo = new GameObject("TickerRule");
            ruleGo.transform.SetParent(bottomBar, false);
            RectTransform ruleRt = ruleGo.AddComponent<RectTransform>();
            ruleRt.anchorMin = new Vector2(0.5f, 0.5f);
            ruleRt.anchorMax = new Vector2(0.5f, 0.5f);
            ruleRt.anchoredPosition = new Vector2(0f, 6f);
            ruleRt.sizeDelta = new Vector2(1236f, 3f);
            _tickerRule = ruleGo.AddComponent<Image>();
            _tickerRule.sprite = _solidSprite;
            _tickerRule.color = DeadpressPalette.TarnishedBrass;
            _tickerRule.raycastTarget = false;

            _clampButtons = new Button[PressConstants.Cols];
            _clampFills = new Image[PressConstants.Cols];
            _clampLabels = new TextMeshProUGUI[PressConstants.Cols];

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                int capturedCol = col;
                float xPos = -480f + col * 168f;
                Button cb = CreateStyledButton(
                    bottomBar,
                    "ClampBtn_" + col,
                    "C" + (col + 1) + " [" + (col + 1) + "]",
                    20f,
                    new Vector2(xPos, -18f),
                    new Vector2(154f, 38f),
                    DeadpressPalette.PittedIron,
                    DeadpressPalette.LampHot,
                    DeadpressPalette.TarnishedBrass,
                    out _clampLabels[col],
                    out _clampFills[col]);
                cb.onClick.AddListener(() => { ClampClicked?.Invoke(capturedCol); });
                _clampButtons[col] = cb;
            }

            _pullButton = CreateStyledButton(
                bottomBar,
                "PullButton",
                "PULL [SPACE]",
                23f,
                new Vector2(445f, -18f),
                new Vector2(310f, 40f),
                DeadpressPalette.TarnishedBrass,
                DeadpressPalette.BunkerVoid,
                DeadpressPalette.LampHot,
                out _pullButtonLabel,
                out _pullButtonFill);
            _pullButton.onClick.AddListener(() => { PullClicked?.Invoke(); });

            BuildCycleSelectModal(_playingGroup.transform);
            BuildGuillotineModal(_playingGroup.transform);
            BuildEditionClearedModal(_playingGroup.transform);
        }

        private void BuildCycleSelectModal(Transform parent)
        {
            RectTransform modal = CreatePanel(
                "CycleSelectModal",
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -12f),
                new Vector2(760f, 250f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.96f),
                DeadpressPalette.TarnishedBrass);
            _cycleModal = modal.gameObject;

            _cycleHeaderText = AddText(modal, "CycleHeader", "CHOOSE CYCLE MODE", 26f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 84f), new Vector2(720f, 42f));

            CycleModeConfig full = StarterCatalog.GetCycleModeConfig(CycleMode.FullPress);
            CycleModeConfig shortEd = StarterCatalog.GetCycleModeConfig(CycleMode.ShortEdition);

            Button fullBtn = CreateStyledButton(
                modal,
                "FullPressButton",
                full.Label + "  [A]\n" + full.Pulls + " PULLS  |  +" + full.StampReward + " STAMP",
                22f,
                new Vector2(-178f, -18f),
                new Vector2(326f, 132f),
                DeadpressPalette.PittedIron,
                DeadpressPalette.AgedNewsprint,
                DeadpressPalette.TarnishedBrass);
            fullBtn.onClick.AddListener(() => { CycleModeClicked?.Invoke(CycleMode.FullPress); });

            Button shortBtn = CreateStyledButton(
                modal,
                "ShortEditionButton",
                shortEd.Label + "  [D]\n" + shortEd.Pulls + " PULLS  |  +" + shortEd.StampReward + " STAMPS",
                22f,
                new Vector2(178f, -18f),
                new Vector2(326f, 132f),
                DeadpressPalette.BloodInk,
                DeadpressPalette.LampHot,
                DeadpressPalette.CensorRed);
            shortBtn.onClick.AddListener(() => { CycleModeClicked?.Invoke(CycleMode.ShortEdition); });

            _cycleModal.SetActive(false);
        }

        private void BuildGuillotineModal(Transform parent)
        {
            RectTransform modal = CreatePanel(
                "GuillotineModal",
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -6f),
                new Vector2(820f, 300f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.97f),
                DeadpressPalette.CensorRed);
            _guillotineModal = modal.gameObject;

            _guillotineHeaderText = AddText(modal, "GuillotineHeader", "GUILLOTINE  --  SEVER 1 DIGIT", 30f, FontStyles.Bold, DeadpressPalette.CensorRed, TextAlignmentOptions.Center, new Vector2(0f, 108f), new Vector2(780f, 42f));
            _guillotinePreviewText = AddText(modal, "GuillotinePreview", "", 19f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 64f), new Vector2(780f, 34f));

            AddText(modal, "LeftHandLabel", "LEFT HAND", 20f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-315f, 12f), new Vector2(140f, 32f));
            AddText(modal, "RightHandLabel", "RIGHT HAND", 20f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-315f, -66f), new Vector2(140f, 32f));

            _leftDigitButtons = new Button[PressConstants.MaxDigitsPerHand];
            _leftDigitLabels = new TextMeshProUGUI[PressConstants.MaxDigitsPerHand];
            _leftDigitFills = new Image[PressConstants.MaxDigitsPerHand];
            _rightDigitButtons = new Button[PressConstants.MaxDigitsPerHand];
            _rightDigitLabels = new TextMeshProUGUI[PressConstants.MaxDigitsPerHand];
            _rightDigitFills = new Image[PressConstants.MaxDigitsPerHand];

            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                int idx = i;
                float x = -158f + i * 124f;
                _leftDigitButtons[i] = CreateStyledButton(
                    modal,
                    "LeftDigit_" + i,
                    "L" + (i + 1),
                    22f,
                    new Vector2(x, 12f),
                    new Vector2(110f, 56f),
                    DeadpressPalette.CharcoalIron,
                    DeadpressPalette.AgedNewsprint,
                    DeadpressPalette.TarnishedBrass,
                    out _leftDigitLabels[i],
                    out _leftDigitFills[i]);
                _leftDigitButtons[i].onClick.AddListener(() => { GuillotineDigitClicked?.Invoke(HandSide.Left, idx); });

                _rightDigitButtons[i] = CreateStyledButton(
                    modal,
                    "RightDigit_" + i,
                    "R" + (i + 1),
                    22f,
                    new Vector2(x, -66f),
                    new Vector2(110f, 56f),
                    DeadpressPalette.CharcoalIron,
                    DeadpressPalette.AgedNewsprint,
                    DeadpressPalette.TarnishedBrass,
                    out _rightDigitLabels[i],
                    out _rightDigitFills[i]);
                _rightDigitButtons[i].onClick.AddListener(() => { GuillotineDigitClicked?.Invoke(HandSide.Right, idx); });
            }

            _guillotineModal.SetActive(false);
        }

        private void BuildEditionClearedModal(Transform parent)
        {
            RectTransform modal = CreatePanel(
                "EditionClearedModal",
                parent,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f),
                new Vector2(960f, 360f),
                WithAlpha(DeadpressPalette.CharcoalIron, 0.97f),
                DeadpressPalette.TarnishedBrass);
            _editionClearedModal = modal.gameObject;

            _editionClearedHeader = AddText(modal, "ClearedHeader", "EDITION CLEARED", 34f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 134f), new Vector2(900f, 44f));
            _editionStampsText = AddText(modal, "ClearedStamps", "BRASS STAMPS: 0", 22f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, new Vector2(0f, 94f), new Vector2(400f, 30f));

            _upgradeCardRoots = new GameObject[3];
            _upgradeTitles = new TextMeshProUGUI[3];
            _upgradeDescs = new TextMeshProUGUI[3];
            _upgradeButtons = new Button[3];
            _upgradeButtonLabels = new TextMeshProUGUI[3];
            _upgradeIds = new string[3];

            for (int c = 0; c < 3; c++)
            {
                int capturedIdx = c;
                float x = -300f + c * 300f;
                RectTransform card = CreatePanel(
                    "UpgradeCard_" + c,
                    modal,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(x, -6f),
                    new Vector2(278f, 156f),
                    DeadpressPalette.PittedIron,
                    DeadpressPalette.DarkBrass);
                _upgradeCardRoots[c] = card.gameObject;
                _upgradeTitles[c] = AddText(card, "Title", "", 22f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 46f), new Vector2(256f, 32f));
                _upgradeDescs[c] = AddText(card, "Desc", "", 19f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, new Vector2(0f, 0f), new Vector2(252f, 58f));
                _upgradeButtons[c] = CreateStyledButton(
                    card,
                    "BuyBtn",
                    "BUY",
                    20f,
                    new Vector2(0f, -48f),
                    new Vector2(232f, 40f),
                    DeadpressPalette.DarkBrass,
                    DeadpressPalette.AgedNewsprint,
                    DeadpressPalette.TarnishedBrass,
                    out _upgradeButtonLabels[c]);
                _upgradeButtons[c].onClick.AddListener(() =>
                {
                    if (!string.IsNullOrEmpty(_upgradeIds[capturedIdx]))
                    {
                        BuyUpgradeClicked?.Invoke(_upgradeIds[capturedIdx]);
                    }
                });
            }

            Button nextBtn = CreateStyledButton(
                modal,
                "NextEditionButton",
                "NEXT EDITION",
                24f,
                new Vector2(0f, -132f),
                new Vector2(340f, 52f),
                DeadpressPalette.DarkBrass,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass);
            nextBtn.onClick.AddListener(() => { NextEditionClicked?.Invoke(); });

            _editionClearedModal.SetActive(false);
        }

        private void BuildPausedOverlay(RectTransform parent)
        {
            _pausedGroup = CreateStretchPanel("PausedOverlay", parent, WithAlpha(DeadpressPalette.BunkerVoid, 0.84f), true);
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
                DeadpressPalette.TarnishedBrass);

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
                DeadpressPalette.TarnishedBrass);
            resumeBtn.onClick.AddListener(() => { ResumeClicked?.Invoke(); });

            // Music volume slider
            AddText(panel, "MusicLabel", "MUSIC", 20f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-175f, 48f), new Vector2(130f, 30f));
            _musicSlider = CreateStyledSlider(panel, "MusicSlider", new Vector2(15f, 48f), new Vector2(230f, 26f));
            _musicValueText = AddText(panel, "MusicValue", "55%", 20f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Right, new Vector2(180f, 48f), new Vector2(78f, 30f));
            _musicSlider.onValueChanged.AddListener(v =>
            {
                _musicValueText.text = Mathf.RoundToInt(v * 100f) + "%";
                MusicVolumeChanged?.Invoke(v);
            });

            // SFX volume slider
            AddText(panel, "SfxLabel", "SFX", 20f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-175f, -4f), new Vector2(130f, 30f));
            _sfxSlider = CreateStyledSlider(panel, "SfxSlider", new Vector2(15f, -4f), new Vector2(230f, 26f));
            _sfxValueText = AddText(panel, "SfxValue", "85%", 20f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Right, new Vector2(180f, -4f), new Vector2(78f, 30f));
            _sfxSlider.onValueChanged.AddListener(v =>
            {
                _sfxValueText.text = Mathf.RoundToInt(v * 100f) + "%";
                SfxVolumeChanged?.Invoke(v);
            });

            // Dither Post toggle
            AddText(panel, "DitherTitle", "DITHER POST", 20f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Left, new Vector2(-132f, -60f), new Vector2(215f, 32f));
            _ditherToggle = CreateStyledToggle(panel, "DitherToggle", new Vector2(115f, -60f), new Vector2(150f, 40f), out _ditherLabelText);
            _ditherToggle.onValueChanged.AddListener(on =>
            {
                SetDitherToggleValue(on);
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
                DeadpressPalette.TarnishedBrass);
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
                DeadpressPalette.CensorRed);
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
                new Vector2(680f, 420f),
                DeadpressPalette.CharcoalIron,
                DeadpressPalette.TarnishedBrass);

            _endedHeaderText = AddText(panel, "EndedHeader", "FINAL PROOF CLEARED", 38f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(0f, 148f), new Vector2(620f, 52f));
            AddBar(panel, "EndedRule", new Vector2(0.5f, 0.5f), new Vector2(0f, 108f), new Vector2(460f, 3f), DeadpressPalette.CensorRed);
            _endedStatsText = AddText(panel, "EndedStats", "", 24f, FontStyles.Bold, DeadpressPalette.AgedNewsprint, TextAlignmentOptions.Center, new Vector2(0f, -6f), new Vector2(580f, 200f));

            Button playAgainBtn = CreateStyledButton(
                panel,
                "PlayAgainButton",
                "PLAY AGAIN",
                26f,
                new Vector2(0f, -142f),
                new Vector2(360f, 58f),
                DeadpressPalette.DarkBrass,
                DeadpressPalette.LampHot,
                DeadpressPalette.TarnishedBrass);
            playAgainBtn.onClick.AddListener(() => { PlayAgainClicked?.Invoke(); });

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
            Color borderColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.sprite = _solidSprite;
            bg.color = fillColor;
            bg.raycastTarget = false;

            // Crisp 3px border strips for 640x360 pixel snap legibility
            AddBorderFrame(rt, borderColor, 3f);
            return rt;
        }

        private void AddBorderFrame(RectTransform parent, Color color, float thickness)
        {
            AddStretchEdge(parent, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero, color);
            AddStretchEdge(parent, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness), color);
            AddStretchEdge(parent, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f), color);
            AddStretchEdge(parent, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero, color);
        }

        private void AddStretchEdge(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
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
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableWordWrapping = true;
            tmp.raycastTarget = false;
            return tmp;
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
            Color borderColor)
        {
            TextMeshProUGUI dummyLabel;
            Image dummyFill;
            return CreateStyledButton(parent, name, label, fontSize, anchoredPos, size, bgColor, textColor, borderColor, out dummyLabel, out dummyFill);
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
            out TextMeshProUGUI labelOut)
        {
            Image dummyFill;
            return CreateStyledButton(parent, name, label, fontSize, anchoredPos, size, bgColor, textColor, borderColor, out labelOut, out dummyFill);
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
            out TextMeshProUGUI labelOut,
            out Image fillOut)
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

            AddBorderFrame(rt, borderColor, 3f);

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.12f, 1.05f, 1f);
            cb.pressedColor = new Color(0.82f, 0.78f, 0.72f, 1f);
            cb.disabledColor = new Color(0.55f, 0.52f, 0.50f, 0.85f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.targetGraphic = img;

            labelOut = AddText(rt, "Label", label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(12f, 8f));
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

            stateText = AddText(rt, "ToggleStateText", "ON", 20f, FontStyles.Bold, DeadpressPalette.LampHot, TextAlignmentOptions.Center, new Vector2(16f, 0f), new Vector2(96f, 32f));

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
            if (_canvas != null)
            {
                SafeDestroy(_canvas.gameObject);
                _canvas = null;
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
