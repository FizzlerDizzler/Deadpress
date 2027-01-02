using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// 3-Act, 8-Edition campaign catalog: 12 expanded Type-Dies (24 total with StarterCatalog),
    /// 8 Pressman's Sundries, 5 Living Slugs with 1920s noir ticker-tape dialogue,
    /// 6 Pneumatic Dispatch route templates, 3 Shift Loadouts, Act-III Censor Decrees,
    /// and deterministic Archive Fuse Breaker sequence rules.
    /// Zero UnityEngine references, pure C# 9, SeededRng only.
    /// </summary>
    public static class CampaignCatalog
    {
        public static readonly EditionQuota[] CampaignEditions =
        {
            new EditionQuota(1, "EDITION NO. 1 -- MORNING DESK", 240),
            new EditionQuota(2, "EDITION NO. 2 -- CITY DESK", 400),
            new EditionQuota(3, "EDITION NO. 3 -- LATE FINAL", 620),
            new EditionQuota(4, "EDITION NO. 4 -- NIGHT WIRE", 960),
            new EditionQuota(5, "EDITION NO. 5 -- TELEGRAPH EXTRA", 1480),
            new EditionQuota(6, "EDITION NO. 6 -- MIDNIGHT PROOF", 2250),
            new EditionQuota(7, "EDITION NO. 7 -- MARTIAL LOCKDOWN", 3450),
            new EditionQuota(8, "EDITION NO. 8 -- FINAL EDITION", 5200)
        };

        public static readonly TypeDieDef[] ExpansionTypeDies =
        {
            // Pressure (3 new -> 6 total)
            new TypeDieDef(
                "heavy_flywheel",
                "Heavy Flywheel",
                TypeDieArchetype.Pressure,
                TypeDieEffectKind.HeavyFlywheel,
                2,
                "+1 Pressure on pulls 2 through 4 each cycle.",
                "Once cast iron gathers momentum, it forgets how to slow."),
            new TypeDieDef(
                "pneumatic_accumulator",
                "Pneumatic Accumulator",
                TypeDieArchetype.Pressure,
                TypeDieEffectKind.PneumaticAccumulator,
                3,
                "+1 Pressure per unheld Brass Clamp owned (max +3).",
                "Unspent air pressure slams straight through the platen."),
            new TypeDieDef(
                "rotary_camshaft",
                "Rotary Camshaft",
                TypeDieArchetype.Pressure,
                TypeDieEffectKind.RotaryCamshaft,
                2,
                "+2 Pressure on even-numbered pulls.",
                "Every second revolution drops with ledger-book cruelty."),

            // InkScaling (3 new -> 6 total)
            new TypeDieDef(
                "gilded_masthead_block",
                "Gilded Masthead Block",
                TypeDieArchetype.InkScaling,
                TypeDieEffectKind.GildedMastheadBlock,
                3,
                "x1.35 score on 5+ cell patterns.",
                "Reserved for front-page headlines that refuse to whisper."),
            new TypeDieDef(
                "carbon_paper_matrix",
                "Carbon-Paper Matrix",
                TypeDieArchetype.InkScaling,
                TypeDieEffectKind.CarbonPaperMatrix,
                2,
                "+3 base value to Wire Bolt, Sunburst, and Asterism.",
                "One strike prints two sheets, one for the desk and one for the vault."),
            new TypeDieDef(
                "proofreaders_loupe",
                "Proofreader's Loupe",
                TypeDieArchetype.InkScaling,
                TypeDieEffectKind.ProofreadersLoupe,
                2,
                "+0.20x Edition Mult per clamped column on scoring pulls (max +0.60x).",
                "Under ground glass, every locked line pays full tariff."),

            // CrucibleFlesh (3 new -> 6 total)
            new TypeDieDef(
                "hot_lead_mold",
                "Hot-Lead Mold",
                TypeDieArchetype.CrucibleFlesh,
                TypeDieEffectKind.HotLeadMold,
                2,
                "+15 flat Impressions on scoring pulls while wearing any prosthetic.",
                "Fresh metal seats deeper against scarred knuckles."),
            new TypeDieDef(
                "bone_saw_gauge",
                "Bone-Saw Gauge",
                TypeDieArchetype.CrucibleFlesh,
                TypeDieEffectKind.BoneSawGauge,
                2,
                "+0.12x Edition Mult per severed digit (max +0.60x).",
                "Each brass notch settles an old accounting."),
            new TypeDieDef(
                "crimson_fountain",
                "Crimson Fountain",
                TypeDieArchetype.CrucibleFlesh,
                TypeDieEffectKind.CrimsonFountain,
                3,
                "+1 Pressure and +10 flat IMP while Blood-Ink Overdrive is active.",
                "The ink well runs richest below eight sound fingers."),

            // Sabotage (3 new -> 6 total)
            new TypeDieDef(
                "blackout_condenser",
                "Blackout Condenser",
                TypeDieArchetype.Sabotage,
                TypeDieEffectKind.BlackoutCondenser,
                2,
                "First non-blackout pull per cycle with 2 Redacted Bars grants +25 IMP and +1 Stamp.",
                "Holds two censor smears like bottled lightning before they arc."),
            new TypeDieDef(
                "redactors_prism",
                "Redactor's Prism",
                TypeDieArchetype.Sabotage,
                TypeDieEffectKind.RedactorsPrism,
                3,
                "Redacted Bars count as wild for Wire Bolt and Sunburst patterns.",
                "Refracts black ink straight down the telegraph wire."),
            new TypeDieDef(
                "seditionists_quoin",
                "Seditionist's Quoin",
                TypeDieArchetype.Sabotage,
                TypeDieEffectKind.SeditionistsQuoin,
                2,
                "+0.35x Edition Mult on 0-clamp pulls; -0.5 Redacted Bar weight.",
                "A brass lock-wedge filed thin enough to beat inspection.")
        };

        public static readonly CensorDecreeDef[] ActThreeDecrees =
        {
            new CensorDecreeDef(
                CensorDecreeId.BlackoutQuotaTax,
                "BLACKOUT QUOTA TAX",
                "RED +1.5 / 4+ CELL +25%",
                "Redacted Bars gain +1.5 weight; 4+ cell patterns gain +25% score.",
                "lethal"),
            new CensorDecreeDef(
                CensorDecreeId.MartialLockdownSeal,
                "MARTIAL LOCKDOWN SEAL",
                "CLAMP 3 MAX / +1P",
                "Maximum 3 clamped columns during Lockdown; base Pressure gains +1.",
                "lethal")
        };

        private static readonly SundryDef[] SundryDefs =
        {
            new SundryDef(
                SundryId.KeroseneFlask,
                "kerosene_flask",
                "Kerosene Lamp Flask",
                1,
                "Drops clamp jam heat by -25% on next pull and grants +2 Pressure.",
                "Clear flame steadies the drum and buys one clean bite."),
            new SundryDef(
                SundryId.BenzineRag,
                "benzine_rag",
                "Typesetter's Benzine Rag",
                1,
                "Scrubs visible Redacted Bars on the current sheet into Section Mark or Ampersand.",
                "Stings the eyes, saves the proof."),
            new SundryDef(
                SundryId.LeadRation,
                "lead_ration",
                "Lead Ingot Ration",
                1,
                "Waives next Crucible Prosthetic or Etching Graft cost (or +25% Pattern Mult mid-cycle).",
                "Unmarked bunker metal asks no questions."),
            new SundryDef(
                SundryId.BoneBurnisher,
                "bone_burnisher",
                "Bone-Folder Burnisher",
                2,
                "Next pull's highest-scoring horizontal or diagonal line retriggers +1 time.",
                "Smooths wet type until it pays twice."),
            new SundryDef(
                SundryId.SmuggledRagPaper,
                "smuggled_rag_paper",
                "Smuggled Rag-Paper Roll",
                1,
                "Immediately banks 60% of unbanked Impressions, safe from Blackout.",
                "Heavy cotton stock hides from censor ink."),
            new SundryDef(
                SundryId.PneumaticBribe,
                "pneumatic_bribe",
                "Pneumatic Bribe Capsule",
                2,
                "Suspends the active Edition's Censor Decree penalty for this cycle.",
                "Folded scrip travels upstairs faster than orders."),
            new SundryDef(
                SundryId.BloodTallowTaper,
                "blood_tallow_taper",
                "Blood-Tallow Taper",
                1,
                "Grants +0.60x Blood-Ink Mult for 2 pulls at +1.5 temporary Redacted Bar weight.",
                "Burns red, casts long shadows on the galley."),
            new SundryDef(
                SundryId.RosinChalk,
                "rosin_chalk",
                "Rosin Grip Chalk",
                1,
                "Suppresses Right-Hand lever drag/jam penalties for 1 cycle and grants +1 temp Clamp.",
                "White dust keeps brass handles honest.")
        };

        private static readonly LivingSlugDef[] LivingSlugDefs =
        {
            new LivingSlugDef(
                LivingSlugId.Proofreader,
                "slug_proofreader",
                "The Proofreader",
                3,
                "+2 Pressure next pull whenever Row 2 stamps a match or pressure hit.",
                new[]
                {
                    "MARGIN THIN. SET CENTER LEAD.",
                    "ROW TWO HOLDS. DO NOT FLINCH.",
                    "INK SHORT. PRESS HARDER, CLERK.",
                    "ANOTHER SLOPPY PROOF. RECHECK.",
                    "CENTER LINE PAYS THE WATCHMAN."
                }),
            new LivingSlugDef(
                LivingSlugId.SeditiousAmpersand,
                "slug_seditious_amp",
                "The Seditious Ampersand",
                3,
                "x1.75 score on any Ampersand pattern; adds +0.35 Redacted weight this cycle when triggered.",
                new[]
                {
                    "AMPERSAND BINDING. BUREAU WATCHES.",
                    "LINK THE NAMES. BURN THE FILE.",
                    "DOUBLE LEDGER PRINTED CLEAN.",
                    "THEY SMELL WET INK UPSTAIRS.",
                    "JOINED IN LEAD. IMPOSSIBLE TO REDACT."
                }),
            new LivingSlugDef(
                LivingSlugId.BlankLead,
                "slug_blank_lead",
                "The Blank Lead",
                2,
                "Echoes the passive effect of your first grafted Type-Die and taps Breaker Fuse clues.",
                new[]
                {
                    "ECHO LOCKED. FIRST DIE REPEATS.",
                    "WALL FOUR BREAKER HUMS SOFT.",
                    "QUIET LEAD HEARS THE VAULT RELAY.",
                    "NO GLYPH. ONLY WIRE AND CODE."
                }),
            new LivingSlugDef(
                LivingSlugId.LinotypeWidow,
                "slug_linotype_widow",
                "The Linotype Widow",
                3,
                "On any 0-pattern dead pull, mints +1 Brass Stamp and vents +2 Pity Pressure next pull.",
                new[]
                {
                    "DEAD SHEET. ONE STAMP SALVAGED.",
                    "ORPHAN LINE. BOILER PAID EXTRA.",
                    "EMPTY PROOF FEEDS THE NEXT DROP.",
                    "STRIKE DRY, COLLECT IN BRASS."
                }),
            new LivingSlugDef(
                LivingSlugId.CensorsMole,
                "slug_censors_mole",
                "The Censor's Mole",
                3,
                "Converts 1-2 Redacted Bars on a non-blackout sheet into +18 IMP each.",
                new[]
                {
                    "TWO BARS CLEANED. FILED QUIET.",
                    "DISPATCH ALTERED. BUREAU BLIND.",
                    "SCRAPED BLACK SMEAR INTO COIN.",
                    "SUB-DESK COPY CLEARED FOR WIRE."
                })
        };

        private static readonly ShiftLoadoutDef[] ShiftLoadoutDefs =
        {
            new ShiftLoadoutDef(
                ShiftLoadoutId.NightDeskStandard,
                "Night-Desk Standard",
                "10 intact fingers, 2 clamps, starts with 1 Kerosene Lamp Flask.",
                10,
                2,
                0f,
                SundryId.KeroseneFlask,
                null,
                false),
            new ShiftLoadoutDef(
                ShiftLoadoutId.IronHandVeteran,
                "Iron-Hand Veteran",
                "9 intact fingers (pre-fitted Iron Knuckle Splint), +0.15x Blood-Ink, 1 Lead Ingot Ration.",
                9,
                2,
                0f,
                SundryId.LeadRation,
                null,
                true),
            new ShiftLoadoutDef(
                ShiftLoadoutId.UndergroundSaboteur,
                "Underground Saboteur",
                "10 intact fingers, 3 clamps, pre-grafted Censor's Razor, 1 Benzine Rag, +0.5 Redacted weight.",
                10,
                3,
                0.5f,
                SundryId.BenzineRag,
                "censors_razor",
                false)
        };

        private static readonly SundryId[] BoilerSundryPool =
        {
            SundryId.KeroseneFlask,
            SundryId.RosinChalk,
            SundryId.BenzineRag
        };

        private static readonly Dictionary<SundryId, SundryDef> SundryById = BuildSundryById();
        private static readonly Dictionary<LivingSlugId, LivingSlugDef> SlugById = BuildSlugById();
        private static readonly Dictionary<ShiftLoadoutId, ShiftLoadoutDef> LoadoutById = BuildLoadoutById();

        public static IReadOnlyList<SundryDef> Sundries
        {
            get { return SundryDefs; }
        }

        public static IReadOnlyList<LivingSlugDef> LivingSlugs
        {
            get { return LivingSlugDefs; }
        }

        public static IReadOnlyList<ShiftLoadoutDef> ShiftLoadouts
        {
            get { return ShiftLoadoutDefs; }
        }

        public static SundryDef GetSundry(SundryId id)
        {
            return SundryById[id];
        }

        public static LivingSlugDef GetLivingSlug(LivingSlugId id)
        {
            return SlugById[id];
        }

        public static ShiftLoadoutDef GetShiftLoadout(ShiftLoadoutId id)
        {
            return LoadoutById[id];
        }

        public static int GetActNumber(int editionNumber)
        {
            if (editionNumber <= 3)
            {
                return 1;
            }
            if (editionNumber <= 6)
            {
                return 2;
            }
            if (editionNumber <= 8)
            {
                return 3;
            }
            return 4;
        }

        public static string GetActTitle(int editionNumber)
        {
            switch (GetActNumber(editionNumber))
            {
                case 1:
                    return "Morning Desk";
                case 2:
                    return "Night Wire";
                case 3:
                    return "Martial Lockdown";
                default:
                    return "Endless Overtime";
            }
        }

        public static EditionQuota GetEditionQuota(int editionNumber)
        {
            if (editionNumber <= 0)
            {
                return CampaignEditions[0];
            }
            if (editionNumber <= CampaignEditions.Length)
            {
                return CampaignEditions[editionNumber - 1];
            }

            int prev = CampaignEditions[CampaignEditions.Length - 1].FinalQuota;
            for (int ed = CampaignEditions.Length + 1; ed <= editionNumber; ed++)
            {
                prev = (int)Math.Round(prev * PressConstants.EndlessQuotaGrowthFactor, MidpointRounding.AwayFromZero);
            }
            return new EditionQuota(editionNumber, "EDITION NO. " + editionNumber + " -- OVERTIME", prev);
        }

        public static SundryDef[] RollSundryDefsForEdition(uint seed, int editionNumber)
        {
            SundryDef[] pool = (SundryDef[])SundryDefs.Clone();
            uint hash = unchecked(seed ^ (0x517CC1B7u * (uint)Math.Max(1, editionNumber)) ^ 0xA5A5A5A5u);
            SeededRng rng = new SeededRng(hash);
            rng.Shuffle(pool);

            int count = Math.Min(PressConstants.SundryOffersPerEdition, pool.Length);
            SundryDef[] rolled = new SundryDef[count];
            for (int i = 0; i < count; i++)
            {
                rolled[i] = pool[i];
            }
            return rolled;
        }

        public static SundryOffer[] CreateSundryOffers(
            IReadOnlyList<SundryDef> defs,
            int brassStamps,
            int ownedCount,
            ISet<SundryId> purchasedIds)
        {
            if (defs == null || defs.Count == 0)
            {
                return Array.Empty<SundryOffer>();
            }
            bool hasSpace = ownedCount < PressConstants.MaxSundrySlots;
            SundryOffer[] offers = new SundryOffer[defs.Count];
            for (int i = 0; i < defs.Count; i++)
            {
                SundryDef d = defs[i];
                bool purchased = purchasedIds != null && purchasedIds.Contains(d.Id);
                offers[i] = new SundryOffer(
                    d.Id,
                    d.Key,
                    d.Name,
                    d.StampCost,
                    d.Description,
                    purchased,
                    !purchased && hasSpace && brassStamps >= d.StampCost);
            }
            return offers;
        }

        public static int[] RollBreakerSequence(uint seed)
        {
            int[] seq = { 0, 1, 2 };
            SeededRng rng = new SeededRng(seed ^ 0x6C8E9CF5u);
            rng.Shuffle(seq);
            return seq;
        }

        public static string PickTickerLine(
            LivingSlugId id,
            SeededRng rng,
            IReadOnlyList<int> breakerExpectedSequence = null,
            int breakerFusesRecovered = 0)
        {
            LivingSlugDef def = GetLivingSlug(id);
            if (id == LivingSlugId.BlankLead && breakerExpectedSequence != null && breakerExpectedSequence.Count >= 3)
            {
                int slotIdx = Math.Min(2, Math.Max(0, breakerFusesRecovered));
                if (rng == null || rng.NextFloat() < 0.55f)
                {
                    return "BREAKER CIPHER " + (slotIdx + 1) + ": SLOT FUSE " + (breakerExpectedSequence[slotIdx] + 1) + ".";
                }
            }
            if (def.TickerLines.Count == 0)
            {
                return def.Name.ToUpperInvariant() + " ACTIVE.";
            }
            if (rng == null)
            {
                return def.TickerLines[0];
            }
            return def.TickerLines[rng.NextInt(def.TickerLines.Count)];
        }

        public static DispatchNodeOffer[] RollDispatchOffers(
            uint seed,
            int clearedEditionNumber,
            int fusesRecovered,
            int ownedSlugCount)
        {
            uint hash = unchecked(seed ^ (0x27D4EB2Fu * (uint)Math.Max(1, clearedEditionNumber)) ^ 0x165667B1u);
            SeededRng rng = new SeededRng(hash);

            List<DispatchRouteKind> pool = new List<DispatchRouteKind>
            {
                DispatchRouteKind.SmelterConduit,
                DispatchRouteKind.BlackMarketTube,
                DispatchRouteKind.BoilerSupplyDrop,
                DispatchRouteKind.BureauAuditOffice,
                DispatchRouteKind.ArchiveSubVault,
                DispatchRouteKind.PressmansCache
            };

            bool needFuse = fusesRecovered < PressConstants.TotalFusesForEscape;
            bool forceFuseLane = needFuse && (
                clearedEditionNumber == 2
                || clearedEditionNumber == 4
                || clearedEditionNumber == 6
                || (clearedEditionNumber >= 7 && fusesRecovered < PressConstants.TotalFusesForEscape));

            if (!needFuse)
            {
                pool.Remove(DispatchRouteKind.ArchiveSubVault);
            }

            rng.Shuffle(pool);

            List<DispatchRouteKind> chosen = new List<DispatchRouteKind>(3);
            if (forceFuseLane)
            {
                chosen.Add(DispatchRouteKind.ArchiveSubVault);
            }

            for (int i = 0; i < pool.Count && chosen.Count < 3; i++)
            {
                if (!chosen.Contains(pool[i]))
                {
                    chosen.Add(pool[i]);
                }
            }

            rng.Shuffle(chosen);

            DispatchNodeOffer[] offers = new DispatchNodeOffer[chosen.Count];
            OperatorMemorialRecord memorial = OperatorMemorialStore.CurrentUnclaimed;
            bool injectMemorial = memorial != null && !memorial.Claimed && clearedEditionNumber >= 2;
            int memorialLane = injectMemorial ? Math.Min(chosen.Count - 1, Math.Max(0, rng.NextInt(chosen.Count))) : -1;
            if (injectMemorial && forceFuseLane && chosen[memorialLane] == DispatchRouteKind.ArchiveSubVault)
            {
                memorialLane = (memorialLane + 1) % chosen.Count;
            }

            for (int i = 0; i < chosen.Count; i++)
            {
                if (i == memorialLane)
                {
                    string nodeId = "ed" + clearedEditionNumber + "_lane" + i + "_operator_parcel";
                    string dieLabel = memorial.SecondaryEffect.HasValue
                        ? (memorial.PrimaryDieName + " [2/2]")
                        : memorial.PrimaryDieName;
                    offers[i] = new DispatchNodeOffer(
                        nodeId,
                        DispatchRouteKind.RecoveredOperatorParcel,
                        "PARCEL: " + memorial.OperatorSerial,
                        "+1 Brass Stamp & Heirloom " + dieLabel + ".",
                        1,
                        0,
                        0f,
                        0f,
                        false,
                        false,
                        false,
                        null,
                        "Salvaged brass galley tag from fallen shift.",
                        memorial);
                }
                else
                {
                    offers[i] = BuildDispatchOffer(chosen[i], clearedEditionNumber, i, rng, ownedSlugCount);
                }
            }
            return offers;
        }

        public static SubDeskDirectiveDef RollSubDeskDirective(uint seed, int editionNumber)
        {
            uint hash = unchecked(seed ^ (0x9E3779B9u * (uint)Math.Max(1, editionNumber)) ^ 0x7F4A7C15u);
            SeededRng rng = new SeededRng(hash);

            bool cleanCol3 = rng.NextInt(2) == 0;
            bool defiance = rng.NextInt(2) == 0;

            string bureauTitle = cleanCol3 ? "COPY DESK COLUMN" : "NO-CLAMP PROOF";
            string bureauRule = cleanCol3 ? "HIT COL_3 WITH 0 REDACTED" : "HIT ROW_4+ WITH 0 CLAMPS";
            string bureauReward = "+2 ST & -0.35 RED WT";
            SubDeskPredicateKind bureauPred = cleanCol3
                ? SubDeskPredicateKind.CleanVerticalCol3
                : SubDeskPredicateKind.UnclampedFourPlusLine;

            string ugTitle = defiance ? "SLIP-PROOF DEFIANCE" : "BLEED THE GALLEY";
            string ugRule = defiance ? "2+ HITS WITH 2 REDACTED" : "3+ HITS ON <=8 DIGITS";
            string ugReward = "FREE CRUCIBLE +0.15x";
            SubDeskPredicateKind ugPred = defiance
                ? SubDeskPredicateKind.RedactedTwoPatternDefiance
                : SubDeskPredicateKind.BloodInkMultiHit;

            return new SubDeskDirectiveDef(
                editionNumber,
                bureauTitle,
                bureauRule,
                bureauReward,
                bureauPred,
                ugTitle,
                ugRule,
                ugReward,
                ugPred,
                SubDeskClauseSide.None);
        }

        private static DispatchNodeOffer BuildDispatchOffer(
            DispatchRouteKind kind,
            int clearedEditionNumber,
            int laneIndex,
            SeededRng rng,
            int ownedSlugCount)
        {
            string nodeId = "ed" + clearedEditionNumber + "_lane" + laneIndex + "_" + kind.ToString().ToLowerInvariant();
            switch (kind)
            {
                case DispatchRouteKind.SmelterConduit:
                    return new DispatchNodeOffer(
                        nodeId,
                        kind,
                        "SMELTER CONDUIT",
                        "+2 Brass Stamps & +1 Free Crucible Action.",
                        2,
                        0,
                        0f,
                        0f,
                        true,
                        false,
                        false,
                        null,
                        "Heat from the foundry line softens one brass graft.");
                case DispatchRouteKind.BlackMarketTube:
                {
                    SundryId sundry = (SundryId)rng.NextInt(SundryDefs.Length);
                    SundryDef def = GetSundry(sundry);
                    return new DispatchNodeOffer(
                        nodeId,
                        kind,
                        "BLACK-MARKET TUBE",
                        "+1 Brass Stamp & " + def.Name + ".",
                        1,
                        0,
                        0f,
                        0f,
                        false,
                        false,
                        false,
                        sundry,
                        "Unstamped parcel drops from the basement chute.");
                }
                case DispatchRouteKind.BoilerSupplyDrop:
                {
                    SundryId sundry = BoilerSundryPool[rng.NextInt(BoilerSundryPool.Length)];
                    SundryDef def = GetSundry(sundry);
                    return new DispatchNodeOffer(
                        nodeId,
                        kind,
                        "BOILER SUPPLY DROP",
                        "+1 Pressure & " + def.Name + ".",
                        0,
                        1,
                        0f,
                        0f,
                        false,
                        false,
                        false,
                        sundry,
                        "Steam fitter leaves a spare valve and a lamp tin.");
                }
                case DispatchRouteKind.BureauAuditOffice:
                    return new DispatchNodeOffer(
                        nodeId,
                        kind,
                        "BUREAU AUDIT OFFICE",
                        "+3 Brass Stamps, +0.10x Edition Mult, +0.25 Redacted weight.",
                        3,
                        0,
                        0.10f,
                        0.25f,
                        false,
                        false,
                        false,
                        null,
                        "Risk the upper desk; the pay is heavy and inked black.");
                case DispatchRouteKind.ArchiveSubVault:
                    return new DispatchNodeOffer(
                        nodeId,
                        kind,
                        "ARCHIVE SUB-VAULT",
                        "+1 Archive Fuse Cipher & +1 Brass Stamp.",
                        1,
                        0,
                        0f,
                        0f,
                        false,
                        true,
                        false,
                        null,
                        "Sealed copper fuse tagged for Rear Breaker Wall 4.");
                case DispatchRouteKind.PressmansCache:
                default:
                    if (ownedSlugCount >= LivingSlugDefs.Length)
                    {
                        return new DispatchNodeOffer(
                            nodeId,
                            DispatchRouteKind.PressmansCache,
                            "PRESSMAN'S CACHE",
                            "+3 Brass Stamps (all 5 Living Slugs recovered).",
                            3,
                            0,
                            0f,
                            0f,
                            false,
                            false,
                            false,
                            null,
                            "Empty velvet tray; scrap brass remains.");
                    }
                    return new DispatchNodeOffer(
                        nodeId,
                        DispatchRouteKind.PressmansCache,
                        "PRESSMAN'S CACHE",
                        "+1 Living Slug & ticker-tape line.",
                        0,
                        0,
                        0f,
                        0f,
                        false,
                        false,
                        true,
                        null,
                        "Something warm hums inside the locked case.");
            }
        }

        private static Dictionary<SundryId, SundryDef> BuildSundryById()
        {
            Dictionary<SundryId, SundryDef> map = new Dictionary<SundryId, SundryDef>(SundryDefs.Length);
            for (int i = 0; i < SundryDefs.Length; i++)
            {
                map[SundryDefs[i].Id] = SundryDefs[i];
            }
            return map;
        }

        private static Dictionary<LivingSlugId, LivingSlugDef> BuildSlugById()
        {
            Dictionary<LivingSlugId, LivingSlugDef> map = new Dictionary<LivingSlugId, LivingSlugDef>(LivingSlugDefs.Length);
            for (int i = 0; i < LivingSlugDefs.Length; i++)
            {
                map[LivingSlugDefs[i].Id] = LivingSlugDefs[i];
            }
            return map;
        }

        private static Dictionary<ShiftLoadoutId, ShiftLoadoutDef> BuildLoadoutById()
        {
            Dictionary<ShiftLoadoutId, ShiftLoadoutDef> map = new Dictionary<ShiftLoadoutId, ShiftLoadoutDef>(ShiftLoadoutDefs.Length);
            for (int i = 0; i < ShiftLoadoutDefs.Length; i++)
            {
                map[ShiftLoadoutDefs[i].Id] = ShiftLoadoutDefs[i];
            }
            return map;
        }
    }
}
