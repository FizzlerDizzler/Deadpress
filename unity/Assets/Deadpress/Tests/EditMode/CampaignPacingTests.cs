using System;
using System.Collections.Generic;
using Deadpress.Core;
using NUnit.Framework;

namespace Deadpress.Tests.EditMode
{
    public sealed class CampaignPacingTests
    {
        private static GlyphId[] MakeNoiseGrid()
        {
            return new[]
            {
                GlyphId.Fleuron, GlyphId.SectionMark, GlyphId.Ampersand,
                GlyphId.Dagger, GlyphId.WireBolt, GlyphId.Sunburst,
                GlyphId.Asterism, GlyphId.DoubleDagger, GlyphId.Fleuron,
                GlyphId.SectionMark, GlyphId.Ampersand, GlyphId.Dagger,
                GlyphId.WireBolt, GlyphId.Sunburst, GlyphId.Asterism
            };
        }

        private static void SetCell(GlyphId[] grid, int col, int row, GlyphId glyph)
        {
            grid[col * PressConstants.Rows + row] = glyph;
        }

        private static GraftedDieSlot MakeGrafted(string dieId, int col = 0, int drumSlot = 0)
        {
            TypeDieDef def = StarterCatalog.GetTypeDie(dieId);
            return new GraftedDieSlot(col, drumSlot, def.Id, def.Name, def.Archetype, def.EffectKind, def.Description);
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

        private static void ClearPendingGuillotine(VerticalSliceRunController controller, HandSide preferredSide)
        {
            int safety = 0;
            while (controller.Phase == RunPhase.GuillotineChoice && safety < 16)
            {
                safety += 1;
                HandSide side = preferredSide;
                int[] indices = controller.Hands.AllFunctionalIndices(side);
                if (indices.Length == 0)
                {
                    side = preferredSide == HandSide.Right ? HandSide.Left : HandSide.Right;
                    indices = controller.Hands.AllFunctionalIndices(side);
                }
                controller.ChooseGuillotineSever(side, indices[indices.Length - 1]);
            }
        }

        [Test]
        public void CampaignCatalog_QuotasAndHoldCurve_MatchDesignSpec()
        {
            Assert.AreEqual(8, PressConstants.TotalEditions);
            Assert.AreEqual(4, PressConstants.TypeDieOffersPerEdition);
            Assert.AreEqual(3, PressConstants.MaxSundrySlots);
            Assert.AreEqual(3, PressConstants.TotalFusesForEscape);

            int[] expectedQuotas = { 240, 400, 620, 960, 1480, 2250, 3450, 5200 };
            for (int ed = 1; ed <= 8; ed++)
            {
                Assert.AreEqual(expectedQuotas[ed - 1], StarterCatalog.GetEditionQuota(ed).FinalQuota);
            }
            Assert.AreEqual((int)Math.Round(5200 * 1.48f, MidpointRounding.AwayFromZero), StarterCatalog.GetEditionQuota(9).FinalQuota);

            float[] expectedJam = { 0f, 0.01f, 0.11f, 0.27f, 0.48f, 0.79f };
            for (int h = 0; h <= 5; h++)
            {
                Assert.AreEqual(expectedJam[h], StarterCatalog.HoldJamByCount[h], 0.0001f);
            }

            Assert.AreEqual(10, (int)RunPhase.DispatchBoard);
            Assert.AreEqual(11, (int)RunPhase.TrueVictory);
            Assert.AreEqual(8, CampaignCatalog.Sundries.Count);
            Assert.AreEqual(5, CampaignCatalog.LivingSlugs.Count);
            Assert.AreEqual(3, CampaignCatalog.ShiftLoadouts.Count);
        }

        [Test]
        public void NewTypeDies_AllTwelveResolveEffectsCorrectly()
        {
            // Pressure dies: HeavyFlywheel, PneumaticAccumulator, RotaryCamshaft, CrimsonFountain
            GraftedDieSlot[] pressureDies =
            {
                MakeGrafted("heavy_flywheel", 0, 0),
                MakeGrafted("pneumatic_accumulator", 1, 0),
                MakeGrafted("rotary_camshaft", 2, 0),
                MakeGrafted("crimson_fountain", 3, 0)
            };
            PullResult p2 = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(101u),
                PullIndex = 2,
                CyclePullIndex = 2,
                Pressure = 2,
                ClampsOwned = 4,
                HeldColumns = new[] { true, false, false, false, false },
                GraftedDies = pressureDies,
                IsBloodInkOverdrive = true,
                SkipJamCheck = true
            });
            // HeavyFlywheel (+1) + PneumaticAccumulator (+3 unheld clamps) + RotaryCamshaft (+2 even) + CrimsonFountain (+1) = +7
            Assert.AreEqual(7, p2.DiePressureBonus);

