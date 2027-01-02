using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// State machine owning the 3-Act, 8-Edition DEADPRESS campaign loop (plus Endless Overtime
    /// and Station 4 Breaker Escape True Ending): Cycle select, 5x3 press pulls with 5x12 drum
    /// slot grafting (2/2 dual-etching and Column Blessings), 24 Type-Dies, 8 Pressman's Sundries,
    /// 5 Living Slugs &amp; ticker-tape, 8 Censor Decrees, 3-lane Pneumatic Dispatch routes,
    /// 3 Shift Loadouts, Crucible Prosthetics, Blood-Ink Overdrive, and 0-finger Game Over.
    /// </summary>
    public sealed class VerticalSliceRunController
    {
        private readonly HandGuillotineState _hands = new HandGuillotineState();
        private readonly bool[] _heldColumns = new bool[PressConstants.Cols];
        private readonly int[] _drumStopOffsets = new int[PressConstants.Cols];
        private readonly GraftedDieSlot[,] _graftMatrix = new GraftedDieSlot[PressConstants.Cols, PressConstants.DrumSlotCount];
        private readonly ColumnBlessingKind[] _columnBlessings = new ColumnBlessingKind[PressConstants.Cols];
        private readonly List<TypeDieDef> _unassignedDies = new List<TypeDieDef>();
        private readonly HashSet<string> _purchasedDieIdsThisEdition = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<SundryDef> _ownedSundries = new List<SundryDef>();
        private readonly HashSet<SundryId> _purchasedSundriesThisEdition = new HashSet<SundryId>();
        private readonly List<LivingSlugInstance> _activeSlugs = new List<LivingSlugInstance>();
        private readonly bool[] _breakerSlottedFuses = new bool[PressConstants.TotalFusesForEscape];
        private readonly List<int> _breakerSlottedOrder = new List<int>(PressConstants.TotalFusesForEscape);
        private readonly int[] _columnShaveStacks = new int[PressConstants.Cols];
        private readonly List<TemperedDrumSlot> _temperedSlots = new List<TemperedDrumSlot>();

        private CensorDecreeDef[] _runDecrees = Array.Empty<CensorDecreeDef>();
        private CensorDecreeDef _activeDecree;
        private SubDeskDirectiveDef _activeDirective;
        private TypeDieDef[] _editionTypeDieDefs = Array.Empty<TypeDieDef>();
        private SundryDef[] _editionSundryDefs = Array.Empty<SundryDef>();
        private DispatchNodeOffer[] _dispatchOffers = Array.Empty<DispatchNodeOffer>();
        private int[] _breakerExpectedSequence = { 0, 1, 2 };

        private SeededRng _rng = new SeededRng(1u);
        private ShiftLoadoutId _selectedLoadout = ShiftLoadoutId.NightDeskStandard;
        private RunPhase _phase = RunPhase.Title;
        private int _editionNumber = 1;
        private int _cycleNumber = 1;
        private bool _isOvertime;
        private bool _isEndlessOvertime;
        private bool _isTrueEnding;
        private bool _dispatchSelectionPending;
        private int _breakerFusesRecovered;
        private bool _breakerOverrideTriggered;
        private bool _pendingOvertimeAfterGuillotine;
        private CycleMode _selectedMode = CycleMode.FullPress;
        private EditionQuota _quota = StarterCatalog.GetEditionQuota(1);

        private int _pullsTotal;
        private int _pullsRemaining;
        private int _pullsUsed;
        private int _pendingBonusPulls;
        private int _unbankedImpressions;
        private int _bankedImpressions;
        private int _brassStamps;
        private int _pressure = PressConstants.DefaultPressure;
        private float _editionMult = 1.0f;
        private int _clampsOwned = PressConstants.MinClamps;
        private int _tempExtraClamps;
        private float _redactedWeightBonus;
        private float _cycleRedactedWeightBonus;
        private bool _bypassFuseArmed;
        private bool _bypassFuseUsedThisEdition;
        private bool _freeCrucibleActionArmed;
        private bool _decreeSuspendedThisCycle;
        private bool _keroseneArmed;
        private bool _burnisherArmed;
        private bool _rosinChalkActive;
        private bool _leadRationCycleMultActive;
        private int _bloodTallowPullsRemaining;
        private bool _blackoutCondenserUsedThisCycle;
        private int _proofreaderPendingPressureBonus;
        private int _widowPendingPityBonus;
        private bool _stampFumbleTriggeredThisEdition;
        private bool _indexingNudgeUsedThisCycle;
        private float _latentRatchetJamHeat;
        private int _ledgerImpressionsEarned;
        private int _ledgerDieAndTemperBonus;
        private int _ledgerImpressionsBurned;
        private int _ledgerPullsJammed;
        private int _ledgerStampsEarned;
        private int _ledgerStampsSpent;
        private int _ledgerIndexingNudges;
        private int _ledgerMatrixShaves;
        private int _ledgerCellsTempered;
        private int _ledgerBureauClaimed;
        private int _ledgerUndergroundClaimed;
        private int _ledgerBreakerShortCircuits;
        private string _ledgerTopContributor = "Standard Press Lines";
        private int _pendingGuillotineChops;
        private int _consecutiveMisses;
        private int _consecutiveHits;
        private int _totalPullsThisRun;
        private int _editionsCleared;
        private int _bestPullScore;
        private PullResult _lastPull;
        private string _lastTickerLine = string.Empty;
        private string _lastStatusMessage = "Press awaits operator.";

        public event Action<SliceSnapshot> StateChanged;
        public event Action<CycleMode> CycleModeSelected;
        public event Action<int, bool, float> ClampToggled;
        public event Action<PullResult> PullStarted;
        public event Action<PullResult> PullResolved;
        public event Action<bool> NearMissTriggered;
        public event Action<int, bool> RedactedBlackoutTriggered;
        public event Action LeverJammed;
        public event Action<int, int, bool> ProofCheckResolved;
        public event Action<int> GuillotineRequired;
        public event Action<SeverPenaltySummary> DigitSevered;
        public event Action<UpgradeOffer> UpgradePurchased;
        public event Action<TypeDieOffer> TypeDiePurchased;
        public event Action<GraftedDieSlot> TypeDieGrafted;
        public event Action<HandSide, int, ProstheticKind> ProstheticCrafted;
        public event Action<int> EarlyDispatchLockedIn;
        public event Action<CensorDecreeDef> DecreeActivated;
        public event Action<int> EditionCleared;
        public event Action<RunPhase> RunEnded;
        public event Action<string> TickerLineEmitted;
        public event Action<SundryId> SundryUsed;
        public event Action<DispatchNodeOffer> DispatchRouteChosen;
        public event Action<LivingSlugInstance> LivingSlugAcquired;
        public event Action<int> BreakerFuseSlotted;
        public event Action BreakerShortCircuited;
        public event Action TrueEndingTriggered;
        public event Action<int, int> IndexingRatchetNudged;
        public event Action<SubDeskClauseSide> WireDirectiveFulfilled;
        public event Action<OperatorMemorialRecord> OperatorMemorialRecorded;

        public RunPhase Phase
        {
            get { return _phase; }
        }

        public int EditionNumber
        {
            get { return _editionNumber; }
        }

        public int CycleNumber
        {
            get { return _cycleNumber; }
        }

        public HandGuillotineState Hands
        {
            get { return _hands; }
        }

        public SeededRng Rng
        {
            get { return _rng; }
        }

        public CensorDecreeDef ActiveDecree
        {
            get { return _activeDecree; }
        }

        public IReadOnlyList<int> DrumStopOffsets
        {
            get { return Array.AsReadOnly((int[])_drumStopOffsets.Clone()); }
        }

        public bool CanLockInEarly
        {
            get
            {
                return (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                    && _pullsRemaining >= 1
                    && (_bankedImpressions + _unbankedImpressions) >= CurrentCheckpointTarget;
            }
        }

        public int EarlyLockInBonusStamps
        {
            get { return CanLockInEarly ? Math.Min(2, _pullsRemaining) : 0; }
        }

        public bool SelectShiftLoadout(ShiftLoadoutId loadoutId)
        {
            if (_phase != RunPhase.Title
                && !(_phase == RunPhase.CycleSelect && _totalPullsThisRun == 0 && _editionNumber == 1 && _cycleNumber == 1))
            {
                return false;
            }
            _selectedLoadout = loadoutId;
            if (_phase == RunPhase.CycleSelect)
            {
                StartNewRun(_rng.Seed);
                return true;
            }
            ShiftLoadoutDef def = CampaignCatalog.GetShiftLoadout(loadoutId);
            _lastStatusMessage = "Shift Loadout armed: " + def.Name + ".";
            EmitStateChanged();
            return true;
        }

        public void StartNewRun(uint seed)
        {
            _rng = new SeededRng(seed);
            _hands.Reset();
            Array.Clear(_heldColumns, 0, _heldColumns.Length);
            Array.Clear(_drumStopOffsets, 0, _drumStopOffsets.Length);
            Array.Clear(_columnBlessings, 0, _columnBlessings.Length);
            Array.Clear(_columnShaveStacks, 0, _columnShaveStacks.Length);
            _temperedSlots.Clear();
            ClearGraftMatrix();
            _unassignedDies.Clear();
            _purchasedDieIdsThisEdition.Clear();
            _ownedSundries.Clear();
            _purchasedSundriesThisEdition.Clear();
            _activeSlugs.Clear();
            Array.Clear(_breakerSlottedFuses, 0, _breakerSlottedFuses.Length);
            _breakerSlottedOrder.Clear();
            _breakerExpectedSequence = CampaignCatalog.RollBreakerSequence(seed);
            _breakerFusesRecovered = 0;
            _breakerOverrideTriggered = false;
            _dispatchOffers = Array.Empty<DispatchNodeOffer>();
            _dispatchSelectionPending = false;
            _isTrueEnding = false;
            _isEndlessOvertime = false;

            _runDecrees = StarterCatalog.RollRunDecrees(seed);
            _editionNumber = 1;
            _activeDecree = _runDecrees.Length > 0 ? _runDecrees[0] : null;
            _activeDirective = CampaignCatalog.RollSubDeskDirective(seed, 1);
            _editionTypeDieDefs = StarterCatalog.RollTypeDieDefsForEdition(seed, 1);
            _editionSundryDefs = CampaignCatalog.RollSundryDefsForEdition(seed, 1);
            _stampFumbleTriggeredThisEdition = false;
            _ledgerImpressionsEarned = 0;
            _ledgerDieAndTemperBonus = 0;
            _ledgerImpressionsBurned = 0;
            _ledgerPullsJammed = 0;
            _ledgerStampsEarned = 0;
            _ledgerStampsSpent = 0;
            _ledgerIndexingNudges = 0;
            _ledgerMatrixShaves = 0;
            _ledgerCellsTempered = 0;
            _ledgerBureauClaimed = 0;
            _ledgerUndergroundClaimed = 0;
            _ledgerBreakerShortCircuits = 0;
            _ledgerTopContributor = "Standard Press Lines";

            _cycleNumber = 1;
            _isOvertime = false;
            _pendingOvertimeAfterGuillotine = false;
            _selectedMode = CycleMode.FullPress;
            _quota = StarterCatalog.GetEditionQuota(1);

            _pullsTotal = StarterCatalog.GetCycleModeConfig(CycleMode.FullPress).Pulls;
            _pullsRemaining = _pullsTotal;
            _pullsUsed = 0;
            _pendingBonusPulls = 0;
            _unbankedImpressions = 0;
            _bankedImpressions = 0;
            _brassStamps = 0;
            _pressure = PressConstants.DefaultPressure;
            _editionMult = 1.0f;
            _clampsOwned = PressConstants.MinClamps;
            _redactedWeightBonus = 0f;
            _bypassFuseArmed = false;
            _bypassFuseUsedThisEdition = false;
            _freeCrucibleActionArmed = false;
            ResetCycleTransientModifiers();
            _pendingGuillotineChops = 0;
            _consecutiveMisses = 0;
            _consecutiveHits = 0;
            _totalPullsThisRun = 0;
            _editionsCleared = 0;
            _bestPullScore = 0;
            _lastPull = null;
            _lastTickerLine = string.Empty;

            ApplySelectedLoadout();

            _phase = RunPhase.CycleSelect;
            _lastStatusMessage = "Edition 1 opened (" + CampaignCatalog.GetShiftLoadout(_selectedLoadout).Name
                + "). Decree: "
                + (_activeDecree != null ? _activeDecree.Title : "NONE")
                + ". Choose Full Press or Short Edition.";

            if (_activeDecree != null)
            {
                DecreeActivated?.Invoke(_activeDecree);
            }
            EmitStateChanged();
        }

        public bool SelectCycleMode(CycleMode mode)
        {
            if (_phase != RunPhase.CycleSelect)
            {
                return false;
            }
            if (_hands.IsGameOver)
            {
                EnterGameOver("Operator has no functional digits remaining.");
                return false;
            }

            CycleModeConfig config = StarterCatalog.GetCycleModeConfig(mode);
            int modePulls = config.Pulls;
            CensorDecreeDef effDecree = EffectiveActiveDecree;
            if (effDecree != null
                && effDecree.Id == CensorDecreeId.ShortShiftMandate
                && mode == CycleMode.FullPress)
            {
                modePulls = 5;
            }

            HandPenaltyState penalties = _hands.GetPenalties();
            int basePulls = penalties.MaxPullsPerCycleCap.HasValue
                ? Math.Min(modePulls, penalties.MaxPullsPerCycleCap.Value)
                : modePulls;

            _selectedMode = mode;
            _pullsTotal = basePulls + _pendingBonusPulls;
            _pullsRemaining = _pullsTotal;
            _pullsUsed = 0;
            _pendingBonusPulls = 0;
            _consecutiveMisses = 0;
            _consecutiveHits = 0;
            _isOvertime = false;
            _hands.BeginCycle();
            Array.Clear(_heldColumns, 0, _heldColumns.Length);

            _phase = RunPhase.ReadyToPull;
            _lastStatusMessage = config.Label + " armed (" + _pullsTotal + " pulls). Proof target: "
                + CurrentCheckpointTarget + ".";

            CycleModeSelected?.Invoke(mode);
            EmitStateChanged();
            return true;
        }

        public bool ToggleClamp(int col)
        {
            if (_phase != RunPhase.ReadyToPull && _phase != RunPhase.Overtime)
            {
                return false;
            }
            if (col < 0 || col >= PressConstants.Cols)
            {
                return false;
            }
            if (_hands.GetPenalties().ColumnHoldDisabled && !_rosinChalkActive)
            {
                _lastStatusMessage = "Right hand injury locks cylinder clamps.";
                EmitStateChanged();
                return false;
            }

            int effClamps = GetEffectiveClampsOwned();
            if (!_heldColumns[col])
            {
                int held = PressResolver.CountHeld(_heldColumns);
                if (held >= effClamps)
                {
                    _lastStatusMessage = "CLAMP LIMIT: " + effClamps;
                    EmitStateChanged();
                    return false;
                }
            }

            _heldColumns[col] = !_heldColumns[col];
            GraftedDieSlot[] grafted = GetGraftedDiesArray();
            PressResolver.ComputeDieAdjacency(grafted, out _, out _, out float adjJamReduction);
            ClampJamState jamState = PressResolver.GetClampJamState(
                effClamps,
                _heldColumns,
                false,
                EffectiveActiveDecree,
                adjJamReduction,
                _columnBlessings,
                _keroseneArmed,
                _latentRatchetJamHeat);

            _lastStatusMessage = _heldColumns[col]
                ? "Column " + (col + 1) + " clamped (+" + Math.Round(jamState.JamChance * 100f) + "% jam)."
                : "Column " + (col + 1) + " released.";

            ClampToggled?.Invoke(col, _heldColumns[col], jamState.JamChance);
            EmitStateChanged();
            return true;
        }

        public PullResult PullPress()
        {
            if (_phase != RunPhase.ReadyToPull && _phase != RunPhase.Overtime)
            {
                return null;
            }
            if (_pullsRemaining <= 0 || _hands.IsGameOver)
            {
                return null;
            }

            HandPenaltyState penalties = _hands.GetPenalties();
            if (penalties.ColumnHoldDisabled && !_rosinChalkActive)
            {
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
            }

            _totalPullsThisRun += 1;
            CensorDecreeDef effDecree = EffectiveActiveDecree;
            int effectivePressure = GetEffectivePressure();
            int effClamps = GetEffectiveClampsOwned();
            bool tourniquetActive = HasGraftedEffect(TypeDieEffectKind.TourniquetClamp);
            int bypassBonusPulls = (effDecree != null && effDecree.Id == CensorDecreeId.OverheatedInkRail)
                ? 1
                : 2;

            bool bloodTallowActive = _bloodTallowPullsRemaining > 0;
            float effBloodInk = _hands.GetBloodInkMult(tourniquetActive) + (bloodTallowActive ? 0.60f : 0f);
            float effRedactedBonus = _redactedWeightBonus
                + _cycleRedactedWeightBonus
                + (bloodTallowActive ? 1.5f : 0f);
            float extraJam = _rosinChalkActive
                ? ComputeLeftOnlyLeverJamDrift(_hands.LeftFunctionalCount)
                : penalties.LeverJamChance;

            PressPullRequest request = new PressPullRequest
            {
                Rng = _rng,
                PullIndex = _totalPullsThisRun,
                CyclePullIndex = _pullsUsed + 1,
                Pressure = effectivePressure,
                ConsecutiveMisses = _consecutiveMisses,
                ConsecutiveHits = _consecutiveHits,
                BloodInkMult = effBloodInk,
                EditionMult = _editionMult,
                UnbankedImpressions = _unbankedImpressions,
                ClampsOwned = effClamps,
                HeldColumns = (bool[])_heldColumns.Clone(),
                PreviousGrid = _lastPull != null ? _lastPull.ToFlatGridCopy() : null,
                PreviousDrumStopOffsets = (int[])_drumStopOffsets.Clone(),
                RedactedWeightBonus = effRedactedBonus,
                ExtraLeverJamChance = extraJam,
                BlackoutBypassArmed = _bypassFuseArmed,
                BonusPullsOnBypass = bypassBonusPulls,
                FunctionalFingersRemaining = _hands.TotalFunctionalDigits,
                SeveredDigitCount = _hands.SeveredCount,
                GraftedDies = GetGraftedDiesArray(),
                ActiveDecree = effDecree,
                BrassThimbleColumns = _hands.GetBrassThimbleColumnMask(),
                JamShieldChargesRemaining = _hands.JamShieldChargesRemaining,
                BloodNibActive = _hands.HasProsthetic(ProstheticKind.BloodNib),
                BloodNibThresholdRaiseAvailable = _hands.BloodNibThresholdAvailable,
                KeroseneArmed = _keroseneArmed,
                BurnisherArmed = _burnisherArmed,
                LeadRationCycleMultActive = _leadRationCycleMultActive,
                BloodTallowActive = bloodTallowActive,
                BlackoutCondenserAvailable = !_blackoutCondenserUsedThisCycle,
                ProstheticDigitCount = CountAllProstheticDigits(),
                IsBloodInkOverdrive = _hands.IsBloodInkOverdrive,
                ProofreaderPendingPressureBonus = _proofreaderPendingPressureBonus,
                WidowPendingPityBonus = _widowPendingPityBonus,
                ActiveSlugs = Array.AsReadOnly(_activeSlugs.ToArray()),
                ColumnBlessings = Array.AsReadOnly((ColumnBlessingKind[])_columnBlessings.Clone()),
                BreakerExpectedSequence = Array.AsReadOnly((int[])_breakerExpectedSequence.Clone()),
                ColumnShaveStacks = (int[])_columnShaveStacks.Clone(),
                TemperedSlots = _temperedSlots.ToArray(),
                LatentRatchetJamHeat = _latentRatchetJamHeat
            };

            PullResult result = PressResolver.ResolvePull(request);

            // Consume single-pull armed sundry charges and latent ratchet heat.
            _keroseneArmed = false;
            _burnisherArmed = false;
            _latentRatchetJamHeat = 0f;
            _proofreaderPendingPressureBonus = 0;
            _widowPendingPityBonus = 0;
            if (_bloodTallowPullsRemaining > 0)
            {
                _bloodTallowPullsRemaining -= 1;
            }
            UpdateTemperedSlotsAfterPull(result);

            _lastPull = result;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                _drumStopOffsets[col] = result.DrumStopOffsets[col];
            }

            if (result.JamShieldAbsorbed)
            {
                _hands.TryConsumeJamShield();
            }
            if (result.BloodNibThresholdConsumed)
            {
                _hands.MarkBloodNibThresholdUsed();
            }
            if (result.BlackoutCondenserTriggered)
            {
                _blackoutCondenserUsedThisCycle = true;
            }
            if (result.SeditiousAmpTriggered)
            {
                _cycleRedactedWeightBonus += 0.35f;
            }
            if (result.ProofreaderTriggered)
            {
                _proofreaderPendingPressureBonus = 2;
            }
            if (result.WidowTriggered)
            {
                _widowPendingPityBonus = 2;
            }
            if (result.BonusStampsEarned > 0)
            {
                _brassStamps += result.BonusStampsEarned;
                _ledgerStampsEarned += result.BonusStampsEarned;
            }
            if (!string.IsNullOrEmpty(result.ActiveSlugSpeechLine))
            {
                EmitTickerLine(result.ActiveSlugSpeechLine);
            }

            _pullsUsed += 1;
            _pullsRemaining = Math.Max(0, _pullsRemaining - 1);
            _consecutiveMisses = result.ConsecutiveMisses;
            _consecutiveHits = result.ConsecutiveHits;

            if (result.LeverJammed)
            {
                _ledgerPullsJammed += 1;
                _lastStatusMessage = "LEVER JAMMED! Cylinder seized; pull wasted.";
                LeverJammed?.Invoke();
            }
            else if (result.TriggeredBlackout && !result.BlackoutBypassed)
            {
                _ledgerImpressionsBurned += result.ImpressionsBurned;
                _unbankedImpressions = 0;
                _lastStatusMessage = "CENSOR BLACKOUT! Burned " + result.ImpressionsBurned + " Impressions.";
                RedactedBlackoutTriggered?.Invoke(result.ImpressionsBurned, false);
            }
            else
            {
                if (result.TriggeredBlackout && result.BlackoutBypassed)
                {
                    _bypassFuseArmed = false;
                    _bypassFuseUsedThisEdition = true;
                    RedactedBlackoutTriggered?.Invoke(0, true);
                }

                _unbankedImpressions += result.ImpressionsEarned;
                _ledgerImpressionsEarned += result.ImpressionsEarned;
                _ledgerDieAndTemperBonus += result.FlatDieBonusImpressions + result.BloodNibBonusImpressions + result.WetProofBonusImpressions;
                if (result.ImpressionsEarned > _bestPullScore)
                {
                    _bestPullScore = result.ImpressionsEarned;
                    UpdateTopContributor(result);
                }
                if (result.BonusPullsGranted > 0)
                {
                    _pullsRemaining += result.BonusPullsGranted;
                    _pullsTotal += result.BonusPullsGranted;
                }
                EvaluateSubDeskDirectiveAfterPull(result);

                if (result.BlackoutBypassed)
                {
                    _lastStatusMessage = "BYPASS FUSE held! +" + result.ImpressionsEarned + " IMP, +"
                        + result.BonusPullsGranted + " pull" + (result.BonusPullsGranted == 1 ? "" : "s") + ".";
                }
                else if (result.JamShieldAbsorbed)
                {
                    _lastStatusMessage = "IRON KNUCKLE absorbed jam! +" + result.ImpressionsEarned + " IMP.";
                }
                else if (result.BloodNibThresholdConsumed)
                {
                    _lastStatusMessage = "BLOOD NIB blocked 3-bar blackout! +" + result.ImpressionsEarned + " IMP.";
                }
                else if (result.ImpressionsEarned > 0)
                {
                    _lastStatusMessage = "Stamped +" + result.ImpressionsEarned + " IMP ("
                        + result.PatternHits.Count + " hit" + (result.PatternHits.Count == 1 ? "" : "s")
                        + (result.BurnisherRetriggered ? ", BURNISHED" : string.Empty)
                        + (result.MoleConvertedCount > 0 ? ", MOLE x" + result.MoleConvertedCount : string.Empty) + ").";
                }
                else if (result.RedactedWarning)
                {
                    _lastStatusMessage = "Dry pull. Censor warning (" + result.RedactedCount + " Redacted).";
                }
                else
                {
                    _lastStatusMessage = "Dry pull. Pity pressure building.";
                }
            }

            if (!result.LeverJammed && result.IsCol5NearMiss)
            {
                NearMissTriggered?.Invoke(true);
            }

            _phase = RunPhase.Rolling;
            PullStarted?.Invoke(result);
            PullResolved?.Invoke(result);
            EmitStateChanged();
            return result;
        }

        public void CompletePullAnimation()
        {
            if (_phase != RunPhase.Rolling && _phase != RunPhase.Resolving)
            {
                return;
            }

            _phase = RunPhase.Resolving;

            if (_pullsRemaining > 0)
            {
                _phase = _isOvertime ? RunPhase.Overtime : RunPhase.ReadyToPull;
                EmitStateChanged();
                return;
            }

            ResolveProofCheck(0);
        }

        public bool LockInDispatchEarly()
        {
            if (!CanLockInEarly)
            {
                return false;
            }

            int bonusStamps = Math.Min(2, _pullsRemaining);
            _brassStamps += bonusStamps;
            _ledgerStampsEarned += bonusStamps;
            _pullsRemaining = 0;
            Array.Clear(_heldColumns, 0, _heldColumns.Length);

            EarlyDispatchLockedIn?.Invoke(bonusStamps);
            ResolveProofCheck(bonusStamps);
            return true;
        }

        public bool BuyTypeDie(string dieId)
        {
            if (string.IsNullOrEmpty(dieId))
            {
                return false;
            }
            if (!IsManagementPhase())
            {
                return false;
            }
            if (_hands.GetPenalties().ShopDisabled)
            {
                _lastStatusMessage = "Left hand unusable. Type-Die requisition locked.";
                EmitStateChanged();
                return false;
            }
            int maxRackSlots = GetMaxActiveUnassignedDieSlots();
            if (_unassignedDies.Count >= maxRackSlots)
            {
                _lastStatusMessage = "Die rack full (" + _unassignedDies.Count + "/" + maxRackSlots + "). Graft a die or fit a prosthetic.";
                EmitStateChanged();
                return false;
            }

            TypeDieDef chosen = null;
            for (int i = 0; i < _editionTypeDieDefs.Length; i++)
            {
                if (string.Equals(_editionTypeDieDefs[i].Id, dieId, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = _editionTypeDieDefs[i];
                    break;
                }
            }

            if (chosen == null || _purchasedDieIdsThisEdition.Contains(chosen.Id))
            {
                return false;
            }
            if (_brassStamps < chosen.StampCost)
            {
                return false;
            }

            _brassStamps -= chosen.StampCost;
            _ledgerStampsSpent += chosen.StampCost;
            bool fumbled = TryApplyStampFumble();
            _purchasedDieIdsThisEdition.Add(chosen.Id);
            _unassignedDies.Add(chosen);

            TypeDieOffer purchasedOffer = new TypeDieOffer(
                chosen.Id,
                chosen.Name,
                chosen.Archetype,
                chosen.StampCost,
                chosen.Description,
                chosen.FlavorText,
                true,
                false);

            _lastStatusMessage = "Acquired Type-Die: " + chosen.Name + ". Ready to graft onto drum slot."
                + (fumbled ? " (Fumbled -1 ST!)" : string.Empty);
            TypeDiePurchased?.Invoke(purchasedOffer);
            EmitStateChanged();
            return true;
        }

        public bool GraftTypeDieToSlot(string dieId, int col, int drumSlot)
        {
            if (string.IsNullOrEmpty(dieId))
            {
                return false;
            }
            if (!IsManagementPhase())
            {
                return false;
            }
            if (col < 0 || col >= PressConstants.Cols)
            {
                return false;
            }
            if (drumSlot < 0 || drumSlot >= PressConstants.DrumSlotCount)
            {
                return false;
            }
            if (_graftMatrix[col, drumSlot] != null)
            {
                return false;
            }

            int unassignedIndex = -1;
            for (int i = 0; i < _unassignedDies.Count; i++)
            {
                if (string.Equals(_unassignedDies[i].Id, dieId, StringComparison.OrdinalIgnoreCase))
                {
                    unassignedIndex = i;
                    break;
                }
            }
            if (unassignedIndex < 0)
            {
                return false;
            }

            TypeDieDef def = _unassignedDies[unassignedIndex];
            _unassignedDies.RemoveAt(unassignedIndex);

            GraftedDieSlot grafted = new GraftedDieSlot(
                col,
                drumSlot,
                def.Id,
                def.Name,
                def.Archetype,
                def.EffectKind,
                def.Description);
            _graftMatrix[col, drumSlot] = grafted;

            _lastStatusMessage = "Grafted " + def.Name + " to Col " + (col + 1) + " Slot " + (drumSlot + 1) + ".";
            TypeDieGrafted?.Invoke(grafted);
            EmitStateChanged();
            return true;
        }

        public bool GraftTypeDieToColumn(string dieId, int col)
        {
            if (col < 0 || col >= PressConstants.Cols)
            {
                return false;
            }

            int offset = PressResolver.NormalizeDrumOffset(_drumStopOffsets[col]);
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                int slot = (offset + row) % PressConstants.DrumSlotCount;
                if (_graftMatrix[col, slot] == null)
                {
                    return GraftTypeDieToSlot(dieId, col, slot);
                }
            }

            for (int slot = 0; slot < PressConstants.DrumSlotCount; slot++)
            {
                if (_graftMatrix[col, slot] == null)
                {
                    return GraftTypeDieToSlot(dieId, col, slot);
                }
            }

            return false;
        }

        public bool BuySundry(SundryId sundryId)
        {
            if (!IsManagementPhase())
            {
                return false;
            }
            if (_hands.GetPenalties().ShopDisabled)
            {
                _lastStatusMessage = "Left hand unusable. Sundries requisition locked.";
                EmitStateChanged();
                return false;
            }
            if (_ownedSundries.Count >= PressConstants.MaxSundrySlots)
            {
                _lastStatusMessage = "Sundries tray full (3/3). Use an item first.";
                EmitStateChanged();
                return false;
            }

            SundryDef chosen = null;
            for (int i = 0; i < _editionSundryDefs.Length; i++)
            {
                if (_editionSundryDefs[i].Id == sundryId)
                {
                    chosen = _editionSundryDefs[i];
                    break;
                }
            }

            if (chosen == null || _purchasedSundriesThisEdition.Contains(chosen.Id))
            {
                return false;
            }
            if (_brassStamps < chosen.StampCost)
            {
                return false;
            }

            _brassStamps -= chosen.StampCost;
            _ledgerStampsSpent += chosen.StampCost;
            bool fumbled = TryApplyStampFumble();
            _purchasedSundriesThisEdition.Add(chosen.Id);
            _ownedSundries.Add(chosen);
            _lastStatusMessage = "Stowed sundry: " + chosen.Name + "." + (fumbled ? " (Fumbled -1 ST!)" : string.Empty);
            EmitStateChanged();
            return true;
        }

        public bool UseSundry(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _ownedSundries.Count)
            {
                return false;
            }
            if (_phase == RunPhase.Title || _phase == RunPhase.GameOver || _phase == RunPhase.Victory || _phase == RunPhase.TrueVictory)
            {
                return false;
            }

            SundryDef item = _ownedSundries[slotIndex];
            bool consumed = false;

            switch (item.Id)
            {
                case SundryId.KeroseneFlask:
                    if (!_keroseneArmed && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime || _phase == RunPhase.CycleSelect))
                    {
                        _keroseneArmed = true;
                        _lastStatusMessage = "Kerosene Lamp Flask lit. Next pull: -25% jam heat, +2 Pressure.";
                        consumed = true;
                    }
                    break;
                case SundryId.BenzineRag:
                    if (_lastPull != null && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime))
                    {
                        int scrubbed = ScrubLastPullRedactedBars();
                        if (scrubbed > 0)
                        {
                            _lastStatusMessage = "Benzine Rag scrubbed " + scrubbed + " Redacted Bar" + (scrubbed == 1 ? "" : "s") + ".";
                            consumed = true;
                        }
                    }
                    break;
                case SundryId.LeadRation:
                    if (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                    {
                        if (!_leadRationCycleMultActive)
                        {
                            _leadRationCycleMultActive = true;
                            _lastStatusMessage = "Lead Ingot Ration burned mid-cycle: +25% Pattern Mult this cycle.";
                            consumed = true;
                        }
                    }
                    else if (!_freeCrucibleActionArmed)
                    {
                        _freeCrucibleActionArmed = true;
                        _lastStatusMessage = "Lead Ingot Ration loaded: next Crucible Prosthetic or Etching Graft is free.";
                        consumed = true;
                    }
                    break;
                case SundryId.BoneBurnisher:
                    if (!_burnisherArmed && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime || _phase == RunPhase.CycleSelect))
                    {
                        _burnisherArmed = true;
                        _lastStatusMessage = "Bone-Folder Burnisher armed: top horizontal/diagonal pattern retriggers +1.";
                        consumed = true;
                    }
                    break;
                case SundryId.SmuggledRagPaper:
                    if (_unbankedImpressions > 0 && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime))
                    {
                        int secured = (int)Math.Round(_unbankedImpressions * 0.60, MidpointRounding.AwayFromZero);
                        secured = Math.Min(_unbankedImpressions, Math.Max(1, secured));
                        _unbankedImpressions -= secured;
                        _bankedImpressions += secured;
                        _lastStatusMessage = "Smuggled Rag-Paper Roll banked +" + secured + " IMP safely.";
                        consumed = true;
                    }
                    break;
                case SundryId.PneumaticBribe:
                    if (!_decreeSuspendedThisCycle && _activeDecree != null
                        && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime || _phase == RunPhase.CycleSelect))
                    {
                        _decreeSuspendedThisCycle = true;
                        _lastStatusMessage = "Pneumatic Bribe Capsule dispatched. Decree suspended this cycle.";
                        consumed = true;
                    }
                    break;
                case SundryId.BloodTallowTaper:
                    if (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime || _phase == RunPhase.CycleSelect)
                    {
                        _bloodTallowPullsRemaining = 2;
                        _lastStatusMessage = "Blood-Tallow Taper lit: +0.60x Blood-Ink for 2 pulls (+1.5 Redacted weight).";
                        consumed = true;
                    }
                    break;
                case SundryId.RosinChalk:
                    if (!_rosinChalkActive && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime || _phase == RunPhase.CycleSelect))
                    {
                        _rosinChalkActive = true;
                        _tempExtraClamps = 1;
                        _lastStatusMessage = "Rosin Grip Chalk applied: Right-Hand drag cleared, +1 temp Clamp this cycle.";
                        consumed = true;
                    }
                    break;
            }

            if (!consumed)
            {
                return false;
            }

            _ownedSundries.RemoveAt(slotIndex);
            SundryUsed?.Invoke(item.Id);
            EmitStateChanged();
            return true;
        }

        public bool GraftDieOntoDie(string unassignedDieId, int col, int drumSlot)
        {
            if (string.IsNullOrEmpty(unassignedDieId) || !IsManagementPhase())
            {
                return false;
            }
            if (_hands.GetPenalties().CrucibleDisabled && !_freeCrucibleActionArmed)
            {
                _lastStatusMessage = "Left hand crippled (1 digit). Fit a Prosthetic Splint or use Lead Ration.";
                EmitStateChanged();
                return false;
            }
            if (col < 0 || col >= PressConstants.Cols || drumSlot < 0 || drumSlot >= PressConstants.DrumSlotCount)
            {
                return false;
            }
            GraftedDieSlot target = _graftMatrix[col, drumSlot];
            if (target == null || target.IsDualEtched)
            {
                return false;
            }
            if (!_freeCrucibleActionArmed && _brassStamps < PressConstants.CrucibleGraftStampCost)
            {
                _lastStatusMessage = "Need 1 Brass Stamp (or Lead Ingot Ration) for 2/2 Etching Graft.";
                EmitStateChanged();
                return false;
            }

            int unassignedIndex = FindUnassignedDieIndex(unassignedDieId);
            if (unassignedIndex < 0)
            {
                return false;
            }

            if (_freeCrucibleActionArmed)
            {
                _freeCrucibleActionArmed = false;
            }
            else
            {
                _brassStamps -= PressConstants.CrucibleGraftStampCost;
            }

            TypeDieDef def = _unassignedDies[unassignedIndex];
            _unassignedDies.RemoveAt(unassignedIndex);

            GraftedDieSlot dual = new GraftedDieSlot(
                target.Col,
                target.DrumSlot,
                target.DieId,
                target.Name,
                target.Archetype,
                target.EffectKind,
                target.Description + " | 2/2: " + def.Description,
                def.EffectKind,
                def.Name);
            _graftMatrix[col, drumSlot] = dual;

            _lastStatusMessage = "Dual-etched " + def.Name + " onto " + target.Name + " (2/2) at Col "
                + (col + 1) + " Slot " + (drumSlot + 1) + ".";
            TypeDieGrafted?.Invoke(dual);
            EmitStateChanged();
            return true;
        }

        public bool ApplyColumnBlessing(string unassignedDieId, int col, ColumnBlessingKind kind)
        {
            if (string.IsNullOrEmpty(unassignedDieId) || kind == ColumnBlessingKind.None || !IsManagementPhase())
            {
                return false;
            }
            if (_hands.GetPenalties().CrucibleDisabled && !_freeCrucibleActionArmed)
            {
                _lastStatusMessage = "Left hand crippled (1 digit). Fit a Prosthetic Splint or use Lead Ration.";
                EmitStateChanged();
                return false;
            }
            if (col < 0 || col >= PressConstants.Cols)
            {
                return false;
            }
            if (!_freeCrucibleActionArmed && _brassStamps < PressConstants.CrucibleGraftStampCost)
            {
                _lastStatusMessage = "Need 1 Brass Stamp (or Lead Ingot Ration) for Column Blessing.";
                EmitStateChanged();
                return false;
            }

            int unassignedIndex = FindUnassignedDieIndex(unassignedDieId);
            if (unassignedIndex < 0)
            {
                return false;
            }

            if (_freeCrucibleActionArmed)
            {
                _freeCrucibleActionArmed = false;
            }
            else
            {
                _brassStamps -= PressConstants.CrucibleGraftStampCost;
            }

            TypeDieDef def = _unassignedDies[unassignedIndex];
            _unassignedDies.RemoveAt(unassignedIndex);
            _columnBlessings[col] = kind;

            _lastStatusMessage = "Smelted " + def.Name + " into Drum " + (col + 1) + " Blessing (" + kind + ").";
            EmitStateChanged();
            return true;
        }

        public bool CraftCrucibleProsthetic(HandSide side, int digitIndex, ProstheticKind kind)
        {
            if (kind == ProstheticKind.None || !IsManagementPhase())
            {
                return false;
            }
            int cost = _freeCrucibleActionArmed ? 0 : PressConstants.ProstheticStampCost;
            if (_brassStamps < cost)
            {
                return false;
            }

            if (!_hands.ApplyProsthetic(side, digitIndex, kind))
            {
                return false;
            }

            if (_freeCrucibleActionArmed)
            {
                _freeCrucibleActionArmed = false;
            }
            else
            {
                _brassStamps -= cost;
            }

            int ladleCount = CountGraftedEffect(TypeDieEffectKind.SlagLadle);
            int refund = ladleCount * 2;
            if (refund > 0)
            {
                _brassStamps += refund;
            }

            _lastStatusMessage = "Forged " + kind + " on " + side + " digit " + (digitIndex + 1)
                + (cost == 0 ? " (Lead Ration waived cost)" : string.Empty)
                + (refund > 0 ? " (Slag Ladle +" + refund + " Stamps)." : ".");
            ProstheticCrafted?.Invoke(side, digitIndex, kind);
            EmitStateChanged();
            return true;
        }

        public string GetVisibleSlotDieId(int col, int row)
        {
            if (col < 0 || col >= PressConstants.Cols || row < 0 || row >= PressConstants.Rows)
            {
                return null;
            }
            int slot = (PressResolver.NormalizeDrumOffset(_drumStopOffsets[col]) + row) % PressConstants.DrumSlotCount;
            GraftedDieSlot grafted = _graftMatrix[col, slot];
            return grafted != null ? grafted.DieId : null;
        }

        public bool IsCellDieActive(int col, int row)
        {
            return !string.IsNullOrEmpty(GetVisibleSlotDieId(col, row));
        }

        public SeverPenaltySummary ChooseGuillotineSever(HandSide side, int digitIndex)
        {
            if (_phase != RunPhase.GuillotineChoice || _pendingGuillotineChops <= 0)
            {
                throw new InvalidOperationException("Guillotine choice is not currently active.");
            }

            SeverPenaltySummary summary = _hands.SeverDigit(side, digitIndex, _editionNumber, _cycleNumber);
            _pendingGuillotineChops -= 1;

            if (_hands.GetPenalties().ColumnHoldDisabled)
            {
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
            }

            DigitSevered?.Invoke(summary);

            if (_hands.IsGameOver)
            {
                _pendingGuillotineChops = 0;
                _pendingOvertimeAfterGuillotine = false;
                EnterGameOver("All ten digits lost. The press claims the operator.");
                return summary;
            }

            if (_pendingGuillotineChops > 0)
            {
                _lastStatusMessage = summary.Description + " " + _pendingGuillotineChops
                    + " chop remaining.";
                GuillotineRequired?.Invoke(_pendingGuillotineChops);
                EmitStateChanged();
                return summary;
            }

            if (_pendingOvertimeAfterGuillotine)
            {
                _pendingOvertimeAfterGuillotine = false;
                _isOvertime = true;
                _pullsTotal = _quota.OvertimePulls;
                _pullsRemaining = _quota.OvertimePulls;
                _pullsUsed = 0;
                _consecutiveMisses = 0;
                _consecutiveHits = 0;
                _hands.BeginCycle();
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
                _phase = RunPhase.Overtime;
                _lastStatusMessage = "OVERTIME: " + _pullsTotal + " pulls to reach "
                    + CurrentCheckpointTarget + ".";
                EmitStateChanged();
                return summary;
            }

            _cycleNumber += 1;
            Array.Clear(_heldColumns, 0, _heldColumns.Length);
            _phase = RunPhase.CycleSelect;
            _lastStatusMessage = summary.Description + " Choose mode for Cycle " + _cycleNumber + ".";
            EmitStateChanged();
            return summary;
        }

        public bool BuyStampUpgrade(string upgradeId)
        {
            if (string.IsNullOrEmpty(upgradeId))
            {
                return false;
            }
            if (!IsManagementPhase())
            {
                return false;
            }
            if (_hands.GetPenalties().ShopDisabled)
            {
                _lastStatusMessage = "Left hand unusable. Stamp requisition locked.";
                EmitStateChanged();
                return false;
            }

            UpgradeOffer[] offers = BuildUpgradeOffers();
            UpgradeOffer chosen = null;
            for (int i = 0; i < offers.Length; i++)
            {
                if (string.Equals(offers[i].Id, upgradeId, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = offers[i];
                    break;
                }
            }

            if (chosen == null || !chosen.Available || !chosen.CanAfford)
            {
                return false;
            }

            _brassStamps -= chosen.StampCost;
            _ledgerStampsSpent += chosen.StampCost;
            bool fumbled = TryApplyStampFumble();
            switch (chosen.Kind)
            {
                case UpgradeKind.PressureRing:
                    _pressure += 1;
                    _lastStatusMessage = "Pressure Ring fitted. Pressure is now " + _pressure + ".";
                    break;
                case UpgradeKind.InkRail:
                    _editionMult = (float)Math.Round(_editionMult + 0.15f, 2);
                    _lastStatusMessage = "Ink Rail fitted. Edition Mult is now x" + _editionMult.ToString("0.00") + ".";
                    break;
                case UpgradeKind.BrassClamp:
                    _clampsOwned = Math.Min(PressConstants.MaxClamps, _clampsOwned + 1);
                    _lastStatusMessage = "Brass Clamp fitted. Max holds: " + _clampsOwned + ".";
                    break;
                case UpgradeKind.ExtraPulls:
                    if (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                    {
                        _pullsRemaining += 1;
                        _pullsTotal += 1;
                        _lastStatusMessage = "Extra Ink Feed poured. +1 Pull this cycle.";
                    }
                    else
                    {
                        _pendingBonusPulls += 1;
                        _lastStatusMessage = "Extra Ink Feed queued. +1 Pull next cycle.";
                    }
                    break;
                case UpgradeKind.BypassFuse:
                    _bypassFuseArmed = true;
                    _lastStatusMessage = "Bypass Fuse armed for Edition " + _editionNumber + ".";
                    break;
            }

            UpgradeOffer updated = new UpgradeOffer(
                chosen.Id,
                chosen.Kind,
                chosen.Name,
                chosen.Description,
                chosen.StampCost,
                chosen.Kind == UpgradeKind.BypassFuse || (chosen.Kind == UpgradeKind.BrassClamp && _clampsOwned >= PressConstants.MaxClamps),
                chosen.Kind != UpgradeKind.BypassFuse && (chosen.Kind != UpgradeKind.BrassClamp || _clampsOwned < PressConstants.MaxClamps),
                _brassStamps >= chosen.StampCost);

            _lastStatusMessage = _lastStatusMessage + (fumbled ? " (Fumbled -1 ST!)" : string.Empty);
            UpgradePurchased?.Invoke(updated);
            EmitStateChanged();
            return true;
        }

        public bool ShaveDrumMatrix(int col)
        {
            if (!IsManagementPhase() || col < 0 || col >= PressConstants.Cols)
            {
                return false;
            }
            if (_hands.GetPenalties().CrucibleDisabled && !_freeCrucibleActionArmed)
            {
                _lastStatusMessage = "Left hand crippled (1 digit). Fit a Prosthetic Splint or use Lead Ration.";
                EmitStateChanged();
                return false;
            }
            if (_columnShaveStacks[col] >= PressConstants.MaxMatrixShavesPerCol)
            {
                _lastStatusMessage = "Drum " + (col + 1) + " matrix already shaved to max (" + PressConstants.MaxMatrixShavesPerCol + "/3).";
                EmitStateChanged();
                return false;
            }
            if (!_freeCrucibleActionArmed && _brassStamps < PressConstants.CrucibleGraftStampCost)
            {
                _lastStatusMessage = "Need 1 Brass Stamp (or Lead Ration) to file Drum " + (col + 1) + " matrix.";
                EmitStateChanged();
                return false;
            }

            if (_freeCrucibleActionArmed)
            {
                _freeCrucibleActionArmed = false;
            }
            else
            {
                _brassStamps -= PressConstants.CrucibleGraftStampCost;
                _ledgerStampsSpent += PressConstants.CrucibleGraftStampCost;
            }
            _columnShaveStacks[col] += 1;
            _ledgerMatrixShaves += 1;
            _lastStatusMessage = "Filed Drum " + (col + 1) + " matrix (" + _columnShaveStacks[col] + "/3). Low-tier weights shaved.";
            EmitStateChanged();
            return true;
        }

        public bool TemperDrumCell(int col, DrumCellTemperKind kind)
        {
            if (!IsManagementPhase() || col < 0 || col >= PressConstants.Cols || kind == DrumCellTemperKind.None)
            {
                return false;
            }
            if (_hands.GetPenalties().CrucibleDisabled && !_freeCrucibleActionArmed)
            {
                _lastStatusMessage = "Left hand crippled (1 digit). Fit a Prosthetic Splint or use Lead Ration.";
                EmitStateChanged();
                return false;
            }
            if (!_freeCrucibleActionArmed && _brassStamps < PressConstants.CrucibleGraftStampCost)
            {
                _lastStatusMessage = "Need 1 Brass Stamp (or Lead Ration) to temper Drum " + (col + 1) + ".";
                EmitStateChanged();
                return false;
            }

            int offset = PressResolver.NormalizeDrumOffset(_drumStopOffsets[col]);
            int chosenSlot = -1;
            int[] prefOrder = { (offset + 1) % PressConstants.DrumSlotCount, offset, (offset + 2) % PressConstants.DrumSlotCount };
            for (int i = 0; i < prefOrder.Length; i++)
            {
                if (!HasTemperedSlot(col, prefOrder[i]))
                {
                    chosenSlot = prefOrder[i];
                    break;
                }
            }
            if (chosenSlot < 0)
            {
                for (int s = 0; s < PressConstants.DrumSlotCount; s++)
                {
                    if (!HasTemperedSlot(col, s))
                    {
                        chosenSlot = s;
                        break;
                    }
                }
            }
            if (chosenSlot < 0)
            {
                return false;
            }

            if (_freeCrucibleActionArmed)
            {
                _freeCrucibleActionArmed = false;
            }
            else
            {
                _brassStamps -= PressConstants.CrucibleGraftStampCost;
                _ledgerStampsSpent += PressConstants.CrucibleGraftStampCost;
            }

            _temperedSlots.Add(new TemperedDrumSlot(col, chosenSlot, kind, 0));
            _ledgerCellsTempered += 1;
            _lastStatusMessage = "Tempered Drum " + (col + 1) + " Slot " + (chosenSlot + 1) + " (" + kind + ").";
            EmitStateChanged();
            return true;
        }

        public bool NudgeColumnIndex(int col)
        {
            if ((_phase != RunPhase.ReadyToPull && _phase != RunPhase.Overtime)
                || _indexingNudgeUsedThisCycle
                || _lastPull == null
                || _lastPull.LeverJammed
                || _hands.IsGameOver
                || col < 0
                || col >= PressConstants.Cols)
            {
                return false;
            }

            int prevOffset = PressResolver.NormalizeDrumOffset(_drumStopOffsets[col]);
            _drumStopOffsets[col] = (prevOffset + 1) % PressConstants.DrumSlotCount;

            GlyphId[] grid = _lastPull.ToFlatGridCopy();
            int baseIdx = col * PressConstants.Rows;
            grid[baseIdx + 0] = grid[baseIdx + 1];
            grid[baseIdx + 1] = grid[baseIdx + 2];
            float effRedBonus = _redactedWeightBonus + _cycleRedactedWeightBonus + (_bloodTallowPullsRemaining > 0 ? 1.5f : 0f);
            CensorDecreeDef effDecree = EffectiveActiveDecree;
            float colRedBonus = effRedBonus
                + (effDecree != null && effDecree.Id == CensorDecreeId.OuterDrumCensorshipTax && (col == 0 || col == PressConstants.Cols - 1) ? 2.0f : 0f);
            grid[baseIdx + 2] = PressResolver.PickWeightedGlyph(_rng, colRedBonus, _columnShaveStacks[col]);

            ScoredSheet rescored = RescoreGridWithCurrentState(grid, out string[] visibleDies, out bool hasWidow);
            int gained = Math.Max(0, rescored.RawImpressions - _lastPull.ImpressionsEarned);
            if (!rescored.TriggeredBlackout && gained > 0)
            {
                _unbankedImpressions += gained;
                _ledgerImpressionsEarned += gained;
                _ledgerDieAndTemperBonus += rescored.WetProofBonusImpressions;
                if (rescored.RawImpressions > _bestPullScore)
                {
                    _bestPullScore = rescored.RawImpressions;
                }
            }
            if (!rescored.TriggeredBlackout && rescored.GildedFoilStampsMinted > 0)
            {
                _brassStamps += rescored.GildedFoilStampsMinted;
                _ledgerStampsEarned += rescored.GildedFoilStampsMinted;
            }

            _indexingNudgeUsedThisCycle = true;
            _latentRatchetJamHeat += PressConstants.IndexingNudgeLatentJamHeat;
            _ledgerIndexingNudges += 1;

            _lastPull = RebuildPullResultFromRescore(_lastPull, grid, visibleDies, rescored, hasWidow, (int[])_drumStopOffsets.Clone());
            UpdateTemperedSlotsAfterPull(_lastPull);
            EvaluateSubDeskDirectiveAfterPull(_lastPull);

            _lastStatusMessage = "Ratchet nudged Col " + (col + 1)
                + (gained > 0 ? " (+" + gained + " IMP)" : " (shifted)")
                + " | +14% next jam heat.";
            IndexingRatchetNudged?.Invoke(col, gained);
            EmitStateChanged();
            return true;
        }

        public bool SelectDispatchRoute(string nodeId)
        {
            if (_phase != RunPhase.DispatchBoard || !_dispatchSelectionPending || _dispatchOffers.Length == 0)
            {
                return false;
            }

            DispatchNodeOffer chosen = null;
            for (int i = 0; i < _dispatchOffers.Length; i++)
            {
                if (string.Equals(_dispatchOffers[i].NodeId, nodeId, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = _dispatchOffers[i];
                    break;
                }
            }
            if (chosen == null)
            {
                return false;
            }

            ApplyDispatchReward(chosen);
            _dispatchSelectionPending = false;
            _dispatchOffers = Array.Empty<DispatchNodeOffer>();
            DispatchRouteChosen?.Invoke(chosen);

            AdvanceToNextEdition("Route: " + chosen.Title + ". ");
            return true;
        }

        public bool SlotBreakerFuse(int fuseSlot)
        {
            if (fuseSlot < 0 || fuseSlot >= PressConstants.TotalFusesForEscape)
            {
                return false;
            }
            if (_phase == RunPhase.Title || _phase == RunPhase.GameOver || _breakerOverrideTriggered)
            {
                return false;
            }
            if (_breakerSlottedFuses[fuseSlot])
            {
                return false;
            }
            if (_breakerSlottedOrder.Count >= _breakerFusesRecovered)
            {
                _lastStatusMessage = "Recover more Archive Fuse Ciphers via Pneumatic Dispatch.";
                EmitStateChanged();
                return false;
            }

            _breakerSlottedFuses[fuseSlot] = true;
            _breakerSlottedOrder.Add(fuseSlot);
            BreakerFuseSlotted?.Invoke(fuseSlot);

            if (_breakerSlottedOrder.Count >= PressConstants.TotalFusesForEscape)
            {
                bool seqMatch = IsBreakerSequenceCorrect();
                _lastStatusMessage = seqMatch
                    ? "CLEAN CIPHER LOCK! All 3 Archive Fuses seated. Master Override armed."
                    : "All 3 Archive Fuses seated. Master Override switch armed on Wall 4.";
                EmitTickerLine(_lastStatusMessage);
            }
            else
            {
                _lastStatusMessage = "Seated Archive Fuse " + (fuseSlot + 1) + " (" + _breakerSlottedOrder.Count + "/3).";
            }

            EmitStateChanged();
            return true;
        }

        public bool TriggerBreakerOverride()
        {
            if (_phase == RunPhase.Title || _phase == RunPhase.GameOver || _breakerOverrideTriggered)
            {
                return false;
            }
            if (_breakerSlottedOrder.Count < PressConstants.TotalFusesForEscape)
            {
                _lastStatusMessage = "Master Override requires 3 seated Archive Fuses.";
                EmitStateChanged();
                return false;
            }

            if (!IsBreakerSequenceCorrect())
            {
                Array.Clear(_breakerSlottedFuses, 0, _breakerSlottedFuses.Length);
                _breakerSlottedOrder.Clear();
                _cycleRedactedWeightBonus += PressConstants.BreakerShortCircuitRedactedPenalty;
                _ledgerBreakerShortCircuits += 1;
                string err = "BREAKER SHORT-CIRCUIT! Wrong cipher sequence -- fuses ejected (+0.75 Redacted heat).";
                _lastStatusMessage = err;
                EmitTickerLine(err);
                BreakerShortCircuited?.Invoke();
                EmitStateChanged();
                return false;
            }

            _breakerOverrideTriggered = true;
            _isTrueEnding = true;
            _phase = RunPhase.TrueVictory;
            string note = "UNREDACTED EDITION TRANSMITTED. Clean cipher override complete.";
            _lastStatusMessage = note;
            EmitTickerLine(note);
            TrueEndingTriggered?.Invoke();
            RunEnded?.Invoke(RunPhase.TrueVictory);
            EmitStateChanged();
            return true;
        }

        public bool EnterEndlessOvertime()
        {
            if (_phase != RunPhase.Victory && _phase != RunPhase.TrueVictory)
            {
                return false;
            }
            _isEndlessOvertime = true;
            AdvanceToNextEdition("ENDLESS OVERTIME engaged. ");
            return true;
        }

        public bool ContinueAfterProofCheck()
        {
            if (_phase == RunPhase.DispatchBoard && _dispatchOffers.Length > 0)
            {
                return SelectDispatchRoute(_dispatchOffers[0].NodeId);
            }

            if (_phase == RunPhase.EditionCleared)
            {
                AdvanceToNextEdition(string.Empty);
                return true;
            }

            if (_phase == RunPhase.CycleSelect)
            {
                return true;
            }

            return false;
        }

        public SliceSnapshot GetSnapshot()
        {
            HandPenaltyState penalties = _hands.GetPenalties();
            GraftedDieSlot[] grafted = GetGraftedDiesArray();
            PressResolver.ComputeDieAdjacency(grafted, out _, out _, out float adjJamReduction);
            int effClamps = GetEffectiveClampsOwned();
            CensorDecreeDef effDecree = EffectiveActiveDecree;
            ClampJamState jamState = PressResolver.GetClampJamState(
                effClamps,
                _heldColumns,
                false,
                effDecree,
                adjJamReduction,
                _columnBlessings,
                _keroseneArmed,
                _latentRatchetJamHeat);

            bool[] sightGlassHot = PressResolver.ComputeSightGlassHotColumns(grafted, _temperedSlots, _drumStopOffsets);
            float effRedForOdds = _redactedWeightBonus + _cycleRedactedWeightBonus + (_bloodTallowPullsRemaining > 0 ? 1.5f : 0f);
            float nextBlackoutChance = PressResolver.EstimateNextPullBlackoutChance(
                _heldColumns,
                _lastPull != null ? _lastPull.ToFlatGridCopy() : null,
                effRedForOdds,
                _columnShaveStacks,
                effDecree,
                _hands.BloodNibThresholdAvailable);
            bool canUseRatchet = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && !_indexingNudgeUsedThisCycle
                && _lastPull != null
                && !_lastPull.LeverJammed
                && !_hands.IsGameOver;
            RunLedgerSummary ledger = new RunLedgerSummary(
                _ledgerImpressionsEarned,
                _ledgerDieAndTemperBonus,
                _ledgerImpressionsBurned,
                _ledgerPullsJammed,
                _ledgerStampsEarned,
                _ledgerStampsSpent,
                _ledgerIndexingNudges,
                _ledgerMatrixShaves,
                _ledgerCellsTempered,
                _ledgerBureauClaimed,
                _ledgerUndergroundClaimed,
                _ledgerBreakerShortCircuits,
                nextBlackoutChance,
                _ledgerTopContributor);
            int maxRackSlots = GetMaxActiveUnassignedDieSlots();
            bool hasMemorial = OperatorMemorialStore.CurrentUnclaimed != null && !OperatorMemorialStore.CurrentUnclaimed.Claimed;

            bool canPull = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && _pullsRemaining > 0
                && !_hands.IsGameOver;
            bool canToggleClamp = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && (!penalties.ColumnHoldDisabled || _rosinChalkActive);

            bool tourniquetActive = HasGraftedEffect(TypeDieEffectKind.TourniquetClamp);
            float effBloodInk = _hands.GetBloodInkMult(tourniquetActive) + (_bloodTallowPullsRemaining > 0 ? 0.60f : 0f);
            string[] visibleDieIds = PressResolver.BuildVisibleDieMap(grafted, _drumStopOffsets);
            TypeDieOffer[] dieOffers = StarterCatalog.CreateTypeDieOffers(
                _editionTypeDieDefs,
                _brassStamps,
                _purchasedDieIdsThisEdition);
            SundryOffer[] sundryOffers = CampaignCatalog.CreateSundryOffers(
                _editionSundryDefs,
                _brassStamps,
                _ownedSundries.Count,
                _purchasedSundriesThisEdition);
            int unSplintedStubs = _hands.UnSplintedStubCount;
            ProstheticOffer[] prostheticOffers = StarterCatalog.CreateProstheticOffers(
                _freeCrucibleActionArmed ? Math.Max(_brassStamps, PressConstants.ProstheticStampCost) : _brassStamps,
                unSplintedStubs);

            BreakerPuzzleState breakerState = new BreakerPuzzleState(
                _breakerFusesRecovered,
                Array.AsReadOnly((bool[])_breakerSlottedFuses.Clone()),
                Array.AsReadOnly((int[])_breakerExpectedSequence.Clone()),
                Array.AsReadOnly(_breakerSlottedOrder.ToArray()),
                IsBreakerSequenceCorrect(),
                _breakerSlottedOrder.Count >= PressConstants.TotalFusesForEscape && !_breakerOverrideTriggered,
                _breakerOverrideTriggered);

            return new SliceSnapshot(
                _phase,
                _rng.Seed,
                _editionNumber,
                PressConstants.TotalEditions,
                _cycleNumber,
                _isOvertime,
                _selectedMode,
                _quota,
                CurrentCheckpointTarget,
                _pullsTotal,
                _pullsRemaining,
                _pullsUsed,
                _unbankedImpressions,
                _bankedImpressions,
                _brassStamps,
                GetEffectivePressure(),
                PressResolver.ComputePityBonus(_consecutiveMisses) + _widowPendingPityBonus,
                _editionMult,
                effBloodInk,
                effClamps,
                Array.AsReadOnly((bool[])_heldColumns.Clone()),
                jamState.JamChance,
                _redactedWeightBonus + _cycleRedactedWeightBonus,
                _bypassFuseArmed,
                _pendingGuillotineChops,
                _hands.LeftFunctionalCount,
                _hands.RightFunctionalCount,
                _hands.TotalFunctionalDigits,
                _hands.SeveredCount,
                Array.AsReadOnly(_hands.GetAllDigits()),
                penalties,
                _lastPull,
                Array.AsReadOnly(BuildUpgradeOffers()),
                _lastStatusMessage,
                canPull,
                canToggleClamp,
                _consecutiveMisses,
                _consecutiveHits,
                _totalPullsThisRun,
                _editionsCleared,
                _bestPullScore,
                Array.AsReadOnly((int[])_drumStopOffsets.Clone()),
                visibleDieIds,
                Array.AsReadOnly(dieOffers),
                Array.AsReadOnly(_unassignedDies.ToArray()),
                Array.AsReadOnly(grafted),
                _activeDecree,
                Array.AsReadOnly(prostheticOffers),
                unSplintedStubs,
                _hands.BloodInkOverdriveStacks,
                _hands.BloodInkOverdriveBonus,
                _hands.IsBloodInkOverdrive,
                _hands.JamShieldChargesRemaining,
                CanLockInEarly,
                EarlyLockInBonusStamps,
                Array.AsReadOnly(_ownedSundries.ToArray()),
                Array.AsReadOnly(sundryOffers),
                Array.AsReadOnly(_activeSlugs.ToArray()),
                _lastTickerLine,
                Array.AsReadOnly((DispatchNodeOffer[])_dispatchOffers.Clone()),
                _selectedLoadout,
                CampaignCatalog.ShiftLoadouts,
                breakerState,
                Array.AsReadOnly((ColumnBlessingKind[])_columnBlessings.Clone()),
                _isTrueEnding,
                _isEndlessOvertime,
                CampaignCatalog.GetActNumber(_editionNumber),
                CampaignCatalog.GetActTitle(_editionNumber),
                _dispatchSelectionPending,
                _freeCrucibleActionArmed,
                _decreeSuspendedThisCycle,
                _burnisherArmed,
                _rosinChalkActive,
                _bloodTallowPullsRemaining,
                _keroseneArmed,
                Array.AsReadOnly((int[])_columnShaveStacks.Clone()),
                Array.AsReadOnly(_temperedSlots.ToArray()),
                Array.AsReadOnly(sightGlassHot),
                canUseRatchet,
                _latentRatchetJamHeat,
                _activeDirective,
                ledger,
                maxRackSlots,
                hasMemorial);
        }

        private CensorDecreeDef EffectiveActiveDecree
        {
            get { return _decreeSuspendedThisCycle ? null : _activeDecree; }
        }

        private int CurrentCheckpointTarget
        {
            get { return _quota.GetTargetForCycle(_cycleNumber); }
        }

        private int GetEffectiveClampsOwned()
        {
            int cap = Math.Min(PressConstants.MaxClamps, _clampsOwned + _tempExtraClamps);
            CensorDecreeDef eff = EffectiveActiveDecree;
            if (eff != null && eff.Id == CensorDecreeId.MartialLockdownSeal)
            {
                cap = Math.Min(cap, 3);
            }
            return cap;
        }

        private int GetEffectivePressure()
        {
            int bonus = 0;
            CensorDecreeDef eff = EffectiveActiveDecree;
            if (eff != null
                && eff.Id == CensorDecreeId.ShortShiftMandate
                && _selectedMode == CycleMode.ShortEdition
                && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime))
            {
                bonus += 1;
            }
            if (_keroseneArmed && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime))
            {
                bonus += 2;
            }
            if (eff != null && eff.Id == CensorDecreeId.MartialLockdownSeal)
            {
                bonus += 1;
            }
            return _pressure + bonus;
        }

        private bool IsManagementPhase()
        {
            return _phase == RunPhase.CycleSelect
                || _phase == RunPhase.EditionCleared
                || _phase == RunPhase.DispatchBoard
                || _phase == RunPhase.ReadyToPull
                || _phase == RunPhase.Overtime;
        }

        private int FindUnassignedDieIndex(string dieId)
        {
            for (int i = 0; i < _unassignedDies.Count; i++)
            {
                if (string.Equals(_unassignedDies[i].Id, dieId, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return -1;
        }

        private bool HasGraftedEffect(TypeDieEffectKind kind)
        {
            return CountGraftedEffect(kind) > 0;
        }

        private int CountGraftedEffect(TypeDieEffectKind kind)
        {
            int count = 0;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int slot = 0; slot < PressConstants.DrumSlotCount; slot++)
                {
                    GraftedDieSlot grafted = _graftMatrix[col, slot];
                    if (grafted != null)
                    {
                        if (grafted.EffectKind == kind)
                        {
                            count += 1;
                        }
                        if (grafted.SecondaryEffectKind.HasValue && grafted.SecondaryEffectKind.Value == kind)
                        {
                            count += 1;
                        }
                    }
                }
            }
            return count;
        }

        private int CountAllProstheticDigits()
        {
            return _hands.CountProsthetic(ProstheticKind.BrassThimble)
                + _hands.CountProsthetic(ProstheticKind.IronKnuckleSplint)
                + _hands.CountProsthetic(ProstheticKind.BloodNib);
        }

        private static float ComputeLeftOnlyLeverJamDrift(int effLeft)
        {
            switch (effLeft)
            {
                case 4: return 0.03f;
                case 3: return 0.06f;
                case 2: return 0.10f;
                case 1: return 0.14f;
                case 0: return 0.18f;
                default: return 0f;
            }
        }

        private bool IsBreakerSequenceCorrect()
        {
            if (_breakerSlottedOrder.Count != PressConstants.TotalFusesForEscape || _breakerExpectedSequence == null || _breakerExpectedSequence.Length < 3)
            {
                return false;
            }
            for (int i = 0; i < PressConstants.TotalFusesForEscape; i++)
            {
                if (_breakerSlottedOrder[i] != _breakerExpectedSequence[i])
                {
                    return false;
                }
            }
            return true;
        }

        private void ApplySelectedLoadout()
        {
            ShiftLoadoutDef def = CampaignCatalog.GetShiftLoadout(_selectedLoadout);
            _clampsOwned = def.StartingClamps;
            _redactedWeightBonus = def.StartingRedactedWeight;

            if (def.StartsWithIronKnuckleSplint)
            {
                _hands.SeverDigit(HandSide.Left, 4, 0, 0);
                _hands.ApplyProsthetic(HandSide.Left, 4, ProstheticKind.IronKnuckleSplint);
                _hands.BeginCycle();
            }

            if (def.StartingSundry.HasValue)
            {
                _ownedSundries.Add(CampaignCatalog.GetSundry(def.StartingSundry.Value));
            }

            if (!string.IsNullOrEmpty(def.StartingDieId) && StarterCatalog.TryGetTypeDie(def.StartingDieId, out TypeDieDef startDie))
            {
                GraftedDieSlot grafted = new GraftedDieSlot(
                    2,
                    0,
                    startDie.Id,
                    startDie.Name,
                    startDie.Archetype,
                    startDie.EffectKind,
                    startDie.Description);
                _graftMatrix[2, 0] = grafted;
            }
        }

        private void ApplyDispatchReward(DispatchNodeOffer offer)
        {
            if (offer.BonusStamps > 0)
            {
                _brassStamps += offer.BonusStamps;
                _ledgerStampsEarned += offer.BonusStamps;
            }
            if (offer.MemorialHeirloom != null)
            {
                OperatorMemorialRecord rec = offer.MemorialHeirloom;
                if (StarterCatalog.TryGetTypeDie(rec.PrimaryDieId, out TypeDieDef baseDef))
                {
                    bool placed = false;
                    for (int col = 0; col < PressConstants.Cols && !placed; col++)
                    {
                        for (int s = 0; s < PressConstants.DrumSlotCount && !placed; s++)
                        {
                            if (_graftMatrix[col, s] == null)
                            {
                                _graftMatrix[col, s] = new GraftedDieSlot(
                                    col,
                                    s,
                                    baseDef.Id,
                                    baseDef.Name,
                                    baseDef.Archetype,
                                    baseDef.EffectKind,
                                    baseDef.Description,
                                    rec.SecondaryEffect,
                                    rec.SecondaryDieName);
                                placed = true;
                            }
                        }
                    }
                    if (!placed)
                    {
                        _unassignedDies.Add(baseDef);
                    }
                }
                OperatorMemorialStore.MarkClaimed();
                if (!string.IsNullOrEmpty(rec.EpitaphLine))
                {
                    EmitTickerLine(rec.EpitaphLine);
                }
            }
            if (offer.BonusPressure > 0)
            {
                _pressure += offer.BonusPressure;
            }
            if (offer.BonusEditionMult > 0f)
            {
                _editionMult = (float)Math.Round(_editionMult + offer.BonusEditionMult, 2);
            }
            if (offer.RedactedWeightDelta != 0f)
            {
                _redactedWeightBonus = Math.Max(0f, _redactedWeightBonus + offer.RedactedWeightDelta);
            }
            if (offer.GrantsFreeCrucibleAction)
            {
                _freeCrucibleActionArmed = true;
            }
            if (offer.GrantedSundry.HasValue)
            {
                if (_ownedSundries.Count < PressConstants.MaxSundrySlots)
                {
                    _ownedSundries.Add(CampaignCatalog.GetSundry(offer.GrantedSundry.Value));
                }
                else
                {
                    _brassStamps += 1;
                }
            }
            if (offer.GrantsArchiveFuse && _breakerFusesRecovered < PressConstants.TotalFusesForEscape)
            {
                _breakerFusesRecovered += 1;
                EmitTickerLine("ARCHIVE FUSE " + _breakerFusesRecovered + "/3 RECOVERED. SLOT AT WALL 4.");
            }
            if (offer.GrantsLivingSlug)
            {
                TryAcquireRandomLivingSlug();
            }
        }

        private bool TryAcquireRandomLivingSlug()
        {
            List<LivingSlugDef> available = new List<LivingSlugDef>();
            IReadOnlyList<LivingSlugDef> all = CampaignCatalog.LivingSlugs;
            for (int i = 0; i < all.Count; i++)
            {
                bool owned = false;
                for (int j = 0; j < _activeSlugs.Count; j++)
                {
                    if (_activeSlugs[j].Id == all[i].Id)
                    {
                        owned = true;
                        break;
                    }
                }
                if (!owned)
                {
                    available.Add(all[i]);
                }
            }
            if (available.Count == 0)
            {
                return false;
            }
            LivingSlugDef picked = available[_rng.NextInt(available.Count)];
            string speech = CampaignCatalog.PickTickerLine(picked.Id, _rng, _breakerExpectedSequence, _breakerFusesRecovered);
            LivingSlugInstance inst = new LivingSlugInstance(
                picked.Id,
                picked.Key,
                picked.Name,
                picked.Description,
                -1,
                -1,
                0,
                speech);
            _activeSlugs.Add(inst);
            EmitTickerLine(speech);
            LivingSlugAcquired?.Invoke(inst);
            return true;
        }

        private void AdvanceToNextEdition(string prefix)
        {
            _editionNumber += 1;
            _cycleNumber = 1;
            _isOvertime = false;
            _pendingOvertimeAfterGuillotine = false;
            _bypassFuseArmed = false;
            _bypassFuseUsedThisEdition = false;
            _purchasedDieIdsThisEdition.Clear();
            _purchasedSundriesThisEdition.Clear();
            ResetCycleTransientModifiers();

            if (_editionNumber <= _runDecrees.Length)
            {
                _activeDecree = _runDecrees[_editionNumber - 1];
            }
            else
            {
                CensorDecreeDef[] act3 = CampaignCatalog.ActThreeDecrees;
                _activeDecree = act3[(_editionNumber - _runDecrees.Length - 1) % act3.Length];
            }

            _editionTypeDieDefs = StarterCatalog.RollTypeDieDefsForEdition(_rng.Seed, _editionNumber);
            _editionSundryDefs = CampaignCatalog.RollSundryDefsForEdition(_rng.Seed, _editionNumber);
            _activeDirective = CampaignCatalog.RollSubDeskDirective(_rng.Seed, _editionNumber);
            _stampFumbleTriggeredThisEdition = false;
            _quota = StarterCatalog.GetEditionQuota(_editionNumber);
            _hands.BeginCycle();
            Array.Clear(_heldColumns, 0, _heldColumns.Length);

            _phase = RunPhase.CycleSelect;
            _lastStatusMessage = prefix + _quota.Title + ". Final quota: " + _quota.FinalQuota
                + (_activeDecree != null ? " | Decree: " + _activeDecree.Title + "." : ".");
            if (_activeDecree != null)
            {
                DecreeActivated?.Invoke(_activeDecree);
            }
            EmitStateChanged();
        }

        private void ResetCycleTransientModifiers()
        {
            _decreeSuspendedThisCycle = false;
            _keroseneArmed = false;
            _burnisherArmed = false;
            _rosinChalkActive = false;
            _tempExtraClamps = 0;
            _leadRationCycleMultActive = false;
            _bloodTallowPullsRemaining = 0;
            _blackoutCondenserUsedThisCycle = false;
            _cycleRedactedWeightBonus = 0f;
            _proofreaderPendingPressureBonus = 0;
            _widowPendingPityBonus = 0;
            _indexingNudgeUsedThisCycle = false;
            _latentRatchetJamHeat = 0f;
        }

        private int ScrubLastPullRedactedBars()
        {
            GlyphId[] grid = _lastPull.ToFlatGridCopy();
            int scrubbed = 0;
            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i] == GlyphId.RedactedBar)
                {
                    grid[i] = (scrubbed % 2 == 0) ? GlyphId.SectionMark : GlyphId.Ampersand;
                    scrubbed += 1;
                }
            }
            if (scrubbed <= 0)
            {
                return 0;
            }

            ScoredSheet rescored = RescoreGridWithCurrentState(grid, out string[] visibleDies, out bool hasWidow);
            int delta = Math.Max(scrubbed * 8, rescored.RawImpressions - _lastPull.ImpressionsEarned);
            if (!rescored.TriggeredBlackout && delta > 0)
            {
                _unbankedImpressions += delta;
                _ledgerImpressionsEarned += delta;
                _ledgerDieAndTemperBonus += delta;
                if (rescored.RawImpressions > _bestPullScore)
                {
                    _bestPullScore = rescored.RawImpressions;
                }
            }
            _lastPull = RebuildPullResultFromRescore(_lastPull, grid, visibleDies, rescored, hasWidow, _lastPull.ToDrumStopOffsetsCopy());
            return scrubbed;
        }

        private int GetMaxActiveUnassignedDieSlots()
        {
            return Math.Max(1, PressConstants.MaxUnassignedDieSlots - _hands.GetPenalties().LockedUpgradeSlots);
        }

        private bool TryApplyStampFumble()
        {
            if (_hands.GetPenalties().StampFumble > 0 && !_rosinChalkActive && !_stampFumbleTriggeredThisEdition && _brassStamps >= 1)
            {
                _brassStamps -= 1;
                _ledgerStampsSpent += 1;
                _stampFumbleTriggeredThisEdition = true;
                return true;
            }
            return false;
        }

        private bool HasTemperedSlot(int col, int drumSlot)
        {
            for (int i = 0; i < _temperedSlots.Count; i++)
            {
                if (_temperedSlots[i].Col == col && _temperedSlots[i].DrumSlot == drumSlot)
                {
                    return true;
                }
            }
            return false;
        }

        private void UpdateTemperedSlotsAfterPull(PullResult result)
        {
            if (_temperedSlots.Count == 0)
            {
                return;
            }
            for (int i = _temperedSlots.Count - 1; i >= 0; i--)
            {
                TemperedDrumSlot ts = _temperedSlots[i];
                if (ts.CooldownPullsRemaining > 0)
                {
                    _temperedSlots[i] = new TemperedDrumSlot(ts.Col, ts.DrumSlot, ts.Kind, ts.CooldownPullsRemaining - 1);
                }
            }

            if (result == null || result.CorrodedTemperSlots == null || result.CorrodedTemperSlots.Count == 0)
            {
                return;
            }
            for (int c = 0; c < result.CorrodedTemperSlots.Count; c++)
            {
                GridCoord gc = result.CorrodedTemperSlots[c];
                int drumSlot = (PressResolver.NormalizeDrumOffset(result.DrumStopOffsets[gc.Col]) + gc.Row) % PressConstants.DrumSlotCount;
                for (int i = _temperedSlots.Count - 1; i >= 0; i--)
                {
                    TemperedDrumSlot ts = _temperedSlots[i];
                    if (ts.Col != gc.Col || ts.DrumSlot != drumSlot)
                    {
                        continue;
                    }
                    if (ts.Kind == DrumCellTemperKind.AcidEtch)
                    {
                        _temperedSlots.RemoveAt(i);
                        _cycleRedactedWeightBonus += PressConstants.AcidEtchCorrosionRedactedPenalty;
                    }
                    else if (ts.Kind == DrumCellTemperKind.GildedFoil)
                    {
                        _temperedSlots[i] = new TemperedDrumSlot(ts.Col, ts.DrumSlot, ts.Kind, PressConstants.GildedFoilCooldownPulls);
                    }
                }
            }
        }

        private void EvaluateSubDeskDirectiveAfterPull(PullResult result)
        {
            if (_activeDirective == null || _activeDirective.ClaimedSide != SubDeskClauseSide.None || result == null)
            {
                return;
            }
            if (PressResolver.EvaluateSubDeskPredicate(_activeDirective.BureauPredicate, result, _hands.TotalFunctionalDigits))
            {
                _activeDirective = _activeDirective.WithClaimed(SubDeskClauseSide.Bureau);
                _brassStamps += 2;
                _ledgerStampsEarned += 2;
                _redactedWeightBonus = Math.Max(0f, _redactedWeightBonus - 0.35f);
                _ledgerBureauClaimed += 1;
                EmitTickerLine("WIRE BUREAU FULFILLED: +2 STAMPS, -0.35 REDACTED WT.");
                WireDirectiveFulfilled?.Invoke(SubDeskClauseSide.Bureau);
            }
            else if (PressResolver.EvaluateSubDeskPredicate(_activeDirective.UndergroundPredicate, result, _hands.TotalFunctionalDigits))
            {
                _activeDirective = _activeDirective.WithClaimed(SubDeskClauseSide.Underground);
                _freeCrucibleActionArmed = true;
                _editionMult = (float)Math.Round(_editionMult + 0.15f, 2);
                _cycleRedactedWeightBonus += 0.30f;
                _ledgerUndergroundClaimed += 1;
                int hintIdx = Math.Min(2, Math.Max(0, _breakerFusesRecovered));
                EmitTickerLine("UNDERGROUND WIRE: +0.15x, FREE CRUCIBLE | FUSE " + (hintIdx + 1) + " -> " + (_breakerExpectedSequence[hintIdx] + 1));
                WireDirectiveFulfilled?.Invoke(SubDeskClauseSide.Underground);
            }
        }

        private void UpdateTopContributor(PullResult result)
        {
            if (result == null || result.PatternHits == null || result.PatternHits.Count == 0)
            {
                return;
            }
            PatternHit best = result.PatternHits[result.PatternHits.Count - 1];
            string extra = result.AcidEtchTriggeredCount > 0
                ? " [ACID x1.8]"
                : (result.WetProofBonusImpressions > 0 ? " [WET-PROOF]" : (result.ActiveVisibleDieCount > 0 ? " [TYPE-DIE]" : string.Empty));
            _ledgerTopContributor = best.PatternName + " +" + best.Score + extra;
        }

        private ScoredSheet RescoreGridWithCurrentState(GlyphId[] grid, out string[] visibleDies, out bool hasWidow)
        {
            GraftedDieSlot[] grafted = GetGraftedDiesArray();
            visibleDies = PressResolver.BuildVisibleDieMap(grafted, _drumStopOffsets);
            DrumCellTemperKind[] visibleTempers = PressResolver.BuildVisibleTemperMap(_temperedSlots, _drumStopOffsets);

            List<TypeDieEffectKind> effects = new List<TypeDieEffectKind>();
            for (int i = 0; i < grafted.Length; i++)
            {
                effects.Add(grafted[i].EffectKind);
                if (grafted[i].SecondaryEffectKind.HasValue)
                {
                    effects.Add(grafted[i].SecondaryEffectKind.Value);
                }
            }

            bool hasSeditiousAmp = false;
            bool hasCensorsMole = false;
            hasWidow = false;
            for (int i = 0; i < _activeSlugs.Count; i++)
            {
                if (_activeSlugs[i].Id == LivingSlugId.SeditiousAmpersand) hasSeditiousAmp = true;
                else if (_activeSlugs[i].Id == LivingSlugId.CensorsMole) hasCensorsMole = true;
                else if (_activeSlugs[i].Id == LivingSlugId.LinotypeWidow) hasWidow = true;
            }

            bool tourniquetActive = HasGraftedEffect(TypeDieEffectKind.TourniquetClamp);
            float effBloodInk = _hands.GetBloodInkMult(tourniquetActive) + (_bloodTallowPullsRemaining > 0 ? 0.60f : 0f);
            int blackoutThreshold = _hands.BloodNibThresholdAvailable
                ? PressConstants.BloodNibBlackoutThreshold
                : PressConstants.BlackoutThreshold;
            int heldCount = PressResolver.CountHeld(_heldColumns);

            return PressResolver.ScoreGrid(
                grid,
                effBloodInk,
                _editionMult,
                _hands.TotalFunctionalDigits,
                effects,
                visibleDies,
                EffectiveActiveDecree,
                heldCount,
                _hands.HasProsthetic(ProstheticKind.BloodNib),
                blackoutThreshold,
                _columnBlessings,
                false,
                _leadRationCycleMultActive,
                _hands.SeveredCount,
                CountAllProstheticDigits(),
                _hands.IsBloodInkOverdrive,
                !_blackoutCondenserUsedThisCycle,
                hasSeditiousAmp,
                hasCensorsMole,
                visibleTempers);
        }

        private PullResult RebuildPullResultFromRescore(
            PullResult source,
            GlyphId[] grid,
            string[] visibleDies,
            ScoredSheet rescored,
            bool hasWidow,
            int[] offsets)
        {
            return new PullResult(
                source.PullIndex,
                source.SeedStep,
                grid,
                source.ToHeldColumnsCopy(),
                new bool[PressConstants.CellCount],
                source.PressureApplied,
                source.PityValveBonus,
                source.PressureTarget,
                rescored.PatternHits,
                PressResolver.DetectNearMissPatterns(grid).AsReadOnly(),
                PressResolver.IsCol5NearMiss(grid),
                rescored.RedactedCount,
                rescored.RedactedWarning,
                rescored.TriggeredBlackout,
                source.BlackoutBypassed,
                rescored.RawImpressions,
                rescored.TriggeredBlackout ? 0 : Math.Max(source.ImpressionsEarned, rescored.RawImpressions),
                source.ImpressionsBurned,
                source.BonusPullsGranted,
                false,
                source.ClampJam,
                source.BloodInkMult,
                rescored.EffectiveEditionMult,
                rescored.PatternHits.Count > 0 ? 0 : source.ConsecutiveMisses,
                rescored.PatternHits.Count > 0 ? Math.Max(1, source.ConsecutiveHits) : source.ConsecutiveHits,
                offsets,
                visibleDies,
                source.AdjacentDiePairCount,
                source.AdjacencyPressureBonus,
                source.AdjacencyJamReduction,
                source.DiePressureBonus,
                rescored.FlatDieBonusImpressions,
                rescored.HalftoneTriggered,
                rescored.DoubleStrikeTriggered,
                rescored.BloodNibBonusImpressions,
                rescored.RedactedConvertedCount,
                source.BloodNibThresholdConsumed,
                source.JamShieldAbsorbed,
                source.GagOrderConvertedManicule,
                source.AutoHeldDaggerCells,
                rescored.ComboTier,
                rescored.TotalCellsScored,
                source.ActiveSlugSpeechLine,
                rescored.BurnisherRetriggered,
                rescored.MoleConvertedCount,
                rescored.SeditiousAmpTriggered,
                hasWidow && rescored.PatternHits.Count == 0,
                rescored.BlackoutCondenserTriggered,
                rescored.GildedFoilStampsMinted,
                source.ProofreaderTriggered,
                rescored.WetProofBonusImpressions,
                rescored.GildedFoilStampsMinted,
                rescored.AcidEtchTriggeredCount,
                rescored.CorrodedTemperSlots);
        }

        private void EmitTickerLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return;
            }
            _lastTickerLine = line;
            TickerLineEmitted?.Invoke(line);
        }

        private GraftedDieSlot[] GetGraftedDiesArray()
        {
            List<GraftedDieSlot> list = new List<GraftedDieSlot>();
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int slot = 0; slot < PressConstants.DrumSlotCount; slot++)
                {
                    if (_graftMatrix[col, slot] != null)
                    {
                        list.Add(_graftMatrix[col, slot]);
                    }
                }
            }
            return list.ToArray();
        }

        private void ClearGraftMatrix()
        {
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int slot = 0; slot < PressConstants.DrumSlotCount; slot++)
                {
                    _graftMatrix[col, slot] = null;
                }
            }
        }

        private void ResolveProofCheck(int earlyDispatchBonusStamps)
        {
            int target = CurrentCheckpointTarget;
            int totalAvailable = _bankedImpressions + _unbankedImpressions;
            bool passed = totalAvailable >= target;
            int checkedCycle = _cycleNumber;
            string earlyPrefix = earlyDispatchBonusStamps > 0
                ? "EARLY DISPATCH! +" + earlyDispatchBonusStamps + " bonus Stamp"
                  + (earlyDispatchBonusStamps == 1 ? "" : "s") + ". "
                : string.Empty;

            CensorDecreeDef effDecreeForReward = EffectiveActiveDecree;
            ProofCheckResolved?.Invoke(checkedCycle, target, passed);
            ResetCycleTransientModifiers();

            if (passed)
            {
                int surplus = totalAvailable - target;
                int stampReward;
                if (_isOvertime)
                {
                    stampReward = 1;
                }
                else if (_selectedMode == CycleMode.ShortEdition
                    && effDecreeForReward != null
                    && effDecreeForReward.Id == CensorDecreeId.ShortShiftMandate)
                {
                    stampReward = 4;
                }
                else
                {
                    stampReward = StarterCatalog.GetCycleModeConfig(_selectedMode).StampReward;
                }

                _bankedImpressions = surplus;
                _unbankedImpressions = 0;
                _brassStamps += stampReward;
                _ledgerStampsEarned += stampReward;
                _isOvertime = false;
                Array.Clear(_heldColumns, 0, _heldColumns.Length);

                if (checkedCycle >= 3)
                {
                    _editionsCleared += 1;
                    EditionCleared?.Invoke(_editionNumber);

                    if (!_isEndlessOvertime && _editionNumber == PressConstants.TotalEditions)
                    {
                        _phase = RunPhase.Victory;
                        _lastStatusMessage = earlyPrefix + "ALL EIGHT EDITIONS CLEARED. Press stands down (or enter Endless Overtime).";
                        RunEnded?.Invoke(RunPhase.Victory);
                        EmitStateChanged();
                        return;
                    }

                    _dispatchOffers = CampaignCatalog.RollDispatchOffers(
                        _rng.Seed,
                        _editionNumber,
                        _breakerFusesRecovered,
                        _activeSlugs.Count);
                    _dispatchSelectionPending = true;
                    _phase = RunPhase.DispatchBoard;
                    _lastStatusMessage = earlyPrefix + "Edition " + _editionNumber + " cleared! Spent " + target
                        + ", surplus " + surplus + ", +" + stampReward + " Stamps. Choose Pneumatic Dispatch route.";
                    EmitStateChanged();
                    return;
                }

                _cycleNumber += 1;
                _phase = RunPhase.CycleSelect;
                _lastStatusMessage = earlyPrefix + "Proof Check " + checkedCycle + " passed! Spent " + target
                    + ", surplus " + surplus + ", +" + stampReward + " Stamps.";
                EmitStateChanged();
                return;
            }

            // Failed Proof Check: keep accumulated Impressions (never spend on miss).
            _bankedImpressions = totalAvailable;
            _unbankedImpressions = 0;
            Array.Clear(_heldColumns, 0, _heldColumns.Length);

            if (checkedCycle >= 3)
            {
                if (_isOvertime)
                {
                    EnterGameOver("Overtime quota missed (" + totalAvailable + "/" + target + ").");
                    return;
                }

                _pendingGuillotineChops = _quota.Cycle3MissPenaltyFingers;
                _pendingOvertimeAfterGuillotine = true;
                _phase = RunPhase.GuillotineChoice;
                _lastStatusMessage = "Final quota missed! Sever " + _pendingGuillotineChops
                    + " digits to enter " + _quota.OvertimePulls + "-pull Overtime.";
                GuillotineRequired?.Invoke(_pendingGuillotineChops);
                EmitStateChanged();
                return;
            }

            _pendingGuillotineChops = 1;
            _pendingOvertimeAfterGuillotine = false;
            _phase = RunPhase.GuillotineChoice;
            _lastStatusMessage = "Proof Check " + checkedCycle + " missed (" + totalAvailable + "/"
                + target + "). Choose 1 digit for the guillotine.";
            GuillotineRequired?.Invoke(1);
            EmitStateChanged();
        }

        private void EnterGameOver(string message)
        {
            TryRecordOperatorMemorial();
            _phase = RunPhase.GameOver;
            _isOvertime = false;
            _lastStatusMessage = message;
            RunEnded?.Invoke(RunPhase.GameOver);
            EmitStateChanged();
        }

        private void TryRecordOperatorMemorial()
        {
            GraftedDieSlot best = null;
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int s = 0; s < PressConstants.DrumSlotCount; s++)
                {
                    GraftedDieSlot g = _graftMatrix[col, s];
                    if (g == null) continue;
                    if (best == null || (g.IsDualEtched && !best.IsDualEtched))
                    {
                        best = g;
                    }
                }
            }
            if (best == null)
            {
                return;
            }
            string serial = "OP-" + ((_rng.Seed % 8999u) + 1000u);
            string epitaph = "TAG " + serial + " -- LOST " + _hands.SeveredCount + " DIGITS IN ED " + _editionNumber + ". KEEP " + best.Name.ToUpperInvariant() + ".";
            OperatorMemorialRecord rec = new OperatorMemorialRecord(
                serial,
                _editionNumber,
                _hands.SeveredCount,
                best.DieId,
                best.Name,
                best.Archetype,
                best.EffectKind,
                best.SecondaryEffectKind,
                best.SecondaryDieName,
                epitaph,
                false);
            OperatorMemorialStore.CurrentUnclaimed = rec;
            OperatorMemorialRecorded?.Invoke(rec);
        }

        private UpgradeOffer[] BuildUpgradeOffers()
        {
            return StarterCatalog.CreateUpgradeOffers(
                _brassStamps,
                _clampsOwned,
                _bypassFuseArmed,
                _bypassFuseUsedThisEdition);
        }

        private void EmitStateChanged()
        {
            StateChanged?.Invoke(GetSnapshot());
        }
    }
}
