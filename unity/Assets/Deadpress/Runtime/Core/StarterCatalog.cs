using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// Starter vertical-slice catalog matching DEADPRESS glyphs.json, patterns.json,
    /// clamp jam heat table, cycle modes, and 3-edition slice quotas.
    /// </summary>
    public static class StarterCatalog
    {
        public static readonly float[] HoldJamByCount = { 0f, 0.08f, 0.18f, 0.34f, 0.55f, 0.86f };

        private static readonly GlyphDef[] GlyphDefs =
        {
            new GlyphDef(
                GlyphId.Fleuron,
                "slug_fleuron",
                "Fleuron",
                "FL",
                2,
                18f,
                GlyphKind.Standard,
                false,
                "Common floral printer ornament, light lead cut"),
            new GlyphDef(
                GlyphId.SectionMark,
                "slug_sec",
                "Section Mark",
                "SC",
                4,
                15f,
                GlyphKind.Standard,
                false,
                "Ornate double-S legal dingbat"),
            new GlyphDef(
                GlyphId.Ampersand,
                "slug_amp",
                "Ampersand",
                "&",
                6,
                13f,
                GlyphKind.Standard,
                false,
                "Heavy 1920s serif ampersand"),
            new GlyphDef(
                GlyphId.Dagger,
                "slug_dag",
                "Dagger",
                "+",
                8,
                11f,
                GlyphKind.Standard,
                false,
                "Single printer dagger obelisk"),
            new GlyphDef(
                GlyphId.DoubleDagger,
                "slug_ddag",
                "Double Dagger",
                "++",
                9,
                9f,
                GlyphKind.Standard,
                false,
                "Diesis mark that pairs with the dagger"),
            new GlyphDef(
                GlyphId.WireBolt,
                "slug_bolt",
                "Wire Bolt",
                "/",
                7,
                8f,
                GlyphKind.Standard,
                false,
                "Telegraph lightning flash for wire news"),
            new GlyphDef(
                GlyphId.Manicule,
                "slug_manicule",
                "Manicule",
                "->",
                14,
                6f,
                GlyphKind.Standard,
                true,
                "Pointing hand wild slug; scales with fingers remaining"),
            new GlyphDef(
                GlyphId.Sunburst,
                "slug_sunburst",
                "Sunburst",
                "*",
                18,
                4f,
                GlyphKind.Standard,
                false,
                "Art Deco radiating masthead seal"),
            new GlyphDef(
                GlyphId.Asterism,
                "slug_asterism",
                "Asterism",
                "***",
                28,
                2f,
                GlyphKind.Standard,
                false,
                "Three-star rare breaking-news jackpot"),
            new GlyphDef(
                GlyphId.RedactedBar,
                "hazard_red",
                "Redacted Bar",
                "###",
                0,
                3f,
                GlyphKind.Hazard,
                false,
                "Thick black censor ink smear")
        };

        private static readonly PatternDef[] PatternDefs = BuildPatterns();

        private static readonly CycleModeConfig[] CycleModes =
        {
            new CycleModeConfig(
                CycleMode.FullPress,
                "FULL PRESS",
                6,
                1,
                "Standard 6-pull cycle for +1 Brass Stamp"),
            new CycleModeConfig(
                CycleMode.ShortEdition,
                "SHORT EDITION",
                4,
                3,
                "High-risk 4-pull cycle for +3 Brass Stamps")
        };

        private static readonly EditionQuota[] EditionQuotas =
        {
            new EditionQuota(1, "EDITION NO. 1 -- CITY DESK", 260),
            new EditionQuota(2, "EDITION NO. 2 -- NIGHT WIRE", 420),
            new EditionQuota(3, "EDITION NO. 3 -- FINAL PROOF", 640)
        };

        private static readonly Dictionary<GlyphId, GlyphDef> GlyphById = BuildGlyphById();
        private static readonly Dictionary<string, GlyphDef> GlyphByKey = BuildGlyphByKey();
        private static readonly Dictionary<PatternId, PatternDef> PatternById = BuildPatternById();

        public static IReadOnlyList<GlyphDef> Glyphs
        {
            get { return GlyphDefs; }
        }

        public static IReadOnlyList<PatternDef> Patterns
        {
            get { return PatternDefs; }
        }

        public static IReadOnlyList<CycleModeConfig> Modes
        {
            get { return CycleModes; }
        }

        public static IReadOnlyList<EditionQuota> Editions
        {
            get { return EditionQuotas; }
        }

        public static GlyphDef GetGlyph(GlyphId id)
        {
            return GlyphById[id];
        }

        public static bool TryGetGlyphByKey(string key, out GlyphDef def)
        {
            if (string.IsNullOrEmpty(key))
            {
                def = null;
                return false;
            }
            return GlyphByKey.TryGetValue(key.Trim().ToLowerInvariant(), out def);
        }

        public static PatternDef GetPattern(PatternId id)
        {
            return PatternById[id];
        }

        public static CycleModeConfig GetCycleModeConfig(CycleMode mode)
        {
            for (int i = 0; i < CycleModes.Length; i++)
            {
                if (CycleModes[i].Mode == mode)
                {
                    return CycleModes[i];
                }
            }
            return CycleModes[0];
        }

        public static EditionQuota GetEditionQuota(int editionNumber)
        {
            int idx = editionNumber - 1;
            if (idx < 0)
            {
                idx = 0;
            }
            if (idx >= EditionQuotas.Length)
            {
                idx = EditionQuotas.Length - 1;
            }
            return EditionQuotas[idx];
        }

        public static float GetHoldJamChance(int heldCount)
        {
            int clamped = heldCount;
            if (clamped < 0)
            {
                clamped = 0;
            }
            if (clamped >= HoldJamByCount.Length)
            {
                clamped = HoldJamByCount.Length - 1;
            }
            return HoldJamByCount[clamped];
        }

        public static UpgradeOffer[] CreateUpgradeOffers(
            int brassStamps,
            int clampsOwned,
            bool bypassFuseArmed,
            bool bypassFuseUsedThisEdition)
        {
            bool clampAvailable = clampsOwned < PressConstants.MaxClamps;
            bool fuseAvailable = !bypassFuseArmed && !bypassFuseUsedThisEdition;

            return new[]
            {
                new UpgradeOffer(
                    "cyl_pressure_ring",
                    UpgradeKind.PressureRing,
                    "Pressure Ring",
                    "+1 Pressure for the rest of the run.",
                    2,
                    false,
                    true,
                    brassStamps >= 2),
                new UpgradeOffer(
                    "cyl_ink_rail",
                    UpgradeKind.InkRail,
                    "Ink Rail",
                    "+0.15x Edition Mult for the rest of the run.",
                    2,
                    false,
                    true,
                    brassStamps >= 2),
                new UpgradeOffer(
                    "brass_clamp",
                    UpgradeKind.BrassClamp,
                    "Brass Clamp",
                    "+1 column clamp (up to 5). Each held cylinder adds jam heat.",
                    2,
                    !clampAvailable,
                    clampAvailable,
                    clampAvailable && brassStamps >= 2),
                new UpgradeOffer(
                    "extra_pulls_pack",
                    UpgradeKind.ExtraPulls,
                    "Extra Ink Feed",
                    "+1 Pull for the active or next cycle.",
                    1,
                    false,
                    true,
                    brassStamps >= 1),
                new UpgradeOffer(
                    "bypass_fuse",
                    UpgradeKind.BypassFuse,
                    "Bypass Fuse",
                    "Absorbs 1 Redacted Blackout this Edition and grants +2 Pulls.",
                    3,
                    bypassFuseArmed || bypassFuseUsedThisEdition,
                    fuseAvailable,
                    fuseAvailable && brassStamps >= 3)
            };
        }

        private static Dictionary<GlyphId, GlyphDef> BuildGlyphById()
        {
            Dictionary<GlyphId, GlyphDef> map = new Dictionary<GlyphId, GlyphDef>(GlyphDefs.Length);
            for (int i = 0; i < GlyphDefs.Length; i++)
            {
                map[GlyphDefs[i].Id] = GlyphDefs[i];
            }
            return map;
        }

        private static Dictionary<string, GlyphDef> BuildGlyphByKey()
        {
            Dictionary<string, GlyphDef> map = new Dictionary<string, GlyphDef>(GlyphDefs.Length * 2);
            for (int i = 0; i < GlyphDefs.Length; i++)
            {
                GlyphDef def = GlyphDefs[i];
                map[def.Key.ToLowerInvariant()] = def;
                map[def.Id.ToString().ToLowerInvariant()] = def;
            }
            return map;
        }

        private static Dictionary<PatternId, PatternDef> BuildPatternById()
        {
            Dictionary<PatternId, PatternDef> map = new Dictionary<PatternId, PatternDef>(PatternDefs.Length);
            for (int i = 0; i < PatternDefs.Length; i++)
            {
                map[PatternDefs[i].Id] = PatternDefs[i];
            }
            return map;
        }

        private static PatternDef[] BuildPatterns()
        {
            List<IReadOnlyList<GridCoord>> row3Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                for (int startCol = 0; startCol <= 2; startCol++)
                {
                    row3Shapes.Add(new[]
                    {
                        new GridCoord(startCol, row),
                        new GridCoord(startCol + 1, row),
                        new GridCoord(startCol + 2, row)
                    });
                }
            }

            List<IReadOnlyList<GridCoord>> col3Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                col3Shapes.Add(new[]
                {
                    new GridCoord(col, 0),
                    new GridCoord(col, 1),
                    new GridCoord(col, 2)
                });
            }

            List<IReadOnlyList<GridCoord>> diag3Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int startCol = 0; startCol <= 2; startCol++)
            {
                diag3Shapes.Add(new[]
                {
                    new GridCoord(startCol, 0),
                    new GridCoord(startCol + 1, 1),
                    new GridCoord(startCol + 2, 2)
                });
                diag3Shapes.Add(new[]
                {
                    new GridCoord(startCol, 2),
                    new GridCoord(startCol + 1, 1),
                    new GridCoord(startCol + 2, 0)
                });
            }

            List<IReadOnlyList<GridCoord>> row4Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                for (int startCol = 0; startCol <= 1; startCol++)
                {
                    row4Shapes.Add(new[]
                    {
                        new GridCoord(startCol, row),
                        new GridCoord(startCol + 1, row),
                        new GridCoord(startCol + 2, row),
                        new GridCoord(startCol + 3, row)
                    });
                }
            }

            IReadOnlyList<GridCoord>[] corner4Shapes =
            {
                new[]
                {
                    new GridCoord(0, 0),
                    new GridCoord(4, 0),
                    new GridCoord(0, 2),
                    new GridCoord(4, 2)
                }
            };

            List<IReadOnlyList<GridCoord>> row5Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int row = 0; row < PressConstants.Rows; row++)
            {
                row5Shapes.Add(new[]
                {
                    new GridCoord(0, row),
                    new GridCoord(1, row),
                    new GridCoord(2, row),
                    new GridCoord(3, row),
                    new GridCoord(4, row)
                });
            }

            List<IReadOnlyList<GridCoord>> cross5Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int centerCol = 1; centerCol <= 3; centerCol++)
            {
                cross5Shapes.Add(new[]
                {
                    new GridCoord(centerCol, 0),
                    new GridCoord(centerCol - 1, 1),
                    new GridCoord(centerCol, 1),
                    new GridCoord(centerCol + 1, 1),
                    new GridCoord(centerCol, 2)
                });
            }

            IReadOnlyList<GridCoord>[] zig5Shapes =
            {
                new[]
                {
                    new GridCoord(0, 0),
                    new GridCoord(1, 1),
                    new GridCoord(2, 2),
                    new GridCoord(3, 1),
                    new GridCoord(4, 0)
                },
                new[]
                {
                    new GridCoord(0, 2),
                    new GridCoord(1, 1),
                    new GridCoord(2, 0),
                    new GridCoord(3, 1),
                    new GridCoord(4, 2)
                }
            };

            List<IReadOnlyList<GridCoord>> x5Shapes = new List<IReadOnlyList<GridCoord>>();
            for (int startCol = 0; startCol <= 2; startCol++)
            {
                x5Shapes.Add(new[]
                {
                    new GridCoord(startCol, 0),
                    new GridCoord(startCol + 2, 0),
                    new GridCoord(startCol + 1, 1),
                    new GridCoord(startCol, 2),
                    new GridCoord(startCol + 2, 2)
                });
            }

            // Note: matches patterns.json id "frame_10" which covers the 12-cell outer perimeter ring.
            IReadOnlyList<GridCoord>[] frameShapes =
            {
                new[]
                {
                    new GridCoord(0, 0),
                    new GridCoord(0, 1),
                    new GridCoord(0, 2),
                    new GridCoord(1, 0),
                    new GridCoord(1, 2),
                    new GridCoord(2, 0),
                    new GridCoord(2, 2),
                    new GridCoord(3, 0),
                    new GridCoord(3, 2),
                    new GridCoord(4, 0),
                    new GridCoord(4, 1),
                    new GridCoord(4, 2)
                }
            };

            List<GridCoord> all15 = new List<GridCoord>(PressConstants.CellCount);
            for (int col = 0; col < PressConstants.Cols; col++)
            {
                for (int row = 0; row < PressConstants.Rows; row++)
                {
                    all15.Add(new GridCoord(col, row));
                }
            }
            IReadOnlyList<GridCoord>[] mastheadShapes = { all15 };

            return new[]
            {
                new PatternDef(PatternId.Row3, "row_3", "Row of 3", "Any 3 horizontally adjacent matching glyphs.", 1.0f, 3, 1, row3Shapes),
                new PatternDef(PatternId.Col3, "col_3", "Full Column", "Any full vertical column of 3 matching glyphs.", 1.2f, 3, 2, col3Shapes),
                new PatternDef(PatternId.Diag3, "diag_3", "Diagonal 3", "Any 3-cell diagonal of matching glyphs.", 1.5f, 3, 3, diag3Shapes),
                new PatternDef(PatternId.Row4, "row_4", "Row of 4", "Any 4 horizontally adjacent matching glyphs.", 2.0f, 4, 4, row4Shapes),
                new PatternDef(PatternId.Corner4, "corner_4", "Four Corners", "All 4 outer corners of the 5x3 sheet.", 2.5f, 4, 5, corner4Shapes),
                new PatternDef(PatternId.Row5, "row_5", "Full Line", "Full horizontal row of 5 matching glyphs.", 3.5f, 5, 6, row5Shapes),
                new PatternDef(PatternId.Cross5, "cross_5", "Plus Cross", "Plus-sign (+) of 5 matching cells.", 4.0f, 5, 7, cross5Shapes),
                new PatternDef(PatternId.Zig5, "zig_5", "Zig-Zag 5", "V or inverted-V across 5 columns.", 4.5f, 5, 8, zig5Shapes),
                new PatternDef(PatternId.X5, "x_5", "X-Cross", "Full 5-cell X-cross in a 3x3 window.", 5.0f, 5, 9, x5Shapes),
                new PatternDef(PatternId.Frame10, "frame_10", "Perimeter Frame", "Outer perimeter ring of the 5x3 sheet.", 7.0f, 12, 10, frameShapes),
                new PatternDef(PatternId.Masthead15, "masthead_15", "Full Masthead", "Full 5x3 sheet, all 15 cells identical.", 12.0f, 15, 11, mastheadShapes)
            };
        }
    }
}