            // InkScaling: GildedMastheadBlock (x1.35 on 5+ cell), CarbonPaperMatrix (+3 Wire/Sun/Ast), ProofreadersLoupe (+0.20x/hold)
            GlyphId[] row5 = MakeNoiseGrid();
            for (int c = 0; c < 5; c++)
            {
                SetCell(row5, c, 1, GlyphId.WireBolt);
            }
            ScoredSheet inkBoosted = PressResolver.ScoreGrid(
                row5,
                1.0f,
                1.0f,
                PressConstants.TotalDigits,
                new[]
                {
                    TypeDieEffectKind.GildedMastheadBlock,
                    TypeDieEffectKind.CarbonPaperMatrix,
                    TypeDieEffectKind.ProofreadersLoupe
                },
                null,
                null,
                2);
            // ProofreadersLoupe adds +0.40x -> 1.40x EditionMult
            // (Row3 x3 = 30 + Row4 x2 = 40 + Row5 x1 * 1.35 Gilded = 47.25) * 1.40 = 164.15 -> 164
            Assert.AreEqual(1.40f, inkBoosted.EffectiveEditionMult, 0.0001f);
            Assert.AreEqual(164, inkBoosted.RawImpressions);

            // CrucibleFlesh: HotLeadMold (+15 flat w/ prosthetic), BoneSawGauge (+0.12x/severed), CrimsonFountain (+10 flat overdrive)
            GlyphId[] simpleHit = MakeNoiseGrid();
            SetCell(simpleHit, 0, 0, GlyphId.Fleuron);
            SetCell(simpleHit, 1, 0, GlyphId.Fleuron);
            SetCell(simpleHit, 2, 0, GlyphId.Fleuron);
            ScoredSheet fleshScored = PressResolver.ScoreGrid(
                simpleHit,
                1.0f,
                1.0f,
                PressConstants.TotalDigits,
                new[]
                {
                    TypeDieEffectKind.HotLeadMold,
                    TypeDieEffectKind.BoneSawGauge,
                    TypeDieEffectKind.CrimsonFountain
                },
                null,
                null,
                0,
                false,
                PressConstants.BlackoutThreshold,
                null,
                false,
                false,
                3,
                1,
                true);
            Assert.AreEqual(1.36f, fleshScored.EffectiveEditionMult, 0.0001f);
            Assert.AreEqual(25, fleshScored.FlatDieBonusImpressions);

            // Sabotage: BlackoutCondenser (+25 & +1 stamp on 2 Redacted), RedactorsPrism (wild Wire/Sun), SeditionistsQuoin (+0.35x on 0 hold)
            GlyphId[] wirePrism = MakeNoiseGrid();
            SetCell(wirePrism, 0, 0, GlyphId.WireBolt);
            SetCell(wirePrism, 1, 0, GlyphId.RedactedBar);
            SetCell(wirePrism, 2, 0, GlyphId.WireBolt);
            SetCell(wirePrism, 4, 2, GlyphId.RedactedBar);
            ScoredSheet sabScored = PressResolver.ScoreGrid(
                wirePrism,
                1.0f,
                1.0f,
                PressConstants.TotalDigits,
                new[]
                {
                    TypeDieEffectKind.BlackoutCondenser,
                    TypeDieEffectKind.RedactorsPrism,
                    TypeDieEffectKind.SeditionistsQuoin
                },
                null,
                null,
                0,
                false,
                PressConstants.BlackoutThreshold,
                null,
                false,
                false,
                0,
                0,
                false,
                true);
            Assert.IsTrue(sabScored.BlackoutCondenserTriggered);
            Assert.AreEqual(1.35f, sabScored.EffectiveEditionMult, 0.0001f);
            Assert.AreEqual(1, sabScored.PatternHits.Count);
            Assert.AreEqual(25, sabScored.FlatDieBonusImpressions);
        }

