using System;
using System.Collections.Generic;
using Deadpress.Core;
using NUnit.Framework;

namespace Deadpress.Tests.EditMode
{
    public sealed class PressCoreTests
    {
        private static GlyphId[] MakeFilledGrid(GlyphId fill)
        {
            GlyphId[] grid = new GlyphId[PressConstants.CellCount];
            for (int i = 0; i < grid.Length; i++)
            {
                grid[i] = fill;
            }
            return grid;
        }

        private static void SetCell(GlyphId[] grid, int col, int row, GlyphId glyph)
        {
            grid[col * PressConstants.Rows + row] = glyph;
        }

        private static GlyphId[] MakeNoiseGrid()
        {
            GlyphId[] order =
            {
                GlyphId.Fleuron, GlyphId.SectionMark, GlyphId.Ampersand,
                GlyphId.Dagger, GlyphId.WireBolt, GlyphId.Sunburst,
                GlyphId.Asterism, GlyphId.DoubleDagger, GlyphId.Fleuron,
                GlyphId.SectionMark, GlyphId.Ampersand, GlyphId.Dagger,
                GlyphId.WireBolt, GlyphId.Sunburst, GlyphId.Asterism
            };
            return order;
        }

        private static void DrivePullsUntilPhaseChanges(VerticalSliceRunController controller, int maxPulls)
        {
            for (int i = 0; i < maxPulls; i++)
            {
                if (controller.Phase != RunPhase.ReadyToPull && controller.Phase != RunPhase.Overtime)
                {
                    break;
                }
                PullResult res = controller.PullPress();
                Assert.IsNotNull(res);
                controller.CompletePullAnimation();
            }
        }

        private static void ClearPendingGuillotine(VerticalSliceRunController controller, HandSide side)
        {
            int safety = 0;
            while (controller.Phase == RunPhase.GuillotineChoice && safety < 12)
            {
                safety += 1;
                int[] indices = controller.Hands.AllFunctionalIndices(side);
                if (indices.Length == 0)
                {
                    HandSide other = side == HandSide.Right ? HandSide.Left : HandSide.Right;
                    indices = controller.Hands.AllFunctionalIndices(other);
                    controller.ChooseGuillotineSever(other, indices[indices.Length - 1]);
                }
                else
                {
                    controller.ChooseGuillotineSever(side, indices[indices.Length - 1]);
                }
            }
        }

        [Test]
        public void SeededRng_Mulberry32_IsDeterministicAndInBounds()
        {
            SeededRng a = new SeededRng(192405u);
            SeededRng b = new SeededRng(192405u);

            for (int i = 0; i < 64; i++)
            {
                float fa = a.NextFloat();
                float fb = b.NextFloat();
                Assert.AreEqual(fb, fa);
                Assert.GreaterOrEqual(fa, 0f);
                Assert.Less(fa, 1f);
            }

            Assert.AreEqual(b.SeedStep, a.SeedStep);

            for (int i = 0; i < 32; i++)
            {
                int r = a.NextRange(-3, 5);
                Assert.GreaterOrEqual(r, -3);
                Assert.LessOrEqual(r, 5);
                int idx = b.NextInt(7);
                Assert.GreaterOrEqual(idx, 0);
                Assert.Less(idx, 7);
            }

            SeededRng clone = a.Clone();
            Assert.AreEqual(a.NextFloat(), clone.NextFloat());
        }

        [Test]
        public void SeededRng_PickWeighted_RespectsWeightsAndRejectsInvalid()
        {
            SeededRng rng = new SeededRng(42u);
            float[] weights = { 0f, 10f, 0f };
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(1, rng.PickWeighted(weights));
            }

            Assert.Throws<ArgumentException>(() => rng.PickWeighted(new[] { 0f, 0f }));
        }

