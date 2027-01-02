using System;
using System.IO;
using Deadpress.Core.Analysis;
using UnityEditor;
using UnityEngine;

namespace ProjectBootstrap
{
    public static class DeadpressAnalysisCliRunner
    {
        public static void RunFullAudit()
        {
            try
            {
                int runs = 6000;
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], "-dpSimRuns", StringComparison.OrdinalIgnoreCase))
                    {
                        int parsed;
                        if (int.TryParse(args[i + 1], out parsed) && parsed >= 12)
                        {
                            runs = parsed;
                        }
                    }
                }

                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string outDir = Path.Combine(projectRoot, "Builds", "Analysis");
                Directory.CreateDirectory(outDir);

                BalanceAuditReport report = DeadpressBalanceSimulator.RunAudit(runs, 192400u);
                string mdPath = Path.Combine(outDir, "deadpress_balance_report.md");
                string jsonPath = Path.Combine(outDir, "deadpress_balance_report.json");

                File.WriteAllText(mdPath, DeadpressBalanceSimulator.FormatMarkdownReport(report));
                File.WriteAllText(jsonPath, DeadpressBalanceSimulator.FormatJsonReport(report));

                Debug.Log("[DeadpressAnalysis] AUDIT_DONE runs=" + report.TotalRuns
                    + " wins=" + report.TotalWins
                    + " (" + (report.OverallWinRate * 100.0).ToString("0.0") + "%)"
                    + " trueWins=" + report.TotalTrueWins
                    + " softLocks=" + report.SoftLockCount
                    + " avgWinPulls=" + report.AvgWinningPulls.ToString("0.0")
                    + " md=" + mdPath);

                EditorApplication.Exit(report.SoftLockCount == 0 ? 0 : 1);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }
    }
}
