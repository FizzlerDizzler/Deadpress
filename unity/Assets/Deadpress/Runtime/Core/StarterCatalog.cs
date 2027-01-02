using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// Starter vertical-slice catalog matching DEADPRESS glyphs.json, patterns.json,
    /// 24 craftable Type-Dies (12 core + 12 CampaignCatalog), 8 Censor Decrees,
    /// 3 Crucible Prosthetics, -7% clamp jam heat table, cycle modes, and 8-edition campaign quotas.
    /// </summary>
    public static class StarterCatalog
    {
        public static readonly float[] HoldJamByCount = { 0f, 0.01f, 0.11f, 0.27f, 0.48f, 0.79f };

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

        private static readonly TypeDieDef[] TypeDieDefs = BuildAllTypeDies();

        private static readonly CensorDecreeDef[] CensorDecreeDefs = BuildAllDecrees();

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

        private static readonly EditionQuota[] EditionQuotas = CampaignCatalog.CampaignEditions;

        private static readonly Dictionary<GlyphId, GlyphDef> GlyphById = BuildGlyphById();
        private static readonly Dictionary<string, GlyphDef> GlyphByKey = BuildGlyphByKey();
        private static readonly Dictionary<PatternId, PatternDef> PatternById = BuildPatternById();
        private static readonly Dictionary<string, TypeDieDef> TypeDieById = BuildTypeDieById();
        private static readonly Dictionary<CensorDecreeId, CensorDecreeDef> DecreeById = BuildDecreeById();

        public static IReadOnlyList<GlyphDef> Glyphs
        {
            get { return GlyphDefs; }
        }

        public static IReadOnlyList<PatternDef> Patterns
        {
            get { return PatternDefs; }
        }

        public static IReadOnlyList<TypeDieDef> TypeDies
        {
            get { return TypeDieDefs; }
        }

        public static IReadOnlyList<CensorDecreeDef> CensorDecrees
        {
            get { return CensorDecreeDefs; }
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

        public static bool TryGetTypeDie(string dieId, out TypeDieDef def)
        {
            if (string.IsNullOrEmpty(dieId))
            {
                def = null;
                return false;
            }
            return TypeDieById.TryGetValue(dieId.Trim().ToLowerInvariant(), out def);
        }

        public static TypeDieDef GetTypeDie(string dieId)
        {
            if (TryGetTypeDie(dieId, out TypeDieDef def))
            {
                return def;
            }
            throw new KeyNotFoundException("Unknown Type-Die id: " + dieId);
        }

        public static CensorDecreeDef GetCensorDecree(CensorDecreeId id)
        {
            return DecreeById[id];
        }

        public static CensorDecreeDef[] RollRunDecrees(uint seed)
        {
            CensorDecreeDef[] act12Pool = new CensorDecreeDef[6];
            for (int i = 0; i < 6; i++)
            {
                act12Pool[i] = CensorDecreeDefs[i];
            }
            CensorDecreeDef[] act3Pool = (CensorDecreeDef[])CampaignCatalog.ActThreeDecrees.Clone();

            SeededRng decreeRng = new SeededRng(seed ^ 0x9E3779B9u);
            decreeRng.Shuffle(act12Pool);
            decreeRng.Shuffle(act3Pool);

            CensorDecreeDef[] chosen = new CensorDecreeDef[PressConstants.TotalEditions];
            for (int i = 0; i < chosen.Length; i++)
            {
                if (i < act12Pool.Length)
                {
                    chosen[i] = act12Pool[i];
                }
                else
                {
                    chosen[i] = act3Pool[(i - act12Pool.Length) % act3Pool.Length];
                }
            }
            return chosen;
        }

        public static TypeDieDef[] RollTypeDieDefsForEdition(uint seed, int editionNumber)
        {
            TypeDieDef[] pool = (TypeDieDef[])TypeDieDefs.Clone();
            uint edHash = unchecked(seed ^ (0x85EBCA6Bu * (uint)Math.Max(1, editionNumber)) ^ 0xC2B2AE35u);
            SeededRng offerRng = new SeededRng(edHash);
            offerRng.Shuffle(pool);

            int count = Math.Min(PressConstants.TypeDieOffersPerEdition, pool.Length);
            TypeDieDef[] rolled = new TypeDieDef[count];
            for (int i = 0; i < count; i++)
            {
                rolled[i] = pool[i];
            }
            return rolled;
        }

        public static TypeDieOffer[] CreateTypeDieOffers(
            IReadOnlyList<TypeDieDef> defs,
            int brassStamps,
            ISet<string> purchasedIds)
        {
            if (defs == null || defs.Count == 0)
            {
                return Array.Empty<TypeDieOffer>();
            }
            TypeDieOffer[] offers = new TypeDieOffer[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                TypeDieDef d = defs[i];
                bool purchased = purchasedIds != null && purchasedIds.Contains(d.Id);
                offers[i] = new TypeDieOffer(
                    d.Id,
                    d.Name,
                    d.Archetype,
                    d.StampCost,
                    d.Description,
                    d.FlavorText,
                    purchased,
                    !purchased && brassStamps >= d.StampCost);
            }
            return offers;
        }

        public static ProstheticOffer[] CreateProstheticOffers(int brassStamps, int unSplintedStubCount)
        {
            bool canForge = unSplintedStubCount > 0 && brassStamps >= PressConstants.ProstheticStampCost;
            return new[]
            {
                new ProstheticOffer(
                    ProstheticKind.BrassThimble,
                    "Brass Thimble",
                    "Restores grip and auto-locks Dagger/Double-Dagger cells in mapped col without clamp heat.",
                    PressConstants.ProstheticStampCost,
                    canForge),
                new ProstheticOffer(
                    ProstheticKind.IronKnuckleSplint,
                    "Iron Knuckle Splint",
                    "Restores grip and absorbs 1 column or lever jam per cycle.",
                    PressConstants.ProstheticStampCost,
                    canForge),
                new ProstheticOffer(
                    ProstheticKind.BloodNib,
                    "Blood Nib",
                    "Restores grip, converts Redacted Bars into +12 IMP each, and raises blackout threshold to 4 once per cycle.",
                    PressConstants.ProstheticStampCost,
                    canForge)
            };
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
            return CampaignCatalog.GetEditionQuota(editionNumber);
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

        private static TypeDieDef[] BuildAllTypeDies()
        {
            TypeDieDef[] core =
            {
                new TypeDieDef(
                    "brass_caliper",
                    "Brass Caliper",
                    TypeDieArchetype.Pressure,
                    TypeDieEffectKind.BrassCaliper,
                    1,
                    "+2 Pressure on Pull 1.",
                    "The first bite of the cylinder is always the deepest."),
                new TypeDieDef(
                    "steam_regulator",
                    "Steam Regulator",
                    TypeDieArchetype.Pressure,
                    TypeDieEffectKind.SteamRegulator,
                    2,
                    "+4 Pressure every 3rd pull.",
                    "A brass valve that coughs when the boiler sulks."),
                new TypeDieDef(
                    "boiler_governor",
                    "Boiler Governor",
                    TypeDieArchetype.Pressure,
                    TypeDieEffectKind.BoilerGovernor,
                    1,
                    "+1 Pressure on every pull.",
                    "Weighted brass balls spin steady while the pipes beg for mercy."),
                new TypeDieDef(
                    "lead_type_case",
                    "Lead Type-Case",
                    TypeDieArchetype.InkScaling,
                    TypeDieEffectKind.LeadTypeCase,
                    1,
                    "+2 base value to Section Mark and Ampersand.",
                    "The case remembers every masthead it has set."),
                new TypeDieDef(
                    "halftone_screen",
                    "Halftone Screen",
                    TypeDieArchetype.InkScaling,
                    TypeDieEffectKind.HalftoneScreen,
                    2,
                    "x1.5 Pattern Mult if 3+ patterns score in one pull.",
                    "Dots become a picture only when they crowd."),
                new TypeDieDef(
                    "double_strike_roller",
                    "Double-Strike Roller",
                    TypeDieArchetype.InkScaling,
                    TypeDieEffectKind.DoubleStrikeRoller,
                    2,
                    "The last scored pattern each pull scores twice.",
                    "The roller comes back for the wet ink."),
                new TypeDieDef(
                    "slag_ladle",
                    "Slag Ladle",
                    TypeDieArchetype.CrucibleFlesh,
                    TypeDieEffectKind.SlagLadle,
                    1,
                    "+2 Brass Stamps when smelting/crafting a Crucible prosthetic.",
                    "Waste metal still spends."),
                new TypeDieDef(
                    "iron_knuckle_block",
                    "Iron Knuckle Block",
                    TypeDieArchetype.CrucibleFlesh,
                    TypeDieEffectKind.IronKnuckleBlock,
                    2,
                    "+1 Pressure per 2 severed biological digits.",
                    "Where flesh gives out, cast iron remembers how to lean."),
                new TypeDieDef(
                    "tourniquet_clamp",
                    "Tourniquet Clamp",
                    TypeDieArchetype.CrucibleFlesh,
                    TypeDieEffectKind.TourniquetClamp,
                    3,
                    "Blood-Ink base per severed digit becomes +0.30x instead of +0.15x.",
                    "The ink trough drinks faster when the clamp is tight."),
                new TypeDieDef(
                    "censors_razor",
                    "Censor's Razor",
                    TypeDieArchetype.Sabotage,
                    TypeDieEffectKind.CensorsRazor,
                    2,
                    "+0.50x Edition Mult per Redacted Bar on sheet if count < 3.",
                    "A little censorship sells. Too much burns the run."),
                new TypeDieDef(
                    "underground_pamphlet",
                    "Underground Pamphlet",
                    TypeDieArchetype.Sabotage,
                    TypeDieEffectKind.UndergroundPamphlet,
                    3,
                    "Redacted Bars count as wild for Dagger and Double-Dagger patterns.",
                    "What they black out, the dagger still prints."),
                new TypeDieDef(
                    "smugglers_chase",
                    "Smuggler's Chase",
                    TypeDieArchetype.Sabotage,
                    TypeDieEffectKind.SmugglersChase,
                    2,
                    "+10 flat Impressions on scoring pull with 0 Redacted Bars.",
                    "Double-walled lockup that clears customs without a smear.")
            };

            TypeDieDef[] extra = CampaignCatalog.ExpansionTypeDies;
            TypeDieDef[] combined = new TypeDieDef[core.Length + extra.Length];
            Array.Copy(core, 0, combined, 0, core.Length);
            Array.Copy(extra, 0, combined, core.Length, extra.Length);
            return combined;
        }

        private static CensorDecreeDef[] BuildAllDecrees()
        {
            CensorDecreeDef[] baseDecrees =
            {
                new CensorDecreeDef(
                    CensorDecreeId.AdjacentClampHeatDouble,
                    "ADJACENT LOCK-BAR SURGE",
                    "ADJ HOLD x2 JAM",
                    "Adjacent clamped columns double clamp jam heat (x2.0).",
                    "strict"),
                new CensorDecreeDef(
                    CensorDecreeId.LeadRationingUnclampedMult,
                    "LEAD RATIONING ORDER",
                    "0 HELD x1.5 / -1P HOLD",
                    "0 clamped columns grants x1.5 Pattern Mult; each clamped column trims -1 Pressure.",
                    "strict"),
                new CensorDecreeDef(
                    CensorDecreeId.GagOrderHeldManiculeRedacts,
                    "BUREAU GAG ORDER",
                    "HELD -> REDACTS",
                    "Any Manicule held in a clamped column converts into a Redacted Bar on the next pull.",
                    "strict"),
                new CensorDecreeDef(
                    CensorDecreeId.OuterDrumCensorshipTax,
                    "OUTER DRUM CENSORSHIP TAX",
                    "OUTER +2 RED / MID +20%",
                    "Outer columns 1 and 5 gain +2.0 Redacted Bar weight; inner-column (2-4) patterns gain +20% score.",
                    "strict"),
                new CensorDecreeDef(
                    CensorDecreeId.ShortShiftMandate,
                    "SHORT-SHIFT MANDATE",
                    "FULL 5P / SHORT +4S +1P",
                    "Full Press has 5 pulls instead of 6; Short Edition grants 4 Brass Stamps and +1 Pressure.",
                    "advisory"),
                new CensorDecreeDef(
                    CensorDecreeId.OverheatedInkRail,
                    "OVERHEATED INK RAIL",
                    "+8% JAM/HOLD / CLEAN +10",
                    "+8% jam heat per clamped column, Bypass Fuse bonus pulls reduced to +1, clean 0-Redacted scoring pulls gain +10 IMP.",
                    "lethal")
            };

            CensorDecreeDef[] act3 = CampaignCatalog.ActThreeDecrees;
            CensorDecreeDef[] combined = new CensorDecreeDef[baseDecrees.Length + act3.Length];
            Array.Copy(baseDecrees, 0, combined, 0, baseDecrees.Length);
            Array.Copy(act3, 0, combined, baseDecrees.Length, act3.Length);
            return combined;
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

        private static Dictionary<string, TypeDieDef> BuildTypeDieById()
        {
            Dictionary<string, TypeDieDef> map = new Dictionary<string, TypeDieDef>(TypeDieDefs.Length);
            for (int i = 0; i < TypeDieDefs.Length; i++)
            {
                map[TypeDieDefs[i].Id.ToLowerInvariant()] = TypeDieDefs[i];
            }
            return map;
        }

        private static Dictionary<CensorDecreeId, CensorDecreeDef> BuildDecreeById()
        {
            Dictionary<CensorDecreeId, CensorDecreeDef> map = new Dictionary<CensorDecreeId, CensorDecreeDef>(CensorDecreeDefs.Length);
            for (int i = 0; i < CensorDecreeDefs.Length; i++)
            {
                map[CensorDecreeDefs[i].Id] = CensorDecreeDefs[i];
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

            // Matches patterns.json id "frame_10" which covers the 12-cell outer perimeter ring.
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