        [Test]
        public void PressResolver_Produces5x3Grid_WithValidGlyphs()
        {
            PressPullRequest request = new PressPullRequest
            {
                Rng = new SeededRng(77u),
                PullIndex = 1,
                Pressure = 3,
                SkipJamCheck = true
            };

            PullResult result = PressResolver.ResolvePull(request);
            Assert.AreEqual(PressConstants.CellCount, result.ToFlatGridCopy().Length);
            Assert.AreEqual(3, result.PressureApplied);
            Assert.IsNotNull(result.PressureTarget);

            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    GlyphId g = result.GetCell(col, row);
                    Assert.IsTrue(Enum.IsDefined(typeof(GlyphId), g));
                }
            }
        }

        [Test]
        public void PressResolver_RedactedBlackout_WipesUnbankedOnThreeOrMore()
        {
            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.RedactedBar);
            SetCell(grid, 2, 1, GlyphId.RedactedBar);
            SetCell(grid, 4, 2, GlyphId.RedactedBar);

            ScoredSheet sheet = PressResolver.ScoreGrid(grid);
            Assert.AreEqual(3, sheet.RedactedCount);
            Assert.IsFalse(sheet.RedactedWarning);
            Assert.IsTrue(sheet.TriggeredBlackout);

            SeededRng rng = new SeededRng(99u);
            PullResult result = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = rng,
                PullIndex = 2,
                Pressure = 0,
                ClampsOwned = 5,
                HeldColumns = new[] { true, true, true, true, true },
                PreviousGrid = grid,
                UnbankedImpressions = 45,
                BlackoutBypassArmed = false,
                SkipJamCheck = true
            });

            Assert.IsTrue(result.TriggeredBlackout);
            Assert.IsFalse(result.BlackoutBypassed);
            Assert.AreEqual(0, result.ImpressionsEarned);
            Assert.AreEqual(45 + result.RawImpressions, result.ImpressionsBurned);
        }

        [Test]
        public void PressResolver_RedactedBlackout_BypassFuseAbsorbsAndGrantsBonusPulls()
        {
            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.SectionMark);
            SetCell(grid, 1, 0, GlyphId.SectionMark);
            SetCell(grid, 2, 0, GlyphId.SectionMark);
            SetCell(grid, 0, 2, GlyphId.RedactedBar);
            SetCell(grid, 2, 2, GlyphId.RedactedBar);
            SetCell(grid, 4, 2, GlyphId.RedactedBar);

            PullResult result = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(105u),
                PullIndex = 3,
                Pressure = 0,
                ClampsOwned = 5,
                HeldColumns = new[] { true, true, true, true, true },
                PreviousGrid = grid,
                UnbankedImpressions = 40,
                BlackoutBypassArmed = true,
                BonusPullsOnBypass = 2,
                SkipJamCheck = true
            });

            Assert.IsTrue(result.TriggeredBlackout);
            Assert.IsTrue(result.BlackoutBypassed);
            Assert.AreEqual(0, result.ImpressionsBurned);
            Assert.AreEqual(2, result.BonusPullsGranted);
            Assert.Greater(result.ImpressionsEarned, 0);
        }

        [Test]
        public void PressResolver_ClampHeatTable_MatchesSpecAndEnforcesLimits()
        {
            float[] expected = { 0f, 0.08f, 0.18f, 0.34f, 0.55f, 0.86f };
            for (int held = 0; held <= 5; held++)
            {
                bool[] mask = new bool[PressConstants.Cols];
                for (int i = 0; i < held; i++)
                {
                    mask[i] = true;
                }
                ClampJamState state = PressResolver.GetClampJamState(5, mask);
                Assert.AreEqual(held, state.HeldCount);
                Assert.AreEqual(expected[held], state.JamChance, 0.0001f);
            }

            bool[] clamped = PressResolver.ClampHeldColumns(new[] { true, true, true, true, true }, 2);
            Assert.AreEqual(2, PressResolver.CountHeld(clamped));
            Assert.IsTrue(clamped[0]);
            Assert.IsTrue(clamped[1]);
            Assert.IsFalse(clamped[2]);

            PullResult jammed = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(12u),
                PullIndex = 1,
                ExtraLeverJamChance = 1.0f
            });
            Assert.IsTrue(jammed.LeverJammed);
            Assert.IsTrue(jammed.ClampJam.IsJammed);
            Assert.AreEqual(0, jammed.ImpressionsEarned);
        }

        [Test]
        public void PressResolver_OverlappingPatternTally_SortsAscendingForCascade()
        {
            GlyphId[] grid = MakeFilledGrid(GlyphId.Ampersand);
            ScoredSheet sheet = PressResolver.ScoreGrid(grid, 1.0f, 1.0f);

            Assert.Greater(sheet.PatternHits.Count, 10);
            int previousOrder = -1;
            bool sawRow3 = false;
            bool sawMasthead = false;

            for (int i = 0; i < sheet.PatternHits.Count; i++)
            {
                PatternHit hit = sheet.PatternHits[i];
                int order = StarterCatalog.GetPattern(hit.PatternId).CascadeOrder;
                Assert.GreaterOrEqual(order, previousOrder);
                Assert.AreEqual(i, hit.CascadeIndex);
                previousOrder = order;

                if (hit.PatternId == PatternId.Row3)
                {
                    sawRow3 = true;
                }
                if (hit.PatternId == PatternId.Masthead15)
                {
                    sawMasthead = true;
                }
            }

            Assert.IsTrue(sawRow3);
            Assert.IsTrue(sawMasthead);
        }

        [Test]
        public void PressResolver_Col5NearMiss_DetectsAlignedEarlierColumnsAbove65Percent()
        {
            GlyphId[] nearMiss = MakeNoiseGrid();
            SetCell(nearMiss, 0, 1, GlyphId.Dagger);
            SetCell(nearMiss, 1, 1, GlyphId.Dagger);
            SetCell(nearMiss, 2, 1, GlyphId.Dagger);
            SetCell(nearMiss, 3, 1, GlyphId.Dagger);
            SetCell(nearMiss, 4, 1, GlyphId.Fleuron);

            Assert.IsTrue(PressResolver.IsCol5NearMiss(nearMiss));
            List<PatternId> patterns = PressResolver.DetectNearMissPatterns(nearMiss);
            Assert.Contains(PatternId.Row5, patterns);

            GlyphId[] noNearMiss = MakeNoiseGrid();
            SetCell(noNearMiss, 0, 1, GlyphId.Dagger);
            SetCell(noNearMiss, 1, 1, GlyphId.Dagger);
            SetCell(noNearMiss, 2, 1, GlyphId.Dagger);
            SetCell(noNearMiss, 3, 1, GlyphId.Sunburst);
            SetCell(noNearMiss, 4, 1, GlyphId.SectionMark);

            Assert.IsFalse(PressResolver.IsCol5NearMiss(noNearMiss));
        }

        [Test]
        public void HandGuillotine_BloodInkMult_UncappedAndPersistsAfterSplint()
        {
            HandGuillotineState hands = new HandGuillotineState();
            Assert.AreEqual(1.0f, hands.BloodInkMult, 0.0001f);

            for (int i = 0; i < 5; i++)
            {
                hands.SeverDigit(HandSide.Left, i);
            }
            for (int i = 0; i < 4; i++)
            {
                hands.SeverDigit(HandSide.Right, i);
            }

            // 9 severed digits => 1.0 + 0.15 * 9 = 2.35 (uncapped).
            Assert.AreEqual(9, hands.SeveredCount);
            Assert.AreEqual(2.35f, hands.BloodInkMult, 0.0001f);

            bool splinted = hands.ApplyBrassSplint(HandSide.Left, 0);
            Assert.IsTrue(splinted);
            Assert.AreEqual(1, hands.LeftFunctionalCount);
            Assert.AreEqual(9, hands.SeveredCount);
            Assert.AreEqual(2.35f, hands.BloodInkMult, 0.0001f);
        }

        [Test]
        public void HandGuillotine_RightHandPenalties_EscalateThroughUnusable()
        {
            HandGuillotineState hands = new HandGuillotineState();

            Assert.AreEqual(HandPenaltyKind.None, hands.GetPenalties().RightPenalty);

            hands.SeverDigit(HandSide.Right, 4);
            Assert.AreEqual(HandPenaltyKind.StiffLever, hands.GetPenalties().RightPenalty);
            Assert.Greater(hands.GetPenalties().LeverDragFactor, 1.0f);

            hands.SeverDigit(HandSide.Right, 3);
            Assert.AreEqual(HandPenaltyKind.SlipperyHold, hands.GetPenalties().RightPenalty);

            hands.SeverDigit(HandSide.Right, 2);
            Assert.AreEqual(HandPenaltyKind.StickyClamp, hands.GetPenalties().RightPenalty);
            Assert.IsTrue(hands.GetPenalties().ColumnHoldDisabled);

            hands.SeverDigit(HandSide.Right, 1);
            Assert.AreEqual(HandPenaltyKind.DeadTrigger, hands.GetPenalties().RightPenalty);
            Assert.Greater(hands.GetPenalties().LeverJamChance, 0f);
            Assert.AreEqual(5, hands.GetPenalties().MaxPullsPerCycleCap);

            hands.SeverDigit(HandSide.Right, 0);
            Assert.AreEqual(HandPenaltyKind.Unusable, hands.GetPenalties().RightPenalty);
            Assert.IsTrue(hands.GetPenalties().RightHandUnusable);
        }

        [Test]
        public void HandGuillotine_LeftHandPenalties_EscalateAndLockSlots()
        {
            HandGuillotineState hands = new HandGuillotineState();

            hands.SeverDigit(HandSide.Left, 4);
            Assert.AreEqual(HandPenaltyKind.StiffLever, hands.GetPenalties().LeftPenalty);
            Assert.AreEqual(1, hands.GetPenalties().LockedUpgradeSlots);

            hands.SeverDigit(HandSide.Left, 3);
            Assert.AreEqual(HandPenaltyKind.SlipperyHold, hands.GetPenalties().LeftPenalty);
            Assert.AreEqual(2, hands.GetPenalties().LockedUpgradeSlots);

            hands.SeverDigit(HandSide.Left, 2);
            Assert.AreEqual(HandPenaltyKind.StickyClamp, hands.GetPenalties().LeftPenalty);
            Assert.AreEqual(1, hands.GetPenalties().StampFumble);

            hands.SeverDigit(HandSide.Left, 1);
            Assert.AreEqual(HandPenaltyKind.DeadTrigger, hands.GetPenalties().LeftPenalty);
            Assert.IsTrue(hands.GetPenalties().CrucibleDisabled);

            hands.SeverDigit(HandSide.Left, 0);
            Assert.AreEqual(HandPenaltyKind.Unusable, hands.GetPenalties().LeftPenalty);
            Assert.IsTrue(hands.GetPenalties().ShopDisabled);
        }

        [Test]
        public void HandGuillotine_ZeroFingers_TriggersGameOver()
        {
            HandGuillotineState hands = new HandGuillotineState();
            SeverPenaltySummary last = default;

            for (int i = 0; i < 5; i++)
            {
                last = hands.SeverDigit(HandSide.Left, i);
            }
            for (int i = 0; i < 5; i++)
            {
                last = hands.SeverDigit(HandSide.Right, i);
            }

            Assert.IsTrue(hands.IsGameOver);
            Assert.IsTrue(last.IsGameOver);
            Assert.AreEqual(0, hands.TotalFunctionalDigits);
            Assert.AreEqual(2.50f, hands.BloodInkMult, 0.0001f);
            Assert.AreEqual(0, hands.AllIntactIndices(HandSide.Left).Length);
            Assert.AreEqual(0, hands.AllIntactIndices(HandSide.Right).Length);
        }

        [Test]
        public void RunController_ProofCheck_SpendsImpressionsOnPassAndAdvancesCycle()
        {
            bool foundPassingSeed = false;
            for (uint seed = 1; seed <= 200; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                Assert.IsTrue(controller.SelectCycleMode(CycleMode.FullPress));

                int target = controller.GetSnapshot().CurrentCheckpointTarget;
                Assert.AreEqual(65, target);

                int earnedTotal = 0;
                for (int i = 0; i < 6; i++)
                {
                    PullResult res = controller.PullPress();
                    Assert.IsNotNull(res);
                    earnedTotal = controller.GetSnapshot().TotalCurrentImpressions;
                    controller.CompletePullAnimation();
                }

                SliceSnapshot after = controller.GetSnapshot();
                if (after.Phase == RunPhase.CycleSelect && after.CycleNumber == 2)
                {
                    Assert.AreEqual(earnedTotal - target, after.BankedImpressions);
                    Assert.AreEqual(0, after.UnbankedImpressions);
                    Assert.AreEqual(1, after.BrassStamps);
                    foundPassingSeed = true;
                    break;
                }
            }

            Assert.IsTrue(foundPassingSeed, "Expected at least one seed in 1..200 to pass Edition 1 Cycle 1.");
        }

        [Test]
        public void RunController_Cycle1Or2Miss_ArmsSingleGuillotineChop()
        {
            bool foundMissingSeed = false;
            for (uint seed = 1; seed <= 500; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                Assert.IsTrue(controller.SelectCycleMode(CycleMode.ShortEdition));
                DrivePullsUntilPhaseChanges(controller, 6);

                SliceSnapshot snap = controller.GetSnapshot();
                if (snap.Phase == RunPhase.GuillotineChoice)
                {
                    Assert.AreEqual(1, snap.PendingGuillotineChops);
                    SeverPenaltySummary summary = controller.ChooseGuillotineSever(HandSide.Left, 4);
                    Assert.AreEqual(1.15f, summary.BloodInkMult, 0.0001f);
                    Assert.AreEqual(RunPhase.CycleSelect, controller.Phase);
                    Assert.AreEqual(2, controller.CycleNumber);
                    foundMissingSeed = true;
                    break;
                }
            }

            Assert.IsTrue(foundMissingSeed, "Expected at least one ShortEdition seed in 1..500 to miss Cycle 1.");
        }

        [Test]
        public void RunController_Cycle3Miss_ArmsTwoChopsThenFourPullOvertime()
        {
            bool exercisedOvertime = false;
            for (uint seed = 1; seed <= 800; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);

                // Play through Cycles 1 and 2 with ShortEdition to increase chance of missing Cycle 3.
                controller.SelectCycleMode(CycleMode.ShortEdition);
                DrivePullsUntilPhaseChanges(controller, 6);
                if (controller.Phase == RunPhase.GuillotineChoice)
                {
                    ClearPendingGuillotine(controller, HandSide.Left);
                }

                if (controller.Phase == RunPhase.CycleSelect && controller.CycleNumber == 2)
                {
                    controller.SelectCycleMode(CycleMode.ShortEdition);
                    DrivePullsUntilPhaseChanges(controller, 6);
                    if (controller.Phase == RunPhase.GuillotineChoice)
                    {
                        ClearPendingGuillotine(controller, HandSide.Left);
                    }
                }

                if (controller.Phase == RunPhase.CycleSelect && controller.CycleNumber == 3)
                {
                    controller.SelectCycleMode(CycleMode.ShortEdition);
                    DrivePullsUntilPhaseChanges(controller, 6);
                    SliceSnapshot afterCycle3 = controller.GetSnapshot();
                    if (afterCycle3.Phase == RunPhase.GuillotineChoice)
                    {
                        Assert.AreEqual(2, afterCycle3.PendingGuillotineChops);
                        int[] rightIdx = controller.Hands.AllFunctionalIndices(HandSide.Right);
                        controller.ChooseGuillotineSever(HandSide.Right, rightIdx[rightIdx.Length - 1]);
                        Assert.AreEqual(RunPhase.GuillotineChoice, controller.Phase);
                        Assert.AreEqual(1, controller.GetSnapshot().PendingGuillotineChops);

                        rightIdx = controller.Hands.AllFunctionalIndices(HandSide.Right);
                        controller.ChooseGuillotineSever(HandSide.Right, rightIdx[rightIdx.Length - 1]);
                        Assert.AreEqual(RunPhase.Overtime, controller.Phase);
                        Assert.AreEqual(4, controller.GetSnapshot().PullsRemaining);
                        Assert.IsTrue(controller.GetSnapshot().IsOvertime);
                        exercisedOvertime = true;
                        break;
                    }
                }
            }

            Assert.IsTrue(exercisedOvertime, "Expected at least one seed in 1..800 to reach Cycle 3 miss Overtime.");
        }

        [Test]
        public void RunController_ShortEdition_AwardsThreeStampsAndFourPulls()
        {
            bool passed = false;
            for (uint seed = 1; seed <= 300; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                Assert.IsTrue(controller.SelectCycleMode(CycleMode.ShortEdition));
                Assert.AreEqual(4, controller.GetSnapshot().PullsRemaining);

                DrivePullsUntilPhaseChanges(controller, 6);
                if (controller.Phase == RunPhase.CycleSelect && controller.CycleNumber == 2)
                {
                    Assert.AreEqual(3, controller.GetSnapshot().BrassStamps);
                    passed = true;
                    break;
                }
            }

            Assert.IsTrue(passed, "Expected at least one seed in 1..300 to clear ShortEdition Cycle 1.");
        }

        [Test]
        public void RunController_StampUpgrades_ApplyEffectsAndRespectCaps()
        {
            bool tested = false;
            for (uint seed = 1; seed <= 300; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                controller.SelectCycleMode(CycleMode.ShortEdition);
                DrivePullsUntilPhaseChanges(controller, 6);
                if (controller.Phase != RunPhase.CycleSelect || controller.GetSnapshot().BrassStamps < 3)
                {
                    continue;
                }

                int startPressure = controller.GetSnapshot().Pressure;
                Assert.IsTrue(controller.BuyStampUpgrade("cyl_pressure_ring"));
                Assert.AreEqual(startPressure + 1, controller.GetSnapshot().Pressure);
                Assert.AreEqual(1, controller.GetSnapshot().BrassStamps);

                Assert.IsTrue(controller.BuyStampUpgrade("extra_pulls_pack"));
                Assert.AreEqual(0, controller.GetSnapshot().BrassStamps);
                Assert.IsFalse(controller.BuyStampUpgrade("cyl_ink_rail"));

                controller.SelectCycleMode(CycleMode.FullPress);
                Assert.AreEqual(7, controller.GetSnapshot().PullsRemaining);
                tested = true;
                break;
            }

            Assert.IsTrue(tested, "Expected at least one seed to earn 3 Stamps for upgrade verification.");
        }

        [Test]
        public void RunController_FullThreeEditionFlow_ReachesVictoryOrRestartCleanly()
        {
            bool reachedVictory = false;

            for (uint seed = 1; seed <= 600; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);

                int safety = 0;
                while (controller.Phase != RunPhase.Victory
                    && controller.Phase != RunPhase.GameOver
                    && safety < 120)
                {
                    safety += 1;
                    switch (controller.Phase)
                    {
                        case RunPhase.CycleSelect:
                            SliceSnapshot snap = controller.GetSnapshot();
                            if (snap.BrassStamps >= 2)
                            {
                                if (snap.EditionNumber == 1)
                                {
                                    controller.BuyStampUpgrade("cyl_pressure_ring");
                                }
                                else
                                {
                                    controller.BuyStampUpgrade("cyl_ink_rail");
                                }
                            }
                            CycleMode mode = snap.EditionNumber == 1 && snap.CycleNumber <= 2
                                ? CycleMode.ShortEdition
                                : CycleMode.FullPress;
                            controller.SelectCycleMode(mode);
                            break;
                        case RunPhase.ReadyToPull:
                        case RunPhase.Overtime:
                            DrivePullsUntilPhaseChanges(controller, 12);
                            break;
                        case RunPhase.GuillotineChoice:
                            ClearPendingGuillotine(controller, HandSide.Left);
                            break;
                        case RunPhase.EditionCleared:
                            Assert.IsTrue(controller.ContinueAfterProofCheck());
                            break;
                        default:
                            controller.CompletePullAnimation();
                            break;
                    }
                }

                if (controller.Phase == RunPhase.Victory)
                {
                    Assert.AreEqual(3, controller.GetSnapshot().EditionsCleared);
                    controller.StartNewRun(seed + 1000u);
                    Assert.AreEqual(RunPhase.CycleSelect, controller.Phase);
                    Assert.AreEqual(1, controller.EditionNumber);
                    Assert.AreEqual(1, controller.CycleNumber);
                    Assert.AreEqual(10, controller.Hands.TotalFunctionalDigits);
                    reachedVictory = true;
                    break;
                }
            }

            Assert.IsTrue(reachedVictory, "Expected at least one seed in 1..600 to clear all 3 Editions to Victory.");
        }
    }
}