        [Test]
        public void ActThreeDecrees_BlackoutQuotaTaxAndMartialLockdownSeal_Apply()
        {
            CensorDecreeDef quotaTax = StarterCatalog.GetCensorDecree(CensorDecreeId.BlackoutQuotaTax);
            GlyphId[] row4 = MakeNoiseGrid();
            for (int c = 0; c < 4; c++)
            {
                SetCell(row4, c, 0, GlyphId.Ampersand);
            }
            ScoredSheet baseSheet = PressResolver.ScoreGrid(row4);
            ScoredSheet taxedSheet = PressResolver.ScoreGrid(row4, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, quotaTax);
            Assert.Greater(taxedSheet.RawImpressions, baseSheet.RawImpressions);

            CensorDecreeDef seal = StarterCatalog.GetCensorDecree(CensorDecreeId.MartialLockdownSeal);
            ClampJamState jam = PressResolver.GetClampJamState(5, new[] { true, true, true, true, true }, false, seal);
            Assert.AreEqual(3, jam.ClampsOwned);
            Assert.AreEqual(3, jam.HeldCount);
        }

        [Test]
        public void DualEtchingGraft_AndColumnBlessings_StackEffectsProperly()
        {
            // Verify 2/2 secondary effect resolution in PressResolver
            GraftedDieSlot dual = new GraftedDieSlot(
                1,
                2,
                "boiler_governor",
                "Boiler Governor",
                TypeDieArchetype.Pressure,
                TypeDieEffectKind.BoilerGovernor,
                "+1 Pressure.",
                TypeDieEffectKind.HeavyFlywheel,
                "Heavy Flywheel");
            PullResult p2 = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(50u),
                PullIndex = 2,
                CyclePullIndex = 2,
                Pressure = 1,
                GraftedDies = new[] { dual },
                SkipJamCheck = true
            });
            Assert.AreEqual(2, p2.DiePressureBonus);

            // Column blessing: HoldHeatMinusFour and BaseValuePlusOne
            ColumnBlessingKind[] blessings =
            {
                ColumnBlessingKind.BaseValuePlusOne,
                ColumnBlessingKind.HoldHeatMinusFour,
                ColumnBlessingKind.None,
                ColumnBlessingKind.None,
                ColumnBlessingKind.None
            };
            ClampJamState blessedJam = PressResolver.GetClampJamState(
                2,
                new[] { false, true, false, false, false },
                false,
                null,
                0f,
                blessings);
            Assert.AreEqual(0f, blessedJam.JamChance, 0.0001f);

            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.Fleuron);
            SetCell(grid, 1, 0, GlyphId.Fleuron);
            SetCell(grid, 2, 0, GlyphId.Fleuron);
            ScoredSheet plain = PressResolver.ScoreGrid(grid);
            ScoredSheet blessed = PressResolver.ScoreGrid(grid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, null, 0, false, 3, blessings);
            Assert.AreEqual(plain.RawImpressions + 1, blessed.RawImpressions);
        }

        [Test]
        public void LivingSlugs_AllFiveEffects_TriggerCleanly()
        {
            LivingSlugInstance[] slugs =
            {
                new LivingSlugInstance(LivingSlugId.Proofreader, "slug_proofreader", "The Proofreader", "desc", 0, 0),
                new LivingSlugInstance(LivingSlugId.SeditiousAmpersand, "slug_seditious_amp", "The Seditious Ampersand", "desc"),
                new LivingSlugInstance(LivingSlugId.BlankLead, "slug_blank_lead", "The Blank Lead", "desc"),
                new LivingSlugInstance(LivingSlugId.LinotypeWidow, "slug_linotype_widow", "The Linotype Widow", "desc"),
                new LivingSlugInstance(LivingSlugId.CensorsMole, "slug_censors_mole", "The Censor's Mole", "desc")
            };

            // BlankLead echoes BoilerGovernor (+1) => +2 total Pressure die bonus
            PullResult echoPull = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(33u),
                PullIndex = 1,
                Pressure = 0,
                GraftedDies = new[] { MakeGrafted("boiler_governor", 4, 9) },
                ActiveSlugs = slugs,
                BreakerExpectedSequence = new[] { 2, 0, 1 },
                SkipJamCheck = true
            });
            Assert.AreEqual(2, echoPull.DiePressureBonus);

            // SeditiousAmpersand + CensorsMole + ComboTier check
            GlyphId[] ampAndBars = MakeNoiseGrid();
            SetCell(ampAndBars, 0, 0, GlyphId.Ampersand);
            SetCell(ampAndBars, 1, 0, GlyphId.Ampersand);
            SetCell(ampAndBars, 2, 0, GlyphId.Ampersand);
            SetCell(ampAndBars, 3, 2, GlyphId.RedactedBar);
            SetCell(ampAndBars, 4, 2, GlyphId.RedactedBar);
            ScoredSheet slugSheet = PressResolver.ScoreGrid(
                ampAndBars,
                1.0f,
                1.0f,
                PressConstants.TotalDigits,
                null,
                null,
                null,
                0,
                false,
                3,
                null,
                false,
                false,
                0,
                0,
                false,
                false,
                true,
                true);
            Assert.IsTrue(slugSheet.SeditiousAmpTriggered);
            Assert.AreEqual(2, slugSheet.MoleConvertedCount);
            // Ampersand 6 * 1.75 = 10.5 -> 11 + 2 * 18 = 47
            Assert.AreEqual(47, slugSheet.RawImpressions);
            Assert.AreEqual(1, slugSheet.ComboTier);

            // LinotypeWidow dead pull mints +1 stamp (guaranteed zero-pattern grid with no Dagger-pair diagonal)
            GlyphId[] deadGrid = MakeNoiseGrid();
            SetCell(deadGrid, 2, 1, GlyphId.Sunburst);
            PullResult deadPull = PressResolver.ResolvePull(new PressPullRequest
            {
                Rng = new SeededRng(88u),
                PullIndex = 1,
                Pressure = 0,
                ClampsOwned = 5,
                HeldColumns = new[] { true, true, true, true, true },
                PreviousGrid = deadGrid,
                ActiveSlugs = slugs,
                SkipJamCheck = true
            });
            Assert.AreEqual(0, deadPull.PatternHits.Count);
            Assert.IsTrue(deadPull.WidowTriggered);
            Assert.AreEqual(1, deadPull.BonusStampsEarned);
            Assert.IsNotEmpty(deadPull.ActiveSlugSpeechLine);
        }

        [Test]
        public void Sundries_BurnisherAndRagPaperAndLoadouts_WorkEndToEnd()
        {
            // Check 3 Loadouts initialize expected traits
            VerticalSliceRunController std = new VerticalSliceRunController();
            std.SelectShiftLoadout(ShiftLoadoutId.NightDeskStandard);
            std.StartNewRun(11u);
            Assert.AreEqual(10, std.GetSnapshot().TotalFunctionalDigits);
            Assert.AreEqual(2, std.GetSnapshot().ClampsOwned);
            Assert.AreEqual(SundryId.KeroseneFlask, std.GetSnapshot().OwnedSundries[0].Id);
            Assert.IsTrue(std.UseSundry(0));
            Assert.IsTrue(std.GetSnapshot().KeroseneArmed);

            VerticalSliceRunController vet = new VerticalSliceRunController();
            vet.SelectShiftLoadout(ShiftLoadoutId.IronHandVeteran);
            vet.StartNewRun(11u);
            Assert.AreEqual(9, vet.Hands.LeftIntactCount + vet.Hands.RightIntactCount);
            Assert.AreEqual(1.15f, vet.GetSnapshot().BloodInkMult, 0.0001f);
            Assert.AreEqual(1, vet.GetSnapshot().JamShieldChargesRemaining);
            Assert.AreEqual(SundryId.LeadRation, vet.GetSnapshot().OwnedSundries[0].Id);

            VerticalSliceRunController sab = new VerticalSliceRunController();
            sab.SelectShiftLoadout(ShiftLoadoutId.UndergroundSaboteur);
            sab.StartNewRun(11u);
            Assert.AreEqual(3, sab.GetSnapshot().ClampsOwned);
            Assert.AreEqual(1, sab.GetSnapshot().GraftedDies.Count);
            Assert.AreEqual("censors_razor", sab.GetSnapshot().GraftedDies[0].DieId);
            Assert.AreEqual(SundryId.BenzineRag, sab.GetSnapshot().OwnedSundries[0].Id);
            Assert.GreaterOrEqual(sab.GetSnapshot().RedactedWeightBonus, 0.5f);

            // Check Burnisher retriggers top horizontal/diagonal pattern
            GlyphId[] grid = MakeNoiseGrid();
            SetCell(grid, 0, 0, GlyphId.Sunburst);
            SetCell(grid, 1, 0, GlyphId.Sunburst);
            SetCell(grid, 2, 0, GlyphId.Sunburst);
            SetCell(grid, 3, 0, GlyphId.Sunburst);
            ScoredSheet normal = PressResolver.ScoreGrid(grid);
            ScoredSheet burnished = PressResolver.ScoreGrid(
                grid,
                1.0f,
                1.0f,
                PressConstants.TotalDigits,
                null,
                null,
                null,
                0,
                false,
                3,
                null,
                true);
            Assert.IsTrue(burnished.BurnisherRetriggered);
            Assert.AreEqual(normal.PatternHits.Count + 1, burnished.PatternHits.Count);
            Assert.Greater(burnished.RawImpressions, normal.RawImpressions);
        }

        [Test]
        public void DispatchOffers_GuaranteeArchiveFusesAcrossCampaign_AndComboTierFourTriggers()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                bool ed2HasFuse = false;
                bool ed4HasFuse = false;
                bool ed6HasFuse = false;
                foreach (DispatchNodeOffer o in CampaignCatalog.RollDispatchOffers(seed, 2, 0, 0))
                {
                    if (o.GrantsArchiveFuse) ed2HasFuse = true;
                }
                foreach (DispatchNodeOffer o in CampaignCatalog.RollDispatchOffers(seed, 4, 1, 0))
                {
                    if (o.GrantsArchiveFuse) ed4HasFuse = true;
                }
                foreach (DispatchNodeOffer o in CampaignCatalog.RollDispatchOffers(seed, 6, 2, 0))
                {
                    if (o.GrantsArchiveFuse) ed6HasFuse = true;
                }
                Assert.IsTrue(ed2HasFuse && ed4HasFuse && ed6HasFuse, "Seed " + seed + " must offer Archive Sub-Vault on Ed 2/4/6.");
            }

            GlyphId[] full = new GlyphId[PressConstants.CellCount];
            for (int i = 0; i < full.Length; i++)
            {
                full[i] = GlyphId.Asterism;
            }
            ScoredSheet mast = PressResolver.ScoreGrid(full);
            Assert.AreEqual(4, mast.ComboTier);
            Assert.AreEqual(15, mast.TotalCellsScored);
        }

        [Test]
        public void Wall4BreakerEscape_AndEndlessOvertime_FunctionCleanly()
        {
            bool testedTrueEnding = false;
            bool testedEndless = false;

            for (uint seed = 1; seed <= 400 && (!testedTrueEnding || !testedEndless); seed++)
            {
                VerticalSliceRunController ctrl = new VerticalSliceRunController();
                ctrl.SelectShiftLoadout(ShiftLoadoutId.UndergroundSaboteur);
                ctrl.StartNewRun(seed);
                bool trueFired = false;
                ctrl.TrueEndingTriggered += () => trueFired = true;

                int safety = 0;
                while (ctrl.Phase != RunPhase.Victory && ctrl.Phase != RunPhase.TrueVictory && ctrl.Phase != RunPhase.GameOver && safety < 500)
                {
                    safety += 1;
                    RunSmartBotStep(ctrl, preferFuses: !testedTrueEnding);
                    if (!testedTrueEnding && ctrl.GetSnapshot().BreakerState.FusesRecovered == 3 && !ctrl.GetSnapshot().BreakerState.OverrideReady)
                    {
                        IReadOnlyList<int> seq = ctrl.GetSnapshot().BreakerState.ExpectedSequence;
                        Assert.IsTrue(ctrl.SlotBreakerFuse(seq[0]));
                        Assert.IsTrue(ctrl.SlotBreakerFuse(seq[1]));
                        Assert.IsTrue(ctrl.SlotBreakerFuse(seq[2]));
                        Assert.IsTrue(ctrl.GetSnapshot().BreakerState.SequenceCorrect);
                        Assert.IsTrue(ctrl.GetSnapshot().BreakerState.OverrideReady);
                        Assert.IsTrue(ctrl.TriggerBreakerOverride());
                        Assert.AreEqual(RunPhase.TrueVictory, ctrl.Phase);
                        Assert.IsTrue(ctrl.GetSnapshot().IsTrueEnding);
                        Assert.IsTrue(trueFired);
                        testedTrueEnding = true;
                        break;
                    }
                }

                if (!testedEndless && ctrl.Phase == RunPhase.Victory)
                {
                    Assert.IsTrue(ctrl.EnterEndlessOvertime());
                    Assert.IsTrue(ctrl.GetSnapshot().IsEndlessOvertime);
                    Assert.AreEqual(9, ctrl.EditionNumber);
                    Assert.AreEqual(StarterCatalog.GetEditionQuota(9).FinalQuota, ctrl.GetSnapshot().Quota.FinalQuota);
                    testedEndless = true;
                }
            }

            Assert.IsTrue(testedTrueEnding, "Expected at least one seed in 1..400 to trigger True Ending via 3 Archive Fuses.");
            Assert.IsTrue(testedEndless, "Expected at least one seed in 1..400 to clear Edition 8 and enter Endless Overtime.");
        }

        [Test]
        public void MonteCarloPacing_200RunsAcrossThreeLoadouts_NoSoftLocksAndViablePacing()
        {
            const int totalRuns = 200;
            ShiftLoadoutId[] loadouts =
            {
                ShiftLoadoutId.NightDeskStandard,
                ShiftLoadoutId.IronHandVeteran,
                ShiftLoadoutId.UndergroundSaboteur
            };

            int[] winsByLoadout = new int[3];
            int[] runsByLoadout = new int[3];
            List<int> deepRunPulls = new List<int>();
            List<int> winningPulls = new List<int>();
            int totalWins = 0;

            for (int r = 0; r < totalRuns; r++)
            {
                int loadoutIdx = r % 3;
                ShiftLoadoutId loadout = loadouts[loadoutIdx];
                runsByLoadout[loadoutIdx] += 1;

                VerticalSliceRunController ctrl = new VerticalSliceRunController();
                ctrl.SelectShiftLoadout(loadout);
                ctrl.StartNewRun((uint)(1000 + r * 37));

                int safety = 0;
                while (ctrl.Phase != RunPhase.Victory
                    && ctrl.Phase != RunPhase.TrueVictory
                    && ctrl.Phase != RunPhase.GameOver
                    && safety < 600)
                {
                    safety += 1;
                    RunSmartBotStep(ctrl, preferFuses: false);
                }

                Assert.Less(safety, 600, "Run " + r + " exceeded safety loop cap (possible soft-lock).");
                SliceSnapshot end = ctrl.GetSnapshot();

                if (end.Phase == RunPhase.Victory || end.Phase == RunPhase.TrueVictory)
                {
                    totalWins += 1;
                    winsByLoadout[loadoutIdx] += 1;
                    winningPulls.Add(end.TotalPullsThisRun);
                    deepRunPulls.Add(end.TotalPullsThisRun);
                }
                else if (end.EditionNumber >= 7)
                {
                    deepRunPulls.Add(end.TotalPullsThisRun);
                }
            }

            Assert.Greater(totalWins, 0, "Expected smart bot to win at least some 8-Edition runs.");
            Assert.Greater(winsByLoadout[0], 0, "NightDeskStandard must have non-zero wins.");
            Assert.Greater(winsByLoadout[1], 0, "IronHandVeteran must have non-zero wins.");
            Assert.Greater(winsByLoadout[2], 0, "UndergroundSaboteur must have non-zero wins.");

            double avgWinPulls = 0.0;
            for (int i = 0; i < winningPulls.Count; i++)
            {
                avgWinPulls += winningPulls[i];
            }
            avgWinPulls /= Math.Max(1, winningPulls.Count);

            // Report exact pacing telemetry to NUnit stdout.
            double estMinutes = (avgWinPulls * 9.2 + 12 * 16 + 14 * 15 + 7 * 32) / 60.0;
            TestContext.Out.WriteLine(
                "MonteCarlo 200 runs: wins={0}/{1} ({2:0.0}%), Loadouts=[Std:{3}/{4}, Vet:{5}/{6}, Sab:{7}/{8}], avgWinPulls={9:0.0}, estMin={10:0.0}",
                totalWins,
                totalRuns,
                totalWins * 100.0 / totalRuns,
                winsByLoadout[0], runsByLoadout[0],
                winsByLoadout[1], runsByLoadout[1],
                winsByLoadout[2], runsByLoadout[2],
                avgWinPulls,
                estMinutes);

            Assert.GreaterOrEqual(avgWinPulls, 115.0, "Winning 8-Edition runs are too short: " + avgWinPulls);
            Assert.LessOrEqual(avgWinPulls, 155.0, "Winning 8-Edition runs are too long: " + avgWinPulls);
        }

        private static void RunSmartBotStep(VerticalSliceRunController ctrl, bool preferFuses)
        {
            SliceSnapshot snap = ctrl.GetSnapshot();
            switch (ctrl.Phase)
            {
                case RunPhase.CycleSelect:
                    // Buy strong sundries if space allows
                    if (snap.OwnedSundries.Count < PressConstants.MaxSundrySlots)
                    {
                        for (int i = 0; i < snap.SundryOffers.Count; i++)
                        {
                            SundryOffer so = snap.SundryOffers[i];
                            if (!so.Purchased && so.CanAfford
                                && (so.Id == SundryId.KeroseneFlask || so.Id == SundryId.BoneBurnisher || so.Id == SundryId.LeadRation || so.Id == SundryId.BloodTallowTaper))
                            {
                                ctrl.BuySundry(so.Id);
                                snap = ctrl.GetSnapshot();
                                break;
                            }
                        }
                    }

                    // Buy strong Type-Dies and graft them
                    for (int i = 0; i < snap.TypeDieOffers.Count; i++)
                    {
                        TypeDieOffer offer = snap.TypeDieOffers[i];
                        if (!offer.Purchased && offer.CanAfford && snap.GraftedDies.Count < 14)
                        {
                            if (ctrl.BuyTypeDie(offer.Id))
                            {
                                snap = ctrl.GetSnapshot();
                            }
                        }
                    }

                    while (snap.UnassignedDies.Count > 0)
                    {
                        TypeDieDef die = snap.UnassignedDies[0];
                        int col = snap.GraftedDies.Count % PressConstants.Cols;
                        bool placed = ctrl.GraftTypeDieToColumn(die.Id, col);
                        if (!placed)
                        {
                            break;
                        }
                        snap = ctrl.GetSnapshot();
                    }

                    // Prosthetic if stub exists
                    if (snap.UnSplintedStubCount > 0 && (snap.BrassStamps >= 2 || snap.FreeCrucibleActionArmed))
                    {
                        for (int i = 0; i < snap.Digits.Count; i++)
                        {
                            if (snap.Digits[i].Status == DigitStatus.BandagedStub)
                            {
                                ctrl.CraftCrucibleProsthetic(snap.Digits[i].Side, snap.Digits[i].Index, ProstheticKind.IronKnuckleSplint);
                                snap = ctrl.GetSnapshot();
                                break;
                            }
                        }
                    }

                    // Spend remaining stamps on Pressure / Ink Rail / Clamp upgrades
                    int buySafety = 0;
                    while (snap.BrassStamps >= 2 && buySafety < 8)
                    {
                        buySafety += 1;
                        bool bought = false;
                        if (snap.Pressure < 7)
                        {
                            bought = ctrl.BuyStampUpgrade("cyl_pressure_ring");
                        }
                        else if (snap.EditionMult < 1.9f)
                        {
                            bought = ctrl.BuyStampUpgrade("cyl_ink_rail");
                        }
                        else if (snap.ClampsOwned < 3)
                        {
                            bought = ctrl.BuyStampUpgrade("brass_clamp");
                        }
                        else
                        {
                            bought = ctrl.BuyStampUpgrade(snap.Pressure <= 10 ? "cyl_pressure_ring" : "cyl_ink_rail");
                        }
                        if (!bought)
                        {
                            break;
                        }
                        snap = ctrl.GetSnapshot();
                    }

                    CycleMode mode = (snap.EditionNumber <= 3 && snap.CycleNumber <= 2)
                        ? CycleMode.ShortEdition
                        : CycleMode.FullPress;
                    ctrl.SelectCycleMode(mode);
                    break;

                case RunPhase.ReadyToPull:
                case RunPhase.Overtime:
                    // Use Kerosene or Burnisher when holding or facing Cycle 3
                    snap = ctrl.GetSnapshot();
                    for (int i = 0; i < snap.OwnedSundries.Count; i++)
                    {
                        SundryId id = snap.OwnedSundries[i].Id;
                        if (id == SundryId.KeroseneFlask && !snap.KeroseneArmed && snap.CycleNumber >= 2)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.BoneBurnisher && !snap.BurnisherArmed && snap.CycleNumber == 3)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.LeadRation && snap.CycleNumber == 3)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.BenzineRag && snap.LastPull != null && snap.LastPull.RedactedCount >= 1)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                    }

                    // Tactical early lock-in: cash out near end of cycle if censor blackout risk is high
                    if (ctrl.CanLockInEarly && snap.PullsRemaining == 1 && snap.LastPull != null && snap.LastPull.RedactedWarning)
                    {
                        ctrl.LockInDispatchEarly();
                        break;
                    }

                    // Light smart hold: hold at most 1 matching high-value column if not jammed/disabled
                    snap = ctrl.GetSnapshot();
                    if (snap.CanToggleClamp && snap.LastPull != null && !snap.LastPull.LeverJammed && !snap.LastPull.TriggeredBlackout)
                    {
                        int bestCol = -1;
                        int bestScore = 0;
                        for (int col = 0; col < PressConstants.Cols; col++)
                        {
                            int s = 0;
                            GlyphId g0 = snap.LastPull.GetCell(col, 0);
                            GlyphId g1 = snap.LastPull.GetCell(col, 1);
                            GlyphId g2 = snap.LastPull.GetCell(col, 2);
                            if (g0 == GlyphId.RedactedBar || g1 == GlyphId.RedactedBar || g2 == GlyphId.RedactedBar)
                            {
                                continue;
                            }
                            if (g0 == g1 && g1 == g2) s = 30;
                            else if (g0 == g1 || g1 == g2 || g0 == g2) s = 12;
                            if (s > bestScore)
                            {
                                bestScore = s;
                                bestCol = col;
                            }
                        }
                        if (bestCol >= 0 && bestScore >= 12 && !snap.HeldColumns[bestCol])
                        {
                            ctrl.ToggleClamp(bestCol);
                        }
                    }

                    PullResult res = ctrl.PullPress();
                    if (res != null)
                    {
                        ctrl.CompletePullAnimation();
                    }
                    break;

                case RunPhase.GuillotineChoice:
                    ClearPendingGuillotine(ctrl, HandSide.Left);
                    break;

                case RunPhase.DispatchBoard:
                    DispatchNodeOffer chosen = snap.DispatchOffers[0];
                    for (int i = 0; i < snap.DispatchOffers.Count; i++)
                    {
                        DispatchNodeOffer o = snap.DispatchOffers[i];
                        if (preferFuses && o.GrantsArchiveFuse)
                        {
                            chosen = o;
                            break;
                        }
                        if (!preferFuses && o.Kind == DispatchRouteKind.BoilerSupplyDrop)
                        {
                            chosen = o;
                            break;
                        }
                        if (!preferFuses && o.Kind == DispatchRouteKind.BureauAuditOffice && snap.EditionMult < 1.8f)
                        {
                            chosen = o;
                        }
                    }
                    ctrl.SelectDispatchRoute(chosen.NodeId);
                    break;

                case RunPhase.EditionCleared:
                    ctrl.ContinueAfterProofCheck();
                    break;

                default:
                    ctrl.CompletePullAnimation();
                    break;
            }
        }
    }
}
