using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    public sealed class ScoredSheet
    {
        public IReadOnlyList<PatternHit> PatternHits { get; }
        public int RawImpressions { get; }
        public int RedactedCount { get; }
        public bool RedactedWarning { get; }
        public bool TriggeredBlackout { get; }
        public int FlatDieBonusImpressions { get; }
        public bool HalftoneTriggered { get; }
        public bool DoubleStrikeTriggered { get; }
        public int BloodNibBonusImpressions { get; }
        public int RedactedConvertedCount { get; }
        public float EffectiveEditionMult { get; }
        public int ComboTier { get; }
        public int TotalCellsScored { get; }
        public bool BurnisherRetriggered { get; }
        public int MoleConvertedCount { get; }
        public bool SeditiousAmpTriggered { get; }
        public bool BlackoutCondenserTriggered { get; }
        public int WetProofBonusImpressions { get; }
        public int GildedFoilStampsMinted { get; }
        public int AcidEtchTriggeredCount { get; }
        public IReadOnlyList<GridCoord> CorrodedTemperSlots { get; }

        public ScoredSheet(
            IReadOnlyList<PatternHit> patternHits,
            int rawImpressions,
            int redactedCount,
            bool redactedWarning,
            bool triggeredBlackout,
            int flatDieBonusImpressions = 0,
            bool halftoneTriggered = false,
            bool doubleStrikeTriggered = false,
            int bloodNibBonusImpressions = 0,
            int redactedConvertedCount = 0,
            float effectiveEditionMult = 1.0f,
            int comboTier = 0,
            int totalCellsScored = 0,
            bool burnisherRetriggered = false,
            int moleConvertedCount = 0,
            bool seditiousAmpTriggered = false,
            bool blackoutCondenserTriggered = false,
            int wetProofBonusImpressions = 0,
            int gildedFoilStampsMinted = 0,
            int acidEtchTriggeredCount = 0,
            IReadOnlyList<GridCoord> corrodedTemperSlots = null)
        {
            PatternHits = patternHits ?? Array.Empty<PatternHit>();
            RawImpressions = rawImpressions;
            RedactedCount = redactedCount;
            RedactedWarning = redactedWarning;
            TriggeredBlackout = triggeredBlackout;
            FlatDieBonusImpressions = flatDieBonusImpressions;
            HalftoneTriggered = halftoneTriggered;
            DoubleStrikeTriggered = doubleStrikeTriggered;
            BloodNibBonusImpressions = bloodNibBonusImpressions;
            RedactedConvertedCount = redactedConvertedCount;
            EffectiveEditionMult = effectiveEditionMult;
            ComboTier = comboTier;
            TotalCellsScored = totalCellsScored;
            BurnisherRetriggered = burnisherRetriggered;
            MoleConvertedCount = moleConvertedCount;
            SeditiousAmpTriggered = seditiousAmpTriggered;
            BlackoutCondenserTriggered = blackoutCondenserTriggered;
            WetProofBonusImpressions = wetProofBonusImpressions;
            GildedFoilStampsMinted = gildedFoilStampsMinted;
            AcidEtchTriggeredCount = acidEtchTriggeredCount;
            CorrodedTemperSlots = corrodedTemperSlots ?? Array.Empty<GridCoord>();
        }
    }

    /// <summary>
    /// Stateless 5x3 Linotype Press resolver: weighted cylinder rolls, 5x12 drum slot
    /// stop offsets, Type-Die passive/visible/adjacency bonuses, Censor Decrees,
    /// Crucible prosthetics, clamp heat table, Pressure + Pity Valve forcing,
    /// Column 5 near-miss detection, Redacted Bar blackouts, and rising-pitch cascades.
    /// </summary>
    public static class PressResolver
    {
        private struct PendingHit
        {
            public PatternDef Pattern;
            public GlyphId ReportedGlyph;
            public IReadOnlyList<GridCoord> Cells;
            public int BaseValue;
        }

        public static int ComputePityBonus(int consecutiveMisses)
        {
            if (consecutiveMisses < 3)
            {
                return 0;
            }
            return 3 + (consecutiveMisses - 3);
        }

        public static bool[] ClampHeldColumns(bool[] heldColumns, int clampsOwned)
        {
            bool[] next = new bool[PressConstants.Cols];
            int cap = clampsOwned;
            if (cap < 0)
            {
                cap = 0;
            }
            if (cap > PressConstants.MaxClamps)
            {
                cap = PressConstants.MaxClamps;
            }

            if (heldColumns == null)
            {
                return next;
            }

            int kept = 0;
            int len = Math.Min(PressConstants.Cols, heldColumns.Length);
            for (int col = 0; col < len; col++)
            {
                if (heldColumns[col] && kept < cap)
                {
                    next[col] = true;
                    kept += 1;
                }
            }
            return next;
        }

        public static int CountHeld(bool[] heldColumns)
        {
            if (heldColumns == null)
            {
                return 0;
            }
            int count = 0;
            int len = Math.Min(PressConstants.Cols, heldColumns.Length);
            for (int col = 0; col < len; col++)
            {
                if (heldColumns[col])
                {
                    count += 1;
                }
            }
            return count;
        }

        public static bool HasAdjacentHeldColumns(bool[] heldColumns)
        {
            if (heldColumns == null)
            {
                return false;
            }
            int len = Math.Min(PressConstants.Cols, heldColumns.Length);
            for (int col = 0; col < len - 1; col++)
            {
                if (heldColumns[col] && heldColumns[col + 1])
                {
                    return true;
                }
            }
            return false;
        }

        public static void ComputeDieAdjacency(
            IReadOnlyList<GraftedDieSlot> graftedDies,
            out int pairCount,
            out int pressureBonus,
            out float jamReduction)
        {
            pairCount = 0;
            pressureBonus = 0;
            jamReduction = 0f;

            if (graftedDies == null || graftedDies.Count < 2)
            {
                return;
            }

            bool[,] occupied = new bool[PressConstants.Cols, PressConstants.DrumSlotCount];
            for (int i = 0; i < graftedDies.Count; i++)
            {
                GraftedDieSlot slot = graftedDies[i];
                if (slot == null)
                {
                    continue;
                }
                if (slot.Col >= 0 && slot.Col < PressConstants.Cols
                    && slot.DrumSlot >= 0 && slot.DrumSlot < PressConstants.DrumSlotCount)
                {
                    occupied[slot.Col, slot.DrumSlot] = true;
                }
            }

            // Same-column vertical adjacency (wrapping around the 12-slot drum) grants -5% jam heat per pair.
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int s = 0; s < PressConstants.DrumSlotCount; s++)
                {
                    int next = (s + 1) % PressConstants.DrumSlotCount;
                    if (occupied[col, s] && occupied[col, next])
                    {
                        pairCount += 1;
                        jamReduction += 0.05f;
                    }
                }
            }

            // Cross-column horizontal adjacency at the same drum slot grants +1 Pressure per pair.
            for (int col = 0; col < PressConstants.Cols - 1; col++)
            {
                for (int s = 0; s < PressConstants.DrumSlotCount; s++)
                {
                    if (occupied[col, s] && occupied[col + 1, s])
                    {
                        pairCount += 1;
                        pressureBonus += 1;
                    }
                }
            }
        }

        public static string[] BuildVisibleDieMap(IReadOnlyList<GraftedDieSlot> graftedDies, int[] drumStopOffsets)
        {
            string[] visible = new string[PressConstants.CellCount];
            if (graftedDies == null || graftedDies.Count == 0)
            {
                return visible;
            }

            string[,] matrix = new string[PressConstants.Cols, PressConstants.DrumSlotCount];
            for (int i = 0; i < graftedDies.Count; i++)
            {
                GraftedDieSlot slot = graftedDies[i];
                if (slot == null)
                {
                    continue;
                }
                if (slot.Col >= 0 && slot.Col < PressConstants.Cols
                    && slot.DrumSlot >= 0 && slot.DrumSlot < PressConstants.DrumSlotCount)
                {
                    matrix[slot.Col, slot.DrumSlot] = slot.DieId;
                }
            }

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                int offset = drumStopOffsets != null && col < drumStopOffsets.Length
                    ? NormalizeDrumOffset(drumStopOffsets[col])
                    : 0;
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int drumSlot = (offset + row) % PressConstants.DrumSlotCount;
                    visible[col * PressConstants.Rows + row] = matrix[col, drumSlot];
                }
            }

            return visible;
        }

        public static int NormalizeDrumOffset(int offset)
        {
            int mod = offset % PressConstants.DrumSlotCount;
            if (mod < 0)
            {
                mod += PressConstants.DrumSlotCount;
            }
            return mod;
        }

        public static ClampJamState GetClampJamState(
            int clampsOwned,
            bool[] heldColumns,
            bool isJammed = false,
            CensorDecreeDef activeDecree = null,
            float adjacencyJamReduction = 0f,
            IReadOnlyList<ColumnBlessingKind> columnBlessings = null,
            bool keroseneArmed = false,
            float latentRatchetJamHeat = 0f)
        {
            int clampedOwned = clampsOwned;
            if (clampedOwned < 0)
            {
                clampedOwned = 0;
            }
            if (clampedOwned > PressConstants.MaxClamps)
            {
                clampedOwned = PressConstants.MaxClamps;
            }
            if (activeDecree != null && activeDecree.Id == CensorDecreeId.MartialLockdownSeal)
            {
                clampedOwned = Math.Min(clampedOwned, 3);
            }

            bool[] clampedHolds = ClampHeldColumns(heldColumns, clampedOwned);
            int heldCount = CountHeld(clampedHolds);
            float jamChance = StarterCatalog.GetHoldJamChance(heldCount);

            if (activeDecree != null)
            {
                if (activeDecree.Id == CensorDecreeId.AdjacentClampHeatDouble && HasAdjacentHeldColumns(clampedHolds))
                {
                    jamChance *= 2.0f;
                }
                else if (activeDecree.Id == CensorDecreeId.OverheatedInkRail && heldCount > 0)
                {
                    jamChance += 0.08f * heldCount;
                }
            }

            if (columnBlessings != null)
            {
                for (int col = 0; col < PressConstants.Cols && col < columnBlessings.Count; col++)
                {
                    if (clampedHolds[col] && columnBlessings[col] == ColumnBlessingKind.HoldHeatMinusFour)
                    {
                        jamChance -= 0.04f;
                    }
                }
            }

            if (latentRatchetJamHeat > 0f)
            {
                jamChance += latentRatchetJamHeat;
            }

            if (adjacencyJamReduction > 0f)
            {
                jamChance -= adjacencyJamReduction;
            }

            if (keroseneArmed)
            {
                jamChance -= 0.25f;
            }

            if (jamChance < 0f)
            {
                jamChance = 0f;
            }

            jamChance = Math.Min(0.985f, jamChance);
            int pct = (int)Math.Round(jamChance * 100f, MidpointRounding.AwayFromZero);
            string desc = "CLAMP " + heldCount + "/" + clampedOwned + " -- +" + pct + "% JAM";
            return new ClampJamState(clampedOwned, heldCount, jamChance, isJammed, desc);
        }

        public static GlyphId PickWeightedGlyph(SeededRng rng, float redactedWeightBonus = 0f, int columnShaveStacks = 0)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }
            IReadOnlyList<GlyphDef> glyphs = StarterCatalog.Glyphs;
            GlyphDef picked = rng.PickWeighted(glyphs, def =>
            {
                float weight = ComputeEffectiveGlyphWeight(def, redactedWeightBonus, columnShaveStacks);
                return weight > 0f ? weight : 0f;
            });
            return picked.Id;
        }

        public static float ComputeEffectiveGlyphWeight(GlyphDef def, float redactedWeightBonus = 0f, int columnShaveStacks = 0)
        {
            if (def == null)
            {
                return 0f;
            }
            float weight = def.BaseWeight;
            if (def.Kind == GlyphKind.Hazard)
            {
                weight += redactedWeightBonus;
            }
            else if (columnShaveStacks > 0)
            {
                if (def.Id == GlyphId.Fleuron)
                {
                    weight = Math.Max(PressConstants.MinShavedGlyphWeight, weight - columnShaveStacks * PressConstants.MatrixShaveFleuronDelta);
                }
                else if (def.Id == GlyphId.SectionMark)
                {
                    weight = Math.Max(PressConstants.MinShavedGlyphWeight, weight - columnShaveStacks * PressConstants.MatrixShaveSectionDelta);
                }
            }
            return weight > 0f ? weight : 0f;
        }

        public static DrumCellTemperKind[] BuildVisibleTemperMap(
            IReadOnlyList<TemperedDrumSlot> temperedSlots,
            int[] drumStopOffsets)
        {
            DrumCellTemperKind[] visible = new DrumCellTemperKind[PressConstants.CellCount];
            if (temperedSlots == null || temperedSlots.Count == 0)
            {
                return visible;
            }

            DrumCellTemperKind[,] matrix = new DrumCellTemperKind[PressConstants.Cols, PressConstants.DrumSlotCount];
            for (int i = 0; i < temperedSlots.Count; i++)
            {
                TemperedDrumSlot ts = temperedSlots[i];
                if (ts == null || !ts.IsReady)
                {
                    continue;
                }
                if (ts.Col >= 0 && ts.Col < PressConstants.Cols
                    && ts.DrumSlot >= 0 && ts.DrumSlot < PressConstants.DrumSlotCount)
                {
                    matrix[ts.Col, ts.DrumSlot] = ts.Kind;
                }
            }

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                int offset = drumStopOffsets != null && col < drumStopOffsets.Length
                    ? NormalizeDrumOffset(drumStopOffsets[col])
                    : 0;
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int drumSlot = (offset + row) % PressConstants.DrumSlotCount;
                    visible[col * PressConstants.Rows + row] = matrix[col, drumSlot];
                }
            }
            return visible;
        }

        public static bool[] ComputeSightGlassHotColumns(
            IReadOnlyList<GraftedDieSlot> graftedDies,
            IReadOnlyList<TemperedDrumSlot> temperedSlots,
            IReadOnlyList<int> drumStopOffsets)
        {
            bool[] hot = new bool[PressConstants.Cols];
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                int offset = drumStopOffsets != null && col < drumStopOffsets.Count
                    ? NormalizeDrumOffset(drumStopOffsets[col])
                    : 0;
                int before = (offset + PressConstants.DrumSlotCount - 1) % PressConstants.DrumSlotCount;
                int after = (offset + PressConstants.Rows) % PressConstants.DrumSlotCount;

                if (graftedDies != null)
                {
                    for (int i = 0; i < graftedDies.Count; i++)
                    {
                        GraftedDieSlot gd = graftedDies[i];
                        if (gd != null && gd.Col == col && (gd.DrumSlot == before || gd.DrumSlot == after))
                        {
                            hot[col] = true;
                            break;
                        }
                    }
                }
                if (!hot[col] && temperedSlots != null)
                {
                    for (int i = 0; i < temperedSlots.Count; i++)
                    {
                        TemperedDrumSlot ts = temperedSlots[i];
                        if (ts != null && ts.IsReady && ts.Col == col && (ts.DrumSlot == before || ts.DrumSlot == after))
                        {
                            hot[col] = true;
                            break;
                        }
                    }
                }
            }
            return hot;
        }

        public static float EstimateNextPullBlackoutChance(
            bool[] heldColumns,
            GlyphId[] previousGrid,
            float redactedWeightBonus,
            IReadOnlyList<int> columnShaveStacks,
            CensorDecreeDef activeDecree,
            bool bloodNibThresholdRaiseAvailable)
        {
            int threshold = bloodNibThresholdRaiseAvailable
                ? PressConstants.BloodNibBlackoutThreshold
                : PressConstants.BlackoutThreshold;
            bool outerTax = activeDecree != null && activeDecree.Id == CensorDecreeId.OuterDrumCensorshipTax;
            bool blackoutTax = activeDecree != null && activeDecree.Id == CensorDecreeId.BlackoutQuotaTax;
            bool gagOrder = activeDecree != null && activeDecree.Id == CensorDecreeId.GagOrderHeldManiculeRedacts;
            float baseRedBonus = redactedWeightBonus + (blackoutTax ? 1.5f : 0f);

            int guaranteed = 0;
            double[] dist = new double[PressConstants.CellCount + 1];
            dist[0] = 1.0;

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                bool held = heldColumns != null && col < heldColumns.Length && heldColumns[col]
                    && previousGrid != null && previousGrid.Length == PressConstants.CellCount;
                if (held)
                {
                    for (int row = 0; row < PressConstants.Rows; row++)
                    {
                        GlyphId g = previousGrid[col * PressConstants.Rows + row];
                        if (g == GlyphId.RedactedBar || (gagOrder && g == GlyphId.Manicule))
                        {
                            guaranteed += 1;
                        }
                    }
                    continue;
                }

                float colRedBonus = baseRedBonus + (outerTax && (col == 0 || col == PressConstants.Cols - 1) ? 2.0f : 0f);
                int shaves = (columnShaveStacks != null && col < columnShaveStacks.Count) ? columnShaveStacks[col] : 0;
                double totalW = 0.0;
                double redW = 0.0;
                IReadOnlyList<GlyphDef> glyphs = StarterCatalog.Glyphs;
                for (int i = 0; i < glyphs.Count; i++)
                {
                    double w = ComputeEffectiveGlyphWeight(glyphs[i], colRedBonus, shaves);
                    totalW += w;
                    if (glyphs[i].Kind == GlyphKind.Hazard)
                    {
                        redW += w;
                    }
                }
                double p = totalW > 0.0 ? Math.Min(1.0, Math.Max(0.0, redW / totalW)) : 0.0;
                for (int r = 0; r < PressConstants.Rows; r++)
                {
                    for (int k = PressConstants.CellCount; k >= 1; k--)
                    {
                        dist[k] = dist[k] * (1.0 - p) + dist[k - 1] * p;
                    }
                    dist[0] *= (1.0 - p);
                }
            }

            if (guaranteed >= threshold)
            {
                return 1f;
            }
            int need = threshold - guaranteed;
            double prob = 0.0;
            for (int k = need; k <= PressConstants.CellCount; k++)
            {
                prob += dist[k];
            }
            return (float)Math.Min(1.0, Math.Max(0.0, prob));
        }

        public static bool EvaluateSubDeskPredicate(
            SubDeskPredicateKind predicate,
            PullResult pull,
            int functionalDigitsRemaining)
        {
            if (pull == null || pull.LeverJammed || (pull.TriggeredBlackout && !pull.BlackoutBypassed))
            {
                return false;
            }
            int heldCount = 0;
            for (int c = 0; c < PressConstants.Cols; c++)
            {
                if (pull.IsColHeld(c)) heldCount += 1;
            }

            switch (predicate)
            {
                case SubDeskPredicateKind.CleanVerticalCol3:
                    if (pull.RedactedCount != 0) return false;
                    for (int i = 0; i < pull.PatternHits.Count; i++)
                    {
                        if (pull.PatternHits[i].PatternId == PatternId.Col3) return true;
                    }
                    return false;
                case SubDeskPredicateKind.UnclampedFourPlusLine:
                    if (heldCount != 0) return false;
                    for (int i = 0; i < pull.PatternHits.Count; i++)
                    {
                        PatternDef def = StarterCatalog.GetPattern(pull.PatternHits[i].PatternId);
                        if (def.CellCount >= 4) return true;
                    }
                    return false;
                case SubDeskPredicateKind.RedactedTwoPatternDefiance:
                    return pull.RedactedCount == 2 && pull.PatternHits.Count >= 2;
                case SubDeskPredicateKind.BloodInkMultiHit:
                    return functionalDigitsRemaining <= PressConstants.BloodInkOverdriveFingerThreshold
                        && pull.PatternHits.Count >= 3;
                default:
                    return false;
            }
        }

        public static PullResult ResolvePull(PressPullRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }
            if (request.Rng == null)
            {
                throw new ArgumentException("PressPullRequest.Rng is required.", nameof(request));
            }

            int effectiveClampCap = request.ClampsOwned;
            if (request.ActiveDecree != null && request.ActiveDecree.Id == CensorDecreeId.MartialLockdownSeal)
            {
                effectiveClampCap = Math.Min(effectiveClampCap, 3);
            }

            bool[] heldColumns = ClampHeldColumns(request.HeldColumns, effectiveClampCap);
            int heldCount = CountHeld(heldColumns);
            ComputeDieAdjacency(
                request.GraftedDies,
                out int adjPairCount,
                out int adjPressureBonus,
                out float adjJamReduction);

            ClampJamState clampJam = GetClampJamState(
                effectiveClampCap,
                heldColumns,
                false,
                request.ActiveDecree,
                adjJamReduction,
                request.ColumnBlessings,
                request.KeroseneArmed,
                request.LatentRatchetJamHeat);
            float extraJam = request.ExtraLeverJamChance > 0f ? request.ExtraLeverJamChance : 0f;
            float totalJamChance = Math.Min(0.985f, clampJam.JamChance + extraJam);

            float bloodInkMult = request.BloodInkMult > 0f ? request.BloodInkMult : 1.0f;
            float editionMult = request.EditionMult > 0f ? request.EditionMult : 1.0f;

            int[] drumStopOffsets = new int[PressConstants.Cols];
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                drumStopOffsets[col] = request.PreviousDrumStopOffsets != null && col < request.PreviousDrumStopOffsets.Length
                    ? NormalizeDrumOffset(request.PreviousDrumStopOffsets[col])
                    : 0;
            }

            bool jamShieldAbsorbed = false;
            bool jamRolled = !request.SkipJamCheck && totalJamChance > 0f && request.Rng.NextFloat() < totalJamChance;
            if (jamRolled)
            {
                if (request.JamShieldChargesRemaining > 0)
                {
                    jamShieldAbsorbed = true;
                }
                else
                {
                    GlyphId[] jamGrid = request.PreviousGrid != null && request.PreviousGrid.Length == PressConstants.CellCount
                        ? (GlyphId[])request.PreviousGrid.Clone()
                        : BuildFallbackJamGrid();
                    string[] jamVisibleDies = BuildVisibleDieMap(request.GraftedDies, drumStopOffsets);
                    ClampJamState jammedState = new ClampJamState(
                        clampJam.ClampsOwned,
                        clampJam.HeldCount,
                        clampJam.JamChance,
                        true,
                        "JAMMED! " + clampJam.Description);

                    return new PullResult(
                        request.PullIndex,
                        request.Rng.SeedStep,
                        jamGrid,
                        heldColumns,
                        new bool[PressConstants.CellCount],
                        0,
                        ComputePityBonus(request.ConsecutiveMisses),
                        null,
                        Array.Empty<PatternHit>(),
                        Array.Empty<PatternId>(),
                        false,
                        0,
                        false,
                        false,
                        false,
                        0,
                        0,
                        0,
                        0,
                        true,
                        jammedState,
                        bloodInkMult,
                        editionMult,
                        request.ConsecutiveMisses,
                        request.ConsecutiveHits,
                        drumStopOffsets,
                        jamVisibleDies,
                        adjPairCount,
                        adjPressureBonus,
                        adjJamReduction);
                }
            }

            // Advance drum stop offsets on spinning columns; preserve on clamped columns.
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                if (!heldColumns[col])
                {
                    drumStopOffsets[col] = request.Rng.NextInt(PressConstants.DrumSlotCount);
                }
            }

            string[] visibleDieIds = BuildVisibleDieMap(request.GraftedDies, drumStopOffsets);

            List<TypeDieEffectKind> activeEffects = ExtractActiveEffects(request.GraftedDies, request.ActiveSlugs);
            int effectivePullIndex = request.CyclePullIndex > 0 ? request.CyclePullIndex : request.PullIndex;
            int quoinCount = CountEffect(activeEffects, TypeDieEffectKind.SeditionistsQuoin);
            int diePressureBonus = ComputeDiePressureBonus(
                activeEffects,
                effectivePullIndex,
                request.SeveredDigitCount,
                request.ClampsOwned,
                heldCount,
                request.IsBloodInkOverdrive);

            bool hasProofreader = HasSlug(request.ActiveSlugs, LivingSlugId.Proofreader, out LivingSlugInstance proofreaderSlug);
            bool proofreaderMountedRow2 = hasProofreader
                && proofreaderSlug.MountedCol >= 0
                && proofreaderSlug.MountedCol < PressConstants.Cols
                && proofreaderSlug.MountedDrumSlot >= 0
                && ((drumStopOffsets[proofreaderSlug.MountedCol] + 1) % PressConstants.DrumSlotCount) == proofreaderSlug.MountedDrumSlot;
            int slugPressureBonus = (hasProofreader ? Math.Max(0, request.ProofreaderPendingPressureBonus) : 0)
                + (proofreaderMountedRow2 ? 2 : 0);

            bool hasWidow = HasSlug(request.ActiveSlugs, LivingSlugId.LinotypeWidow, out _);
            bool hasSeditiousAmp = HasSlug(request.ActiveSlugs, LivingSlugId.SeditiousAmpersand, out _);
            bool hasCensorsMole = HasSlug(request.ActiveSlugs, LivingSlugId.CensorsMole, out _);
            bool hasBlankLead = HasSlug(request.ActiveSlugs, LivingSlugId.BlankLead, out _);

            bool outerTax = request.ActiveDecree != null
                && request.ActiveDecree.Id == CensorDecreeId.OuterDrumCensorshipTax;
            bool gagOrder = request.ActiveDecree != null
                && request.ActiveDecree.Id == CensorDecreeId.GagOrderHeldManiculeRedacts;
            bool leadRation = request.ActiveDecree != null
                && request.ActiveDecree.Id == CensorDecreeId.LeadRationingUnclampedMult;
            bool blackoutTax = request.ActiveDecree != null
                && request.ActiveDecree.Id == CensorDecreeId.BlackoutQuotaTax;
            bool martialSeal = request.ActiveDecree != null
                && request.ActiveDecree.Id == CensorDecreeId.MartialLockdownSeal;

            float netRedactedBonus = request.RedactedWeightBonus
                - (0.5f * quoinCount)
                + (blackoutTax ? 1.5f : 0f);

            bool[] autoLockedMask = new bool[PressConstants.CellCount];
            List<GridCoord> autoHeldDaggerCells = new List<GridCoord>();
            bool gagOrderConverted = false;

            GlyphId[] grid = new GlyphId[PressConstants.CellCount];
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                bool copyPrev = heldColumns[col]
                    && request.PreviousGrid != null
                    && request.PreviousGrid.Length == PressConstants.CellCount;
                bool thimbleCol = request.BrassThimbleColumns != null
                    && col < request.BrassThimbleColumns.Length
                    && request.BrassThimbleColumns[col];
                float colRedactedBonus = netRedactedBonus
                    + (outerTax && (col == 0 || col == PressConstants.Cols - 1) ? 2.0f : 0f);

                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int idx = col * PressConstants.Rows + row;
                    if (copyPrev)
                    {
                        GlyphId heldGlyph = request.PreviousGrid[idx];
                        if (gagOrder && heldGlyph == GlyphId.Manicule)
                        {
                            grid[idx] = GlyphId.RedactedBar;
                            gagOrderConverted = true;
                        }
                        else
                        {
                            grid[idx] = heldGlyph;
                        }
                    }
                    else if (thimbleCol
                        && request.PreviousGrid != null
                        && request.PreviousGrid.Length == PressConstants.CellCount
                        && IsDaggerFamily(request.PreviousGrid[idx]))
                    {
                        grid[idx] = request.PreviousGrid[idx];
                        autoLockedMask[idx] = true;
                        autoHeldDaggerCells.Add(new GridCoord(col, row));
                    }
                    else
                    {
                        int colShaves = (request.ColumnShaveStacks != null && col < request.ColumnShaveStacks.Length)
                            ? request.ColumnShaveStacks[col]
                            : 0;
                        grid[idx] = PickWeightedGlyph(request.Rng, colRedactedBonus, colShaves);
                    }
                }
            }

            int pityBonus = ComputePityBonus(request.ConsecutiveMisses) + Math.Max(0, request.WidowPendingPityBonus);
            int decreePressureDelta = (martialSeal ? 1 : 0) - (leadRation ? heldCount : 0);
            int kerosenePressure = request.KeroseneArmed ? 2 : 0;
            int pressureApplied = Math.Max(
                0,
                Math.Max(0, request.Pressure)
                + pityBonus
                + diePressureBonus
                + adjPressureBonus
                + slugPressureBonus
                + kerosenePressure
                + decreePressureDelta);

            GlyphId? pressureTarget = null;
            bool[] forcedCells = new bool[PressConstants.CellCount];

            if (pressureApplied > 0)
            {
                GlyphId target = PickWeightedGlyph(request.Rng, netRedactedBonus);
                pressureTarget = target;
                ApplyPressure(grid, forcedCells, pressureApplied, target, request.Rng, heldColumns, autoLockedMask);
            }

            int blackoutThreshold = request.BloodNibThresholdRaiseAvailable
                ? PressConstants.BloodNibBlackoutThreshold
                : PressConstants.BlackoutThreshold;

            DrumCellTemperKind[] visibleTempers = BuildVisibleTemperMap(request.TemperedSlots, drumStopOffsets);

            ScoredSheet scored = ScoreGrid(
                grid,
                bloodInkMult,
                editionMult,
                request.FunctionalFingersRemaining,
                activeEffects,
                visibleDieIds,
                request.ActiveDecree,
                heldCount,
                request.BloodNibActive,
                blackoutThreshold,
                request.ColumnBlessings,
                request.BurnisherArmed,
                request.LeadRationCycleMultActive,
                request.SeveredDigitCount,
                request.ProstheticDigitCount,
                request.IsBloodInkOverdrive,
                request.BlackoutCondenserAvailable,
                hasSeditiousAmp,
                hasCensorsMole,
                visibleTempers);

            bool bloodNibThresholdConsumed = request.BloodNibThresholdRaiseAvailable
                && scored.RedactedCount >= PressConstants.BlackoutThreshold
                && scored.RedactedCount < PressConstants.BloodNibBlackoutThreshold;

            bool bypassed = scored.TriggeredBlackout && request.BlackoutBypassArmed;
            bool wipe = scored.TriggeredBlackout && !bypassed;
            int impressionsEarned = wipe ? 0 : Math.Max(0, scored.RawImpressions);
            int impressionsBurned = wipe ? Math.Max(0, request.UnbankedImpressions) + scored.RawImpressions : 0;
            int bypassPulls = Math.Max(0, request.BonusPullsOnBypass);
            if (request.ActiveDecree != null && request.ActiveDecree.Id == CensorDecreeId.OverheatedInkRail)
            {
                bypassPulls = Math.Min(bypassPulls, 1);
            }
            int bonusPullsGranted = bypassed ? bypassPulls : 0;

            bool hadHit = !wipe && scored.PatternHits.Count > 0;
            int nextMisses = hadHit ? 0 : request.ConsecutiveMisses + 1;
            int nextHits = hadHit ? request.ConsecutiveHits + 1 : 0;

            bool widowTriggered = hasWidow && !wipe && scored.PatternHits.Count == 0;
            int gildedStamps = wipe ? 0 : scored.GildedFoilStampsMinted;
            int bonusStampsEarned = (widowTriggered ? 1 : 0) + (scored.BlackoutCondenserTriggered ? 1 : 0) + gildedStamps;

            bool row2Activity = false;
            if (hasProofreader)
            {
                for (int col = 0; col < PressConstants.Cols; col++)
                {
                    if (forcedCells[col * PressConstants.Rows + 1])
                    {
                        row2Activity = true;
                        break;
                    }
                }
                if (!row2Activity && !wipe)
                {
                    for (int h = 0; h < scored.PatternHits.Count; h++)
                    {
                        IReadOnlyList<GridCoord> cells = scored.PatternHits[h].Cells;
                        for (int c = 0; c < cells.Count; c++)
                        {
                            if (cells[c].Row == 1)
                            {
                                row2Activity = true;
                                break;
                            }
                        }
                        if (row2Activity)
                        {
                            break;
                        }
                    }
                }
            }
            bool proofreaderTriggered = proofreaderMountedRow2 || row2Activity;

            string activeSlugSpeech = string.Empty;
            if (scored.MoleConvertedCount > 0 && hasCensorsMole)
            {
                activeSlugSpeech = CampaignCatalog.PickTickerLine(LivingSlugId.CensorsMole, request.Rng);
            }
            else if (scored.SeditiousAmpTriggered && hasSeditiousAmp)
            {
                activeSlugSpeech = CampaignCatalog.PickTickerLine(LivingSlugId.SeditiousAmpersand, request.Rng);
            }
            else if (widowTriggered)
            {
                activeSlugSpeech = CampaignCatalog.PickTickerLine(LivingSlugId.LinotypeWidow, request.Rng);
            }
            else if (proofreaderTriggered)
            {
                activeSlugSpeech = CampaignCatalog.PickTickerLine(LivingSlugId.Proofreader, request.Rng);
            }
            else if (hasBlankLead && request.GraftedDies != null && request.GraftedDies.Length > 0)
            {
                activeSlugSpeech = CampaignCatalog.PickTickerLine(
                    LivingSlugId.BlankLead,
                    request.Rng,
                    request.BreakerExpectedSequence);
            }

            List<PatternId> nearMissPatterns = DetectNearMissPatterns(grid);
            bool isCol5NearMiss = nearMissPatterns.Count > 0;

            int finalComboTier = wipe ? 0 : scored.ComboTier;
            int finalCellsScored = wipe ? 0 : scored.TotalCellsScored;

            return new PullResult(
                request.PullIndex,
                request.Rng.SeedStep,
                grid,
                heldColumns,
                forcedCells,
                pressureApplied,
                pityBonus,
                pressureTarget,
                scored.PatternHits,
                nearMissPatterns.AsReadOnly(),
                isCol5NearMiss,
                scored.RedactedCount,
                scored.RedactedWarning,
                scored.TriggeredBlackout,
                bypassed,
                scored.RawImpressions,
                impressionsEarned,
                impressionsBurned,
                bonusPullsGranted,
                false,
                clampJam,
                bloodInkMult,
                scored.EffectiveEditionMult,
                nextMisses,
                nextHits,
                drumStopOffsets,
                visibleDieIds,
                adjPairCount,
                adjPressureBonus,
                adjJamReduction,
                diePressureBonus,
                scored.FlatDieBonusImpressions,
                scored.HalftoneTriggered,
                scored.DoubleStrikeTriggered,
                scored.BloodNibBonusImpressions,
                scored.RedactedConvertedCount,
                bloodNibThresholdConsumed,
                jamShieldAbsorbed,
                gagOrderConverted,
                autoHeldDaggerCells.AsReadOnly(),
                finalComboTier,
                finalCellsScored,
                activeSlugSpeech,
                scored.BurnisherRetriggered,
                scored.MoleConvertedCount,
                scored.SeditiousAmpTriggered,
                widowTriggered,
                scored.BlackoutCondenserTriggered,
                bonusStampsEarned,
                proofreaderTriggered,
                wipe ? 0 : scored.WetProofBonusImpressions,
                gildedStamps,
                wipe ? 0 : scored.AcidEtchTriggeredCount,
                wipe ? Array.Empty<GridCoord>() : scored.CorrodedTemperSlots);
        }

        public static ScoredSheet ScoreGrid(
            GlyphId[] grid,
            float bloodInkMult = 1.0f,
            float editionMult = 1.0f,
            int functionalFingersRemaining = PressConstants.TotalDigits,
            IReadOnlyList<TypeDieEffectKind> activeDieEffects = null,
            string[] visibleDieIds = null,
            CensorDecreeDef activeDecree = null,
            int heldColumnCount = 0,
            bool bloodNibActive = false,
            int blackoutThreshold = PressConstants.BlackoutThreshold,
            IReadOnlyList<ColumnBlessingKind> columnBlessings = null,
            bool burnisherArmed = false,
            bool leadRationCycleMultActive = false,
            int severedDigitCount = 0,
            int prostheticDigitCount = 0,
            bool isBloodInkOverdrive = false,
            bool blackoutCondenserAvailable = false,
            bool seditiousAmpActive = false,
            bool censorsMoleActive = false,
            DrumCellTemperKind[] visibleTempers = null)
        {
            if (grid == null || grid.Length != PressConstants.CellCount)
            {
                throw new ArgumentException("Grid must contain exactly 15 cells.", nameof(grid));
            }

            float safeBloodInk = bloodInkMult > 0f ? bloodInkMult : 1.0f;
            float baseEdition = editionMult > 0f ? editionMult : 1.0f;

            int leadTypeCaseCount = CountEffect(activeDieEffects, TypeDieEffectKind.LeadTypeCase);
            int halftoneCount = CountEffect(activeDieEffects, TypeDieEffectKind.HalftoneScreen);
            bool doubleStrikeRoller = CountEffect(activeDieEffects, TypeDieEffectKind.DoubleStrikeRoller) > 0;
            int censorsRazorCount = CountEffect(activeDieEffects, TypeDieEffectKind.CensorsRazor);
            bool undergroundPamphlet = CountEffect(activeDieEffects, TypeDieEffectKind.UndergroundPamphlet) > 0;
            bool smugglersChase = CountEffect(activeDieEffects, TypeDieEffectKind.SmugglersChase) > 0;
            int gildedMastheadCount = CountEffect(activeDieEffects, TypeDieEffectKind.GildedMastheadBlock);
            int carbonPaperCount = CountEffect(activeDieEffects, TypeDieEffectKind.CarbonPaperMatrix);
            int proofreadersLoupeCount = CountEffect(activeDieEffects, TypeDieEffectKind.ProofreadersLoupe);
            int hotLeadMoldCount = CountEffect(activeDieEffects, TypeDieEffectKind.HotLeadMold);
            int boneSawGaugeCount = CountEffect(activeDieEffects, TypeDieEffectKind.BoneSawGauge);
            int crimsonFountainCount = CountEffect(activeDieEffects, TypeDieEffectKind.CrimsonFountain);
            int blackoutCondenserCount = CountEffect(activeDieEffects, TypeDieEffectKind.BlackoutCondenser);
            bool redactorsPrism = CountEffect(activeDieEffects, TypeDieEffectKind.RedactorsPrism) > 0;
            int seditionistsQuoinCount = CountEffect(activeDieEffects, TypeDieEffectKind.SeditionistsQuoin);

            int redactedCount = 0;
            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i] == GlyphId.RedactedBar)
                {
                    redactedCount += 1;
                }
            }

            int safeThreshold = blackoutThreshold > 0 ? blackoutThreshold : PressConstants.BlackoutThreshold;
            bool warning = redactedCount > 0 && redactedCount < safeThreshold;
            bool blackout = redactedCount >= safeThreshold;

            bool outerTaxActive = activeDecree != null
                && activeDecree.Id == CensorDecreeId.OuterDrumCensorshipTax;
            bool leadRationUnclamped = activeDecree != null
                && activeDecree.Id == CensorDecreeId.LeadRationingUnclampedMult
                && heldColumnCount == 0;
            bool overheatedRail = activeDecree != null
                && activeDecree.Id == CensorDecreeId.OverheatedInkRail;
            bool blackoutQuotaTax = activeDecree != null
                && activeDecree.Id == CensorDecreeId.BlackoutQuotaTax;

            List<PatternDef> sortedPatterns = new List<PatternDef>(StarterCatalog.Patterns);
            sortedPatterns.Sort((a, b) => a.CascadeOrder.CompareTo(b.CascadeOrder));

            List<PendingHit> pendingHits = new List<PendingHit>();
            for (int p = 0; p < sortedPatterns.Count; p++)
            {
                PatternDef pattern = sortedPatterns[p];
                for (int s = 0; s < pattern.Shapes.Count; s++)
                {
                    IReadOnlyList<GridCoord> shape = pattern.Shapes[s];
                    if (!TryResolveShapeGlyph(
                        grid,
                        shape,
                        undergroundPamphlet,
                        out GlyphId target,
                        out bool isDaggerPair,
                        redactorsPrism))
                    {
                        continue;
                    }
                    if (!ShapeMatches(grid, shape, target, isDaggerPair, undergroundPamphlet, redactorsPrism))
                    {
                        continue;
                    }

                    int baseValue = ComputeGlyphBaseValue(target, isDaggerPair, functionalFingersRemaining);
                    if (leadTypeCaseCount > 0
                        && (target == GlyphId.SectionMark || target == GlyphId.Ampersand))
                    {
                        baseValue += 2 * leadTypeCaseCount;
                    }
                    if (carbonPaperCount > 0
                        && (target == GlyphId.WireBolt || target == GlyphId.Sunburst || target == GlyphId.Asterism))
                    {
                        baseValue += 3 * carbonPaperCount;
                    }

                    if (columnBlessings != null)
                    {
                        for (int c = 0; c < shape.Count; c++)
                        {
                            int col = shape[c].Col;
                            if (col >= 0 && col < columnBlessings.Count && columnBlessings[col] == ColumnBlessingKind.BaseValuePlusOne)
                            {
                                baseValue += 1;
                            }
                        }
                    }

                    // Visible-slot die bonus: each landed grafted die inside this scoring pattern adds +2 base value.
                    if (visibleDieIds != null && visibleDieIds.Length == PressConstants.CellCount)
                    {
                        for (int c = 0; c < shape.Count; c++)
                        {
                            if (!string.IsNullOrEmpty(visibleDieIds[shape[c].FlatIndex]))
                            {
                                baseValue += 2;
                            }
                        }
                    }

                    GlyphId reportedGlyph = isDaggerPair ? GlyphId.DoubleDagger : target;
                    pendingHits.Add(new PendingHit
                    {
                        Pattern = pattern,
                        ReportedGlyph = reportedGlyph,
                        Cells = shape,
                        BaseValue = baseValue
                    });
                }
            }

            float safeEdition = baseEdition;
            if (censorsRazorCount > 0 && redactedCount > 0 && redactedCount < PressConstants.BlackoutThreshold)
            {
                safeEdition += 0.50f * redactedCount * censorsRazorCount;
            }
            if (proofreadersLoupeCount > 0 && heldColumnCount > 0 && pendingHits.Count > 0)
            {
                safeEdition += Math.Min(3, heldColumnCount) * 0.20f * proofreadersLoupeCount;
            }
            if (boneSawGaugeCount > 0 && severedDigitCount > 0)
            {
                safeEdition += Math.Min(5, severedDigitCount) * 0.12f * boneSawGaugeCount;
            }
            if (seditionistsQuoinCount > 0 && heldColumnCount == 0)
            {
                safeEdition += 0.35f * seditionistsQuoinCount;
            }

            bool halftoneTriggered = halftoneCount > 0 && pendingHits.Count >= 3;
            float globalPatternFactor = 1.0f;
            if (leadRationUnclamped)
            {
                globalPatternFactor *= 1.5f;
            }
            if (halftoneTriggered)
            {
                globalPatternFactor *= 1.5f;
            }
            if (leadRationCycleMultActive)
            {
                globalPatternFactor *= 1.25f;
            }

            bool seditiousAmpTriggered = false;
            int wetProofBonus = 0;
            int gildedFoilStamps = 0;
            int acidEtchTriggers = 0;
            HashSet<GridCoord> corrodedSet = new HashSet<GridCoord>();
            HashSet<GridCoord> gildedUsedSet = new HashSet<GridCoord>();
            bool hasTempers = visibleTempers != null && visibleTempers.Length == PressConstants.CellCount;

            List<PatternHit> rawHits = new List<PatternHit>(pendingHits.Count);
            for (int i = 0; i < pendingHits.Count; i++)
            {
                PendingHit ph = pendingHits[i];
                float effPatternMult = ph.Pattern.Multiplier * globalPatternFactor;
                double rawScore = ph.BaseValue * effPatternMult * safeBloodInk * safeEdition;
                if (outerTaxActive && AreAllCellsInnerColumns(ph.Cells))
                {
                    rawScore *= 1.20;
                }
                if (blackoutQuotaTax && ph.Pattern.CellCount >= 4)
                {
                    rawScore *= 1.25;
                }
                if (gildedMastheadCount > 0 && ph.Pattern.CellCount >= 5)
                {
                    rawScore *= Math.Pow(1.35, gildedMastheadCount);
                }
                if (seditiousAmpActive && PatternContainsAmpersand(grid, ph.ReportedGlyph, ph.Cells))
                {
                    rawScore *= 1.75;
                    seditiousAmpTriggered = true;
                }
                if (hasTempers && !blackout)
                {
                    bool hitAcid = false;
                    for (int c = 0; c < ph.Cells.Count; c++)
                    {
                        GridCoord gc = ph.Cells[c];
                        DrumCellTemperKind t = visibleTempers[gc.FlatIndex];
                        if (t == DrumCellTemperKind.AcidEtch)
                        {
                            hitAcid = true;
                            corrodedSet.Add(gc);
                        }
                        else if (t == DrumCellTemperKind.GildedFoil && ph.Pattern.CellCount >= 4 && gildedUsedSet.Add(gc))
                        {
                            gildedFoilStamps += 1;
                            corrodedSet.Add(gc);
                        }
                        if (gc.Row > 0)
                        {
                            int aboveIdx = gc.Col * PressConstants.Rows + (gc.Row - 1);
                            if (visibleTempers[aboveIdx] == DrumCellTemperKind.WetProof)
                            {
                                int aboveVal = StarterCatalog.GetGlyph(grid[aboveIdx]).BaseValue;
                                wetProofBonus += Math.Max(2, (int)Math.Ceiling(aboveVal * 0.5f));
                            }
                        }
                    }
                    if (hitAcid)
                    {
                        rawScore *= PressConstants.AcidEtchPatternMultiplier;
                        acidEtchTriggers += 1;
                    }
                }
                int score = (int)Math.Round(rawScore, MidpointRounding.AwayFromZero);
                if (score < 0)
                {
                    score = 0;
                }

                rawHits.Add(new PatternHit(
                    ph.Pattern.Id,
                    ph.Pattern.Key,
                    ph.Pattern.Name,
                    ph.ReportedGlyph,
                    ph.Cells,
                    ph.BaseValue,
                    effPatternMult,
                    safeBloodInk,
                    safeEdition,
                    score,
                    0));
            }

            // Sort ascending by cascade order, then score, then pattern id for rising-pitch chimes.
            rawHits.Sort((a, b) =>
            {
                int orderCmp = StarterCatalog.GetPattern(a.PatternId).CascadeOrder
                    .CompareTo(StarterCatalog.GetPattern(b.PatternId).CascadeOrder);
                if (orderCmp != 0)
                {
                    return orderCmp;
                }
                int scoreCmp = a.Score.CompareTo(b.Score);
                if (scoreCmp != 0)
                {
                    return scoreCmp;
                }
                return ((int)a.PatternId).CompareTo((int)b.PatternId);
            });

            List<PatternHit> indexedHits = new List<PatternHit>(rawHits.Count + 2);
            int totalRaw = 0;
            for (int i = 0; i < rawHits.Count; i++)
            {
                PatternHit h = rawHits[i];
                indexedHits.Add(new PatternHit(
                    h.PatternId,
                    h.PatternKey,
                    h.PatternName,
                    h.GlyphId,
                    h.Cells,
                    h.GlyphBaseValue,
                    h.PatternMult,
                    h.BloodInkMult,
                    h.EditionMult,
                    h.Score,
                    i));
                totalRaw += h.Score;
            }

            bool doubleStrikeTriggered = doubleStrikeRoller && indexedHits.Count > 0;
            if (doubleStrikeTriggered)
            {
                PatternHit last = indexedHits[indexedHits.Count - 1];
                indexedHits.Add(new PatternHit(
                    last.PatternId,
                    last.PatternKey,
                    last.PatternName,
                    last.GlyphId,
                    last.Cells,
                    last.GlyphBaseValue,
                    last.PatternMult,
                    last.BloodInkMult,
                    last.EditionMult,
                    last.Score,
                    indexedHits.Count));
                totalRaw += last.Score;
            }

            bool burnisherRetriggered = false;
            if (burnisherArmed && rawHits.Count > 0)
            {
                PatternHit bestLine = null;
                for (int i = 0; i < rawHits.Count; i++)
                {
                    if (!IsHorizontalOrDiagonalPattern(rawHits[i].PatternId))
                    {
                        continue;
                    }
                    if (bestLine == null || rawHits[i].Score > bestLine.Score)
                    {
                        bestLine = rawHits[i];
                    }
                }
                if (bestLine != null)
                {
                    burnisherRetriggered = true;
                    indexedHits.Add(new PatternHit(
                        bestLine.PatternId,
                        bestLine.PatternKey,
                        bestLine.PatternName,
                        bestLine.GlyphId,
                        bestLine.Cells,
                        bestLine.GlyphBaseValue,
                        bestLine.PatternMult,
                        bestLine.BloodInkMult,
                        bestLine.EditionMult,
                        bestLine.Score,
                        indexedHits.Count));
                    totalRaw += bestLine.Score;
                }
            }

            int flatDieBonus = 0;
            int bloodNibBonus = 0;
            int redactedConverted = 0;
            int moleConverted = 0;
            bool blackoutCondenserTriggered = false;

            if (!blackout)
            {
                if (smugglersChase && indexedHits.Count > 0 && redactedCount == 0)
                {
                    flatDieBonus += 10;
                }
                if (overheatedRail && indexedHits.Count > 0 && redactedCount == 0)
                {
                    flatDieBonus += 10;
                }
                if (hotLeadMoldCount > 0 && indexedHits.Count > 0 && prostheticDigitCount > 0)
                {
                    flatDieBonus += 15 * hotLeadMoldCount;
                }
                if (crimsonFountainCount > 0 && isBloodInkOverdrive)
                {
                    flatDieBonus += 10 * crimsonFountainCount;
                }
                if (blackoutCondenserCount > 0 && blackoutCondenserAvailable && redactedCount == 2)
                {
                    flatDieBonus += 25;
                    blackoutCondenserTriggered = true;
                }
                if (bloodNibActive && redactedCount > 0)
                {
                    redactedConverted = redactedCount;
                    bloodNibBonus = redactedCount * PressConstants.BloodNibRedactedFlatBonus;
                }
                if (censorsMoleActive && redactedCount > 0)
                {
                    moleConverted = Math.Min(2, redactedCount);
                    flatDieBonus += moleConverted * 18;
                }
                totalRaw += flatDieBonus + bloodNibBonus + wetProofBonus;
            }

            int comboTier = ComputeComboTier(indexedHits, blackout);
            int totalCellsScored = CountDistinctCellsScored(indexedHits);
            List<GridCoord> corrodedList = corrodedSet.Count > 0 ? new List<GridCoord>(corrodedSet) : null;

            return new ScoredSheet(
                indexedHits.AsReadOnly(),
                totalRaw,
                redactedCount,
                warning,
                blackout,
                flatDieBonus,
                halftoneTriggered,
                doubleStrikeTriggered,
                bloodNibBonus,
                redactedConverted,
                safeEdition,
                comboTier,
                totalCellsScored,
                burnisherRetriggered,
                moleConverted,
                seditiousAmpTriggered,
                blackoutCondenserTriggered,
                wetProofBonus,
                gildedFoilStamps,
                acidEtchTriggers,
                corrodedList != null ? corrodedList.AsReadOnly() : (IReadOnlyList<GridCoord>)Array.Empty<GridCoord>());
        }

        /// <summary>
        /// Returns true if any pattern touching Column 5 has at least 65% of its shape
        /// already matched in Columns 1-4 and misses at most 1 cell in Column 5.
        /// </summary>
        public static bool IsCol5NearMiss(GlyphId[] grid)
        {
            return DetectNearMissPatterns(grid).Count > 0;
        }

        public static List<PatternId> DetectNearMissPatterns(GlyphId[] grid)
        {
            List<PatternId> near = new List<PatternId>();
            if (grid == null || grid.Length != PressConstants.CellCount)
            {
                return near;
            }

            HashSet<PatternId> seen = new HashSet<PatternId>();
            IReadOnlyList<PatternDef> patterns = StarterCatalog.Patterns;
            for (int p = 0; p < patterns.Count; p++)
            {
                PatternDef pattern = patterns[p];
                for (int s = 0; s < pattern.Shapes.Count; s++)
                {
                    IReadOnlyList<GridCoord> shape = pattern.Shapes[s];
                    List<GridCoord> col5Cells = new List<GridCoord>();
                    List<GridCoord> earlierCells = new List<GridCoord>();

                    for (int c = 0; c < shape.Count; c++)
                    {
                        GridCoord coord = shape[c];
                        if (coord.Col == PressConstants.Cols - 1)
                        {
                            col5Cells.Add(coord);
                        }
                        else
                        {
                            earlierCells.Add(coord);
                        }
                    }

                    if (col5Cells.Count == 0 || earlierCells.Count == 0)
                    {
                        continue;
                    }

                    float earlierRatio = (float)earlierCells.Count / shape.Count;
                    if (earlierRatio < PressConstants.Col5NearMissSlowRollThreshold)
                    {
                        continue;
                    }

                    if (!TryResolveShapeGlyph(grid, earlierCells, false, out GlyphId target, out bool isDaggerPair))
                    {
                        continue;
                    }

                    bool pairAllowed = isDaggerPair || IsDaggerFamily(target);
                    if (!ShapeMatches(grid, earlierCells, target, pairAllowed, false))
                    {
                        continue;
                    }

                    int missingOnCol5 = 0;
                    for (int c = 0; c < col5Cells.Count; c++)
                    {
                        GlyphId cell = grid[col5Cells[c].FlatIndex];
                        if (!CellCountsAs(cell, target, pairAllowed, false))
                        {
                            missingOnCol5 += 1;
                        }
                    }

                    if (missingOnCol5 <= 1 && seen.Add(pattern.Id))
                    {
                        near.Add(pattern.Id);
                    }
                }
            }

            return near;
        }

        private static List<TypeDieEffectKind> ExtractActiveEffects(
            IReadOnlyList<GraftedDieSlot> graftedDies,
            IReadOnlyList<LivingSlugInstance> activeSlugs = null)
        {
            if (graftedDies == null || graftedDies.Count == 0)
            {
                return new List<TypeDieEffectKind>(0);
            }
            List<TypeDieEffectKind> list = new List<TypeDieEffectKind>(graftedDies.Count * 2 + 1);
            TypeDieEffectKind? firstEffect = null;
            for (int i = 0; i < graftedDies.Count; i++)
            {
                GraftedDieSlot slot = graftedDies[i];
                if (slot != null)
                {
                    if (!firstEffect.HasValue)
                    {
                        firstEffect = slot.EffectKind;
                    }
                    list.Add(slot.EffectKind);
                    if (slot.SecondaryEffectKind.HasValue)
                    {
                        list.Add(slot.SecondaryEffectKind.Value);
                    }
                }
            }
            if (firstEffect.HasValue && HasSlug(activeSlugs, LivingSlugId.BlankLead, out _))
            {
                list.Add(firstEffect.Value);
            }
            return list;
        }

        private static bool HasSlug(
            IReadOnlyList<LivingSlugInstance> activeSlugs,
            LivingSlugId target,
            out LivingSlugInstance found)
        {
            found = null;
            if (activeSlugs == null)
            {
                return false;
            }
            for (int i = 0; i < activeSlugs.Count; i++)
            {
                LivingSlugInstance inst = activeSlugs[i];
                if (inst != null && inst.Id == target)
                {
                    found = inst;
                    return true;
                }
            }
            return false;
        }

        private static bool PatternContainsAmpersand(GlyphId[] grid, GlyphId reportedGlyph, IReadOnlyList<GridCoord> cells)
        {
            if (reportedGlyph == GlyphId.Ampersand)
            {
                return true;
            }
            for (int i = 0; i < cells.Count; i++)
            {
                if (grid[cells[i].FlatIndex] == GlyphId.Ampersand)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsHorizontalOrDiagonalPattern(PatternId patternId)
        {
            return patternId == PatternId.Row3
                || patternId == PatternId.Row4
                || patternId == PatternId.Row5
                || patternId == PatternId.Diag3
                || patternId == PatternId.Zig5
                || patternId == PatternId.X5;
        }

        private static int ComputeComboTier(IReadOnlyList<PatternHit> hits, bool blackout)
        {
            if (blackout || hits == null || hits.Count == 0)
            {
                return 0;
            }
            int count = hits.Count;
            if (count >= 8)
            {
                return 4;
            }
            for (int i = 0; i < count; i++)
            {
                PatternId id = hits[i].PatternId;
                if (id == PatternId.Frame10 || id == PatternId.Masthead15)
                {
                    return 4;
                }
            }
            if (count >= 5)
            {
                return 3;
            }
            if (count >= 3)
            {
                return 2;
            }
            return 1;
        }

        private static int CountDistinctCellsScored(IReadOnlyList<PatternHit> hits)
        {
            if (hits == null || hits.Count == 0)
            {
                return 0;
            }
            bool[] seen = new bool[PressConstants.CellCount];
            int count = 0;
            for (int i = 0; i < hits.Count; i++)
            {
                IReadOnlyList<GridCoord> cells = hits[i].Cells;
                for (int c = 0; c < cells.Count; c++)
                {
                    int flat = cells[c].FlatIndex;
                    if (flat >= 0 && flat < seen.Length && !seen[flat])
                    {
                        seen[flat] = true;
                        count += 1;
                    }
                }
            }
            return count;
        }

        private static int CountEffect(IReadOnlyList<TypeDieEffectKind> effects, TypeDieEffectKind target)
        {
            if (effects == null || effects.Count == 0)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] == target)
                {
                    count += 1;
                }
            }
            return count;
        }

        private static int ComputeDiePressureBonus(
            IReadOnlyList<TypeDieEffectKind> effects,
            int effectivePullIndex,
            int severedDigitCount,
            int clampsOwned = PressConstants.MinClamps,
            int heldCount = 0,
            bool isBloodInkOverdrive = false)
        {
            if (effects == null || effects.Count == 0)
            {
                return 0;
            }
            int bonus = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                switch (effects[i])
                {
                    case TypeDieEffectKind.BrassCaliper:
                        if (effectivePullIndex == 1)
                        {
                            bonus += 2;
                        }
                        break;
                    case TypeDieEffectKind.SteamRegulator:
                        if (effectivePullIndex > 0 && (effectivePullIndex % 3) == 0)
                        {
                            bonus += 4;
                        }
                        break;
                    case TypeDieEffectKind.BoilerGovernor:
                        bonus += 1;
                        break;
                    case TypeDieEffectKind.IronKnuckleBlock:
                        if (severedDigitCount >= 2)
                        {
                            bonus += severedDigitCount / 2;
                        }
                        break;
                    case TypeDieEffectKind.HeavyFlywheel:
                        if (effectivePullIndex >= 2 && effectivePullIndex <= 4)
                        {
                            bonus += 1;
                        }
                        break;
                    case TypeDieEffectKind.PneumaticAccumulator:
                        bonus += Math.Min(3, Math.Max(0, clampsOwned - heldCount));
                        break;
                    case TypeDieEffectKind.RotaryCamshaft:
                        if (effectivePullIndex > 0 && (effectivePullIndex % 2) == 0)
                        {
                            bonus += 2;
                        }
                        break;
                    case TypeDieEffectKind.CrimsonFountain:
                        if (isBloodInkOverdrive)
                        {
                            bonus += 1;
                        }
                        break;
                }
            }
            return bonus;
        }

        private static bool AreAllCellsInnerColumns(IReadOnlyList<GridCoord> cells)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                int col = cells[i].Col;
                if (col < 1 || col > PressConstants.Cols - 2)
                {
                    return false;
                }
            }
            return true;
        }

        private static void ApplyPressure(
            GlyphId[] grid,
            bool[] forcedCells,
            int pressure,
            GlyphId target,
            SeededRng rng,
            bool[] heldColumns,
            bool[] autoLockedMask)
        {
            List<int> openIndices = new List<int>(PressConstants.CellCount);
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                if (heldColumns[col])
                {
                    continue;
                }
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int idx = col * PressConstants.Rows + row;
                    if (autoLockedMask != null && autoLockedMask[idx])
                    {
                        continue;
                    }
                    openIndices.Add(idx);
                }
            }

            int maxForce = Math.Max(0, openIndices.Count - 3);
            int stamps = Math.Min(maxForce, pressure);
            if (stamps <= 0)
            {
                return;
            }

            rng.Shuffle(openIndices);
            for (int i = 0; i < stamps; i++)
            {
                int idx = openIndices[i];
                grid[idx] = target;
                forcedCells[idx] = true;
            }
        }

        private static int ComputeGlyphBaseValue(GlyphId target, bool isDaggerPair, int fingersRemaining)
        {
            GlyphDef def = StarterCatalog.GetGlyph(target);
            if (isDaggerPair)
            {
                GlyphDef ddag = StarterCatalog.GetGlyph(GlyphId.DoubleDagger);
                return (int)Math.Round(
                    ((def.BaseValue + ddag.BaseValue) / 2.0) * PressConstants.DaggerPairMultiplier,
                    MidpointRounding.AwayFromZero);
            }

            if (target == GlyphId.Manicule)
            {
                float strength = fingersRemaining / (float)PressConstants.TotalDigits;
                if (strength < 0.2f)
                {
                    strength = 0.2f;
                }
                if (strength > 1.0f)
                {
                    strength = 1.0f;
                }
                return Math.Max(2, (int)Math.Round(def.BaseValue * strength, MidpointRounding.AwayFromZero));
            }

            return def.BaseValue;
        }

        private static bool IsDaggerFamily(GlyphId id)
        {
            return id == GlyphId.Dagger || id == GlyphId.DoubleDagger;
        }

        private static bool IsWireSunFamily(GlyphId id)
        {
            return id == GlyphId.WireBolt || id == GlyphId.Sunburst;
        }

        private static bool CellCountsAs(
            GlyphId cell,
            GlyphId target,
            bool pairMode,
            bool redactedWildForDaggers,
            bool redactedWildForWireSun = false)
        {
            if (cell == target)
            {
                return true;
            }
            if (cell == GlyphId.Manicule && target != GlyphId.RedactedBar)
            {
                return true;
            }
            if (redactedWildForDaggers && cell == GlyphId.RedactedBar && IsDaggerFamily(target))
            {
                return true;
            }
            if (redactedWildForWireSun && cell == GlyphId.RedactedBar && IsWireSunFamily(target))
            {
                return true;
            }
            if (pairMode && IsDaggerFamily(cell) && IsDaggerFamily(target))
            {
                return true;
            }
            return false;
        }

        private static bool TryResolveShapeGlyph(
            GlyphId[] grid,
            IReadOnlyList<GridCoord> shape,
            bool redactedWildForDaggers,
            out GlyphId target,
            out bool isDaggerPair,
            bool redactedWildForWireSun = false)
        {
            target = GlyphId.Fleuron;
            isDaggerPair = false;

            bool hasManicule = false;
            bool hasRedacted = false;
            bool hasConcrete = false;
            bool hasDag = false;
            bool hasDdag = false;
            bool allConcreteDaggers = true;
            bool allConcreteWireSun = true;
            GlyphId firstConcrete = GlyphId.Fleuron;
            bool allConcreteSame = true;

            for (int i = 0; i < shape.Count; i++)
            {
                GlyphId id = grid[shape[i].FlatIndex];
                if (id == GlyphId.RedactedBar)
                {
                    if (!redactedWildForDaggers && !redactedWildForWireSun)
                    {
                        return false;
                    }
                    hasRedacted = true;
                    continue;
                }
                if (id == GlyphId.Manicule)
                {
                    hasManicule = true;
                    continue;
                }

                if (!hasConcrete)
                {
                    hasConcrete = true;
                    firstConcrete = id;
                }
                else if (id != firstConcrete)
                {
                    allConcreteSame = false;
                }

                if (id == GlyphId.Dagger)
                {
                    hasDag = true;
                }
                else if (id == GlyphId.DoubleDagger)
                {
                    hasDdag = true;
                }
                else
                {
                    allConcreteDaggers = false;
                }

                if (!IsWireSunFamily(id))
                {
                    allConcreteWireSun = false;
                }
            }

            if (hasRedacted)
            {
                if (!hasConcrete)
                {
                    return false;
                }
                if (redactedWildForDaggers && allConcreteDaggers)
                {
                    if (hasDag && hasDdag)
                    {
                        target = GlyphId.Dagger;
                        isDaggerPair = true;
                        return true;
                    }
                    target = firstConcrete;
                    return true;
                }
                if (redactedWildForWireSun && allConcreteWireSun && allConcreteSame)
                {
                    target = firstConcrete;
                    return true;
                }
                return false;
            }

            if (hasConcrete)
            {
                if (allConcreteDaggers && hasDag && hasDdag)
                {
                    target = GlyphId.Dagger;
                    isDaggerPair = true;
                    return true;
                }
                if (allConcreteSame)
                {
                    target = firstConcrete;
                    return true;
                }
                return false;
            }

            if (hasManicule)
            {
                target = GlyphId.Manicule;
                return true;
            }

            return false;
        }

        private static bool ShapeMatches(
            GlyphId[] grid,
            IReadOnlyList<GridCoord> shape,
            GlyphId target,
            bool pairMode,
            bool redactedWildForDaggers,
            bool redactedWildForWireSun = false)
        {
            for (int i = 0; i < shape.Count; i++)
            {
                if (!CellCountsAs(grid[shape[i].FlatIndex], target, pairMode, redactedWildForDaggers, redactedWildForWireSun))
                {
                    return false;
                }
            }
            return true;
        }

        private static GlyphId[] BuildFallbackJamGrid()
        {
            GlyphId[] cols =
            {
                GlyphId.Fleuron,
                GlyphId.SectionMark,
                GlyphId.Ampersand,
                GlyphId.Dagger,
                GlyphId.DoubleDagger
            };
            GlyphId[] grid = new GlyphId[PressConstants.CellCount];
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    grid[col * PressConstants.Rows + row] = cols[col];
                }
            }
            return grid;
        }
    }
}
