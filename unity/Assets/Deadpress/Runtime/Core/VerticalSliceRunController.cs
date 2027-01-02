using System;

namespace Deadpress.Core
{
    /// <summary>
    /// State machine owning the minimal 3-Edition DEADPRESS vertical slice loop:
    /// Cycle select, 5x3 press pulls with clamp heat & near-miss, Proof Checks
    /// spending Impressions on pass, Guillotine finger loss, Cycle 3 Overtime,
    /// Brass Stamp upgrades, Edition advancement, Victory, and 0-finger Game Over.
    /// </summary>
    public sealed class VerticalSliceRunController
    {
        private readonly HandGuillotineState _hands = new HandGuillotineState();
        private readonly bool[] _heldColumns = new bool[PressConstants.Cols];

        private SeededRng _rng = new SeededRng(1u);
        private RunPhase _phase = RunPhase.Title;
        private int _editionNumber = 1;
        private int _cycleNumber = 1;
        private bool _isOvertime;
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
        private float _redactedWeightBonus;
        private bool _bypassFuseArmed;
        private bool _bypassFuseUsedThisEdition;
        private int _pendingGuillotineChops;
        private int _consecutiveMisses;
        private int _consecutiveHits;
        private int _totalPullsThisRun;
        private int _editionsCleared;
        private int _bestPullScore;
        private PullResult _lastPull;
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
        public event Action<int> EditionCleared;
        public event Action<RunPhase> RunEnded;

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

