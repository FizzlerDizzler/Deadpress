using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// State machine owning the 3-Edition DEADPRESS vertical slice loop:
    /// Cycle select, 5x3 press pulls with 5x12 drum slot grafting, Censor Decrees,
    /// clamp heat & near-miss, Proof Checks, Mid-Cycle Early Dispatch Lock-In,
    /// Guillotine finger loss, Crucible Prosthetics, Blood-Ink Overdrive,
    /// Cycle 3 Overtime, Brass Stamp upgrades, Victory, and 0-finger Game Over.
    /// </summary>
    public sealed class VerticalSliceRunController
    {
        private readonly HandGuillotineState _hands = new HandGuillotineState();
        private readonly bool[] _heldColumns = new bool[PressConstants.Cols];
        private readonly int[] _drumStopOffsets = new int[PressConstants.Cols];
        private readonly GraftedDieSlot[,] _graftMatrix = new GraftedDieSlot[PressConstants.Cols, PressConstants.DrumSlotCount];
        private readonly List<TypeDieDef> _unassignedDies = new List<TypeDieDef>();
        private readonly HashSet<string> _purchasedDieIdsThisEdition = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private CensorDecreeDef[] _runDecrees = Array.Empty<CensorDecreeDef>();
        private CensorDecreeDef _activeDecree;
        private TypeDieDef[] _editionTypeDieDefs = Array.Empty<TypeDieDef>();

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
        public event Action<TypeDieOffer> TypeDiePurchased;
        public event Action<GraftedDieSlot> TypeDieGrafted;
        public event Action<HandSide, int, ProstheticKind> ProstheticCrafted;
        public event Action<int> EarlyDispatchLockedIn;
        public event Action<CensorDecreeDef> DecreeActivated;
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
            get { return CanLockInEarly ? _pullsRemaining : 0; }
        }

        public void StartNewRun(uint seed)
        {
            _rng = new SeededRng(seed);
            _hands.Reset();
            Array.Clear(_heldColumns, 0, _heldColumns.Length);
            Array.Clear(_drumStopOffsets, 0, _drumStopOffsets.Length);
            ClearGraftMatrix();
            _unassignedDies.Clear();
            _purchasedDieIdsThisEdition.Clear();

            _runDecrees = StarterCatalog.RollRunDecrees(seed);
            _editionNumber = 1;
            _activeDecree = _runDecrees.Length > 0 ? _runDecrees[0] : null;
            _editionTypeDieDefs = StarterCatalog.RollTypeDieDefsForEdition(seed, 1);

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
            _lastStatusMessage = "Edition 1 opened. Decree: "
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
            if (_activeDecree != null
                && _activeDecree.Id == CensorDecreeId.ShortShiftMandate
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
            GraftedDieSlot[] grafted = GetGraftedDiesArray();
            PressResolver.ComputeDieAdjacency(grafted, out _, out _, out float adjJamReduction);
            ClampJamState jamState = PressResolver.GetClampJamState(
                _clampsOwned,
                _heldColumns,
                false,
                _activeDecree,
                adjJamReduction);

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
            if (penalties.ColumnHoldDisabled)
            {
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
            }

            _totalPullsThisRun += 1;
            int effectivePressure = GetEffectivePressure();
            bool tourniquetActive = HasGraftedEffect(TypeDieEffectKind.TourniquetClamp);
            int bypassBonusPulls = (_activeDecree != null && _activeDecree.Id == CensorDecreeId.OverheatedInkRail)
                ? 1
                : 2;

            PressPullRequest request = new PressPullRequest
            {
                Rng = _rng,
                PullIndex = _totalPullsThisRun,
                CyclePullIndex = _pullsUsed + 1,
                Pressure = effectivePressure,
                ConsecutiveMisses = _consecutiveMisses,
                ConsecutiveHits = _consecutiveHits,
                BloodInkMult = _hands.GetBloodInkMult(tourniquetActive),
                EditionMult = _editionMult,
                UnbankedImpressions = _unbankedImpressions,
                ClampsOwned = _clampsOwned,
                HeldColumns = (bool[])_heldColumns.Clone(),
                PreviousGrid = _lastPull != null ? _lastPull.ToFlatGridCopy() : null,
                PreviousDrumStopOffsets = (int[])_drumStopOffsets.Clone(),
                RedactedWeightBonus = _redactedWeightBonus,
                ExtraLeverJamChance = penalties.LeverJamChance,
                BlackoutBypassArmed = _bypassFuseArmed,
                BonusPullsOnBypass = bypassBonusPulls,
                FunctionalFingersRemaining = _hands.TotalFunctionalDigits,
                SeveredDigitCount = _hands.SeveredCount,
                GraftedDies = GetGraftedDiesArray(),
                ActiveDecree = _activeDecree,
                BrassThimbleColumns = _hands.GetBrassThimbleColumnMask(),
                JamShieldChargesRemaining = _hands.JamShieldChargesRemaining,
                BloodNibActive = _hands.HasProsthetic(ProstheticKind.BloodNib),
                BloodNibThresholdRaiseAvailable = _hands.BloodNibThresholdAvailable
            };

            PullResult result = PressResolver.ResolvePull(request);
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

            ResolveProofCheck(0);
        }

        public bool LockInDispatchEarly()
        {
            if (!CanLockInEarly)
            {
                return false;
            }

            int bonusStamps = _pullsRemaining;
            _brassStamps += bonusStamps;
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

            _lastStatusMessage = "Acquired Type-Die: " + chosen.Name + ". Ready to graft onto drum slot.";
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

        public bool CraftCrucibleProsthetic(HandSide side, int digitIndex, ProstheticKind kind)
        {
            if (kind == ProstheticKind.None || !IsManagementPhase())
            {
                return false;
            }
            if (_brassStamps < PressConstants.ProstheticStampCost)
            {
                return false;
            }

            if (!_hands.ApplyProsthetic(side, digitIndex, kind))
            {
                return false;
            }

            _brassStamps -= PressConstants.ProstheticStampCost;
            int ladleCount = CountGraftedEffect(TypeDieEffectKind.SlagLadle);
            int refund = ladleCount * 2;
            if (refund > 0)
            {
                _brassStamps += refund;
            }

            _lastStatusMessage = "Forged " + kind + " on " + side + " digit " + (digitIndex + 1)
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
                _purchasedDieIdsThisEdition.Clear();
                _activeDecree = (_editionNumber - 1 >= 0 && _editionNumber - 1 < _runDecrees.Length)
                    ? _runDecrees[_editionNumber - 1]
                    : null;
                _editionTypeDieDefs = StarterCatalog.RollTypeDieDefsForEdition(_rng.Seed, _editionNumber);
                _quota = StarterCatalog.GetEditionQuota(_editionNumber);
                _hands.BeginCycle();
                Array.Clear(_heldColumns, 0, _heldColumns.Length);
                _phase = RunPhase.CycleSelect;
                _lastStatusMessage = _quota.Title + ". Final quota: " + _quota.FinalQuota
                    + (_activeDecree != null ? " | Decree: " + _activeDecree.Title + "." : ".");
                if (_activeDecree != null)
                {
                    DecreeActivated?.Invoke(_activeDecree);
                }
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
            GraftedDieSlot[] grafted = GetGraftedDiesArray();
            PressResolver.ComputeDieAdjacency(grafted, out _, out _, out float adjJamReduction);
            ClampJamState jamState = PressResolver.GetClampJamState(
                _clampsOwned,
                _heldColumns,
                false,
                _activeDecree,
                adjJamReduction);

            bool canPull = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && _pullsRemaining > 0
                && !_hands.IsGameOver;
            bool canToggleClamp = (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime)
                && !penalties.ColumnHoldDisabled;

            bool tourniquetActive = HasGraftedEffect(TypeDieEffectKind.TourniquetClamp);
            string[] visibleDieIds = PressResolver.BuildVisibleDieMap(grafted, _drumStopOffsets);
            TypeDieOffer[] dieOffers = StarterCatalog.CreateTypeDieOffers(
                _editionTypeDieDefs,
                _brassStamps,
                _purchasedDieIdsThisEdition);
            int unSplintedStubs = _hands.UnSplintedStubCount;
            ProstheticOffer[] prostheticOffers = StarterCatalog.CreateProstheticOffers(_brassStamps, unSplintedStubs);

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
                PressResolver.ComputePityBonus(_consecutiveMisses),
                _editionMult,
                _hands.GetBloodInkMult(tourniquetActive),
                _clampsOwned,
                Array.AsReadOnly((bool[])_heldColumns.Clone()),
                jamState.JamChance,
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
                EarlyLockInBonusStamps);
        }

        private int CurrentCheckpointTarget
        {
            get { return _quota.GetTargetForCycle(_cycleNumber); }
        }

        private int GetEffectivePressure()
        {
            int bonus = 0;
            if (_activeDecree != null
                && _activeDecree.Id == CensorDecreeId.ShortShiftMandate
                && _selectedMode == CycleMode.ShortEdition
                && (_phase == RunPhase.ReadyToPull || _phase == RunPhase.Overtime))
            {
                bonus += 1;
            }
            return _pressure + bonus;
        }

        private bool IsManagementPhase()
        {
            return _phase == RunPhase.CycleSelect
                || _phase == RunPhase.EditionCleared
                || _phase == RunPhase.ReadyToPull
                || _phase == RunPhase.Overtime;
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
                    if (grafted != null && grafted.EffectKind == kind)
                    {
                        count += 1;
                    }
                }
            }
            return count;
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

            ProofCheckResolved?.Invoke(checkedCycle, target, passed);

            if (passed)
            {
                int surplus = totalAvailable - target;
                int stampReward;
                if (_isOvertime)
                {
                    stampReward = 1;
                }
                else if (_selectedMode == CycleMode.ShortEdition
                    && _activeDecree != null
                    && _activeDecree.Id == CensorDecreeId.ShortShiftMandate)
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
                _isOvertime = false;
                Array.Clear(_heldColumns, 0, _heldColumns.Length);

                if (checkedCycle >= 3)
                {
                    _editionsCleared += 1;
                    EditionCleared?.Invoke(_editionNumber);

                    if (_editionNumber >= PressConstants.TotalEditions)
                    {
                        _phase = RunPhase.Victory;
                        _lastStatusMessage = earlyPrefix + "ALL THREE EDITIONS CLEARED. Press stands down.";
                        RunEnded?.Invoke(RunPhase.Victory);
                        EmitStateChanged();
                        return;
                    }

                    _phase = RunPhase.EditionCleared;
                    _lastStatusMessage = earlyPrefix + "Edition " + _editionNumber + " cleared! Spent " + target
                        + ", surplus " + surplus + ", +" + stampReward + " Stamps.";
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
