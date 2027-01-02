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
            float[] expected = { 0f, 0.01f, 0.11f, 0.27f, 0.48f, 0.79f };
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
                Assert.AreEqual(60, target);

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
                if (controller.ActiveDecree != null && controller.ActiveDecree.Id == CensorDecreeId.ShortShiftMandate)
                {
                    continue;
                }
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
                if (controller.ActiveDecree != null && controller.ActiveDecree.Id == CensorDecreeId.ShortShiftMandate)
                {
                    continue;
                }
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
                    && safety < 400)
                {
                    safety += 1;
                    switch (controller.Phase)
                    {
                        case RunPhase.CycleSelect:
                            SliceSnapshot snap = controller.GetSnapshot();
                            for (int i = 0; i < snap.TypeDieOffers.Count; i++)
                            {
                                TypeDieOffer offer = snap.TypeDieOffers[i];
                                if (!offer.Purchased && offer.CanAfford && snap.BrassStamps >= offer.StampCost)
                                {
                                    controller.BuyTypeDie(offer.Id);
                                    snap = controller.GetSnapshot();
                                }
                            }
                            if (snap.UnassignedDies.Count > 0)
                            {
                                TypeDieDef die = snap.UnassignedDies[0];
                                if (snap.GraftedDies.Count < 8)
                                {
                                    controller.GraftTypeDieToColumn(die.Id, snap.GraftedDies.Count % PressConstants.Cols);
                                }
                                else if (snap.BrassStamps >= PressConstants.CrucibleGraftStampCost || snap.FreeCrucibleActionArmed)
                                {
                                    for (int g = 0; g < snap.GraftedDies.Count; g++)
                                    {
                                        if (!snap.GraftedDies[g].IsDualEtched)
                                        {
                                            controller.GraftDieOntoDie(die.Id, snap.GraftedDies[g].Col, snap.GraftedDies[g].DrumSlot);
                                            break;
                                        }
                                    }
                                }
                                snap = controller.GetSnapshot();
                            }
                            while (snap.BrassStamps >= 2)
                            {
                                bool bought = snap.EditionNumber <= 3
                                    ? controller.BuyStampUpgrade("cyl_pressure_ring")
                                    : controller.BuyStampUpgrade("cyl_ink_rail");
                                if (!bought)
                                {
                                    break;
                                }
                                snap = controller.GetSnapshot();
                            }
                            CycleMode mode = snap.EditionNumber <= 2 && snap.CycleNumber <= 2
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
                        case RunPhase.DispatchBoard:
                            Assert.IsTrue(controller.ContinueAfterProofCheck());
                            break;
                        default:
                            controller.CompletePullAnimation();
                            break;
                    }
                }

                if (controller.Phase == RunPhase.Victory)
                {
                    Assert.AreEqual(PressConstants.TotalEditions, controller.GetSnapshot().EditionsCleared);
                    controller.StartNewRun(seed + 1000u);
                    Assert.AreEqual(RunPhase.CycleSelect, controller.Phase);
                    Assert.AreEqual(1, controller.EditionNumber);
                    Assert.AreEqual(1, controller.CycleNumber);
                    Assert.AreEqual(10, controller.Hands.TotalFunctionalDigits);
                    reachedVictory = true;
                    break;
                }
            }

            Assert.IsTrue(reachedVictory, "Expected at least one seed in 1..600 to clear all 8 Editions to Victory.");
        }

        private static VerticalSliceRunController ReachCycleSelectWithStamps(int minStamps, uint startSeed = 1u)
        {
            for (uint seed = startSeed; seed <= startSeed + 400u; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                controller.SelectCycleMode(CycleMode.ShortEdition);
                DrivePullsUntilPhaseChanges(controller, 6);
                if (controller.Phase == RunPhase.CycleSelect && controller.GetSnapshot().BrassStamps >= minStamps)
                {
                    return controller;
                }
            }
            Assert.Fail("Could not reach CycleSelect with at least " + minStamps + " stamps.");
            return null;
        }

        private static GraftedDieSlot MakeGrafted(string dieId, int col = 0, int drumSlot = 0)
        {
            TypeDieDef def = StarterCatalog.GetTypeDie(dieId);
            return new GraftedDieSlot(col, drumSlot, def.Id, def.Name, def.Archetype, def.EffectKind, def.Description);
        }

        [Test]
        public void StarterCatalog_TypeDies_ContainsTwelveWithThreePerArchetype()
        {
            IReadOnlyList<TypeDieDef> dies = StarterCatalog.TypeDies;
            Assert.AreEqual(24, dies.Count);

            Dictionary<TypeDieArchetype, int> counts = new Dictionary<TypeDieArchetype, int>();
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < dies.Count; i++)
            {
                TypeDieDef d = dies[i];
                Assert.IsTrue(ids.Add(d.Id), "Duplicate die id: " + d.Id);
                if (!counts.ContainsKey(d.Archetype))
                {
                    counts[d.Archetype] = 0;
                }
                counts[d.Archetype] += 1;
            }

            Assert.AreEqual(6, counts[TypeDieArchetype.Pressure]);
            Assert.AreEqual(6, counts[TypeDieArchetype.InkScaling]);
            Assert.AreEqual(6, counts[TypeDieArchetype.CrucibleFlesh]);
            Assert.AreEqual(6, counts[TypeDieArchetype.Sabotage]);
        }

        [Test]
        public void StarterCatalog_RollTypeDieOffers_ReturnsThreeDeterministicDistinctPerEdition()
        {
            TypeDieDef[] ed1a = StarterCatalog.RollTypeDieDefsForEdition(777u, 1);
            TypeDieDef[] ed1b = StarterCatalog.RollTypeDieDefsForEdition(777u, 1);
            Assert.AreEqual(PressConstants.TypeDieOffersPerEdition, ed1a.Length);
            HashSet<string> unique = new HashSet<string>();
            for (int i = 0; i < ed1a.Length; i++)
            {
                Assert.AreEqual(ed1a[i].Id, ed1b[i].Id);
                Assert.IsTrue(unique.Add(ed1a[i].Id));
            }
            Assert.AreEqual(4, unique.Count);
        }

        [Test]
        public void StarterCatalog_RollRunDecrees_ReturnsThreeDistinctDeterministicPerRun()
        {
            Assert.AreEqual(8, StarterCatalog.CensorDecrees.Count);
            CensorDecreeDef[] runA = StarterCatalog.RollRunDecrees(1929u);
            CensorDecreeDef[] runB = StarterCatalog.RollRunDecrees(1929u);
            Assert.AreEqual(PressConstants.TotalEditions, runA.Length);
            HashSet<CensorDecreeId> distinct = new HashSet<CensorDecreeId>();
            for (int i = 0; i < runA.Length; i++)
            {
                Assert.AreEqual(runA[i].Id, runB[i].Id);
                Assert.IsTrue(distinct.Add(runA[i].Id));
            }
            Assert.AreEqual(8, distinct.Count);
        }

        [Test]
        public void RunController_BuyAndGraftTypeDie_SlotAndColumnPreferencePreserveWindow()
        {
            VerticalSliceRunController controller = ReachCycleSelectWithStamps(3, 1u);
            SliceSnapshot before = controller.GetSnapshot();
            Assert.AreEqual(4, before.TypeDieOffers.Count);

            TypeDieOffer pick = null;
            for (int i = 0; i < before.TypeDieOffers.Count; i++)
            {
                if (before.TypeDieOffers[i].CanAfford)
                {
                    pick = before.TypeDieOffers[i];
                    break;
                }
            }
            Assert.IsNotNull(pick, "Expected at least one affordable Type-Die offer.");

            int stampsBefore = before.BrassStamps;
            Assert.IsTrue(controller.BuyTypeDie(pick.Id));
            Assert.IsFalse(controller.BuyTypeDie(pick.Id));

            SliceSnapshot afterBuy = controller.GetSnapshot();
            Assert.AreEqual(stampsBefore - pick.StampCost, afterBuy.BrassStamps);
            Assert.AreEqual(1, afterBuy.UnassignedDies.Count);

            int col = 2;
            int offset = afterBuy.DrumStopOffsets[col];
            Assert.IsTrue(controller.GraftTypeDieToColumn(pick.Id, col));

            SliceSnapshot afterGraft = controller.GetSnapshot();
            Assert.AreEqual(0, afterGraft.UnassignedDies.Count);
            Assert.AreEqual(1, afterGraft.GraftedDies.Count);
            Assert.AreEqual(col, afterGraft.GraftedDies[0].Col);
            Assert.AreEqual(offset % PressConstants.DrumSlotCount, afterGraft.GraftedDies[0].DrumSlot);
            Assert.IsTrue(afterGraft.IsCellDieActive(col, 0));
            Assert.AreEqual(pick.Id, afterGraft.GetVisibleSlotDieId(col, 0));
        }

        [Test]
        public void PressResolver_DrumStopOffsets_PreserveOnHeldAndRollOnSpinning()
        {
            int[] prevOffsets = { 4, 7, 1, 9, 11 };
            bool[] held = { true, false, true, false, false };
            PullResult result = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(31415u),
                PullIndex = 2,
                Pressure = 0,
                ClampsOwned = 2,
                HeldColumns = held,
                PreviousDrumStopOffsets = prevOffsets,
                GraftedDies = new[] { MakeGrafted("boiler_governor", 0, 5) },
                SkipJamCheck = true
            });

            Assert.AreEqual(4, result.DrumStopOffsets[0]);
            Assert.AreEqual(1, result.DrumStopOffsets[2]);
            Assert.IsTrue(result.IsCellDieActive(0, 1));
            Assert.AreEqual("boiler_governor", result.GetVisibleSlotDieId(0, 1));
            Assert.AreEqual(1, result.ActiveVisibleDieCount);
        }

        [Test]
        public void PressResolver_VisibleSlotDieBonus_AndAdjacencySynergies()
        {
            GraftedDieSlot[] dies =
            {
                MakeGrafted("boiler_governor", 1, 3),
                MakeGrafted("lead_type_case", 1, 4),
                MakeGrafted("slag_ladle", 2, 3)
            };

            PressResolver.ComputeDieAdjacency(dies, out int pairs, out int pressureBonus, out float jamReduction);
            Assert.AreEqual(2, pairs);
            Assert.AreEqual(1, pressureBonus);
            Assert.AreEqual(0.05f, jamReduction, 0.0001f);

            ClampJamState jamState = PressResolver.GetClampJamState(2, new[] { true, false, false, false, false }, false, null, jamReduction);
            Assert.AreEqual(0f, jamState.JamChance, 0.0001f);

            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.Fleuron);
            SetCell(grid, 1, 0, GlyphId.Fleuron);
            SetCell(grid, 2, 0, GlyphId.Fleuron);

            ScoredSheet withoutVisible = PressResolver.ScoreGrid(grid);
            string[] visible = new string[PressConstants.CellCount];
            visible[1 * PressConstants.Rows + 0] = "boiler_governor";
            ScoredSheet withVisible = PressResolver.ScoreGrid(grid, 1.0f, 1.0f, PressConstants.TotalDigits, null, visible);
            Assert.AreEqual(withoutVisible.RawImpressions + 2, withVisible.RawImpressions);
        }

        [Test]
        public void PressResolver_TypeDie_PressureDies_CaliperRegulatorGovernorIronKnuckle()
        {
            GraftedDieSlot[] dies =
            {
                MakeGrafted("brass_caliper", 0, 0),
                MakeGrafted("steam_regulator", 1, 2),
                MakeGrafted("boiler_governor", 2, 4),
                MakeGrafted("iron_knuckle_block", 3, 6)
            };

            PullResult pull1 = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(10u),
                PullIndex = 1,
                CyclePullIndex = 1,
                Pressure = 2,
                SeveredDigitCount = 4,
                GraftedDies = dies,
                SkipJamCheck = true
            });
            // brass_caliper (+2) + boiler_governor (+1) + iron_knuckle_block (+2 for 4 severed) = +5
            Assert.AreEqual(5, pull1.DiePressureBonus);
            Assert.AreEqual(7, pull1.PressureApplied);

            PullResult pull3 = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(10u),
                PullIndex = 3,
                CyclePullIndex = 3,
                Pressure = 2,
                SeveredDigitCount = 4,
                GraftedDies = dies,
                SkipJamCheck = true
            });
            // steam_regulator (+4) + boiler_governor (+1) + iron_knuckle_block (+2) = +7
            Assert.AreEqual(7, pull3.DiePressureBonus);
            Assert.AreEqual(9, pull3.PressureApplied);
        }

        [Test]
        public void PressResolver_TypeDie_InkScaling_LeadTypeCaseHalftoneDoubleStrike()
        {
            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.SectionMark);
            SetCell(grid, 1, 0, GlyphId.SectionMark);
            SetCell(grid, 2, 0, GlyphId.SectionMark);
            SetCell(grid, 3, 0, GlyphId.WireBolt);
            SetCell(grid, 0, 1, GlyphId.Ampersand);
            SetCell(grid, 1, 1, GlyphId.Ampersand);
            SetCell(grid, 2, 1, GlyphId.Ampersand);
            SetCell(grid, 3, 1, GlyphId.Sunburst);
            SetCell(grid, 0, 2, GlyphId.Fleuron);
            SetCell(grid, 1, 2, GlyphId.Fleuron);
            SetCell(grid, 2, 2, GlyphId.Fleuron);
            SetCell(grid, 3, 2, GlyphId.Dagger);

            ScoredSheet baseline = PressResolver.ScoreGrid(grid);
            Assert.AreEqual(3, baseline.PatternHits.Count);

            TypeDieEffectKind[] effects =
            {
                TypeDieEffectKind.LeadTypeCase,
                TypeDieEffectKind.HalftoneScreen,
                TypeDieEffectKind.DoubleStrikeRoller
            };
            ScoredSheet boosted = PressResolver.ScoreGrid(grid, 1.0f, 1.0f, PressConstants.TotalDigits, effects);
            Assert.IsTrue(boosted.HalftoneTriggered);
            Assert.IsTrue(boosted.DoubleStrikeTriggered);
            // 3 base hits + 1 retriggered last hit = 4 hits.
            Assert.AreEqual(4, boosted.PatternHits.Count);
            // SectionMark (4+2=6)*1.5=9, Ampersand (6+2=8)*1.5=12, Fleuron 2*1.5=3 -> last hit (12) doubled = 36.
            Assert.AreEqual(9 + 12 + 3 + 12, boosted.RawImpressions);
        }

        [Test]
        public void PressResolver_TypeDie_Sabotage_CensorsRazorUndergroundPamphletSmugglersChase()
        {
            GlyphId[] daggerGrid = MakeNoiseGrid();
            SetCell(daggerGrid, 0, 0, GlyphId.Dagger);
            SetCell(daggerGrid, 1, 0, GlyphId.RedactedBar);
            SetCell(daggerGrid, 2, 0, GlyphId.Dagger);
            SetCell(daggerGrid, 2, 1, GlyphId.WireBolt);
            SetCell(daggerGrid, 3, 2, GlyphId.Sunburst);
            SetCell(daggerGrid, 4, 2, GlyphId.RedactedBar);

            ScoredSheet withoutSabotage = PressResolver.ScoreGrid(daggerGrid);
            Assert.AreEqual(0, withoutSabotage.PatternHits.Count);

            TypeDieEffectKind[] sabotage =
            {
                TypeDieEffectKind.CensorsRazor,
                TypeDieEffectKind.UndergroundPamphlet
            };
            ScoredSheet withSabotage = PressResolver.ScoreGrid(daggerGrid, 1.0f, 1.0f, PressConstants.TotalDigits, sabotage);
            Assert.AreEqual(1, withSabotage.PatternHits.Count);
            Assert.AreEqual(2.0f, withSabotage.EffectiveEditionMult, 0.0001f);
            // Dagger base 8 * 1.0 * 1.0 * (1.0 + 0.5*2) = 16
            Assert.AreEqual(16, withSabotage.RawImpressions);

            GlyphId[] cleanGrid = MakeNoiseGrid();
            SetCell(cleanGrid, 0, 0, GlyphId.Fleuron);
            SetCell(cleanGrid, 1, 0, GlyphId.Fleuron);
            SetCell(cleanGrid, 2, 0, GlyphId.Fleuron);
            ScoredSheet smuggled = PressResolver.ScoreGrid(
                cleanGrid,
                1.0f,
                1.0f,
                PressConstants.TotalDigits,
                new[] { TypeDieEffectKind.SmugglersChase });
            Assert.AreEqual(10, smuggled.FlatDieBonusImpressions);
            Assert.AreEqual(12, smuggled.RawImpressions);
        }

        [Test]
        public void RunController_TypeDie_TourniquetClampAndSlagLadle_ApplyInRun()
        {
            // Verify tourniquet_clamp doubles base severed Blood-Ink rate (+0.30/digit).
            HandGuillotineState hands = new HandGuillotineState();
            hands.SeverDigit(HandSide.Left, 4);
            hands.SeverDigit(HandSide.Left, 3);
            Assert.AreEqual(1.30f, hands.GetBloodInkMult(false), 0.0001f);
            Assert.AreEqual(1.60f, hands.GetBloodInkMult(true), 0.0001f);

            // Verify slag_ladle grants +2 Brass Stamps refund when crafting a Crucible prosthetic.
            bool verifiedLadle = false;
            for (uint seed = 1; seed <= 1200; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                SliceSnapshot start = controller.GetSnapshot();
                bool hasLadle = false;
                for (int i = 0; i < start.TypeDieOffers.Count; i++)
                {
                    if (start.TypeDieOffers[i].Id == "slag_ladle")
                    {
                        hasLadle = true;
                        break;
                    }
                }
                if (!hasLadle)
                {
                    continue;
                }

                // First miss Cycle 1 to create a BandagedStub, then clear Cycle 2 ShortEdition for 3 stamps.
                controller.SelectCycleMode(CycleMode.ShortEdition);
                DrivePullsUntilPhaseChanges(controller, 6);
                if (controller.Phase != RunPhase.GuillotineChoice)
                {
                    continue;
                }
                controller.ChooseGuillotineSever(HandSide.Left, 4);
                controller.SelectCycleMode(CycleMode.ShortEdition);
                DrivePullsUntilPhaseChanges(controller, 6);
                if (controller.Phase != RunPhase.CycleSelect || controller.GetSnapshot().BrassStamps < 3)
                {
                    continue;
                }

                int stampsBefore = controller.GetSnapshot().BrassStamps;
                Assert.IsTrue(controller.BuyTypeDie("slag_ladle"));
                Assert.AreEqual(stampsBefore - 1, controller.GetSnapshot().BrassStamps);
                Assert.IsTrue(controller.GraftTypeDieToColumn("slag_ladle", 0));

                int beforeCraft = controller.GetSnapshot().BrassStamps;
                Assert.IsTrue(controller.CraftCrucibleProsthetic(HandSide.Left, 4, ProstheticKind.BrassThimble));
                // Cost 2, slag_ladle refunds +2 -> net 0!
                Assert.AreEqual(beforeCraft, controller.GetSnapshot().BrassStamps);
                Assert.AreEqual(ProstheticKind.BrassThimble, controller.Hands.GetDigit(HandSide.Left, 4).Prosthetic);
                verifiedLadle = true;
                break;
            }
            Assert.IsTrue(verifiedLadle, "Expected a seed in 1..1200 to test slag_ladle Crucible refund.");
        }

        [Test]
        public void PressResolver_Decree_AdjacentClampHeatDouble_DoublesOnlyWhenAdjacent()
        {
            CensorDecreeDef decree = StarterCatalog.GetCensorDecree(CensorDecreeId.AdjacentClampHeatDouble);
            ClampJamState spread = PressResolver.GetClampJamState(
                2,
                new[] { true, false, true, false, false },
                false,
                decree);
            Assert.AreEqual(0.11f, spread.JamChance, 0.0001f);

            ClampJamState adjacent = PressResolver.GetClampJamState(
                2,
                new[] { true, true, false, false, false },
                false,
                decree);
            Assert.AreEqual(0.22f, adjacent.JamChance, 0.0001f);
        }

        [Test]
        public void PressResolver_Decree_LeadRationingUnclampedMult_BoostsUnclampedAndTrimsPressureWhenHeld()
        {
            CensorDecreeDef decree = StarterCatalog.GetCensorDecree(CensorDecreeId.LeadRationingUnclampedMult);
            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.Ampersand);
            SetCell(grid, 1, 0, GlyphId.Ampersand);
            SetCell(grid, 2, 0, GlyphId.Ampersand);

            ScoredSheet unclamped = PressResolver.ScoreGrid(grid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, decree, 0);
            ScoredSheet clamped = PressResolver.ScoreGrid(grid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, decree, 2);
            Assert.AreEqual(9, unclamped.RawImpressions);
            Assert.AreEqual(6, clamped.RawImpressions);

            PullResult res = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(55u),
                PullIndex = 1,
                Pressure = 4,
                ClampsOwned = 2,
                HeldColumns = new[] { true, true, false, false, false },
                ActiveDecree = decree,
                SkipJamCheck = true
            });
            Assert.AreEqual(2, res.PressureApplied);
        }

        [Test]
        public void PressResolver_Decree_GagOrderHeldManiculeRedacts_ConvertsHeldManicule()
        {
            CensorDecreeDef decree = StarterCatalog.GetCensorDecree(CensorDecreeId.GagOrderHeldManiculeRedacts);
            GlyphId[] prev = MakeNoiseGrid();
            SetCell(prev, 1, 1, GlyphId.Manicule);

            PullResult res = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(73u),
                PullIndex = 2,
                Pressure = 0,
                ClampsOwned = 2,
                HeldColumns = new[] { false, true, false, false, false },
                PreviousGrid = prev,
                ActiveDecree = decree,
                SkipJamCheck = true
            });

            Assert.IsTrue(res.GagOrderConvertedManicule);
            Assert.AreEqual(GlyphId.RedactedBar, res.GetCell(1, 1));
        }

        [Test]
        public void PressResolver_Decree_OuterDrumCensorshipTax_BoostsInnerColumnsAndTaxesOuter()
        {
            CensorDecreeDef decree = StarterCatalog.GetCensorDecree(CensorDecreeId.OuterDrumCensorshipTax);
            GlyphId[] innerGrid = MakeNoiseGrid();
            SetCell(innerGrid, 1, 0, GlyphId.Dagger);
            SetCell(innerGrid, 2, 0, GlyphId.Dagger);
            SetCell(innerGrid, 3, 0, GlyphId.Dagger);
            SetCell(innerGrid, 2, 1, GlyphId.WireBolt);
            SetCell(innerGrid, 3, 2, GlyphId.Sunburst);

            ScoredSheet innerScored = PressResolver.ScoreGrid(innerGrid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, decree);
            // Dagger 8 * 1.20 = 9.6 -> 10
            Assert.AreEqual(10, innerScored.RawImpressions);

            GlyphId[] outerGrid = MakeNoiseGrid();
            SetCell(outerGrid, 0, 0, GlyphId.Dagger);
            SetCell(outerGrid, 1, 0, GlyphId.Dagger);
            SetCell(outerGrid, 2, 0, GlyphId.Dagger);
            SetCell(outerGrid, 2, 1, GlyphId.WireBolt);
            SetCell(outerGrid, 3, 2, GlyphId.Sunburst);
            ScoredSheet outerScored = PressResolver.ScoreGrid(outerGrid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, decree);
            Assert.AreEqual(8, outerScored.RawImpressions);
        }

        [Test]
        public void RunController_Decree_ShortShiftMandate_FivePullFullPressAndFourStampShortEdition()
        {
            bool foundFull = false;
            bool foundShortPass = false;
            for (uint seed = 1; seed <= 1200; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                if (controller.ActiveDecree.Id != CensorDecreeId.ShortShiftMandate)
                {
                    continue;
                }

                if (!foundFull)
                {
                    Assert.IsTrue(controller.SelectCycleMode(CycleMode.FullPress));
                    Assert.AreEqual(5, controller.GetSnapshot().PullsRemaining);
                    foundFull = true;
                    continue;
                }

                if (!foundShortPass)
                {
                    Assert.IsTrue(controller.SelectCycleMode(CycleMode.ShortEdition));
                    Assert.AreEqual(PressConstants.DefaultPressure + 1, controller.GetSnapshot().Pressure);
                    DrivePullsUntilPhaseChanges(controller, 6);
                    if (controller.Phase == RunPhase.CycleSelect && controller.CycleNumber == 2)
                    {
                        int expectedStamps = controller.GetSnapshot().ActiveDirective != null
                            && controller.GetSnapshot().ActiveDirective.ClaimedSide == SubDeskClauseSide.Bureau
                            ? 6
                            : 4;
                        Assert.AreEqual(expectedStamps, controller.GetSnapshot().BrassStamps);
                        foundShortPass = true;
                    }
                }

                if (foundFull && foundShortPass)
                {
                    break;
                }
            }

            Assert.IsTrue(foundFull && foundShortPass, "Expected ShortShiftMandate tests to trigger within seeds 1..1200.");
        }

        [Test]
        public void PressResolver_Decree_OverheatedInkRail_AddsJamCutsBypassAndRewardsCleanSheet()
        {
            CensorDecreeDef decree = StarterCatalog.GetCensorDecree(CensorDecreeId.OverheatedInkRail);
            ClampJamState jam = PressResolver.GetClampJamState(2, new[] { true, false, true, false, false }, false, decree);
            // 0.11 + 2 * 0.08 = 0.27
            Assert.AreEqual(0.27f, jam.JamChance, 0.0001f);

            GlyphId[] cleanGrid = MakeNoiseGrid();
            SetCell(cleanGrid, 0, 0, GlyphId.Fleuron);
            SetCell(cleanGrid, 1, 0, GlyphId.Fleuron);
            SetCell(cleanGrid, 2, 0, GlyphId.Fleuron);
            ScoredSheet clean = PressResolver.ScoreGrid(cleanGrid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, decree);
            Assert.AreEqual(12, clean.RawImpressions);

            GlyphId[] blackoutGrid = MakeNoiseGrid();
            SetCell(blackoutGrid, 0, 0, GlyphId.RedactedBar);
            SetCell(blackoutGrid, 2, 1, GlyphId.RedactedBar);
            SetCell(blackoutGrid, 4, 2, GlyphId.RedactedBar);
            PullResult bypassed = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(81u),
                PullIndex = 1,
                Pressure = 0,
                ClampsOwned = 5,
                HeldColumns = new[] { true, true, true, true, true },
                PreviousGrid = blackoutGrid,
                BlackoutBypassArmed = true,
                BonusPullsOnBypass = 2,
                ActiveDecree = decree,
                SkipJamCheck = true
            });
            Assert.IsTrue(bypassed.BlackoutBypassed);
            Assert.AreEqual(1, bypassed.BonusPullsGranted);
        }

        [Test]
        public void CrucibleProsthetics_BrassThimble_AutoLocksDaggersWithoutClampHeat()
        {
            GlyphId[] prev = MakeNoiseGrid();
            SetCell(prev, 2, 1, GlyphId.Dagger);
            SetCell(prev, 2, 2, GlyphId.DoubleDagger);

            PullResult res = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(404u),
                PullIndex = 2,
                Pressure = 2,
                ClampsOwned = 2,
                HeldColumns = new bool[PressConstants.Cols],
                PreviousGrid = prev,
                BrassThimbleColumns = new[] { false, false, true, false, false },
                SkipJamCheck = false
            });

            Assert.IsFalse(res.LeverJammed);
            Assert.AreEqual(0f, res.ClampJam.JamChance, 0.0001f);
            Assert.AreEqual(GlyphId.Dagger, res.GetCell(2, 1));
            Assert.AreEqual(GlyphId.DoubleDagger, res.GetCell(2, 2));
            Assert.AreEqual(2, res.AutoHeldDaggerCells.Count);
        }

        [Test]
        public void CrucibleProsthetics_IronKnuckleSplint_AbsorbsOneJamPerCycle()
        {
            HandGuillotineState hands = new HandGuillotineState();
            hands.SeverDigit(HandSide.Left, 4);
            Assert.IsTrue(hands.ApplyProsthetic(HandSide.Left, 4, ProstheticKind.IronKnuckleSplint));
            hands.BeginCycle();
            Assert.AreEqual(1, hands.JamShieldChargesRemaining);

            PullResult absorbed = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(12u),
                PullIndex = 1,
                ExtraLeverJamChance = 1.0f,
                JamShieldChargesRemaining = hands.JamShieldChargesRemaining
            });
            Assert.IsTrue(absorbed.JamShieldAbsorbed);
            Assert.IsFalse(absorbed.LeverJammed);
            Assert.IsTrue(hands.TryConsumeJamShield());
            Assert.AreEqual(0, hands.JamShieldChargesRemaining);

            PullResult jammed = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(12u),
                PullIndex = 2,
                ExtraLeverJamChance = 1.0f,
                JamShieldChargesRemaining = hands.JamShieldChargesRemaining
            });
            Assert.IsFalse(jammed.JamShieldAbsorbed);
            Assert.IsTrue(jammed.LeverJammed);

            hands.BeginCycle();
            Assert.AreEqual(1, hands.JamShieldChargesRemaining);
        }

        [Test]
        public void CrucibleProsthetics_BloodNib_ConvertsRedactedAndRaisesThresholdOncePerCycle()
        {
            GlyphId[] threeRedacted = MakeNoiseGrid();
            SetCell(threeRedacted, 0, 0, GlyphId.RedactedBar);
            SetCell(threeRedacted, 2, 1, GlyphId.RedactedBar);
            SetCell(threeRedacted, 4, 2, GlyphId.RedactedBar);

            PullResult saved = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(202u),
                PullIndex = 1,
                Pressure = 0,
                ClampsOwned = 5,
                HeldColumns = new[] { true, true, true, true, true },
                PreviousGrid = threeRedacted,
                BloodNibActive = true,
                BloodNibThresholdRaiseAvailable = true,
                SkipJamCheck = true
            });
            Assert.IsFalse(saved.TriggeredBlackout);
            Assert.IsTrue(saved.BloodNibThresholdConsumed);
            Assert.AreEqual(3, saved.RedactedConvertedCount);
            Assert.AreEqual(36, saved.BloodNibBonusImpressions);
            Assert.AreEqual(36, saved.ImpressionsEarned);

            PullResult secondPull = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(202u),
                PullIndex = 2,
                Pressure = 0,
                ClampsOwned = 5,
                HeldColumns = new[] { true, true, true, true, true },
                PreviousGrid = threeRedacted,
                BloodNibActive = true,
                BloodNibThresholdRaiseAvailable = false,
                SkipJamCheck = true
            });
            Assert.IsTrue(secondPull.TriggeredBlackout);
            Assert.AreEqual(0, secondPull.ImpressionsEarned);
        }

        [Test]
        public void HandGuillotine_BloodInkOverdrive_ScalesBelowEightAndProstheticReducesStacks()
        {
            HandGuillotineState hands = new HandGuillotineState();
            hands.SeverDigit(HandSide.Left, 4);
            hands.SeverDigit(HandSide.Left, 3);
            Assert.AreEqual(2, hands.UnSplintedStubCount);
            Assert.AreEqual(0, hands.BloodInkOverdriveStacks);
            Assert.IsFalse(hands.IsBloodInkOverdrive);
            Assert.AreEqual(1.30f, hands.GetBloodInkMult(false), 0.0001f);

            hands.SeverDigit(HandSide.Left, 2);
            hands.SeverDigit(HandSide.Left, 1);
            Assert.AreEqual(4, hands.UnSplintedStubCount);
            Assert.AreEqual(2, hands.BloodInkOverdriveStacks);
            Assert.AreEqual(0.50f, hands.BloodInkOverdriveBonus, 0.0001f);
            Assert.IsTrue(hands.IsBloodInkOverdrive);
            // Base 1.0 + 4*0.15 (1.60) + overdrive 0.50 = 2.10
            Assert.AreEqual(2.10f, hands.GetBloodInkMult(false), 0.0001f);

            // Fitting a prosthetic restores grip and drops un-splinted stub count by 1 (reducing overdrive by 1 stack).
            Assert.IsTrue(hands.ApplyProsthetic(HandSide.Left, 1, ProstheticKind.BloodNib));
            Assert.AreEqual(3, hands.UnSplintedStubCount);
            Assert.AreEqual(1, hands.BloodInkOverdriveStacks);
            Assert.AreEqual(0.25f, hands.BloodInkOverdriveBonus, 0.0001f);
            // Base still reflects 4 severed biological digits (1.60) + 0.25 overdrive = 1.85.
            Assert.AreEqual(1.85f, hands.GetBloodInkMult(false), 0.0001f);
        }

        [Test]
        public void RunController_EarlyDispatchLockIn_ConvertsRemainingPullsToStampsAndAdvances()
        {
            bool exercised = false;
            for (uint seed = 1; seed <= 400; seed++)
            {
                VerticalSliceRunController controller = new VerticalSliceRunController();
                controller.StartNewRun(seed);
                controller.SelectCycleMode(CycleMode.FullPress);
                Assert.IsFalse(controller.CanLockInEarly);

                int receivedBonus = -1;
                controller.EarlyDispatchLockedIn += bonus => receivedBonus = bonus;

                for (int i = 0; i < 5; i++)
                {
                    if (controller.Phase != RunPhase.ReadyToPull)
                    {
                        break;
                    }
                    controller.PullPress();
                    controller.CompletePullAnimation();
                    if (controller.CanLockInEarly)
                    {
                        int expectedBonus = controller.EarlyLockInBonusStamps;
                        Assert.GreaterOrEqual(expectedBonus, 1);
                        int stampsBefore = controller.GetSnapshot().BrassStamps;
                        Assert.IsTrue(controller.LockInDispatchEarly());
                        Assert.AreEqual(expectedBonus, receivedBonus);
                        Assert.AreEqual(stampsBefore + expectedBonus + 1, controller.GetSnapshot().BrassStamps);
                        Assert.AreEqual(RunPhase.CycleSelect, controller.Phase);
                        Assert.AreEqual(2, controller.CycleNumber);
                        exercised = true;
                        break;
                    }
                }

                if (exercised)
                {
                    break;
                }
            }

            Assert.IsTrue(exercised, "Expected at least one seed in 1..400 to hit Cycle 1 quota early and lock in.");
        }
    }
}