        public void StartNewRun(uint seed)
        {
            _rng = new SeededRng(seed);
            _hands.Reset();
            Array.Clear(_heldColumns, 0, _heldColumns.Length);

            _editionNumber = 1;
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
            _pendingGuillotineChops = 0;
            _consecutiveMisses = 0;
            _consecutiveHits = 0;
            _totalPullsThisRun = 0;
            _editionsCleared = 0;
            _bestPullScore = 0;
            _lastPull = null;
            _phase = RunPhase.CycleSelect;
            _lastStatusMessage = "Edition 1 opened. Choose Full Press or Short Edition.";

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
            HandPenaltyState penalties = _hands.GetPenalties();
            int basePulls = penalties.MaxPullsPerCycleCap.HasValue
                ? Math.Min(config.Pulls, penalties.MaxPullsPerCycleCap.Value)
                : config.Pulls;

            _selectedMode = mode;
            _pullsTotal = basePulls + _pendingBonusPulls;
            _pullsRemaining = _pullsTotal;
            _pullsUsed = 0;
            _pendingBonusPulls = 0;
            _consecutiveMisses = 0;
            _consecutiveHits = 0;
            _isOvertime = false;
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
            if (_hands.GetPenalties().ColumnHoldDisabled)
            {
                _lastStatusMessage = "Right hand injury locks cylinder clamps.";
                EmitStateChanged();
                return false;
            }

            if (!_heldColumns[col])
            {
                int held = PressResolver.CountHeld(_heldColumns);
                if (held >= _clampsOwned)
                {
                    _lastStatusMessage = "CLAMP LIMIT: " + _clampsOwned;
                    EmitStateChanged();
                    return false;
                }
            }

            _heldColumns[col] = !_heldColumns[col];
            float jamChance = StarterCatalog.GetHoldJamChance(PressResolver.CountHeld(_heldColumns));
            _lastStatusMessage = _heldColumns[col]
                ? "Column " + (col + 1) + " clamped (+" + Math.Round(jamChance * 100f) + "% jam)."
                : "Column " + (col + 1) + " released.";

            ClampToggled?.Invoke(col, _heldColumns[col], jamChance);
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
            if (penalties.ColumnHoldDisabled)
            {
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
            }

            _totalPullsThisRun += 1;
            PressPullRequest request = new PressPullRequest
            {
                Rng = _rng,
                PullIndex = _totalPullsThisRun,
                Pressure = _pressure,
                ConsecutiveMisses = _consecutiveMisses,
                ConsecutiveHits = _consecutiveHits,
                BloodInkMult = _hands.BloodInkMult,
                EditionMult = _editionMult,
                UnbankedImpressions = _unbankedImpressions,
                ClampsOwned = _clampsOwned,
                HeldColumns = (bool[])_heldColumns.Clone(),
                PreviousGrid = _lastPull != null ? _lastPull.ToFlatGridCopy() : null,
                RedactedWeightBonus = _redactedWeightBonus,
                ExtraLeverJamChance = penalties.LeverJamChance,
                BlackoutBypassArmed = _bypassFuseArmed,
                BonusPullsOnBypass = 2,
                FunctionalFingersRemaining = _hands.TotalFunctionalDigits
            };

            PullResult result = PressResolver.ResolvePull(request);
            _lastPull = result;
            _pullsUsed += 1;
            _pullsRemaining = Math.Max(0, _pullsRemaining - 1);
            _consecutiveMisses = result.ConsecutiveMisses;
            _consecutiveHits = result.ConsecutiveHits;

            if (result.LeverJammed)
            {
                _lastStatusMessage = "LEVER JAMMED! Cylinder seized; pull wasted.";
                LeverJammed?.Invoke();
            }
            else if (result.TriggeredBlackout && !result.BlackoutBypassed)
            {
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
                if (result.ImpressionsEarned > _bestPullScore)
                {
                    _bestPullScore = result.ImpressionsEarned;
                }
                if (result.BonusPullsGranted > 0)
                {
                    _pullsRemaining += result.BonusPullsGranted;
                    _pullsTotal += result.BonusPullsGranted;
                }

                if (result.BlackoutBypassed)
                {
                    _lastStatusMessage = "BYPASS FUSE held! +" + result.ImpressionsEarned + " IMP, +"
                        + result.BonusPullsGranted + " pulls.";
                }
                else if (result.ImpressionsEarned > 0)
                {
                    _lastStatusMessage = "Stamped +" + result.ImpressionsEarned + " IMP ("
                        + result.PatternHits.Count + " hit" + (result.PatternHits.Count == 1 ? "" : "s") + ").";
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

            ResolveProofCheck();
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
            if (_phase != RunPhase.CycleSelect
                && _phase != RunPhase.EditionCleared
                && _phase != RunPhase.ReadyToPull
                && _phase != RunPhase.Overtime)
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

            UpgradePurchased?.Invoke(updated);
            EmitStateChanged();
            return true;
        }

        public bool ContinueAfterProofCheck()
        {
            if (_phase == RunPhase.EditionCleared)
            {
                _editionNumber += 1;
                _cycleNumber = 1;
                _isOvertime = false;
                _pendingOvertimeAfterGuillotine = false;
                _bypassFuseArmed = false;
                _bypassFuseUsedThisEdition = false;
                _quota = StarterCatalog.GetEditionQuota(_editionNumber);
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
                _phase = RunPhase.CycleSelect;
                _lastStatusMessage = _quota.Title + ". Final quota: " + _quota.FinalQuota + ".";
                EmitStateChanged();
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
            int heldCount = PressResolver.CountHeld(_heldColumns);
            float jamChance = StarterCatalog.GetHoldJamChance(heldCount);
            bool canPull = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && _pullsRemaining > 0
                && !_hands.IsGameOver;
            bool canToggleClamp = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && !penalties.ColumnHoldDisabled;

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
                _pressure,
                PressResolver.ComputePityBonus(_consecutiveMisses),
                _editionMult,
                _hands.BloodInkMult,
                _clampsOwned,
                Array.AsReadOnly((bool[])_heldColumns.Clone()),
                jamChance,
                _redactedWeightBonus,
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
                _bestPullScore);
        }

        private int CurrentCheckpointTarget
        {
            get { return _quota.GetTargetForCycle(_cycleNumber); }
        }

        private void ResolveProofCheck()
        {
            int target = CurrentCheckpointTarget;
            int totalAvailable = _bankedImpressions + _unbankedImpressions;
            bool passed = totalAvailable >= target;
            int checkedCycle = _cycleNumber;

            ProofCheckResolved?.Invoke(checkedCycle, target, passed);

            if (passed)
            {
                int surplus = totalAvailable - target;
                int stampReward = _isOvertime
                    ? 1
                    : StarterCatalog.GetCycleModeConfig(_selectedMode).StampReward;
                _bankedImpressions = surplus;
                _unbankedImpressions = 0;
                _brassStamps += stampReward;
                _isOvertime = false;
                Array.Clear(_heldColumns, 0, _heldColumns.Length);

                if (checkedCycle >= 3)
                {
                    _editionsCleared += 1;
                    EditionCleared?.Invoke(_editionNumber);

                    if (_editionNumber >= PressConstants.TotalEditions)
                    {
                        _phase = RunPhase.Victory;
                        _lastStatusMessage = "ALL THREE EDITIONS CLEARED. Press stands down.";
                        RunEnded?.Invoke(RunPhase.Victory);
                        EmitStateChanged();
                        return;
                    }

                    _phase = RunPhase.EditionCleared;
                    _lastStatusMessage = "Edition " + _editionNumber + " cleared! Spent " + target
                        + ", surplus " + surplus + ", +" + stampReward + " Stamps.";
                    EmitStateChanged();
                    return;
                }

                _cycleNumber += 1;
                _phase = RunPhase.CycleSelect;
                _lastStatusMessage = "Proof Check " + checkedCycle + " passed! Spent " + target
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
            _phase = RunPhase.GameOver;
            _isOvertime = false;
            _lastStatusMessage = message;
            RunEnded?.Invoke(RunPhase.GameOver);
            EmitStateChanged();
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
