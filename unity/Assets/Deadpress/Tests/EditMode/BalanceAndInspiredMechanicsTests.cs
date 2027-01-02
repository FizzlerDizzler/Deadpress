using System;
using System.Collections.Generic;
using Deadpress.Core;
using Deadpress.Core.Analysis;
using NUnit.Framework;

namespace Deadpress.Tests.EditMode
{
    public sealed class BalanceAndInspiredMechanicsTests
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

        [Test]
        public void AuditFixes_LeftHandPenalties_EnforceRackCapCrucibleLockAndFumble()
        {
            VerticalSliceRunController ctrl = new VerticalSliceRunController();
            ctrl.StartNewRun(123u);
            Assert.AreEqual(6, ctrl.GetSnapshot().MaxActiveUnassignedDieSlots);

            // Sever 4 Left digits -> 1 functional digit remaining: Rack cap = 2, CrucibleDisabled = true, StampFumble = 1.
            ctrl.Hands.SeverDigit(HandSide.Left, 4);
            ctrl.Hands.SeverDigit(HandSide.Left, 3);
            ctrl.Hands.SeverDigit(HandSide.Left, 2);
            ctrl.Hands.SeverDigit(HandSide.Left, 1);

            SliceSnapshot snap = ctrl.GetSnapshot();
            Assert.AreEqual(2, snap.MaxActiveUnassignedDieSlots);
            Assert.IsTrue(snap.HandPenalties.CrucibleDisabled);
            Assert.AreEqual(1, snap.HandPenalties.StampFumble);

            // Shaving/tempering blocked when left hand crippled (no free crucible action armed).
            Assert.IsFalse(ctrl.ShaveDrumMatrix(0));
            Assert.IsFalse(ctrl.TemperDrumCell(0, DrumCellTemperKind.WetProof));
        }

        [Test]
        public void AuditFixes_Wall4Breaker_ShortCircuitsWrongOrderAndWinsOnExactSequence()
        {
            VerticalSliceRunController ctrl = new VerticalSliceRunController();
            ctrl.StartNewRun(42u);
            ctrl.SelectCycleMode(CycleMode.FullPress);

            // Simulate recovering 3 Archive Fuses via reflection-free path? Use private field? No, test through Dispatch or expected seq check.
            // Use CampaignCatalog + deterministic controller run to verify short-circuit behavior via EscapeCipherHunter or direct helper:
            IReadOnlyList<int> expected = ctrl.GetSnapshot().BreakerState.ExpectedSequence;
            // Drive a run until 3 fuses recovered using a cipher-hunting loop.
            bool verified = false;
            for (uint seed = 1; seed <= 300 && !verified; seed++)
            {
                VerticalSliceRunController c = new VerticalSliceRunController();
                c.SelectShiftLoadout(ShiftLoadoutId.UndergroundSaboteur);
                c.StartNewRun(seed);
                bool shortCircuited = false;
                c.BreakerShortCircuited += () => shortCircuited = true;

                int safety = 0;
                while (c.Phase != RunPhase.Victory && c.Phase != RunPhase.GameOver && safety < 500)
                {
                    safety += 1;
                    SliceSnapshot s = c.GetSnapshot();
                    if (s.BreakerState.FusesRecovered >= 3 && s.Phase != RunPhase.GuillotineChoice)
                    {
                        IReadOnlyList<int> seq = s.BreakerState.ExpectedSequence;
                        // Intentionally slot WRONG order (swap first two).
                        Assert.IsTrue(c.SlotBreakerFuse(seq[1]));
                        Assert.IsTrue(c.SlotBreakerFuse(seq[0]));
                        Assert.IsTrue(c.SlotBreakerFuse(seq[2]));
                        Assert.IsFalse(c.TriggerBreakerOverride(), "Wrong cipher order must short-circuit, not win!");
                        Assert.IsTrue(shortCircuited);
                        Assert.AreEqual(0, c.GetSnapshot().BreakerState.SlottedOrder.Count);
                        Assert.Greater(c.GetSnapshot().RedactedWeightBonus, 0.7f);

                        // Now slot EXACT order -> TrueVictory!
                        Assert.IsTrue(c.SlotBreakerFuse(seq[0]));
                        Assert.IsTrue(c.SlotBreakerFuse(seq[1]));
                        Assert.IsTrue(c.SlotBreakerFuse(seq[2]));
                        Assert.IsTrue(c.TriggerBreakerOverride());
                        Assert.AreEqual(RunPhase.TrueVictory, c.Phase);
                        verified = true;
                        break;
                    }

                    if (c.Phase == RunPhase.CycleSelect)
                    {
                        c.SelectCycleMode(CycleMode.FullPress);
                    }
                    else if (c.Phase == RunPhase.ReadyToPull || c.Phase == RunPhase.Overtime)
                    {
                        PullResult pr = c.PullPress();
                        if (pr != null) c.CompletePullAnimation();
                    }
                    else if (c.Phase == RunPhase.GuillotineChoice)
                    {
                        int[] idx = c.Hands.AllFunctionalIndices(HandSide.Left);
                        if (idx.Length == 0) idx = c.Hands.AllFunctionalIndices(HandSide.Right);
                        HandSide hs = c.Hands.LeftFunctionalCount > 0 ? HandSide.Left : HandSide.Right;
                        c.ChooseGuillotineSever(hs, idx[idx.Length - 1]);
                    }
                    else if (c.Phase == RunPhase.DispatchBoard)
                    {
                        DispatchNodeOffer pick = s.DispatchOffers[0];
                        for (int i = 0; i < s.DispatchOffers.Count; i++)
                        {
                            if (s.DispatchOffers[i].GrantsArchiveFuse)
                            {
                                pick = s.DispatchOffers[i];
                                break;
                            }
                        }
                        c.SelectDispatchRoute(pick.NodeId);
                    }
                    else if (c.Phase == RunPhase.EditionCleared)
                    {
                        c.ContinueAfterProofCheck();
                    }
                    else
                    {
                        c.CompletePullAnimation();
                    }
                }
            }
            Assert.IsTrue(verified, "Expected at least one seed to verify wrong-order short-circuit and exact-order TrueVictory.");
        }

