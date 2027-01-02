using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// Tracks the 10-digit guillotine state (5 Left, 5 Right), Blood-Ink multiplier
    /// (+15% per severed digit base, +30% with Tourniquet Clamp), Blood-Ink Overdrive
    /// (+0.25x per un-splinted missing digit below 8 effective digits), Crucible
    /// prosthetics, and escalating hand penalties.
    /// </summary>
    public sealed class HandGuillotineState
    {
        private readonly DigitState[] _leftDigits = new DigitState[PressConstants.MaxDigitsPerHand];
        private readonly DigitState[] _rightDigits = new DigitState[PressConstants.MaxDigitsPerHand];
        private int _jamShieldChargesRemaining;
        private bool _bloodNibThresholdChargeUsed;

        public HandGuillotineState()
        {
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                _leftDigits[i] = new DigitState(HandSide.Left, i, DigitStatus.Intact, 0, 0, ProstheticKind.None);
                _rightDigits[i] = new DigitState(HandSide.Right, i, DigitStatus.Intact, 0, 0, ProstheticKind.None);
            }
            _jamShieldChargesRemaining = 0;
            _bloodNibThresholdChargeUsed = false;
        }

        public void BeginCycle()
        {
            _jamShieldChargesRemaining = CountProsthetic(ProstheticKind.IronKnuckleSplint);
            _bloodNibThresholdChargeUsed = false;
        }

        public int SeveredCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
                {
                    if (_leftDigits[i].IsSevered)
                    {
                        count += 1;
                    }
                    if (_rightDigits[i].IsSevered)
                    {
                        count += 1;
                    }
                }
                return count;
            }
        }

        public int UnSplintedStubCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
                {
                    if (_leftDigits[i].Status == DigitStatus.BandagedStub && _leftDigits[i].Prosthetic == ProstheticKind.None)
                    {
                        count += 1;
                    }
                    if (_rightDigits[i].Status == DigitStatus.BandagedStub && _rightDigits[i].Prosthetic == ProstheticKind.None)
                    {
                        count += 1;
                    }
                }
                return count;
            }
        }

        public int BloodInkOverdriveStacks
        {
            get
            {
                int unSplintedStubs = UnSplintedStubCount;
                int effective = PressConstants.TotalDigits - unSplintedStubs;
                return Math.Max(0, PressConstants.BloodInkOverdriveFingerThreshold - effective);
            }
        }

        public float BloodInkOverdriveBonus
        {
            get
            {
                return (float)Math.Round(
                    BloodInkOverdriveStacks * PressConstants.BloodInkOverdrivePerStack,
                    4,
                    MidpointRounding.AwayFromZero);
            }
        }

        public bool IsBloodInkOverdrive
        {
            get { return BloodInkOverdriveStacks > 0; }
        }

        public int JamShieldChargesRemaining
        {
            get { return _jamShieldChargesRemaining; }
        }

        public bool BloodNibThresholdAvailable
        {
            get { return HasProsthetic(ProstheticKind.BloodNib) && !_bloodNibThresholdChargeUsed; }
        }

        /// <summary>
        /// Uncapped base Blood-Ink multiplier: 1.0f + 0.15f * severedCount.
        /// Persists even after splinting. Use GetBloodInkMult(bool) for Tourniquet + Overdrive.
        /// </summary>
        public float BloodInkMult
        {
            get
            {
                return 1.0f + PressConstants.BloodInkPerSeveredDigit * SeveredCount;
            }
        }

        /// <summary>
        /// Full effective Blood-Ink multiplier including Tourniquet Clamp (+0.30/digit)
        /// and Blood-Ink Overdrive (+0.25 per un-splinted missing digit below 8 effective digits).
        /// </summary>
        public float GetBloodInkMult(bool tourniquetActive)
        {
            float perDigit = tourniquetActive
                ? PressConstants.TourniquetBloodInkPerSeveredDigit
                : PressConstants.BloodInkPerSeveredDigit;
            return 1.0f + perDigit * SeveredCount + BloodInkOverdriveBonus;
        }

        public int LeftFunctionalCount
        {
            get { return CountFunctional(_leftDigits); }
        }

        public int RightFunctionalCount
        {
            get { return CountFunctional(_rightDigits); }
        }

        public int LeftIntactCount
        {
            get { return CountIntact(_leftDigits); }
        }

        public int RightIntactCount
        {
            get { return CountIntact(_rightDigits); }
        }

        public int TotalFunctionalDigits
        {
            get { return LeftFunctionalCount + RightFunctionalCount; }
        }

        public bool IsGameOver
        {
            get { return TotalFunctionalDigits <= 0; }
        }

        public DigitState GetDigit(HandSide side, int digitIndex)
        {
            ValidateIndex(digitIndex);
            DigitState[] hand = GetHandArray(side);
            return hand[digitIndex];
        }

        public DigitState[] GetAllDigits()
        {
            DigitState[] all = new DigitState[PressConstants.TotalDigits];
            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                all[i] = _leftDigits[i];
                all[PressConstants.MaxDigitsPerHand + i] = _rightDigits[i];
            }
            return all;
        }

        public int[] AllIntactIndices(HandSide side)
        {
            DigitState[] hand = GetHandArray(side);
            List<int> indices = new List<int>(PressConstants.MaxDigitsPerHand);
            for (int i = 0; i < hand.Length; i++)
            {
                if (hand[i].Status == DigitStatus.Intact)
                {
                    indices.Add(i);
                }
            }
            return indices.ToArray();
        }

        public int[] AllFunctionalIndices(HandSide side)
        {
            DigitState[] hand = GetHandArray(side);
            List<int> indices = new List<int>(PressConstants.MaxDigitsPerHand);
            for (int i = 0; i < hand.Length; i++)
            {
                if (hand[i].IsFunctional)
                {
                    indices.Add(i);
                }
            }
            return indices.ToArray();
        }

        public int CountProsthetic(ProstheticKind kind)
        {
            if (kind == ProstheticKind.None)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < PressConstants.MaxDigitsPerHand; i++)
            {
                if (_leftDigits[i].Status == DigitStatus.BrassSplint && _leftDigits[i].Prosthetic == kind)
                {
                    count += 1;
                }
                if (_rightDigits[i].Status == DigitStatus.BrassSplint && _rightDigits[i].Prosthetic == kind)
                {
                    count += 1;
                }
            }
            return count;
        }

        public bool HasProsthetic(ProstheticKind kind)
        {
            return CountProsthetic(kind) > 0;
        }

        public bool[] GetBrassThimbleColumnMask()
        {
            bool[] mask = new bool[PressConstants.Cols];
            for (int i = 0; i < PressConstants.Cols; i++)
            {
                bool leftHas = _leftDigits[i].Status == DigitStatus.BrassSplint
                    && _leftDigits[i].Prosthetic == ProstheticKind.BrassThimble;
                bool rightHas = _rightDigits[i].Status == DigitStatus.BrassSplint
                    && _rightDigits[i].Prosthetic == ProstheticKind.BrassThimble;
                mask[i] = leftHas || rightHas;
            }
            return mask;
        }

        public bool TryConsumeJamShield()
        {
            if (_jamShieldChargesRemaining <= 0)
            {
                return false;
            }
            _jamShieldChargesRemaining -= 1;
            return true;
        }

        public void MarkBloodNibThresholdUsed()
        {
            _bloodNibThresholdChargeUsed = true;
        }

        public SeverPenaltySummary SeverDigit(HandSide side, int digitIndex, int edition = 1, int cycle = 1)
        {
            ValidateIndex(digitIndex);
            DigitState[] hand = GetHandArray(side);
            if (!hand[digitIndex].IsFunctional)
            {
                throw new InvalidOperationException(
                    "Digit " + side + "[" + digitIndex + "] is already severed.");
            }

            if (hand[digitIndex].Status == DigitStatus.BrassSplint
                && hand[digitIndex].Prosthetic == ProstheticKind.IronKnuckleSplint
                && _jamShieldChargesRemaining > 0)
            {
                _jamShieldChargesRemaining -= 1;
            }

            hand[digitIndex] = new DigitState(side, digitIndex, DigitStatus.BandagedStub, edition, cycle, ProstheticKind.None);
            HandPenaltyState penalties = GetPenalties();
            HandPenaltyKind handPenalty = side == HandSide.Right
                ? penalties.RightPenalty
                : penalties.LeftPenalty;
            int remainingOnHand = side == HandSide.Right ? RightFunctionalCount : LeftFunctionalCount;
            int totalRemaining = TotalFunctionalDigits;
            bool gameOver = totalRemaining <= 0;

            string description = gameOver
                ? "Final digit severed. Press operator incapacitated."
                : side + " digit " + (digitIndex + 1) + " severed (" + handPenalty + "). Blood-Ink x"
                  + BloodInkMult.ToString("0.00") + ".";

            return new SeverPenaltySummary(
                side,
                digitIndex,
                handPenalty,
                BloodInkMult,
                remainingOnHand,
                totalRemaining,
                gameOver,
                description);
        }

        public SeverPenaltySummary SeverNextAvailable(HandSide side, int edition = 1, int cycle = 1)
        {
            DigitState[] hand = GetHandArray(side);
            for (int i = PressConstants.MaxDigitsPerHand - 1; i >= 0; i--)
            {
                if (hand[i].IsFunctional)
                {
                    return SeverDigit(side, i, edition, cycle);
                }
            }
            throw new InvalidOperationException("No functional digits remain on the " + side + " hand.");
        }

        /// <summary>
        /// Restores functional grip to a severed digit while keeping base BloodInkMult intact.
        /// </summary>
        public bool ApplyBrassSplint(HandSide side, int digitIndex)
        {
            ValidateIndex(digitIndex);
            DigitState[] hand = GetHandArray(side);
            DigitState current = hand[digitIndex];
            if (current.Status != DigitStatus.BandagedStub)
            {
                return false;
            }
            hand[digitIndex] = new DigitState(
                side,
                digitIndex,
                DigitStatus.BrassSplint,
                current.SeveredAtEdition,
                current.SeveredAtCycle,
                ProstheticKind.None);
            return true;
        }

        /// <summary>
        /// Fits a Crucible prosthetic onto an un-splinted BandagedStub digit.
        /// Restores functional grip and activates the prosthetic's press effect.
        /// </summary>
        public bool ApplyProsthetic(HandSide side, int digitIndex, ProstheticKind kind)
        {
            if (kind == ProstheticKind.None)
            {
                return false;
            }
            ValidateIndex(digitIndex);
            DigitState[] hand = GetHandArray(side);
            DigitState current = hand[digitIndex];
            if (current.Status != DigitStatus.BandagedStub)
            {
                return false;
            }

            hand[digitIndex] = new DigitState(
                side,
                digitIndex,
                DigitStatus.BrassSplint,
                current.SeveredAtEdition,
                current.SeveredAtCycle,
                kind);

            if (kind == ProstheticKind.IronKnuckleSplint)
            {
                _jamShieldChargesRemaining += 1;
            }

            return true;
        }

        public HandPenaltyState GetPenalties()
        {
            int effLeft = LeftFunctionalCount;
            int effRight = RightFunctionalCount;
            List<HandPenaltyKind> active = new List<HandPenaltyKind>(2);
            List<string> notes = new List<string>(4);

            HandPenaltyKind rightPenalty = HandPenaltyKind.None;
            float leverDragFactor = 1.0f;
            bool columnHoldDisabled = false;
            float rightJamChance = 0f;
            int? maxPullsCap = null;
            bool rightUnusable = false;

            if (effRight == 4)
            {
                rightPenalty = HandPenaltyKind.StiffLever;
                leverDragFactor = 1.25f;
                notes.Add("Right Stiff Lever");
            }
            else if (effRight == 3)
            {
                rightPenalty = HandPenaltyKind.SlipperyHold;
                leverDragFactor = 1.35f;
                notes.Add("Right Slippery Hold");
            }
            else if (effRight == 2)
            {
                rightPenalty = HandPenaltyKind.StickyClamp;
                leverDragFactor = 1.50f;
                columnHoldDisabled = true;
                notes.Add("Right Sticky Clamp (holds locked)");
            }
            else if (effRight == 1)
            {
                rightPenalty = HandPenaltyKind.DeadTrigger;
                leverDragFactor = 1.75f;
                columnHoldDisabled = true;
                rightJamChance = 0.25f;
                maxPullsCap = 5;
                notes.Add("Right Dead Trigger (25% jam, cap 5)");
            }
            else if (effRight <= 0)
            {
                rightPenalty = HandPenaltyKind.Unusable;
                leverDragFactor = 2.00f;
                columnHoldDisabled = true;
                rightJamChance = 0.25f;
                maxPullsCap = 5;
                rightUnusable = true;
                notes.Add("Right Hand Unusable");
            }

            if (rightPenalty != HandPenaltyKind.None)
            {
                active.Add(rightPenalty);
            }

            HandPenaltyKind leftPenalty = HandPenaltyKind.None;
            int lockedUpgradeSlots = Math.Max(0, PressConstants.MaxDigitsPerHand - effLeft);
            int stampFumble = 0;
            bool crucibleDisabled = false;
            bool shopDisabled = false;
            float leftJamDrift = 0f;

            if (effLeft == 4)
            {
                leftPenalty = HandPenaltyKind.StiffLever;
                leftJamDrift = 0.03f;
                notes.Add("Left Stiff Lever (+3% jam)");
            }
            else if (effLeft == 3)
            {
                leftPenalty = HandPenaltyKind.SlipperyHold;
                leftJamDrift = 0.06f;
                notes.Add("Left Slippery Hold (+6% jam)");
            }
            else if (effLeft == 2)
            {
                leftPenalty = HandPenaltyKind.StickyClamp;
                stampFumble = 1;
                leftJamDrift = 0.10f;
                notes.Add("Left Sticky Clamp (+10% jam)");
            }
            else if (effLeft == 1)
            {
                leftPenalty = HandPenaltyKind.DeadTrigger;
                stampFumble = 1;
                crucibleDisabled = true;
                leftJamDrift = 0.14f;
                notes.Add("Left Dead Trigger (+14% jam)");
            }
            else if (effLeft <= 0)
            {
                leftPenalty = HandPenaltyKind.Unusable;
                stampFumble = 1;
                crucibleDisabled = true;
                shopDisabled = true;
                leftJamDrift = 0.18f;
                notes.Add("Left Hand Unusable (shop locked)");
            }

            if (leftPenalty != HandPenaltyKind.None && !active.Contains(leftPenalty))
            {
                active.Add(leftPenalty);
            }

            float combinedJamChance = Math.Min(0.85f, rightJamChance + leftJamDrift);
            string summary = notes.Count == 0 ? "Hands intact" : string.Join("; ", notes);

            return new HandPenaltyState(
                rightPenalty,
                leftPenalty,
                leverDragFactor,
                columnHoldDisabled,
                combinedJamChance,
                maxPullsCap,
                rightUnusable,
                lockedUpgradeSlots,
                stampFumble,
                crucibleDisabled,
                shopDisabled,
                active.AsReadOnly(),
                summary);
        }

        private DigitState[] GetHandArray(HandSide side)
        {
            return side == HandSide.Left ? _leftDigits : _rightDigits;
        }

        private static int CountFunctional(DigitState[] hand)
        {
            int count = 0;
            for (int i = 0; i < hand.Length; i++)
            {
                if (hand[i].IsFunctional)
                {
                    count += 1;
                }
            }
            return count;
        }

        private static int CountIntact(DigitState[] hand)
        {
            int count = 0;
            for (int i = 0; i < hand.Length; i++)
            {
                if (hand[i].Status == DigitStatus.Intact)
                {
                    count += 1;
                }
            }
            return count;
        }

        private static void ValidateIndex(int digitIndex)
        {
            if (digitIndex < 0 || digitIndex >= PressConstants.MaxDigitsPerHand)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(digitIndex),
                    digitIndex,
                    "Digit index must be between 0 and 4.");
            }
        }
    }
}
