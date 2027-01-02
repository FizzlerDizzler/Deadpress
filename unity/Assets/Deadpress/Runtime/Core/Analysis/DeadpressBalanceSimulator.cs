using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Deadpress.Core.Analysis
{
    /// <summary>
    /// Headless, zero-UnityEngine multi-policy Monte Carlo balance &amp; attribution analyzer.
    /// Evaluates progression funnels, loadout/policy win-rate spread, item pick/win-delta outliers,
    /// and usage metrics for Matrix Shaving, Tempered Cells, Indexing Ratchets, Wire Directives,
    /// and Prior Operator Galley Tags.
    /// </summary>
    public static class DeadpressBalanceSimulator
    {
        private sealed class MutableItemStats
        {
            public string Category;
            public string Id;
            public string Name;
            public int OfferedRuns;
            public int PickedRuns;
            public int WinsWhenPicked;
        }

        public static BalanceAuditReport RunAudit(int totalRuns, uint baseSeed = 192400u)
        {
            int safeRuns = Math.Max(6, totalRuns);
            BalanceAuditReport report = new BalanceAuditReport();
            report.TotalRuns = safeRuns;

            BotPolicyKind[] policies = (BotPolicyKind[])Enum.GetValues(typeof(BotPolicyKind));
            ShiftLoadoutId[] loadouts =
            {
                ShiftLoadoutId.NightDeskStandard,
                ShiftLoadoutId.IronHandVeteran,
                ShiftLoadoutId.UndergroundSaboteur
            };

            Dictionary<BotPolicyKind, PolicySummaryRow> policyMap = new Dictionary<BotPolicyKind, PolicySummaryRow>();
            Dictionary<BotPolicyKind, double> policyEdSum = new Dictionary<BotPolicyKind, double>();
            Dictionary<BotPolicyKind, double> policyWinPullSum = new Dictionary<BotPolicyKind, double>();
            Dictionary<BotPolicyKind, double> policyDigitsSum = new Dictionary<BotPolicyKind, double>();
            for (int i = 0; i < policies.Length; i++)
            {
                policyMap[policies[i]] = new PolicySummaryRow { Policy = policies[i] };
                policyEdSum[policies[i]] = 0.0;
                policyWinPullSum[policies[i]] = 0.0;
                policyDigitsSum[policies[i]] = 0.0;
            }

            Dictionary<ShiftLoadoutId, LoadoutSummaryRow> loadoutMap = new Dictionary<ShiftLoadoutId, LoadoutSummaryRow>();
            Dictionary<ShiftLoadoutId, double> loadoutEdSum = new Dictionary<ShiftLoadoutId, double>();
            Dictionary<ShiftLoadoutId, double> loadoutBlackoutSum = new Dictionary<ShiftLoadoutId, double>();
            for (int i = 0; i < loadouts.Length; i++)
            {
                loadoutMap[loadouts[i]] = new LoadoutSummaryRow { Loadout = loadouts[i] };
                loadoutEdSum[loadouts[i]] = 0.0;
                loadoutBlackoutSum[loadouts[i]] = 0.0;
            }

            EditionFunnelRow[] funnel = new EditionFunnelRow[PressConstants.TotalEditions];
            double[] funnelDigitsSum = new double[PressConstants.TotalEditions];
            for (int e = 0; e < PressConstants.TotalEditions; e++)
            {
                funnel[e] = new EditionFunnelRow { EditionNumber = e + 1 };
            }

            Dictionary<string, MutableItemStats> items = new Dictionary<string, MutableItemStats>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < StarterCatalog.TypeDies.Count; i++)
            {
                TypeDieDef d = StarterCatalog.TypeDies[i];
                items["die:" + d.Id] = new MutableItemStats { Category = "TypeDie", Id = d.Id, Name = d.Name };
            }
            for (int i = 0; i < CampaignCatalog.Sundries.Count; i++)
            {
                SundryDef s = CampaignCatalog.Sundries[i];
                items["sun:" + s.Key] = new MutableItemStats { Category = "Sundry", Id = s.Key, Name = s.Name };
            }
            for (int i = 0; i < CampaignCatalog.LivingSlugs.Count; i++)
            {
                LivingSlugDef sl = CampaignCatalog.LivingSlugs[i];
                items["slug:" + sl.Key] = new MutableItemStats { Category = "LivingSlug", Id = sl.Key, Name = sl.Name };
            }

            double totalWinPulls = 0.0;
            double totalDigitsLost = 0.0;
            OperatorMemorialStore.Clear();

            for (int r = 0; r < safeRuns; r++)
            {
                BotPolicyKind policy = policies[r % policies.Length];
                ShiftLoadoutId loadout = loadouts[(r / policies.Length) % loadouts.Length];
                uint seed = unchecked(baseSeed + (uint)(r * 73));

                HashSet<string> offeredThisRun = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                HashSet<string> pickedThisRun = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int maxEditionReached = 1;
                int maxEditionCleared = 0;
                int nudgeImpGained = 0;
                int memorialsRecorded = 0;
                int memorialsClaimed = 0;

                VerticalSliceRunController ctrl = new VerticalSliceRunController();
                ctrl.IndexingRatchetNudged += (col, gain) => { nudgeImpGained += gain; };
                ctrl.OperatorMemorialRecorded += rec => { memorialsRecorded += 1; };
                ctrl.DispatchRouteChosen += offer =>
                {
                    if (offer != null && offer.MemorialHeirloom != null)
                    {
                        memorialsClaimed += 1;
                    }
                };
                ctrl.SelectShiftLoadout(loadout);
                ctrl.StartNewRun(seed);

                // Clear any leftover memorial on policy boundaries only if desired; let real cross-run succession flow!
                int safety = 0;
                while (ctrl.Phase != RunPhase.Victory
                    && ctrl.Phase != RunPhase.TrueVictory
                    && ctrl.Phase != RunPhase.GameOver
                    && safety < 650)
                {
                    safety += 1;
                    SliceSnapshot snap = ctrl.GetSnapshot();
                    if (snap.EditionNumber > maxEditionReached) maxEditionReached = snap.EditionNumber;
                    if (snap.EditionsCleared > maxEditionCleared) maxEditionCleared = snap.EditionsCleared;

                    TrackOffers(snap, items, offeredThisRun);
                    RunPolicyStep(ctrl, snap, policy, items, pickedThisRun);
                }

                if (safety >= 650)
                {
                    report.SoftLockCount += 1;
                }

                SliceSnapshot endSnap = ctrl.GetSnapshot();
                if (endSnap.EditionNumber > maxEditionReached) maxEditionReached = endSnap.EditionNumber;
                if (endSnap.EditionsCleared > maxEditionCleared) maxEditionCleared = endSnap.EditionsCleared;

                bool isWin = endSnap.Phase == RunPhase.Victory || endSnap.Phase == RunPhase.TrueVictory;
                bool isTrueWin = endSnap.Phase == RunPhase.TrueVictory;
                if (isWin)
                {
                    report.TotalWins += 1;
                    totalWinPulls += endSnap.TotalPullsThisRun;
                }
                else
                {
                    report.TotalGameOvers += 1;
                }
                if (isTrueWin)
                {
                    report.TotalTrueWins += 1;
                }
                totalDigitsLost += endSnap.TotalSeveredDigits;

                PolicySummaryRow pr = policyMap[policy];
                pr.Runs += 1;
                if (isWin) pr.Wins += 1;
                if (isTrueWin) pr.TrueWins += 1;
                policyEdSum[policy] += maxEditionReached;
                if (isWin) policyWinPullSum[policy] += endSnap.TotalPullsThisRun;
                policyDigitsSum[policy] += endSnap.TotalSeveredDigits;

                LoadoutSummaryRow lr = loadoutMap[loadout];
                lr.Runs += 1;
                if (isWin) lr.Wins += 1;
                if (isTrueWin) lr.TrueWins += 1;
                loadoutEdSum[loadout] += maxEditionReached;
                if (endSnap.RunLedger != null)
                {
                    loadoutBlackoutSum[loadout] += endSnap.RunLedger.ImpressionsBurnedByBlackouts;
                }

                int cappedReached = Math.Min(PressConstants.TotalEditions, maxEditionReached);
                int cappedCleared = Math.Min(PressConstants.TotalEditions, maxEditionCleared);
                for (int e = 0; e < cappedReached; e++)
                {
                    funnel[e].RunsReached += 1;
                }
                for (int e = 0; e < cappedCleared; e++)
                {
                    funnel[e].RunsCleared += 1;
                    funnelDigitsSum[e] += endSnap.TotalSeveredDigits;
                }
                if (!isWin && cappedReached >= 1)
                {
                    funnel[cappedReached - 1].DeathsHere += 1;
                }

                foreach (string key in offeredThisRun)
                {
                    if (items.TryGetValue(key, out MutableItemStats st))
                    {
                        st.OfferedRuns += 1;
                    }
                }
                foreach (string key in pickedThisRun)
                {
                    if (items.TryGetValue(key, out MutableItemStats st))
                    {
                        st.PickedRuns += 1;
                        if (isWin) st.WinsWhenPicked += 1;
                    }
                }

                if (endSnap.RunLedger != null)
                {
                    report.Mechanics.TotalMatrixShaves += endSnap.RunLedger.MatrixShavesApplied;
                    report.Mechanics.TotalCellsTempered += endSnap.RunLedger.CellsTempered;
                    report.Mechanics.TotalIndexingNudges += endSnap.RunLedger.IndexingNudgesUsed;
                    report.Mechanics.TotalBureauDirectives += endSnap.RunLedger.BureauDirectivesClaimed;
                    report.Mechanics.TotalUndergroundDirectives += endSnap.RunLedger.UndergroundDirectivesClaimed;
                    report.Mechanics.TotalBreakerShortCircuits += endSnap.RunLedger.BreakerShortCircuits;
                    report.Mechanics.TotalPullsJammed += endSnap.RunLedger.PullsLostToJams;
                    report.Mechanics.TotalBlackoutsBurned += endSnap.RunLedger.ImpressionsBurnedByBlackouts;
                }
                report.Mechanics.TotalNudgeImpressionsGained += nudgeImpGained;
                report.Mechanics.TotalMemorialsRecorded += memorialsRecorded;
                report.Mechanics.TotalMemorialsClaimed += memorialsClaimed;
            }

            OperatorMemorialStore.Clear();

            report.OverallWinRate = report.TotalWins / (double)safeRuns;
            report.AvgWinningPulls = report.TotalWins > 0 ? totalWinPulls / report.TotalWins : 0.0;
            report.EstimatedMinutesPerWin = report.AvgWinningPulls > 0.0
                ? (report.AvgWinningPulls * 9.2 + 12 * 16 + 14 * 15 + 7 * 32) / 60.0
                : 0.0;
            report.AvgDigitsLostOverall = totalDigitsLost / safeRuns;

            for (int i = 0; i < policies.Length; i++)
            {
                BotPolicyKind pk = policies[i];
                PolicySummaryRow pr = policyMap[pk];
                pr.WinRate = pr.Runs > 0 ? pr.Wins / (double)pr.Runs : 0.0;
                pr.AvgEditionReached = pr.Runs > 0 ? policyEdSum[pk] / pr.Runs : 0.0;
                pr.AvgPullsOnWin = pr.Wins > 0 ? policyWinPullSum[pk] / pr.Wins : 0.0;
                pr.AvgDigitsLost = pr.Runs > 0 ? policyDigitsSum[pk] / pr.Runs : 0.0;
                report.PolicyRows.Add(pr);
            }

            for (int i = 0; i < loadouts.Length; i++)
            {
                ShiftLoadoutId lid = loadouts[i];
                LoadoutSummaryRow lr = loadoutMap[lid];
                lr.WinRate = lr.Runs > 0 ? lr.Wins / (double)lr.Runs : 0.0;
                lr.AvgEditionReached = lr.Runs > 0 ? loadoutEdSum[lid] / lr.Runs : 0.0;
                lr.AvgBlackoutLoss = lr.Runs > 0 ? loadoutBlackoutSum[lid] / lr.Runs : 0.0;
                report.LoadoutRows.Add(lr);
            }

            for (int e = 0; e < funnel.Length; e++)
            {
                EditionFunnelRow fr = funnel[e];
                fr.ReachRate = fr.RunsReached / (double)safeRuns;
                fr.ClearRateGivenReached = fr.RunsReached > 0 ? fr.RunsCleared / (double)fr.RunsReached : 0.0;
                fr.AvgDigitsSeveredAtClear = fr.RunsCleared > 0 ? funnelDigitsSum[e] / fr.RunsCleared : 0.0;
                report.FunnelRows.Add(fr);
            }

            foreach (MutableItemStats st in items.Values)
            {
                double pickRate = st.OfferedRuns > 0 ? st.PickedRuns / (double)st.OfferedRuns : 0.0;
                double winWhenPicked = st.PickedRuns > 0 ? st.WinsWhenPicked / (double)st.PickedRuns : 0.0;
                double delta = st.PickedRuns > 0 ? winWhenPicked - report.OverallWinRate : 0.0;
                string flag = "OK";
                if (st.Category != "LivingSlug" && st.OfferedRuns >= 20 && pickRate < 0.05)
                {
                    flag = "LOW_PICK";
                }
                else if (st.PickedRuns >= 25 && delta > 0.18)
                {
                    flag = "OP_SKEW";
                }
                else if (st.PickedRuns >= 25 && delta < -0.15)
                {
                    flag = "TRAP_SKEW";
                }

                report.ItemRows.Add(new ItemAttributionRow
                {
                    Category = st.Category,
                    Id = st.Id,
                    Name = st.Name,
                    OfferedRuns = st.OfferedRuns,
                    PickedRuns = st.PickedRuns,
                    PickRate = pickRate,
                    WinsWhenPicked = st.WinsWhenPicked,
                    WinRateWhenPicked = winWhenPicked,
                    WinRateDeltaVsMean = delta,
                    OutlierFlag = flag
                });
            }

            report.ItemRows.Sort((a, b) =>
            {
                int cat = string.Compare(a.Category, b.Category, StringComparison.Ordinal);
                if (cat != 0) return cat;
                return b.WinRateDeltaVsMean.CompareTo(a.WinRateDeltaVsMean);
            });

            return report;
        }

        private static void TrackOffers(
            SliceSnapshot snap,
            Dictionary<string, MutableItemStats> items,
            HashSet<string> offeredThisRun)
        {
            if (snap.TypeDieOffers != null)
            {
                for (int i = 0; i < snap.TypeDieOffers.Count; i++)
                {
                    offeredThisRun.Add("die:" + snap.TypeDieOffers[i].Id);
                }
            }
            if (snap.SundryOffers != null)
            {
                for (int i = 0; i < snap.SundryOffers.Count; i++)
                {
                    offeredThisRun.Add("sun:" + snap.SundryOffers[i].Key);
                }
            }
            if (snap.ActiveSlugs != null)
            {
                for (int i = 0; i < snap.ActiveSlugs.Count; i++)
                {
                    string key = "slug:" + snap.ActiveSlugs[i].Key;
                    offeredThisRun.Add(key);
                }
            }
        }

        private static void RunPolicyStep(
            VerticalSliceRunController ctrl,
            SliceSnapshot snap,
            BotPolicyKind policy,
            Dictionary<string, MutableItemStats> items,
            HashSet<string> pickedThisRun)
        {
            if (snap.ActiveSlugs != null)
            {
                for (int i = 0; i < snap.ActiveSlugs.Count; i++)
                {
                    pickedThisRun.Add("slug:" + snap.ActiveSlugs[i].Key);
                }
            }

            // EscapeCipherHunter actively slots and throws Wall 4 override in exact order once 3 fuses are recovered.
            if (policy == BotPolicyKind.EscapeCipherHunter
                && snap.BreakerState != null
                && snap.BreakerState.FusesRecovered >= PressConstants.TotalFusesForEscape
                && snap.Phase != RunPhase.GuillotineChoice
                && snap.Phase != RunPhase.Title)
            {
                IReadOnlyList<int> seq = snap.BreakerState.ExpectedSequence;
                if (snap.BreakerState.SlottedOrder.Count < 3)
                {
                    for (int i = 0; i < seq.Count; i++)
                    {
                        if (!snap.BreakerState.SlottedFuses[seq[i]])
                        {
                            ctrl.SlotBreakerFuse(seq[i]);
                            return;
                        }
                    }
                }
                else if (snap.BreakerState.OverrideReady)
                {
                    ctrl.TriggerBreakerOverride();
                    return;
                }
            }

            switch (ctrl.Phase)
            {
                case RunPhase.CycleSelect:
                    // Fit prosthetic if needed (BloodInkMartyr intentionally keeps 2+ stubs for Overdrive!).
                    int minStubsToKeep = policy == BotPolicyKind.BloodInkMartyr ? 2 : 0;
                    if (snap.UnSplintedStubCount > minStubsToKeep && (snap.BrassStamps >= 2 || snap.FreeCrucibleActionArmed))
                    {
                        for (int i = 0; i < snap.Digits.Count; i++)
                        {
                            DigitState ds = snap.Digits[i];
                            if (ds.Status == DigitStatus.BandagedStub)
                            {
                                ProstheticKind pk = policy == BotPolicyKind.SabotageRedactor
                                    ? ProstheticKind.BloodNib
                                    : (ds.Side == HandSide.Left ? ProstheticKind.IronKnuckleSplint : ProstheticKind.BrassThimble);
                                ctrl.CraftCrucibleProsthetic(ds.Side, ds.Index, pk);
                                snap = ctrl.GetSnapshot();
                                break;
                            }
                        }
                    }

                    // Buy sundries aligned to policy.
                    if (snap.OwnedSundries.Count < PressConstants.MaxSundrySlots)
                    {
                        for (int i = 0; i < snap.SundryOffers.Count; i++)
                        {
                            SundryOffer so = snap.SundryOffers[i];
                            if (!so.Purchased && so.CanAfford)
                            {
                                if (ShouldBuySundry(policy, so.Id) && ctrl.BuySundry(so.Id))
                                {
                                    pickedThisRun.Add("sun:" + so.Key);
                                    snap = ctrl.GetSnapshot();
                                    break;
                                }
                            }
                        }
                    }

                    // Buy & graft Type-Dies aligned to policy.
                    for (int i = 0; i < snap.TypeDieOffers.Count; i++)
                    {
                        TypeDieOffer offer = snap.TypeDieOffers[i];
                        if (!offer.Purchased && offer.CanAfford && snap.GraftedDies.Count < 14)
                        {
                            if (ShouldBuyDie(policy, offer.Archetype) && ctrl.BuyTypeDie(offer.Id))
                            {
                                pickedThisRun.Add("die:" + offer.Id);
                                snap = ctrl.GetSnapshot();
                            }
                        }
                    }

                    while (snap.UnassignedDies.Count > 0)
                    {
                        TypeDieDef die = snap.UnassignedDies[0];
                        int col = snap.GraftedDies.Count % PressConstants.Cols;
                        if (!ctrl.GraftTypeDieToColumn(die.Id, col))
                        {
                            break;
                        }
                        snap = ctrl.GetSnapshot();
                    }

                    // Use new Crucible Metallurgy actions (Matrix Shave & Tempered Cells).
                    if (snap.BrassStamps >= 3 || snap.FreeCrucibleActionArmed)
                    {
                        int targetCol = snap.EditionNumber % PressConstants.Cols;
                        if (snap.ColumnShaveStacks[targetCol] < 2 && (policy == BotPolicyKind.ClampPrecision || policy == BotPolicyKind.BalancedPressman || snap.FreeCrucibleActionArmed))
                        {
                            ctrl.ShaveDrumMatrix(targetCol);
                            snap = ctrl.GetSnapshot();
                        }
                        else if (snap.TemperedSlots.Count < 3)
                        {
                            DrumCellTemperKind tk = policy == BotPolicyKind.SabotageRedactor
                                ? DrumCellTemperKind.AcidEtch
                                : (policy == BotPolicyKind.ShortShiftGambler ? DrumCellTemperKind.GildedFoil : DrumCellTemperKind.WetProof);
                            ctrl.TemperDrumCell(targetCol, tk);
                            snap = ctrl.GetSnapshot();
                        }
                    }

                    // Spend remaining stamps on upgrades.
                    int buyGuard = 0;
                    while (snap.BrassStamps >= 2 && buyGuard < 6)
                    {
                        buyGuard += 1;
                        bool bought = false;
                        if (policy == BotPolicyKind.SabotageRedactor && snap.BrassStamps >= 3 && !snap.BypassFuseArmed)
                        {
                            bought = ctrl.BuyStampUpgrade("bypass_fuse");
                        }
                        if (!bought)
                        {
                            if (snap.Pressure < 7) bought = ctrl.BuyStampUpgrade("cyl_pressure_ring");
                            else if (snap.EditionMult < 2.0f) bought = ctrl.BuyStampUpgrade("cyl_ink_rail");
                            else if (snap.ClampsOwned < 3 && policy == BotPolicyKind.ClampPrecision) bought = ctrl.BuyStampUpgrade("brass_clamp");
                            else bought = ctrl.BuyStampUpgrade(snap.Pressure <= 10 ? "cyl_pressure_ring" : "cyl_ink_rail");
                        }
                        if (!bought) break;
                        snap = ctrl.GetSnapshot();
                    }

                    CycleMode mode = CycleMode.FullPress;
                    if (policy == BotPolicyKind.ShortShiftGambler)
                    {
                        mode = snap.CycleNumber <= 2 ? CycleMode.ShortEdition : CycleMode.FullPress;
                    }
                    else if (policy == BotPolicyKind.BalancedPressman || policy == BotPolicyKind.EscapeCipherHunter)
                    {
                        mode = (snap.EditionNumber <= 3 && snap.CycleNumber <= 2) ? CycleMode.ShortEdition : CycleMode.FullPress;
                    }
                    else if (policy == BotPolicyKind.ClampPrecision)
                    {
                        mode = (snap.EditionNumber <= 2 && snap.CycleNumber == 1) ? CycleMode.ShortEdition : CycleMode.FullPress;
                    }
                    ctrl.SelectCycleMode(mode);
                    break;

                case RunPhase.ReadyToPull:
                case RunPhase.Overtime:
                    // Use Indexing Ratchet on near-miss or hot Sight-Glass column once per cycle.
                    if (snap.CanUseIndexingRatchet && snap.LastPull != null)
                    {
                        if (snap.LastPull.IsCol5NearMiss)
                        {
                            ctrl.NudgeColumnIndex(4);
                            snap = ctrl.GetSnapshot();
                        }
                        else if (snap.SightGlassHotColumns != null)
                        {
                            for (int c = 0; c < PressConstants.Cols; c++)
                            {
                                if (snap.SightGlassHotColumns[c])
                                {
                                    ctrl.NudgeColumnIndex(c);
                                    snap = ctrl.GetSnapshot();
                                    break;
                                }
                            }
                        }
                    }

                    // Use sundries smartly.
                    for (int i = 0; i < snap.OwnedSundries.Count; i++)
                    {
                        SundryId id = snap.OwnedSundries[i].Id;
                        if (id == SundryId.BenzineRag && snap.LastPull != null && snap.LastPull.RedactedCount >= 1)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.KeroseneFlask && !snap.KeroseneArmed && (snap.LatentRatchetJamHeat > 0f || snap.CycleNumber >= 2))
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
                        if (id == SundryId.SmuggledRagPaper && snap.UnbankedImpressions >= 40)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.PneumaticBribe && !snap.DecreeSuspendedThisCycle && snap.EditionNumber >= 5)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.BloodTallowTaper && policy == BotPolicyKind.BloodInkMartyr && snap.BloodTallowPullsRemaining == 0)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                        if (id == SundryId.RosinChalk && !snap.RosinChalkActive && snap.RightFunctionalDigits <= 3)
                        {
                            ctrl.UseSundry(i);
                            break;
                        }
                    }

                    snap = ctrl.GetSnapshot();
                    if (ctrl.CanLockInEarly && snap.PullsRemaining >= 1 && snap.LastPull != null && snap.LastPull.RedactedWarning)
                    {
                        ctrl.LockInDispatchEarly();
                        break;
                    }

                    // Clamping strategy.
                    int maxClampsToUse = policy == BotPolicyKind.ClampPrecision ? 2 : 1;
                    if (snap.CanToggleClamp && snap.LastPull != null && !snap.LastPull.LeverJammed && !snap.LastPull.TriggeredBlackout)
                    {
                        int held = 0;
                        for (int c = 0; c < PressConstants.Cols; c++)
                        {
                            if (snap.HeldColumns[c]) held += 1;
                        }
                        if (held < maxClampsToUse)
                        {
                            for (int col = 0; col < PressConstants.Cols; col++)
                            {
                                if (snap.HeldColumns[col]) continue;
                                GlyphId g0 = snap.LastPull.GetCell(col, 0);
                                GlyphId g1 = snap.LastPull.GetCell(col, 1);
                                GlyphId g2 = snap.LastPull.GetCell(col, 2);
                                if (g0 == GlyphId.RedactedBar || g1 == GlyphId.RedactedBar || g2 == GlyphId.RedactedBar) continue;
                                if ((g0 == g1 && g1 == g2) || (policy == BotPolicyKind.ClampPrecision && (g0 == g1 || g1 == g2)))
                                {
                                    ctrl.ToggleClamp(col);
                                    break;
                                }
                            }
                        }
                    }

                    PullResult res = ctrl.PullPress();
                    if (res != null)
                    {
                        ctrl.CompletePullAnimation();
                    }
                    break;

                case RunPhase.GuillotineChoice:
                    HandSide pref = policy == BotPolicyKind.BloodInkMartyr ? HandSide.Left : HandSide.Right;
                    if (ctrl.Hands.LeftFunctionalCount <= 2) pref = HandSide.Right;
                    if (ctrl.Hands.RightFunctionalCount <= 2) pref = HandSide.Left;
                    int[] idx = ctrl.Hands.AllFunctionalIndices(pref);
                    if (idx.Length == 0)
                    {
                        pref = pref == HandSide.Left ? HandSide.Right : HandSide.Left;
                        idx = ctrl.Hands.AllFunctionalIndices(pref);
                    }
                    if (idx.Length > 0)
                    {
                        ctrl.ChooseGuillotineSever(pref, idx[idx.Length - 1]);
                    }
                    break;

                case RunPhase.DispatchBoard:
                    DispatchNodeOffer pick = snap.DispatchOffers[0];
                    for (int i = 0; i < snap.DispatchOffers.Count; i++)
                    {
                        DispatchNodeOffer o = snap.DispatchOffers[i];
                        if (policy == BotPolicyKind.EscapeCipherHunter && o.GrantsArchiveFuse)
                        {
                            pick = o;
                            break;
                        }
                        if (o.Kind == DispatchRouteKind.RecoveredOperatorParcel)
                        {
                            pick = o;
                            break;
                        }
                        if (o.Kind == DispatchRouteKind.BoilerSupplyDrop)
                        {
                            pick = o;
                        }
                        else if (o.Kind == DispatchRouteKind.SmelterConduit && policy == BotPolicyKind.BalancedPressman)
                        {
                            pick = o;
                        }
                    }
                    ctrl.SelectDispatchRoute(pick.NodeId);
                    break;

                case RunPhase.EditionCleared:
                    ctrl.ContinueAfterProofCheck();
                    break;

                default:
                    ctrl.CompletePullAnimation();
                    break;
            }
        }

        private static bool ShouldBuySundry(BotPolicyKind policy, SundryId id)
        {
            if (policy == BotPolicyKind.BalancedPressman) return true;
            if (policy == BotPolicyKind.BloodInkMartyr) return id == SundryId.BloodTallowTaper || id == SundryId.LeadRation || id == SundryId.KeroseneFlask;
            if (policy == BotPolicyKind.SabotageRedactor) return id == SundryId.BenzineRag || id == SundryId.SmuggledRagPaper || id == SundryId.PneumaticBribe;
            return id == SundryId.KeroseneFlask || id == SundryId.BoneBurnisher || id == SundryId.LeadRation || id == SundryId.RosinChalk || id == SundryId.BenzineRag;
        }

        private static bool ShouldBuyDie(BotPolicyKind policy, TypeDieArchetype arch)
        {
            if (policy == BotPolicyKind.BalancedPressman || policy == BotPolicyKind.EscapeCipherHunter) return true;
            if (policy == BotPolicyKind.BloodInkMartyr) return arch == TypeDieArchetype.CrucibleFlesh || arch == TypeDieArchetype.InkScaling;
            if (policy == BotPolicyKind.SabotageRedactor) return arch == TypeDieArchetype.Sabotage || arch == TypeDieArchetype.Pressure;
            return arch != TypeDieArchetype.Sabotage;
        }

        public static string FormatMarkdownReport(BalanceAuditReport r)
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine("# DEADPRESS Unity — Headless Balance & Attribution Report");
            sb.AppendLine();
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- **Total Runs**: {0} | **Wins**: {1} ({2:0.0}%) | **True Endings**: {3} | **Soft-Locks**: {4}",
                r.TotalRuns, r.TotalWins, r.OverallWinRate * 100.0, r.TotalTrueWins, r.SoftLockCount));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- **Avg Winning Pulls**: {0:0.0} (~{1:0.0} min) | **Avg Digits Lost**: {2:0.00}",
                r.AvgWinningPulls, r.EstimatedMinutesPerWin, r.AvgDigitsLostOverall));
            sb.AppendLine();

            sb.AppendLine("## 1. Bot Policy Performance");
            sb.AppendLine("| Policy | Runs | Wins | True Wins | Win % | Avg Ed | Avg Win Pulls | Avg Digits Lost |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            for (int i = 0; i < r.PolicyRows.Count; i++)
            {
                PolicySummaryRow p = r.PolicyRows[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| `{0}` | {1} | {2} | {3} | {4:0.0}% | {5:0.00} | {6:0.0} | {7:0.00} |",
                    p.Policy, p.Runs, p.Wins, p.TrueWins, p.WinRate * 100.0, p.AvgEditionReached, p.AvgPullsOnWin, p.AvgDigitsLost));
            }
            sb.AppendLine();

            sb.AppendLine("## 2. Shift Loadout Balance");
            sb.AppendLine("| Loadout | Runs | Wins | True Wins | Win % | Avg Ed | Avg Blackout Burned |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
            for (int i = 0; i < r.LoadoutRows.Count; i++)
            {
                LoadoutSummaryRow l = r.LoadoutRows[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| `{0}` | {1} | {2} | {3} | {4:0.0}% | {5:0.00} | {6:0.0} |",
                    l.Loadout, l.Runs, l.Wins, l.TrueWins, l.WinRate * 100.0, l.AvgEditionReached, l.AvgBlackoutLoss));
            }
            sb.AppendLine();

            sb.AppendLine("## 3. 8-Edition Progression Funnel");
            sb.AppendLine("| Edition | Reached | Reach % | Cleared | Clear % | Deaths | Avg Digits Lost |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
            for (int i = 0; i < r.FunnelRows.Count; i++)
            {
                EditionFunnelRow f = r.FunnelRows[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| Edition {0} | {1} | {2:0.0}% | {3} | {4:0.0}% | {5} | {6:0.00} |",
                    f.EditionNumber, f.RunsReached, f.ReachRate * 100.0, f.RunsCleared, f.ClearRateGivenReached * 100.0, f.DeathsHere, f.AvgDigitsSeveredAtClear));
            }
            sb.AppendLine();

            sb.AppendLine("## 4. Inspired Mechanics & System Telemetry");
            InspiredMechanicsSummary m = r.Mechanics;
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Matrix Shaves Applied: **{0}** | Tempered Cells Forged: **{1}**", m.TotalMatrixShaves, m.TotalCellsTempered));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Indexing Ratchet Nudges: **{0}** (+{1} IMP rescued)", m.TotalIndexingNudges, m.TotalNudgeImpressionsGained));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Wire Directives Claimed: Bureau **{0}** / Underground **{1}**", m.TotalBureauDirectives, m.TotalUndergroundDirectives));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Operator Galley Tags: **{0}** recorded / **{1}** reclaimed", m.TotalMemorialsRecorded, m.TotalMemorialsClaimed));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "- Hazards: Jams **{0}** | Blackout IMP Burned **{1}** | Breaker Short-Circuits **{2}**", m.TotalPullsJammed, m.TotalBlackoutsBurned, m.TotalBreakerShortCircuits));
            sb.AppendLine();

            sb.AppendLine("## 5. Item Attribution & Outlier Flags");
            sb.AppendLine("| Category | Id | Offered | Picked | Pick % | Win % (Picked) | Delta vs Mean | Flag |");
            sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | --- |");
            for (int i = 0; i < r.ItemRows.Count; i++)
            {
                ItemAttributionRow it = r.ItemRows[i];
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| {0} | `{1}` | {2} | {3} | {4:0.0}% | {5:0.0}% | {6:+0.0;-0.0;0.0}% | `{7}` |",
                    it.Category, it.Id, it.OfferedRuns, it.PickedRuns, it.PickRate * 100.0,
                    it.WinRateWhenPicked * 100.0, it.WinRateDeltaVsMean * 100.0, it.OutlierFlag));
            }
            return sb.ToString();
        }

        public static string FormatJsonReport(BalanceAuditReport r)
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine("{");
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"totalRuns\": {0},\n", r.TotalRuns);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"totalWins\": {0},\n", r.TotalWins);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"totalTrueWins\": {0},\n", r.TotalTrueWins);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"softLockCount\": {0},\n", r.SoftLockCount);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"overallWinRate\": {0:0.0000},\n", r.OverallWinRate);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"avgWinningPulls\": {0:0.00},\n", r.AvgWinningPulls);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"estimatedMinutesPerWin\": {0:0.00},\n", r.EstimatedMinutesPerWin);
            sb.AppendFormat(CultureInfo.InvariantCulture, "  \"avgDigitsLost\": {0:0.00},\n", r.AvgDigitsLostOverall);
            sb.AppendLine("  \"policies\": [");
            for (int i = 0; i < r.PolicyRows.Count; i++)
            {
                PolicySummaryRow p = r.PolicyRows[i];
                sb.AppendFormat(CultureInfo.InvariantCulture,
                    "    {{ \"policy\": \"{0}\", \"runs\": {1}, \"wins\": {2}, \"trueWins\": {3}, \"winRate\": {4:0.0000} }}{5}\n",
                    p.Policy, p.Runs, p.Wins, p.TrueWins, p.WinRate, i + 1 < r.PolicyRows.Count ? "," : "");
            }
            sb.AppendLine("  ],");
            sb.AppendLine("  \"loadouts\": [");
            for (int i = 0; i < r.LoadoutRows.Count; i++)
            {
                LoadoutSummaryRow l = r.LoadoutRows[i];
                sb.AppendFormat(CultureInfo.InvariantCulture,
                    "    {{ \"loadout\": \"{0}\", \"runs\": {1}, \"wins\": {2}, \"trueWins\": {3}, \"winRate\": {4:0.0000} }}{5}\n",
                    l.Loadout, l.Runs, l.Wins, l.TrueWins, l.WinRate, i + 1 < r.LoadoutRows.Count ? "," : "");
            }
            sb.AppendLine("  ],");
            sb.AppendLine("  \"mechanics\": {");
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"matrixShaves\": {0},\n", r.Mechanics.TotalMatrixShaves);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"cellsTempered\": {0},\n", r.Mechanics.TotalCellsTempered);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"indexingNudges\": {0},\n", r.Mechanics.TotalIndexingNudges);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"nudgeImpressionsGained\": {0},\n", r.Mechanics.TotalNudgeImpressionsGained);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"bureauDirectives\": {0},\n", r.Mechanics.TotalBureauDirectives);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"undergroundDirectives\": {0},\n", r.Mechanics.TotalUndergroundDirectives);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"memorialsRecorded\": {0},\n", r.Mechanics.TotalMemorialsRecorded);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"memorialsClaimed\": {0},\n", r.Mechanics.TotalMemorialsClaimed);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"pullsJammed\": {0},\n", r.Mechanics.TotalPullsJammed);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"blackoutsBurned\": {0},\n", r.Mechanics.TotalBlackoutsBurned);
            sb.AppendFormat(CultureInfo.InvariantCulture, "    \"breakerShortCircuits\": {0}\n", r.Mechanics.TotalBreakerShortCircuits);
            sb.AppendLine("  }");
            sb.AppendLine("}");
            return sb.ToString();
        }
    }
}
