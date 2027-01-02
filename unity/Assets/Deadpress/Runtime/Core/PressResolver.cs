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

        public ScoredSheet(
            IReadOnlyList<PatternHit> patternHits,
            int rawImpressions,
            int redactedCount,
            bool redactedWarning,
            bool triggeredBlackout)
        {
            PatternHits = patternHits ?? Array.Empty<PatternHit>();
            RawImpressions = rawImpressions;
            RedactedCount = redactedCount;
            RedactedWarning = redactedWarning;
            TriggeredBlackout = triggeredBlackout;
        }
    }

    /// <summary>
    /// Stateless 5x3 Linotype Press resolver: weighted cylinder rolls, clamp heat table,
    /// Pressure + Pity Valve forcing, Column 5 near-miss detection, Redacted Bar blackouts,
    /// and overlapping pattern scoring sorted ascending for rising-pitch cascades.
    /// </summary>
    public static class PressResolver
    {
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

        public static ClampJamState GetClampJamState(int clampsOwned, bool[] heldColumns, bool isJammed = false)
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

            bool[] clampedHolds = ClampHeldColumns(heldColumns, clampedOwned);
            int heldCount = CountHeld(clampedHolds);
            float jamChance = StarterCatalog.GetHoldJamChance(heldCount);
            int pct = (int)Math.Round(jamChance * 100f, MidpointRounding.AwayFromZero);
            string desc = "CLAMP " + heldCount + "/" + clampedOwned + " -- +" + pct + "% JAM";
            return new ClampJamState(clampedOwned, heldCount, jamChance, isJammed, desc);
        }

        public static GlyphId PickWeightedGlyph(SeededRng rng, float redactedWeightBonus = 0f)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }
            IReadOnlyList<GlyphDef> glyphs = StarterCatalog.Glyphs;
            GlyphDef picked = rng.PickWeighted(glyphs, def =>
            {
                float bonus = def.Kind == GlyphKind.Hazard ? redactedWeightBonus : 0f;
                float weight = def.BaseWeight + bonus;
                return weight > 0f ? weight : 0f;
            });
            return picked.Id;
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

            bool[] heldColumns = ClampHeldColumns(request.HeldColumns, request.ClampsOwned);
            ClampJamState clampJam = GetClampJamState(request.ClampsOwned, heldColumns, false);
            float extraJam = request.ExtraLeverJamChance > 0f ? request.ExtraLeverJamChance : 0f;
            float totalJamChance = Math.Min(0.985f, clampJam.JamChance + extraJam);

            float bloodInkMult = request.BloodInkMult > 0f ? request.BloodInkMult : 1.0f;
            float editionMult = request.EditionMult > 0f ? request.EditionMult : 1.0f;

            if (!request.SkipJamCheck && totalJamChance > 0f && request.Rng.NextFloat() < totalJamChance)
            {
                GlyphId[] jamGrid = request.PreviousGrid != null && request.PreviousGrid.Length == PressConstants.CellCount
                    ? (GlyphId[])request.PreviousGrid.Clone()
                    : BuildFallbackJamGrid();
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
                    request.ConsecutiveHits);
            }

            GlyphId[] grid = new GlyphId[PressConstants.CellCount];
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                bool copyPrev = heldColumns[col]
                    && request.PreviousGrid != null
                    && request.PreviousGrid.Length == PressConstants.CellCount;

                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    int idx = col * PressConstants.Rows + row;
                    grid[idx] = copyPrev
                        ? request.PreviousGrid[idx]
                        : PickWeightedGlyph(request.Rng, request.RedactedWeightBonus);
                }
            }

            int pityBonus = ComputePityBonus(request.ConsecutiveMisses);
            int pressureApplied = Math.Max(0, request.Pressure) + pityBonus;
            GlyphId? pressureTarget = null;
            bool[] forcedCells = new bool[PressConstants.CellCount];

            if (pressureApplied > 0)
            {
                GlyphId target = PickWeightedGlyph(request.Rng, request.RedactedWeightBonus);
                pressureTarget = target;
                ApplyPressure(grid, forcedCells, pressureApplied, target, request.Rng, heldColumns);
            }

            ScoredSheet scored = ScoreGrid(
                grid,
                bloodInkMult,
                editionMult,
                request.FunctionalFingersRemaining);

            bool bypassed = scored.TriggeredBlackout && request.BlackoutBypassArmed;
            bool wipe = scored.TriggeredBlackout && !bypassed;
            int impressionsEarned = wipe ? 0 : Math.Max(0, scored.RawImpressions);
            int impressionsBurned = wipe ? Math.Max(0, request.UnbankedImpressions) + scored.RawImpressions : 0;
            int bonusPullsGranted = bypassed ? Math.Max(0, request.BonusPullsOnBypass) : 0;

            bool hadHit = !wipe && scored.PatternHits.Count > 0;
            int nextMisses = hadHit ? 0 : request.ConsecutiveMisses + 1;
            int nextHits = hadHit ? request.ConsecutiveHits + 1 : 0;

            List<PatternId> nearMissPatterns = DetectNearMissPatterns(grid);
            bool isCol5NearMiss = nearMissPatterns.Count > 0;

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
                editionMult,
                nextMisses,
                nextHits);
        }

        public static ScoredSheet ScoreGrid(
            GlyphId[] grid,
            float bloodInkMult = 1.0f,
            float editionMult = 1.0f,
            int functionalFingersRemaining = PressConstants.TotalDigits)
        {
            if (grid == null || grid.Length != PressConstants.CellCount)
            {
                throw new ArgumentException("Grid must contain exactly 15 cells.", nameof(grid));
            }

            float safeBloodInk = bloodInkMult > 0f ? bloodInkMult : 1.0f;
            float safeEdition = editionMult > 0f ? editionMult : 1.0f;

            List<PatternDef> sortedPatterns = new List<PatternDef>(StarterCatalog.Patterns);
            sortedPatterns.Sort((a, b) => a.CascadeOrder.CompareTo(b.CascadeOrder));

            List<PatternHit> rawHits = new List<PatternHit>();
            for (int p = 0; p < sortedPatterns.Count; p++)
            {
                PatternDef pattern = sortedPatterns[p];
                for (int s = 0; s < pattern.Shapes.Count; s++)
                {
                    IReadOnlyList<GridCoord> shape = pattern.Shapes[s];
                    if (!TryResolveShapeGlyph(grid, shape, out GlyphId target, out bool isDaggerPair))
                    {
                        continue;
                    }
                    if (!ShapeMatches(grid, shape, target, isDaggerPair))
                    {
                        continue;
                    }

                    int baseValue = ComputeGlyphBaseValue(target, isDaggerPair, functionalFingersRemaining);
                    int score = (int)Math.Round(
                        baseValue * pattern.Multiplier * safeBloodInk * safeEdition,
                        MidpointRounding.AwayFromZero);
                    if (score < 0)
                    {
                        score = 0;
                    }

                    GlyphId reportedGlyph = isDaggerPair ? GlyphId.DoubleDagger : target;
                    rawHits.Add(new PatternHit(
                        pattern.Id,
                        pattern.Key,
                        pattern.Name,
                        reportedGlyph,
                        shape,
                        baseValue,
                        pattern.Multiplier,
                        safeBloodInk,
                        safeEdition,
                        score,
                        0));
                }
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

            List<PatternHit> indexedHits = new List<PatternHit>(rawHits.Count);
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

            int redactedCount = 0;
            for (int i = 0; i < grid.Length; i++)
            {
                if (grid[i] == GlyphId.RedactedBar)
                {
                    redactedCount += 1;
                }
            }

            bool warning = redactedCount > 0 && redactedCount < PressConstants.BlackoutThreshold;
            bool blackout = redactedCount >= PressConstants.BlackoutThreshold;

            return new ScoredSheet(
                indexedHits.AsReadOnly(),
                totalRaw,
                redactedCount,
                warning,
                blackout);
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

                    if (!TryResolveShapeGlyph(grid, earlierCells, out GlyphId target, out bool isDaggerPair))
                    {
                        continue;
                    }

                    bool pairAllowed = isDaggerPair || IsDaggerFamily(target);
                    if (!ShapeMatches(grid, earlierCells, target, pairAllowed))
                    {
                        continue;
                    }

                    int missingOnCol5 = 0;
                    for (int c = 0; c < col5Cells.Count; c++)
                    {
                        GlyphId cell = grid[col5Cells[c].FlatIndex];
                        if (!CellCountsAs(cell, target, pairAllowed))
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

        private static void ApplyPressure(
            GlyphId[] grid,
            bool[] forcedCells,
            int pressure,
            GlyphId target,
            SeededRng rng,
            bool[] heldColumns)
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
                    openIndices.Add(col * PressConstants.Rows + row);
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

        private static bool CellCountsAs(GlyphId cell, GlyphId target, bool pairMode)
        {
            if (cell == target)
            {
                return true;
            }
            if (cell == GlyphId.Manicule && target != GlyphId.RedactedBar)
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
            out GlyphId target,
            out bool isDaggerPair)
        {
            target = GlyphId.Fleuron;
            isDaggerPair = false;

            bool hasManicule = false;
            bool hasConcrete = false;
            bool hasDag = false;
            bool hasDdag = false;
            bool allConcreteDaggers = true;
            GlyphId firstConcrete = GlyphId.Fleuron;
            bool allConcreteSame = true;

            for (int i = 0; i < shape.Count; i++)
            {
                GlyphId id = grid[shape[i].FlatIndex];
                if (id == GlyphId.RedactedBar)
                {
                    return false;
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
            bool pairMode)
        {
            for (int i = 0; i < shape.Count; i++)
            {
                if (!CellCountsAs(grid[shape[i].FlatIndex], target, pairMode))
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
