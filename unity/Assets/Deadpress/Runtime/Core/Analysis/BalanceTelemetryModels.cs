using System;
using System.Collections.Generic;

namespace Deadpress.Core.Analysis
{
    public enum BotPolicyKind
    {
        BalancedPressman = 0,
        ShortShiftGambler = 1,
        ClampPrecision = 2,
        BloodInkMartyr = 3,
        SabotageRedactor = 4,
        EscapeCipherHunter = 5
    }

    public sealed class ItemAttributionRow
    {
        public string Category;
        public string Id;
        public string Name;
        public int OfferedRuns;
        public int PickedRuns;
        public double PickRate;
        public int WinsWhenPicked;
        public double WinRateWhenPicked;
        public double WinRateDeltaVsMean;
        public string OutlierFlag;
    }

    public sealed class PolicySummaryRow
    {
        public BotPolicyKind Policy;
        public int Runs;
        public int Wins;
        public int TrueWins;
        public double WinRate;
        public double AvgEditionReached;
        public double AvgPullsOnWin;
        public double AvgDigitsLost;
    }

    public sealed class LoadoutSummaryRow
    {
        public ShiftLoadoutId Loadout;
        public int Runs;
        public int Wins;
        public int TrueWins;
        public double WinRate;
        public double AvgEditionReached;
        public double AvgBlackoutLoss;
    }

    public sealed class EditionFunnelRow
    {
        public int EditionNumber;
        public int RunsReached;
        public int RunsCleared;
        public int DeathsHere;
        public double ReachRate;
        public double ClearRateGivenReached;
        public double AvgDigitsSeveredAtClear;
    }

    public sealed class InspiredMechanicsSummary
    {
        public int TotalMatrixShaves;
        public int TotalCellsTempered;
        public int TotalIndexingNudges;
        public int TotalNudgeImpressionsGained;
        public int TotalBureauDirectives;
        public int TotalUndergroundDirectives;
        public int TotalBreakerShortCircuits;
        public int TotalMemorialsRecorded;
        public int TotalMemorialsClaimed;
        public int TotalPullsJammed;
        public int TotalBlackoutsBurned;
    }

    public sealed class BalanceAuditReport
    {
        public int TotalRuns;
        public int TotalWins;
        public int TotalTrueWins;
        public int TotalGameOvers;
        public int SoftLockCount;
        public double OverallWinRate;
        public double AvgWinningPulls;
        public double EstimatedMinutesPerWin;
        public double AvgDigitsLostOverall;
        public List<PolicySummaryRow> PolicyRows = new List<PolicySummaryRow>();
        public List<LoadoutSummaryRow> LoadoutRows = new List<LoadoutSummaryRow>();
        public List<EditionFunnelRow> FunnelRows = new List<EditionFunnelRow>();
        public List<ItemAttributionRow> ItemRows = new List<ItemAttributionRow>();
        public InspiredMechanicsSummary Mechanics = new InspiredMechanicsSummary();
    }
}