        [Test]
        public void Inspired_MatrixShaving_ThinsLowTierWeightsDeterministically()
        {
            GlyphDef fleuron = StarterCatalog.GetGlyph(GlyphId.Fleuron);
            GlyphDef section = StarterCatalog.GetGlyph(GlyphId.SectionMark);
            float baseF = PressResolver.ComputeEffectiveGlyphWeight(fleuron, 0f, 0);
            float shavedF = PressResolver.ComputeEffectiveGlyphWeight(fleuron, 0f, 2);
            float maxShavedF = PressResolver.ComputeEffectiveGlyphWeight(fleuron, 0f, 10);
            float shavedS = PressResolver.ComputeEffectiveGlyphWeight(section, 0f, 3);

            Assert.Less(shavedF, baseF);
            Assert.AreEqual(PressConstants.MinShavedGlyphWeight, maxShavedF, 0.0001f);
            Assert.Less(shavedS, PressResolver.ComputeEffectiveGlyphWeight(section, 0f, 0));

            // Blackout odds analytical helper returns bounded probability in [0, 1].
            float bo = PressResolver.EstimateNextPullBlackoutChance(
                new bool[5],
                null,
                0f,
                new[] { 0, 0, 0, 0, 0 },
                null,
                false);
            Assert.Greater(bo, 0f);
            Assert.Less(bo, 0.25f);
        }

        [Test]
        public void Inspired_TemperedDrumCells_WetProofGildedFoilAndAcidEtchResolve()
        {
            GlyphId[] grid = MakeNoiseGrid();
            // 4-in-a-row on row 1 (col 0..3) with Ampersand (base 6)
            SetCell(grid, 0, 1, GlyphId.Ampersand);
            SetCell(grid, 1, 1, GlyphId.Ampersand);
            SetCell(grid, 2, 1, GlyphId.Ampersand);
            SetCell(grid, 3, 1, GlyphId.Ampersand);
            // Put Sunburst (18) above (0,1) at (0,0) for WetProof bleed (+9).
            SetCell(grid, 0, 0, GlyphId.Sunburst);

            DrumCellTemperKind[] tempers = new DrumCellTemperKind[PressConstants.CellCount];
            tempers[0 * PressConstants.Rows + 0] = DrumCellTemperKind.WetProof;
            tempers[1 * PressConstants.Rows + 1] = DrumCellTemperKind.GildedFoil;
            tempers[2 * PressConstants.Rows + 1] = DrumCellTemperKind.AcidEtch;

            ScoredSheet plain = PressResolver.ScoreGrid(grid);
            ScoredSheet tempered = PressResolver.ScoreGrid(
                grid, 1.0f, 1.0f, PressConstants.TotalDigits, null, null, null, 0, false, 3,
                null, false, false, 0, 0, false, false, false, false, tempers);

            Assert.Greater(tempered.WetProofBonusImpressions, 0);
            Assert.GreaterOrEqual(tempered.GildedFoilStampsMinted, 1);
            Assert.GreaterOrEqual(tempered.AcidEtchTriggeredCount, 1);
            Assert.Greater(tempered.CorrodedTemperSlots.Count, 0);
            Assert.Greater(tempered.RawImpressions, plain.RawImpressions);
        }

        [Test]
        public void Inspired_IndexingRatchet_AdvancesDrumNotchRescoresAndAddsLatentJamHeat()
        {
            VerticalSliceRunController ctrl = new VerticalSliceRunController();
            ctrl.StartNewRun(55u);
            ctrl.SelectCycleMode(CycleMode.FullPress);
            PullResult pr = ctrl.PullPress();
            ctrl.CompletePullAnimation();
            Assert.IsNotNull(pr);

            int beforeOff = ctrl.GetSnapshot().DrumStopOffsets[0];
            Assert.IsTrue(ctrl.GetSnapshot().CanUseIndexingRatchet);
            Assert.IsTrue(ctrl.NudgeColumnIndex(0));

            SliceSnapshot after = ctrl.GetSnapshot();
            Assert.AreEqual((beforeOff + 1) % PressConstants.DrumSlotCount, after.DrumStopOffsets[0]);
            Assert.IsFalse(after.CanUseIndexingRatchet);
            Assert.GreaterOrEqual(after.LatentRatchetJamHeat, PressConstants.IndexingNudgeLatentJamHeat - 0.0001f);
            Assert.IsFalse(ctrl.NudgeColumnIndex(1), "Indexing Ratchet must be strictly once per cycle.");
        }

        [Test]
        public void Inspired_PriorOperatorGalleyTag_SerializesAndSurfacesInDispatch()
        {
            OperatorMemorialStore.Clear();
            OperatorMemorialRecord rec = new OperatorMemorialRecord(
                "OP-4412",
                4,
                10,
                "boiler_governor",
                "Boiler Governor",
                TypeDieArchetype.Pressure,
                TypeDieEffectKind.BoilerGovernor,
                TypeDieEffectKind.HeavyFlywheel,
                "Heavy Flywheel",
                "TAG OP-4412 -- KEEP BOILER GOVERNOR.");
            string line = OperatorMemorialStore.SerializeToTabLine(rec);
            Assert.IsTrue(OperatorMemorialStore.TryParseTabLine(line, out OperatorMemorialRecord parsed));
            Assert.AreEqual("OP-4412", parsed.OperatorSerial);
            Assert.AreEqual(TypeDieEffectKind.HeavyFlywheel, parsed.SecondaryEffect);

            OperatorMemorialStore.CurrentUnclaimed = parsed;
            DispatchNodeOffer[] offers = CampaignCatalog.RollDispatchOffers(77u, 2, 0, 0);
            bool foundParcel = false;
            for (int i = 0; i < offers.Length; i++)
            {
                if (offers[i].Kind == DispatchRouteKind.RecoveredOperatorParcel && offers[i].MemorialHeirloom != null)
                {
                    foundParcel = true;
                    break;
                }
            }
            OperatorMemorialStore.Clear();
            Assert.IsTrue(foundParcel, "Expected unclaimed Operator Memorial to appear on Act II+ Dispatch board.");
        }

        [Test]
        public void AuditFixes_BenzineRag_RescoresScrubbedSheetAndCreditsImpressions()
        {
            bool tested = false;
            for (uint seed = 1; seed <= 400 && !tested; seed++)
            {
                VerticalSliceRunController ctrl = new VerticalSliceRunController();
                ctrl.SelectShiftLoadout(ShiftLoadoutId.UndergroundSaboteur); // starts with BenzineRag
                ctrl.StartNewRun(seed);
                ctrl.SelectCycleMode(CycleMode.FullPress);
                for (int p = 0; p < 5 && (ctrl.Phase == RunPhase.ReadyToPull || ctrl.Phase == RunPhase.Overtime); p++)
                {
                    PullResult res = ctrl.PullPress();
                    ctrl.CompletePullAnimation();
                    if (res != null && !res.LeverJammed && res.RedactedCount >= 1 && res.RedactedCount <= 2 && ctrl.Phase == RunPhase.ReadyToPull)
                    {
                        int impBefore = ctrl.GetSnapshot().TotalCurrentImpressions;
                        Assert.IsTrue(ctrl.UseSundry(0));
                        SliceSnapshot after = ctrl.GetSnapshot();
                        Assert.Greater(after.TotalCurrentImpressions, impBefore, "BenzineRag must credit re-scored/scrubbed Impressions.");
                        Assert.AreEqual(0, after.LastPull.RedactedCount);
                        tested = true;
                        break;
                    }
                }
            }
            Assert.IsTrue(tested, "Expected at least one seed to land 1-2 Redacted Bars to verify BenzineRag re-score.");
        }

        [Test]
        public void BalanceAnalyzer_600RunsMultiPolicy_ZeroSoftLocksAndProducesAttributionReport()
        {
            BalanceAuditReport report = DeadpressBalanceSimulator.RunAudit(600, 192400u);
            Assert.AreEqual(600, report.TotalRuns);
            Assert.AreEqual(0, report.SoftLockCount, "Expected zero soft-locks across 600 multi-policy runs.");
            Assert.AreEqual(6, report.PolicyRows.Count);
            Assert.AreEqual(3, report.LoadoutRows.Count);
            Assert.Greater(report.ItemRows.Count, 20);
            Assert.Greater(report.Mechanics.TotalIndexingNudges, 0);

            string md = DeadpressBalanceSimulator.FormatMarkdownReport(report);
            string json = DeadpressBalanceSimulator.FormatJsonReport(report);
            Assert.IsTrue(md.Contains("Bot Policy Performance"));
            Assert.IsTrue(json.Contains("\"totalRuns\": 600"));
        }
    }
}
