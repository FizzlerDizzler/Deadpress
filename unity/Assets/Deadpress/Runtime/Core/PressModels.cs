using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    public static class PressConstants
    {
        public const int Cols = 5;
        public const int Rows = 3;
        public const int CellCount = Cols * Rows;
        public const int DrumSlotCount = 12;
        public const int TypeDieOffersPerEdition = 4;
        public const int MinClamps = 2;
        public const int MaxClamps = 5;
        public const int BlackoutThreshold = 3;
        public const int BloodNibBlackoutThreshold = 4;
        public const int BloodNibRedactedFlatBonus = 12;
        public const int DefaultPressure = 3;
        public const int OvertimePulls = 4;
        public const int Cycle3MissFingers = 2;
        public const int MaxDigitsPerHand = 5;
        public const int TotalDigits = MaxDigitsPerHand * 2;
        public const int ProstheticStampCost = 2;
        public const int CrucibleGraftStampCost = 1;
        public const int MaxSundrySlots = 3;
        public const int SundryOffersPerEdition = 4;
        public const int TotalFusesForEscape = 3;
        public const float BloodInkPerSeveredDigit = 0.15f;
        public const float TourniquetBloodInkPerSeveredDigit = 0.30f;
        public const int BloodInkOverdriveFingerThreshold = 8;
        public const float BloodInkOverdrivePerStack = 0.25f;
        public const float DaggerPairMultiplier = 1.6f;
        public const float Col5NearMissSlowRollThreshold = 0.65f;
        public const float ProofCheckCycle1Ratio = 0.25f;
        public const float ProofCheckCycle2Ratio = 0.60f;
        public const float ProofCheckCycle3Ratio = 1.00f;
        public const float EndlessQuotaGrowthFactor = 1.48f;
        public const int TotalEditions = 8;
        public const int MaxUnassignedDieSlots = 6;
        public const int MaxMatrixShavesPerCol = 3;
        public const float MatrixShaveFleuronDelta = 4.5f;
        public const float MatrixShaveSectionDelta = 2.5f;
        public const float MinShavedGlyphWeight = 1.5f;
        public const float IndexingNudgeLatentJamHeat = 0.14f;
        public const float BreakerShortCircuitRedactedPenalty = 0.75f;
        public const int GildedFoilCooldownPulls = 2;
        public const float AcidEtchPatternMultiplier = 1.80f;
        public const float AcidEtchCorrosionRedactedPenalty = 0.30f;
    }

    public enum GlyphId
    {
        Fleuron = 0,
        SectionMark = 1,
        Ampersand = 2,
        Dagger = 3,
        DoubleDagger = 4,
        WireBolt = 5,
        Manicule = 6,
        Sunburst = 7,
        Asterism = 8,
        RedactedBar = 9
    }

    public enum GlyphKind
    {
        Standard = 0,
        Hazard = 1
    }

    public enum PatternId
    {
        Row3 = 0,
        Col3 = 1,
        Diag3 = 2,
        Row4 = 3,
        Corner4 = 4,
        Row5 = 5,
        Cross5 = 6,
        Zig5 = 7,
        X5 = 8,
        Frame10 = 9,
        Masthead15 = 10
    }

    public enum CycleMode
    {
        FullPress = 0,
        ShortEdition = 1
    }

    public enum RunPhase
    {
        Title = 0,
        CycleSelect = 1,
        ReadyToPull = 2,
        Rolling = 3,
        Resolving = 4,
        GuillotineChoice = 5,
        Overtime = 6,
        EditionCleared = 7,
        Victory = 8,
        GameOver = 9,
        DispatchBoard = 10,
        TrueVictory = 11
    }

    public enum HandSide
    {
        Left = 0,
        Right = 1
    }

    public enum DigitStatus
    {
        Intact = 0,
        BandagedStub = 1,
        BrassSplint = 2
    }

    public enum ProstheticKind
    {
        None = 0,
        BrassThimble = 1,
        IronKnuckleSplint = 2,
        BloodNib = 3
    }

    public enum HandPenaltyKind
    {
        None = 0,
        StiffLever = 1,
        SlipperyHold = 2,
        StickyClamp = 3,
        Unusable = 4,
        DeadTrigger = 5
    }

    public enum UpgradeKind
    {
        PressureRing = 0,
        InkRail = 1,
        BrassClamp = 2,
        ExtraPulls = 3,
        BypassFuse = 4
    }

    public enum TypeDieArchetype
    {
        Pressure = 0,
        InkScaling = 1,
        CrucibleFlesh = 2,
        Sabotage = 3
    }

    public enum TypeDieEffectKind
    {
        BrassCaliper = 0,
        SteamRegulator = 1,
        BoilerGovernor = 2,
        LeadTypeCase = 3,
        HalftoneScreen = 4,
        DoubleStrikeRoller = 5,
        SlagLadle = 6,
        IronKnuckleBlock = 7,
        TourniquetClamp = 8,
        CensorsRazor = 9,
        UndergroundPamphlet = 10,
        SmugglersChase = 11,
        HeavyFlywheel = 12,
        PneumaticAccumulator = 13,
        RotaryCamshaft = 14,
        GildedMastheadBlock = 15,
        CarbonPaperMatrix = 16,
        ProofreadersLoupe = 17,
        HotLeadMold = 18,
        BoneSawGauge = 19,
        CrimsonFountain = 20,
        BlackoutCondenser = 21,
        RedactorsPrism = 22,
        SeditionistsQuoin = 23
    }

    public enum CensorDecreeId
    {
        AdjacentClampHeatDouble = 0,
        LeadRationingUnclampedMult = 1,
        GagOrderHeldManiculeRedacts = 2,
        OuterDrumCensorshipTax = 3,
        ShortShiftMandate = 4,
        OverheatedInkRail = 5,
        BlackoutQuotaTax = 6,
        MartialLockdownSeal = 7
    }

    public enum SundryId
    {
        KeroseneFlask = 0,
        BenzineRag = 1,
        LeadRation = 2,
        BoneBurnisher = 3,
        SmuggledRagPaper = 4,
        PneumaticBribe = 5,
        BloodTallowTaper = 6,
        RosinChalk = 7
    }

    public enum LivingSlugId
    {
        Proofreader = 0,
        SeditiousAmpersand = 1,
        BlankLead = 2,
        LinotypeWidow = 3,
        CensorsMole = 4
    }

    public enum DispatchRouteKind
    {
        SmelterConduit = 0,
        BlackMarketTube = 1,
        BoilerSupplyDrop = 2,
        BureauAuditOffice = 3,
        ArchiveSubVault = 4,
        PressmansCache = 5,
        RecoveredOperatorParcel = 6
    }

    public enum DrumCellTemperKind
    {
        None = 0,
        WetProof = 1,
        GildedFoil = 2,
        AcidEtch = 3
    }

    public enum SubDeskClauseSide
    {
        None = 0,
        Bureau = 1,
        Underground = 2
    }

    public enum SubDeskPredicateKind
    {
        CleanVerticalCol3 = 0,
        UnclampedFourPlusLine = 1,
        RedactedTwoPatternDefiance = 2,
        BloodInkMultiHit = 3
    }

    [Serializable]
    public sealed class TemperedDrumSlot
    {
        public int Col { get; }
        public int DrumSlot { get; }
        public DrumCellTemperKind Kind { get; }
        public int CooldownPullsRemaining { get; }

        public bool IsReady
        {
            get { return Kind != DrumCellTemperKind.None && CooldownPullsRemaining <= 0; }
        }

        public TemperedDrumSlot(int col, int drumSlot, DrumCellTemperKind kind, int cooldownPullsRemaining = 0)
        {
            Col = col;
            DrumSlot = drumSlot;
            Kind = kind;
            CooldownPullsRemaining = Math.Max(0, cooldownPullsRemaining);
        }
    }

    [Serializable]
    public sealed class SubDeskDirectiveDef
    {
        public int EditionNumber { get; }
        public string BureauTitle { get; }
        public string BureauRule { get; }
        public string BureauRewardText { get; }
        public SubDeskPredicateKind BureauPredicate { get; }
        public string UndergroundTitle { get; }
        public string UndergroundRule { get; }
        public string UndergroundRewardText { get; }
        public SubDeskPredicateKind UndergroundPredicate { get; }
        public SubDeskClauseSide ClaimedSide { get; }

        public SubDeskDirectiveDef(
            int editionNumber,
            string bureauTitle,
            string bureauRule,
            string bureauRewardText,
            SubDeskPredicateKind bureauPredicate,
            string undergroundTitle,
            string undergroundRule,
            string undergroundRewardText,
            SubDeskPredicateKind undergroundPredicate,
            SubDeskClauseSide claimedSide = SubDeskClauseSide.None)
        {
            EditionNumber = editionNumber;
            BureauTitle = bureauTitle ?? string.Empty;
            BureauRule = bureauRule ?? string.Empty;
            BureauRewardText = bureauRewardText ?? string.Empty;
            BureauPredicate = bureauPredicate;
            UndergroundTitle = undergroundTitle ?? string.Empty;
            UndergroundRule = undergroundRule ?? string.Empty;
            UndergroundRewardText = undergroundRewardText ?? string.Empty;
            UndergroundPredicate = undergroundPredicate;
            ClaimedSide = claimedSide;
        }

        public SubDeskDirectiveDef WithClaimed(SubDeskClauseSide side)
        {
            return new SubDeskDirectiveDef(
                EditionNumber,
                BureauTitle,
                BureauRule,
                BureauRewardText,
                BureauPredicate,
                UndergroundTitle,
                UndergroundRule,
                UndergroundRewardText,
                UndergroundPredicate,
                side);
        }
    }

    [Serializable]
    public sealed class OperatorMemorialRecord
    {
        public string OperatorSerial { get; }
        public int FallenEdition { get; }
        public int SeveredDigits { get; }
        public string PrimaryDieId { get; }
        public string PrimaryDieName { get; }
        public TypeDieArchetype Archetype { get; }
        public TypeDieEffectKind PrimaryEffect { get; }
        public TypeDieEffectKind? SecondaryEffect { get; }
        public string SecondaryDieName { get; }
        public string EpitaphLine { get; }
        public bool Claimed { get; }

        public OperatorMemorialRecord(
            string operatorSerial,
            int fallenEdition,
            int severedDigits,
            string primaryDieId,
            string primaryDieName,
            TypeDieArchetype archetype,
            TypeDieEffectKind primaryEffect,
            TypeDieEffectKind? secondaryEffect,
            string secondaryDieName,
            string epitaphLine,
            bool claimed = false)
        {
            OperatorSerial = operatorSerial ?? "OP-0000";
            FallenEdition = Math.Max(1, fallenEdition);
            SeveredDigits = Math.Max(0, severedDigits);
            PrimaryDieId = primaryDieId ?? string.Empty;
            PrimaryDieName = primaryDieName ?? "Tarnished Die";
            Archetype = archetype;
            PrimaryEffect = primaryEffect;
            SecondaryEffect = secondaryEffect;
            SecondaryDieName = secondaryDieName ?? string.Empty;
            EpitaphLine = epitaphLine ?? string.Empty;
            Claimed = claimed;
        }

        public OperatorMemorialRecord WithClaimed()
        {
            return new OperatorMemorialRecord(
                OperatorSerial,
                FallenEdition,
                SeveredDigits,
                PrimaryDieId,
                PrimaryDieName,
                Archetype,
                PrimaryEffect,
                SecondaryEffect,
                SecondaryDieName,
                EpitaphLine,
                true);
        }
    }

    public static class OperatorMemorialStore
    {
        public static OperatorMemorialRecord CurrentUnclaimed { get; set; }

        public static void Clear()
        {
            CurrentUnclaimed = null;
        }

        public static void MarkClaimed()
        {
            if (CurrentUnclaimed != null)
            {
                CurrentUnclaimed = CurrentUnclaimed.WithClaimed();
                CurrentUnclaimed = null;
            }
        }

        public static string SerializeToTabLine(OperatorMemorialRecord rec)
        {
            if (rec == null || rec.Claimed)
            {
                return string.Empty;
            }
            string secEff = rec.SecondaryEffect.HasValue ? ((int)rec.SecondaryEffect.Value).ToString() : "-1";
            return string.Join("\t", new[]
            {
                Sanitize(rec.OperatorSerial),
                rec.FallenEdition.ToString(),
                rec.SeveredDigits.ToString(),
                Sanitize(rec.PrimaryDieId),
                Sanitize(rec.PrimaryDieName),
                ((int)rec.Archetype).ToString(),
                ((int)rec.PrimaryEffect).ToString(),
                secEff,
                Sanitize(rec.SecondaryDieName),
                Sanitize(rec.EpitaphLine)
            });
        }

        public static bool TryParseTabLine(string line, out OperatorMemorialRecord rec)
        {
            rec = null;
            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }
            string[] parts = line.Trim().Split('\t');
            if (parts.Length < 10)
            {
                return false;
            }
            int fallenEd;
            int severed;
            int archInt;
            int primInt;
            int secInt;
            if (!int.TryParse(parts[1], out fallenEd)
                || !int.TryParse(parts[2], out severed)
                || !int.TryParse(parts[5], out archInt)
                || !int.TryParse(parts[6], out primInt)
                || !int.TryParse(parts[7], out secInt))
            {
                return false;
            }
            if (string.IsNullOrEmpty(parts[3]))
            {
                return false;
            }
            TypeDieEffectKind? secEff = secInt >= 0 ? (TypeDieEffectKind?)secInt : null;
            rec = new OperatorMemorialRecord(
                parts[0],
                fallenEd,
                severed,
                parts[3],
                parts[4],
                (TypeDieArchetype)archInt,
                (TypeDieEffectKind)primInt,
                secEff,
                parts[8],
                parts[9],
                false);
            return true;
        }

        private static string Sanitize(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return string.Empty;
            }
            return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        }
    }

    [Serializable]
    public sealed class RunLedgerSummary
    {
        public int TotalImpressionsEarned { get; }
        public int DieAndTemperBonusImpressions { get; }
        public int ImpressionsBurnedByBlackouts { get; }
        public int PullsLostToJams { get; }
        public int StampsEarned { get; }
        public int StampsSpent { get; }
        public int IndexingNudgesUsed { get; }
        public int MatrixShavesApplied { get; }
        public int CellsTempered { get; }
        public int BureauDirectivesClaimed { get; }
        public int UndergroundDirectivesClaimed { get; }
        public int BreakerShortCircuits { get; }
        public float NextPullBlackoutChance { get; }
        public string TopContributorSummary { get; }

        public RunLedgerSummary(
            int totalImpressionsEarned,
            int dieAndTemperBonusImpressions,
            int impressionsBurnedByBlackouts,
            int pullsLostToJams,
            int stampsEarned,
            int stampsSpent,
            int indexingNudgesUsed,
            int matrixShavesApplied,
            int cellsTempered,
            int bureauDirectivesClaimed,
            int undergroundDirectivesClaimed,
            int breakerShortCircuits,
            float nextPullBlackoutChance,
            string topContributorSummary)
        {
            TotalImpressionsEarned = totalImpressionsEarned;
            DieAndTemperBonusImpressions = dieAndTemperBonusImpressions;
            ImpressionsBurnedByBlackouts = impressionsBurnedByBlackouts;
            PullsLostToJams = pullsLostToJams;
            StampsEarned = stampsEarned;
            StampsSpent = stampsSpent;
            IndexingNudgesUsed = indexingNudgesUsed;
            MatrixShavesApplied = matrixShavesApplied;
            CellsTempered = cellsTempered;
            BureauDirectivesClaimed = bureauDirectivesClaimed;
            UndergroundDirectivesClaimed = undergroundDirectivesClaimed;
            BreakerShortCircuits = breakerShortCircuits;
            NextPullBlackoutChance = nextPullBlackoutChance;
            TopContributorSummary = topContributorSummary ?? "Standard Press Lines";
        }
    }

    public enum ShiftLoadoutId
    {
        NightDeskStandard = 0,
        IronHandVeteran = 1,
        UndergroundSaboteur = 2
    }

    public enum ColumnBlessingKind
    {
        None = 0,
        BaseValuePlusOne = 1,
        HoldHeatMinusFour = 2
    }

    [Serializable]
    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        public readonly int Col;
        public readonly int Row;

        public GridCoord(int col, int row)
        {
            Col = col;
            Row = row;
        }

        public int FlatIndex
        {
            get { return Col * PressConstants.Rows + Row; }
        }

        public bool Equals(GridCoord other)
        {
            return Col == other.Col && Row == other.Row;
        }

        public override bool Equals(object obj)
        {
            return obj is GridCoord other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (Col * 397) ^ Row;
        }

        public override string ToString()
        {
            return "(" + Col + "," + Row + ")";
        }
    }

    [Serializable]
    public sealed class GlyphDef
    {
        public GlyphId Id { get; }
        public string Key { get; }
        public string Name { get; }
        public string AsciiToken { get; }
        public int BaseValue { get; }
        public float BaseWeight { get; }
        public GlyphKind Kind { get; }
        public bool IsWild { get; }
        public string VisualMotif { get; }

        public GlyphDef(
            GlyphId id,
            string key,
            string name,
            string asciiToken,
            int baseValue,
            float baseWeight,
            GlyphKind kind,
            bool isWild,
            string visualMotif)
        {
            Id = id;
            Key = key;
            Name = name;
            AsciiToken = asciiToken;
            BaseValue = baseValue;
            BaseWeight = baseWeight;
            Kind = kind;
            IsWild = isWild;
            VisualMotif = visualMotif;
        }
    }

    [Serializable]
    public sealed class PatternDef
    {
        public PatternId Id { get; }
        public string Key { get; }
        public string Name { get; }
        public string Description { get; }
        public float Multiplier { get; }
        public int CellCount { get; }
        public int CascadeOrder { get; }
        public IReadOnlyList<IReadOnlyList<GridCoord>> Shapes { get; }

        public PatternDef(
            PatternId id,
            string key,
            string name,
            string description,
            float multiplier,
            int cellCount,
            int cascadeOrder,
            IReadOnlyList<IReadOnlyList<GridCoord>> shapes)
        {
            Id = id;
            Key = key;
            Name = name;
            Description = description;
            Multiplier = multiplier;
            CellCount = cellCount;
            CascadeOrder = cascadeOrder;
            Shapes = shapes;
        }
    }

    [Serializable]
    public sealed class CycleModeConfig
    {
        public CycleMode Mode { get; }
        public string Label { get; }
        public int Pulls { get; }
        public int StampReward { get; }
        public string Description { get; }

        public CycleModeConfig(CycleMode mode, string label, int pulls, int stampReward, string description)
        {
            Mode = mode;
            Label = label;
            Pulls = pulls;
            StampReward = stampReward;
            Description = description;
        }
    }

    [Serializable]
    public sealed class TypeDieDef
    {
        public string Id { get; }
        public string Name { get; }
        public TypeDieArchetype Archetype { get; }
        public TypeDieEffectKind EffectKind { get; }
        public int StampCost { get; }
        public string Description { get; }
        public string FlavorText { get; }

        public TypeDieDef(
            string id,
            string name,
            TypeDieArchetype archetype,
            TypeDieEffectKind effectKind,
            int stampCost,
            string description,
            string flavorText)
        {
            Id = id;
            Name = name;
            Archetype = archetype;
            EffectKind = effectKind;
            StampCost = stampCost;
            Description = description;
            FlavorText = flavorText;
        }
    }

    [Serializable]
    public sealed class TypeDieOffer
    {
        public string Id { get; }
        public string Name { get; }
        public TypeDieArchetype Archetype { get; }
        public int StampCost { get; }
        public string Description { get; }
        public string FlavorText { get; }
        public bool Purchased { get; }
        public bool CanAfford { get; }

        public TypeDieOffer(
            string id,
            string name,
            TypeDieArchetype archetype,
            int stampCost,
            string description,
            string flavorText,
            bool purchased,
            bool canAfford)
        {
            Id = id;
            Name = name;
            Archetype = archetype;
            StampCost = stampCost;
            Description = description;
            FlavorText = flavorText;
            Purchased = purchased;
            CanAfford = canAfford;
        }
    }

    [Serializable]
    public sealed class GraftedDieSlot
    {
        public int Col { get; }
        public int DrumSlot { get; }
        public string DieId { get; }
        public string Name { get; }
        public TypeDieArchetype Archetype { get; }
        public TypeDieEffectKind EffectKind { get; }
        public string Description { get; }
        public TypeDieEffectKind? SecondaryEffectKind { get; }
        public string SecondaryDieName { get; }

        public bool IsDualEtched
        {
            get { return SecondaryEffectKind.HasValue; }
        }

        public GraftedDieSlot(
            int col,
            int drumSlot,
            string dieId,
            string name,
            TypeDieArchetype archetype,
            TypeDieEffectKind effectKind,
            string description,
            TypeDieEffectKind? secondaryEffectKind = null,
            string secondaryDieName = null)
        {
            Col = col;
            DrumSlot = drumSlot;
            DieId = dieId;
            Name = name;
            Archetype = archetype;
            EffectKind = effectKind;
            Description = description;
            SecondaryEffectKind = secondaryEffectKind;
            SecondaryDieName = secondaryDieName ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class SundryDef
    {
        public SundryId Id { get; }
        public string Key { get; }
        public string Name { get; }
        public int StampCost { get; }
        public string Description { get; }
        public string FlavorText { get; }

        public SundryDef(
            SundryId id,
            string key,
            string name,
            int stampCost,
            string description,
            string flavorText)
        {
            Id = id;
            Key = key;
            Name = name;
            StampCost = stampCost;
            Description = description;
            FlavorText = flavorText;
        }
    }

    [Serializable]
    public sealed class SundryOffer
    {
        public SundryId Id { get; }
        public string Key { get; }
        public string Name { get; }
        public int StampCost { get; }
        public string Description { get; }
        public bool Purchased { get; }
        public bool CanAfford { get; }

        public SundryOffer(
            SundryId id,
            string key,
            string name,
            int stampCost,
            string description,
            bool purchased,
            bool canAfford)
        {
            Id = id;
            Key = key;
            Name = name;
            StampCost = stampCost;
            Description = description;
            Purchased = purchased;
            CanAfford = canAfford;
        }
    }

    [Serializable]
    public sealed class LivingSlugDef
    {
        public LivingSlugId Id { get; }
        public string Key { get; }
        public string Name { get; }
        public int StampCost { get; }
        public string Description { get; }
        public IReadOnlyList<string> TickerLines { get; }

        public LivingSlugDef(
            LivingSlugId id,
            string key,
            string name,
            int stampCost,
            string description,
            IReadOnlyList<string> tickerLines)
        {
            Id = id;
            Key = key;
            Name = name;
            StampCost = stampCost;
            Description = description;
            TickerLines = tickerLines ?? Array.Empty<string>();
        }
    }

    [Serializable]
    public sealed class LivingSlugInstance
    {
        public LivingSlugId Id { get; }
        public string Key { get; }
        public string Name { get; }
        public string Description { get; }
        public int MountedCol { get; }
        public int MountedDrumSlot { get; }
        public int TriggerCount { get; }
        public string LastSpeechLine { get; }

        public LivingSlugInstance(
            LivingSlugId id,
            string key,
            string name,
            string description,
            int mountedCol = -1,
            int mountedDrumSlot = -1,
            int triggerCount = 0,
            string lastSpeechLine = null)
        {
            Id = id;
            Key = key;
            Name = name;
            Description = description;
            MountedCol = mountedCol;
            MountedDrumSlot = mountedDrumSlot;
            TriggerCount = triggerCount;
            LastSpeechLine = lastSpeechLine ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class DispatchNodeOffer
    {
        public string NodeId { get; }
        public DispatchRouteKind Kind { get; }
        public string Title { get; }
        public string RewardSummary { get; }
        public int BonusStamps { get; }
        public int BonusPressure { get; }
        public float BonusEditionMult { get; }
        public float RedactedWeightDelta { get; }
        public bool GrantsFreeCrucibleAction { get; }
        public bool GrantsArchiveFuse { get; }
        public bool GrantsLivingSlug { get; }
        public SundryId? GrantedSundry { get; }
        public string FlavorText { get; }
        public OperatorMemorialRecord MemorialHeirloom { get; }

        public DispatchNodeOffer(
            string nodeId,
            DispatchRouteKind kind,
            string title,
            string rewardSummary,
            int bonusStamps,
            int bonusPressure,
            float bonusEditionMult,
            float redactedWeightDelta,
            bool grantsFreeCrucibleAction,
            bool grantsArchiveFuse,
            bool grantsLivingSlug,
            SundryId? grantedSundry,
            string flavorText,
            OperatorMemorialRecord memorialHeirloom = null)
        {
            NodeId = nodeId;
            Kind = kind;
            Title = title;
            RewardSummary = rewardSummary;
            BonusStamps = bonusStamps;
            BonusPressure = bonusPressure;
            BonusEditionMult = bonusEditionMult;
            RedactedWeightDelta = redactedWeightDelta;
            GrantsFreeCrucibleAction = grantsFreeCrucibleAction;
            GrantsArchiveFuse = grantsArchiveFuse;
            GrantsLivingSlug = grantsLivingSlug;
            GrantedSundry = grantedSundry;
            FlavorText = flavorText ?? string.Empty;
            MemorialHeirloom = memorialHeirloom;
        }
    }

    [Serializable]
    public sealed class ShiftLoadoutDef
    {
        public ShiftLoadoutId Id { get; }
        public string Name { get; }
        public string Description { get; }
        public int StartingIntactDigits { get; }
        public int StartingClamps { get; }
        public float StartingRedactedWeight { get; }
        public SundryId? StartingSundry { get; }
        public string StartingDieId { get; }
        public bool StartsWithIronKnuckleSplint { get; }

        public ShiftLoadoutDef(
            ShiftLoadoutId id,
            string name,
            string description,
            int startingIntactDigits,
            int startingClamps,
            float startingRedactedWeight,
            SundryId? startingSundry,
            string startingDieId,
            bool startsWithIronKnuckleSplint)
        {
            Id = id;
            Name = name;
            Description = description;
            StartingIntactDigits = startingIntactDigits;
            StartingClamps = startingClamps;
            StartingRedactedWeight = startingRedactedWeight;
            StartingSundry = startingSundry;
            StartingDieId = startingDieId;
            StartsWithIronKnuckleSplint = startsWithIronKnuckleSplint;
        }
    }

    [Serializable]
    public sealed class BreakerPuzzleState
    {
        public int FusesRecovered { get; }
        public int TotalFusesRequired { get; }
        public IReadOnlyList<bool> SlottedFuses { get; }
        public IReadOnlyList<int> ExpectedSequence { get; }
        public IReadOnlyList<int> SlottedOrder { get; }
        public bool SequenceCorrect { get; }
        public bool OverrideReady { get; }
        public bool OverrideTriggered { get; }

        public BreakerPuzzleState(
            int fusesRecovered,
            IReadOnlyList<bool> slottedFuses,
            IReadOnlyList<int> expectedSequence,
            IReadOnlyList<int> slottedOrder,
            bool sequenceCorrect,
            bool overrideReady,
            bool overrideTriggered,
            int totalFusesRequired = PressConstants.TotalFusesForEscape)
        {
            FusesRecovered = fusesRecovered;
            TotalFusesRequired = totalFusesRequired;
            SlottedFuses = slottedFuses ?? Array.Empty<bool>();
            ExpectedSequence = expectedSequence ?? Array.Empty<int>();
            SlottedOrder = slottedOrder ?? Array.Empty<int>();
            SequenceCorrect = sequenceCorrect;
            OverrideReady = overrideReady;
            OverrideTriggered = overrideTriggered;
        }
    }

    [Serializable]
    public sealed class CensorDecreeDef
    {
        public CensorDecreeId Id { get; }
        public string Title { get; }
        public string PenaltyTag { get; }
        public string RuleSummary { get; }
        public string Severity { get; }

        public CensorDecreeDef(
            CensorDecreeId id,
            string title,
            string penaltyTag,
            string ruleSummary,
            string severity)
        {
            Id = id;
            Title = title;
            PenaltyTag = penaltyTag;
            RuleSummary = ruleSummary;
            Severity = severity;
        }
    }

    [Serializable]
    public sealed class ProstheticOffer
    {
        public ProstheticKind Kind { get; }
        public string Name { get; }
        public string Description { get; }
        public int StampCost { get; }
        public bool CanAfford { get; }

        public ProstheticOffer(
            ProstheticKind kind,
            string name,
            string description,
            int stampCost,
            bool canAfford)
        {
            Kind = kind;
            Name = name;
            Description = description;
            StampCost = stampCost;
            CanAfford = canAfford;
        }
    }

    [Serializable]
    public readonly struct ClampJamState
    {
        public readonly int ClampsOwned;
        public readonly int HeldCount;
        public readonly float JamChance;
        public readonly bool IsJammed;
        public readonly string Description;

        public ClampJamState(int clampsOwned, int heldCount, float jamChance, bool isJammed, string description)
        {
            ClampsOwned = clampsOwned;
            HeldCount = heldCount;
            JamChance = jamChance;
            IsJammed = isJammed;
            Description = description;
        }
    }

    [Serializable]
    public sealed class PatternHit
    {
        public PatternId PatternId { get; }
        public string PatternKey { get; }
        public string PatternName { get; }
        public GlyphId GlyphId { get; }
        public IReadOnlyList<GridCoord> Cells { get; }
        public int GlyphBaseValue { get; }
        public float PatternMult { get; }
        public float BloodInkMult { get; }
        public float EditionMult { get; }
        public int Score { get; }
        public int CascadeIndex { get; }

        public PatternHit(
            PatternId patternId,
            string patternKey,
            string patternName,
            GlyphId glyphId,
            IReadOnlyList<GridCoord> cells,
            int glyphBaseValue,
            float patternMult,
            float bloodInkMult,
            float editionMult,
            int score,
            int cascadeIndex)
        {
            PatternId = patternId;
            PatternKey = patternKey;
            PatternName = patternName;
            GlyphId = glyphId;
            Cells = cells;
            GlyphBaseValue = glyphBaseValue;
            PatternMult = patternMult;
            BloodInkMult = bloodInkMult;
            EditionMult = editionMult;
            Score = score;
            CascadeIndex = cascadeIndex;
        }
    }

    [Serializable]
    public sealed class PullResult
    {
        private readonly GlyphId[] _grid;
        private readonly bool[] _heldColumns;
        private readonly bool[] _forcedCells;
        private readonly int[] _drumStopOffsets;
        private readonly string[] _visibleDieIds;

        public int PullIndex { get; }
        public int SeedStep { get; }
        public int PressureApplied { get; }
        public int PityValveBonus { get; }
        public GlyphId? PressureTarget { get; }
        public IReadOnlyList<PatternHit> PatternHits { get; }
        public IReadOnlyList<PatternId> NearMissPatterns { get; }
        public bool IsCol5NearMiss { get; }
        public int RedactedCount { get; }
        public bool RedactedWarning { get; }
        public bool TriggeredBlackout { get; }
        public bool BlackoutBypassed { get; }
        public int RawImpressions { get; }
        public int ImpressionsEarned { get; }
        public int ImpressionsBurned { get; }
        public int BonusPullsGranted { get; }
        public bool LeverJammed { get; }
        public ClampJamState ClampJam { get; }
        public float BloodInkMult { get; }
        public float EditionMult { get; }
        public int ConsecutiveMisses { get; }
        public int ConsecutiveHits { get; }
        public IReadOnlyList<int> DrumStopOffsets { get; }
        public int ActiveVisibleDieCount { get; }
        public int AdjacentDiePairCount { get; }
        public int AdjacencyPressureBonus { get; }
        public float AdjacencyJamReduction { get; }
        public int DiePressureBonus { get; }
        public int FlatDieBonusImpressions { get; }
        public bool HalftoneTriggered { get; }
        public bool DoubleStrikeTriggered { get; }
        public int BloodNibBonusImpressions { get; }
        public int RedactedConvertedCount { get; }
        public bool BloodNibThresholdConsumed { get; }
        public bool JamShieldAbsorbed { get; }
        public bool GagOrderConvertedManicule { get; }
        public IReadOnlyList<GridCoord> AutoHeldDaggerCells { get; }
        public int ComboTier { get; }
        public int TotalCellsScored { get; }
        public string ActiveSlugSpeechLine { get; }
        public bool BurnisherRetriggered { get; }
        public int MoleConvertedCount { get; }
        public bool SeditiousAmpTriggered { get; }
        public bool WidowTriggered { get; }
        public bool BlackoutCondenserTriggered { get; }
        public int BonusStampsEarned { get; }
        public bool ProofreaderTriggered { get; }
        public int WetProofBonusImpressions { get; }
        public int GildedFoilStampsMinted { get; }
        public int AcidEtchTriggeredCount { get; }
        public IReadOnlyList<GridCoord> CorrodedTemperSlots { get; }

        public PullResult(
            int pullIndex,
            int seedStep,
            GlyphId[] grid,
            bool[] heldColumns,
            bool[] forcedCells,
            int pressureApplied,
            int pityValveBonus,
            GlyphId? pressureTarget,
            IReadOnlyList<PatternHit> patternHits,
            IReadOnlyList<PatternId> nearMissPatterns,
            bool isCol5NearMiss,
            int redactedCount,
            bool redactedWarning,
            bool triggeredBlackout,
            bool blackoutBypassed,
            int rawImpressions,
            int impressionsEarned,
            int impressionsBurned,
            int bonusPullsGranted,
            bool leverJammed,
            ClampJamState clampJam,
            float bloodInkMult,
            float editionMult,
            int consecutiveMisses,
            int consecutiveHits,
            int[] drumStopOffsets = null,
            string[] visibleDieIds = null,
            int adjacentDiePairCount = 0,
            int adjacencyPressureBonus = 0,
            float adjacencyJamReduction = 0f,
            int diePressureBonus = 0,
            int flatDieBonusImpressions = 0,
            bool halftoneTriggered = false,
            bool doubleStrikeTriggered = false,
            int bloodNibBonusImpressions = 0,
            int redactedConvertedCount = 0,
            bool bloodNibThresholdConsumed = false,
            bool jamShieldAbsorbed = false,
            bool gagOrderConvertedManicule = false,
            IReadOnlyList<GridCoord> autoHeldDaggerCells = null,
            int comboTier = 0,
            int totalCellsScored = 0,
            string activeSlugSpeechLine = null,
            bool burnisherRetriggered = false,
            int moleConvertedCount = 0,
            bool seditiousAmpTriggered = false,
            bool widowTriggered = false,
            bool blackoutCondenserTriggered = false,
            int bonusStampsEarned = 0,
            bool proofreaderTriggered = false,
            int wetProofBonusImpressions = 0,
            int gildedFoilStampsMinted = 0,
            int acidEtchTriggeredCount = 0,
            IReadOnlyList<GridCoord> corrodedTemperSlots = null)
        {
            if (grid == null || grid.Length != PressConstants.CellCount)
            {
                throw new ArgumentException("Grid must contain exactly 15 cells.", nameof(grid));
            }
            _grid = (GlyphId[])grid.Clone();
            _heldColumns = heldColumns != null && heldColumns.Length == PressConstants.Cols
                ? (bool[])heldColumns.Clone()
                : new bool[PressConstants.Cols];
            _forcedCells = forcedCells != null && forcedCells.Length == PressConstants.CellCount
                ? (bool[])forcedCells.Clone()
                : new bool[PressConstants.CellCount];
            _drumStopOffsets = drumStopOffsets != null && drumStopOffsets.Length == PressConstants.Cols
                ? (int[])drumStopOffsets.Clone()
                : new int[PressConstants.Cols];
            _visibleDieIds = visibleDieIds != null && visibleDieIds.Length == PressConstants.CellCount
                ? (string[])visibleDieIds.Clone()
                : new string[PressConstants.CellCount];

            int activeCount = 0;
            for (int i = 0; i < _visibleDieIds.Length; i++)
            {
                if (!string.IsNullOrEmpty(_visibleDieIds[i]))
                {
                    activeCount += 1;
                }
            }

            PullIndex = pullIndex;
            SeedStep = seedStep;
            PressureApplied = pressureApplied;
            PityValveBonus = pityValveBonus;
            PressureTarget = pressureTarget;
            PatternHits = patternHits ?? Array.Empty<PatternHit>();
            NearMissPatterns = nearMissPatterns ?? Array.Empty<PatternId>();
            IsCol5NearMiss = isCol5NearMiss;
            RedactedCount = redactedCount;
            RedactedWarning = redactedWarning;
            TriggeredBlackout = triggeredBlackout;
            BlackoutBypassed = blackoutBypassed;
            RawImpressions = rawImpressions;
            ImpressionsEarned = impressionsEarned;
            ImpressionsBurned = impressionsBurned;
            BonusPullsGranted = bonusPullsGranted;
            LeverJammed = leverJammed;
            ClampJam = clampJam;
            BloodInkMult = bloodInkMult;
            EditionMult = editionMult;
            ConsecutiveMisses = consecutiveMisses;
            ConsecutiveHits = consecutiveHits;
            DrumStopOffsets = Array.AsReadOnly(_drumStopOffsets);
            ActiveVisibleDieCount = activeCount;
            AdjacentDiePairCount = adjacentDiePairCount;
            AdjacencyPressureBonus = adjacencyPressureBonus;
            AdjacencyJamReduction = adjacencyJamReduction;
            DiePressureBonus = diePressureBonus;
            FlatDieBonusImpressions = flatDieBonusImpressions;
            HalftoneTriggered = halftoneTriggered;
            DoubleStrikeTriggered = doubleStrikeTriggered;
            BloodNibBonusImpressions = bloodNibBonusImpressions;
            RedactedConvertedCount = redactedConvertedCount;
            BloodNibThresholdConsumed = bloodNibThresholdConsumed;
            JamShieldAbsorbed = jamShieldAbsorbed;
            GagOrderConvertedManicule = gagOrderConvertedManicule;
            AutoHeldDaggerCells = autoHeldDaggerCells ?? Array.Empty<GridCoord>();
            ComboTier = comboTier;
            TotalCellsScored = totalCellsScored;
            ActiveSlugSpeechLine = activeSlugSpeechLine ?? string.Empty;
            BurnisherRetriggered = burnisherRetriggered;
            MoleConvertedCount = moleConvertedCount;
            SeditiousAmpTriggered = seditiousAmpTriggered;
            WidowTriggered = widowTriggered;
            BlackoutCondenserTriggered = blackoutCondenserTriggered;
            BonusStampsEarned = bonusStampsEarned;
            ProofreaderTriggered = proofreaderTriggered;
            WetProofBonusImpressions = wetProofBonusImpressions;
            GildedFoilStampsMinted = gildedFoilStampsMinted;
            AcidEtchTriggeredCount = acidEtchTriggeredCount;
            CorrodedTemperSlots = corrodedTemperSlots ?? Array.Empty<GridCoord>();
        }

        public GlyphId GetCell(int col, int row)
        {
            ValidateCoord(col, row);
            return _grid[col * PressConstants.Rows + row];
        }

        public bool IsCellForced(int col, int row)
        {
            ValidateCoord(col, row);
            return _forcedCells[col * PressConstants.Rows + row];
        }

        public string GetVisibleSlotDieId(int col, int row)
        {
            ValidateCoord(col, row);
            return _visibleDieIds[col * PressConstants.Rows + row];
        }

        public bool IsCellDieActive(int col, int row)
        {
            return !string.IsNullOrEmpty(GetVisibleSlotDieId(col, row));
        }

        public bool IsColHeld(int col)
        {
            if (col < 0 || col >= PressConstants.Cols)
            {
                throw new ArgumentOutOfRangeException(nameof(col));
            }
            return _heldColumns[col];
        }

        public GlyphId[] ToFlatGridCopy()
        {
            return (GlyphId[])_grid.Clone();
        }

        public bool[] ToHeldColumnsCopy()
        {
            return (bool[])_heldColumns.Clone();
        }

        public int[] ToDrumStopOffsetsCopy()
        {
            return (int[])_drumStopOffsets.Clone();
        }

        private static void ValidateCoord(int col, int row)
        {
            if (col < 0 || col >= PressConstants.Cols)
            {
                throw new ArgumentOutOfRangeException(nameof(col));
            }
            if (row < 0 || row >= PressConstants.Rows)
            {
                throw new ArgumentOutOfRangeException(nameof(row));
            }
        }
    }

    [Serializable]
    public readonly struct DigitState
    {
        public readonly HandSide Side;
        public readonly int Index;
        public readonly DigitStatus Status;
        public readonly int SeveredAtEdition;
        public readonly int SeveredAtCycle;
        public readonly ProstheticKind Prosthetic;

        public DigitState(HandSide side, int index, DigitStatus status, int severedAtEdition, int severedAtCycle)
            : this(side, index, status, severedAtEdition, severedAtCycle, ProstheticKind.None)
        {
        }

        public DigitState(
            HandSide side,
            int index,
            DigitStatus status,
            int severedAtEdition,
            int severedAtCycle,
            ProstheticKind prosthetic)
        {
            Side = side;
            Index = index;
            Status = status;
            SeveredAtEdition = severedAtEdition;
            SeveredAtCycle = severedAtCycle;
            Prosthetic = prosthetic;
        }

        public bool IsFunctional
        {
            get { return Status == DigitStatus.Intact || Status == DigitStatus.BrassSplint; }
        }

        public bool IsSevered
        {
            get { return Status != DigitStatus.Intact; }
        }
    }

    [Serializable]
    public readonly struct SeverPenaltySummary
    {
        public readonly HandSide Side;
        public readonly int DigitIndex;
        public readonly HandPenaltyKind HandPenalty;
        public readonly float BloodInkMult;
        public readonly int RemainingFunctionalOnHand;
        public readonly int TotalRemainingFunctional;
        public readonly bool IsGameOver;
        public readonly string Description;

        public SeverPenaltySummary(
            HandSide side,
            int digitIndex,
            HandPenaltyKind handPenalty,
            float bloodInkMult,
            int remainingFunctionalOnHand,
            int totalRemainingFunctional,
            bool isGameOver,
            string description)
        {
            Side = side;
            DigitIndex = digitIndex;
            HandPenalty = handPenalty;
            BloodInkMult = bloodInkMult;
            RemainingFunctionalOnHand = remainingFunctionalOnHand;
            TotalRemainingFunctional = totalRemainingFunctional;
            IsGameOver = isGameOver;
            Description = description;
        }
    }

    [Serializable]
    public sealed class HandPenaltyState
    {
        public HandPenaltyKind RightPenalty { get; }
        public HandPenaltyKind LeftPenalty { get; }
        public float LeverDragFactor { get; }
        public bool ColumnHoldDisabled { get; }
        public float LeverJamChance { get; }
        public int? MaxPullsPerCycleCap { get; }
        public bool RightHandUnusable { get; }
        public int LockedUpgradeSlots { get; }
        public int StampFumble { get; }
        public bool CrucibleDisabled { get; }
        public bool ShopDisabled { get; }
        public IReadOnlyList<HandPenaltyKind> ActivePenalties { get; }
        public string SummaryText { get; }

        public HandPenaltyState(
            HandPenaltyKind rightPenalty,
            HandPenaltyKind leftPenalty,
            float leverDragFactor,
            bool columnHoldDisabled,
            float leverJamChance,
            int? maxPullsPerCycleCap,
            bool rightHandUnusable,
            int lockedUpgradeSlots,
            int stampFumble,
            bool crucibleDisabled,
            bool shopDisabled,
            IReadOnlyList<HandPenaltyKind> activePenalties,
            string summaryText)
        {
            RightPenalty = rightPenalty;
            LeftPenalty = leftPenalty;
            LeverDragFactor = leverDragFactor;
            ColumnHoldDisabled = columnHoldDisabled;
            LeverJamChance = leverJamChance;
            MaxPullsPerCycleCap = maxPullsPerCycleCap;
            RightHandUnusable = rightHandUnusable;
            LockedUpgradeSlots = lockedUpgradeSlots;
            StampFumble = stampFumble;
            CrucibleDisabled = crucibleDisabled;
            ShopDisabled = shopDisabled;
            ActivePenalties = activePenalties ?? Array.Empty<HandPenaltyKind>();
            SummaryText = summaryText ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class EditionQuota
    {
        public int EditionNumber { get; }
        public string Title { get; }
        public int FinalQuota { get; }
        public int Cycle1Target { get; }
        public int Cycle2Target { get; }
        public int Cycle3Target { get; }
        public float Cycle1Ratio { get; }
        public float Cycle2Ratio { get; }
        public float Cycle3Ratio { get; }
        public int Cycle3MissPenaltyFingers { get; }
        public int OvertimePulls { get; }

        public EditionQuota(
            int editionNumber,
            string title,
            int finalQuota,
            float cycle1Ratio = PressConstants.ProofCheckCycle1Ratio,
            float cycle2Ratio = PressConstants.ProofCheckCycle2Ratio,
            float cycle3Ratio = PressConstants.ProofCheckCycle3Ratio,
            int cycle3MissPenaltyFingers = PressConstants.Cycle3MissFingers,
            int overtimePulls = PressConstants.OvertimePulls)
        {
            EditionNumber = editionNumber;
            Title = title;
            FinalQuota = finalQuota;
            Cycle1Ratio = cycle1Ratio;
            Cycle2Ratio = cycle2Ratio;
            Cycle3Ratio = cycle3Ratio;
            Cycle1Target = (int)Math.Round(finalQuota * cycle1Ratio, MidpointRounding.AwayFromZero);
            Cycle2Target = (int)Math.Round(finalQuota * cycle2Ratio, MidpointRounding.AwayFromZero);
            Cycle3Target = (int)Math.Round(finalQuota * cycle3Ratio, MidpointRounding.AwayFromZero);
            Cycle3MissPenaltyFingers = cycle3MissPenaltyFingers;
            OvertimePulls = overtimePulls;
        }

        public int GetTargetForCycle(int cycleNumber)
        {
            if (cycleNumber <= 1)
            {
                return Cycle1Target;
            }
            if (cycleNumber == 2)
            {
                return Cycle2Target;
            }
            return Cycle3Target;
        }
    }

    [Serializable]
    public sealed class UpgradeOffer
    {
        public string Id { get; }
        public UpgradeKind Kind { get; }
        public string Name { get; }
        public string Description { get; }
        public int StampCost { get; }
        public bool Purchased { get; }
        public bool Available { get; }
        public bool CanAfford { get; }

        public UpgradeOffer(
            string id,
            UpgradeKind kind,
            string name,
            string description,
            int stampCost,
            bool purchased,
            bool available,
            bool canAfford)
        {
            Id = id;
            Kind = kind;
            Name = name;
            Description = description;
            StampCost = stampCost;
            Purchased = purchased;
            Available = available;
            CanAfford = canAfford;
        }
    }

    [Serializable]
    public sealed class SliceSnapshot
    {
        private readonly string[] _visibleDieIds;

        public RunPhase Phase { get; }
        public uint Seed { get; }
        public int EditionNumber { get; }
        public int TotalEditions { get; }
        public int CycleNumber { get; }
        public bool IsOvertime { get; }
        public CycleMode SelectedMode { get; }
        public EditionQuota Quota { get; }
        public int CurrentCheckpointTarget { get; }
        public int PullsTotal { get; }
        public int PullsRemaining { get; }
        public int PullsUsed { get; }
        public int UnbankedImpressions { get; }
        public int BankedImpressions { get; }
        public int TotalCurrentImpressions { get; }
        public int BrassStamps { get; }
        public int Pressure { get; }
        public int PityValveBonus { get; }
        public float EditionMult { get; }
        public float BloodInkMult { get; }
        public int ClampsOwned { get; }
        public IReadOnlyList<bool> HeldColumns { get; }
        public float CurrentJamChance { get; }
        public float RedactedWeightBonus { get; }
        public bool BypassFuseArmed { get; }
        public int PendingGuillotineChops { get; }
        public int LeftFunctionalDigits { get; }
        public int RightFunctionalDigits { get; }
        public int TotalFunctionalDigits { get; }
        public int TotalSeveredDigits { get; }
        public IReadOnlyList<DigitState> Digits { get; }
        public HandPenaltyState HandPenalties { get; }
        public PullResult LastPull { get; }
        public IReadOnlyList<UpgradeOffer> Upgrades { get; }
        public string LastStatusMessage { get; }
        public bool CanPull { get; }
        public bool CanToggleClamp { get; }
        public int ConsecutiveMisses { get; }
        public int ConsecutiveHits { get; }
        public int TotalPullsThisRun { get; }
        public int EditionsCleared { get; }
        public int BestPullScore { get; }
        public IReadOnlyList<int> DrumStopOffsets { get; }
        public IReadOnlyList<TypeDieOffer> TypeDieOffers { get; }
        public IReadOnlyList<TypeDieDef> UnassignedDies { get; }
        public IReadOnlyList<GraftedDieSlot> GraftedDies { get; }
        public CensorDecreeDef ActiveDecree { get; }
        public IReadOnlyList<ProstheticOffer> ProstheticOffers { get; }
        public int UnSplintedStubCount { get; }
        public int BloodInkOverdriveStacks { get; }
        public float BloodInkOverdriveBonus { get; }
        public bool IsBloodInkOverdrive { get; }
        public int JamShieldChargesRemaining { get; }
        public bool CanLockInEarly { get; }
        public int EarlyLockInBonusStamps { get; }
        public IReadOnlyList<SundryDef> OwnedSundries { get; }
        public IReadOnlyList<SundryOffer> SundryOffers { get; }
        public IReadOnlyList<LivingSlugInstance> ActiveSlugs { get; }
        public string LastTickerLine { get; }
        public IReadOnlyList<DispatchNodeOffer> DispatchOffers { get; }
        public ShiftLoadoutId SelectedLoadout { get; }
        public IReadOnlyList<ShiftLoadoutDef> AvailableLoadouts { get; }
        public BreakerPuzzleState BreakerState { get; }
        public IReadOnlyList<ColumnBlessingKind> ColumnBlessings { get; }
        public bool IsTrueEnding { get; }
        public bool IsEndlessOvertime { get; }
        public int ActNumber { get; }
        public string ActTitle { get; }
        public bool DispatchSelectionPending { get; }
        public bool FreeCrucibleActionArmed { get; }
        public bool DecreeSuspendedThisCycle { get; }
        public bool BurnisherArmed { get; }
        public bool RosinChalkActive { get; }
        public int BloodTallowPullsRemaining { get; }
        public bool KeroseneArmed { get; }
        public IReadOnlyList<int> ColumnShaveStacks { get; }
        public IReadOnlyList<TemperedDrumSlot> TemperedSlots { get; }
        public IReadOnlyList<bool> SightGlassHotColumns { get; }
        public bool CanUseIndexingRatchet { get; }
        public float LatentRatchetJamHeat { get; }
        public SubDeskDirectiveDef ActiveDirective { get; }
        public RunLedgerSummary RunLedger { get; }
        public int MaxActiveUnassignedDieSlots { get; }
        public bool HasUnclaimedPriorOperatorParcel { get; }

        public SliceSnapshot(
            RunPhase phase,
            uint seed,
            int editionNumber,
            int totalEditions,
            int cycleNumber,
            bool isOvertime,
            CycleMode selectedMode,
            EditionQuota quota,
            int currentCheckpointTarget,
            int pullsTotal,
            int pullsRemaining,
            int pullsUsed,
            int unbankedImpressions,
            int bankedImpressions,
            int brassStamps,
            int pressure,
            int pityValveBonus,
            float editionMult,
            float bloodInkMult,
            int clampsOwned,
            IReadOnlyList<bool> heldColumns,
            float currentJamChance,
            float redactedWeightBonus,
            bool bypassFuseArmed,
            int pendingGuillotineChops,
            int leftFunctionalDigits,
            int rightFunctionalDigits,
            int totalFunctionalDigits,
            int totalSeveredDigits,
            IReadOnlyList<DigitState> digits,
            HandPenaltyState handPenalties,
            PullResult lastPull,
            IReadOnlyList<UpgradeOffer> upgrades,
            string lastStatusMessage,
            bool canPull,
            bool canToggleClamp,
            int consecutiveMisses,
            int consecutiveHits,
            int totalPullsThisRun,
            int editionsCleared,
            int bestPullScore,
            IReadOnlyList<int> drumStopOffsets = null,
            string[] visibleDieIds = null,
            IReadOnlyList<TypeDieOffer> typeDieOffers = null,
            IReadOnlyList<TypeDieDef> unassignedDies = null,
            IReadOnlyList<GraftedDieSlot> graftedDies = null,
            CensorDecreeDef activeDecree = null,
            IReadOnlyList<ProstheticOffer> prostheticOffers = null,
            int unSplintedStubCount = 0,
            int bloodInkOverdriveStacks = 0,
            float bloodInkOverdriveBonus = 0f,
            bool isBloodInkOverdrive = false,
            int jamShieldChargesRemaining = 0,
            bool canLockInEarly = false,
            int earlyLockInBonusStamps = 0,
            IReadOnlyList<SundryDef> ownedSundries = null,
            IReadOnlyList<SundryOffer> sundryOffers = null,
            IReadOnlyList<LivingSlugInstance> activeSlugs = null,
            string lastTickerLine = null,
            IReadOnlyList<DispatchNodeOffer> dispatchOffers = null,
            ShiftLoadoutId selectedLoadout = ShiftLoadoutId.NightDeskStandard,
            IReadOnlyList<ShiftLoadoutDef> availableLoadouts = null,
            BreakerPuzzleState breakerState = null,
            IReadOnlyList<ColumnBlessingKind> columnBlessings = null,
            bool isTrueEnding = false,
            bool isEndlessOvertime = false,
            int actNumber = 1,
            string actTitle = null,
            bool dispatchSelectionPending = false,
            bool freeCrucibleActionArmed = false,
            bool decreeSuspendedThisCycle = false,
            bool burnisherArmed = false,
            bool rosinChalkActive = false,
            int bloodTallowPullsRemaining = 0,
            bool keroseneArmed = false,
            IReadOnlyList<int> columnShaveStacks = null,
            IReadOnlyList<TemperedDrumSlot> temperedSlots = null,
            IReadOnlyList<bool> sightGlassHotColumns = null,
            bool canUseIndexingRatchet = false,
            float latentRatchetJamHeat = 0f,
            SubDeskDirectiveDef activeDirective = null,
            RunLedgerSummary runLedger = null,
            int maxActiveUnassignedDieSlots = PressConstants.MaxUnassignedDieSlots,
            bool hasUnclaimedPriorOperatorParcel = false)
        {
            Phase = phase;
            Seed = seed;
            EditionNumber = editionNumber;
            TotalEditions = totalEditions;
            CycleNumber = cycleNumber;
            IsOvertime = isOvertime;
            SelectedMode = selectedMode;
            Quota = quota;
            CurrentCheckpointTarget = currentCheckpointTarget;
            PullsTotal = pullsTotal;
            PullsRemaining = pullsRemaining;
            PullsUsed = pullsUsed;
            UnbankedImpressions = unbankedImpressions;
            BankedImpressions = bankedImpressions;
            TotalCurrentImpressions = bankedImpressions + unbankedImpressions;
            BrassStamps = brassStamps;
            Pressure = pressure;
            PityValveBonus = pityValveBonus;
            EditionMult = editionMult;
            BloodInkMult = bloodInkMult;
            ClampsOwned = clampsOwned;
            HeldColumns = heldColumns;
            CurrentJamChance = currentJamChance;
            RedactedWeightBonus = redactedWeightBonus;
            BypassFuseArmed = bypassFuseArmed;
            PendingGuillotineChops = pendingGuillotineChops;
            LeftFunctionalDigits = leftFunctionalDigits;
            RightFunctionalDigits = rightFunctionalDigits;
            TotalFunctionalDigits = totalFunctionalDigits;
            TotalSeveredDigits = totalSeveredDigits;
            Digits = digits;
            HandPenalties = handPenalties;
            LastPull = lastPull;
            Upgrades = upgrades;
            LastStatusMessage = lastStatusMessage ?? string.Empty;
            CanPull = canPull;
            CanToggleClamp = canToggleClamp;
            ConsecutiveMisses = consecutiveMisses;
            ConsecutiveHits = consecutiveHits;
            TotalPullsThisRun = totalPullsThisRun;
            EditionsCleared = editionsCleared;
            BestPullScore = bestPullScore;
            DrumStopOffsets = drumStopOffsets ?? Array.AsReadOnly(new int[PressConstants.Cols]);
            _visibleDieIds = visibleDieIds != null && visibleDieIds.Length == PressConstants.CellCount
                ? (string[])visibleDieIds.Clone()
                : new string[PressConstants.CellCount];
            TypeDieOffers = typeDieOffers ?? Array.Empty<TypeDieOffer>();
            UnassignedDies = unassignedDies ?? Array.Empty<TypeDieDef>();
            GraftedDies = graftedDies ?? Array.Empty<GraftedDieSlot>();
            ActiveDecree = activeDecree;
            ProstheticOffers = prostheticOffers ?? Array.Empty<ProstheticOffer>();
            UnSplintedStubCount = unSplintedStubCount;
            BloodInkOverdriveStacks = bloodInkOverdriveStacks;
            BloodInkOverdriveBonus = bloodInkOverdriveBonus;
            IsBloodInkOverdrive = isBloodInkOverdrive;
            JamShieldChargesRemaining = jamShieldChargesRemaining;
            CanLockInEarly = canLockInEarly;
            EarlyLockInBonusStamps = earlyLockInBonusStamps;
            OwnedSundries = ownedSundries ?? Array.Empty<SundryDef>();
            SundryOffers = sundryOffers ?? Array.Empty<SundryOffer>();
            ActiveSlugs = activeSlugs ?? Array.Empty<LivingSlugInstance>();
            LastTickerLine = lastTickerLine ?? string.Empty;
            DispatchOffers = dispatchOffers ?? Array.Empty<DispatchNodeOffer>();
            SelectedLoadout = selectedLoadout;
            AvailableLoadouts = availableLoadouts ?? Array.Empty<ShiftLoadoutDef>();
            BreakerState = breakerState;
            ColumnBlessings = columnBlessings ?? Array.AsReadOnly(new ColumnBlessingKind[PressConstants.Cols]);
            IsTrueEnding = isTrueEnding;
            IsEndlessOvertime = isEndlessOvertime;
            ActNumber = actNumber;
            ActTitle = actTitle ?? string.Empty;
            DispatchSelectionPending = dispatchSelectionPending;
            FreeCrucibleActionArmed = freeCrucibleActionArmed;
            DecreeSuspendedThisCycle = decreeSuspendedThisCycle;
            BurnisherArmed = burnisherArmed;
            RosinChalkActive = rosinChalkActive;
            BloodTallowPullsRemaining = bloodTallowPullsRemaining;
            KeroseneArmed = keroseneArmed;
            ColumnShaveStacks = columnShaveStacks ?? Array.AsReadOnly(new int[PressConstants.Cols]);
            TemperedSlots = temperedSlots ?? Array.Empty<TemperedDrumSlot>();
            SightGlassHotColumns = sightGlassHotColumns ?? Array.AsReadOnly(new bool[PressConstants.Cols]);
            CanUseIndexingRatchet = canUseIndexingRatchet;
            LatentRatchetJamHeat = latentRatchetJamHeat;
            ActiveDirective = activeDirective;
            RunLedger = runLedger;
            MaxActiveUnassignedDieSlots = maxActiveUnassignedDieSlots;
            HasUnclaimedPriorOperatorParcel = hasUnclaimedPriorOperatorParcel;
        }

        public string GetVisibleSlotDieId(int col, int row)
        {
            if (col < 0 || col >= PressConstants.Cols)
            {
                throw new ArgumentOutOfRangeException(nameof(col));
            }
            if (row < 0 || row >= PressConstants.Rows)
            {
                throw new ArgumentOutOfRangeException(nameof(row));
            }
            return _visibleDieIds[col * PressConstants.Rows + row];
        }

        public bool IsCellDieActive(int col, int row)
        {
            return !string.IsNullOrEmpty(GetVisibleSlotDieId(col, row));
        }
    }

    public sealed class PressPullRequest
    {
        public SeededRng Rng { get; set; }
        public int PullIndex { get; set; }
        public int CyclePullIndex { get; set; }
        public int Pressure { get; set; } = PressConstants.DefaultPressure;
        public int ConsecutiveMisses { get; set; }
        public int ConsecutiveHits { get; set; }
        public float BloodInkMult { get; set; } = 1.0f;
        public float EditionMult { get; set; } = 1.0f;
        public int UnbankedImpressions { get; set; }
        public int ClampsOwned { get; set; } = PressConstants.MinClamps;
        public bool[] HeldColumns { get; set; }
        public GlyphId[] PreviousGrid { get; set; }
        public int[] PreviousDrumStopOffsets { get; set; }
        public float RedactedWeightBonus { get; set; }
        public float ExtraLeverJamChance { get; set; }
        public bool BlackoutBypassArmed { get; set; }
        public int BonusPullsOnBypass { get; set; } = 2;
        public int FunctionalFingersRemaining { get; set; } = PressConstants.TotalDigits;
        public int SeveredDigitCount { get; set; }
        public bool SkipJamCheck { get; set; }
        public GraftedDieSlot[] GraftedDies { get; set; }
        public CensorDecreeDef ActiveDecree { get; set; }
        public bool[] BrassThimbleColumns { get; set; }
        public int JamShieldChargesRemaining { get; set; }
        public bool BloodNibActive { get; set; }
        public bool BloodNibThresholdRaiseAvailable { get; set; }
        public bool KeroseneArmed { get; set; }
        public bool BurnisherArmed { get; set; }
        public bool LeadRationCycleMultActive { get; set; }
        public bool BloodTallowActive { get; set; }
        public bool BlackoutCondenserAvailable { get; set; }
        public int ProstheticDigitCount { get; set; }
        public bool IsBloodInkOverdrive { get; set; }
        public int ProofreaderPendingPressureBonus { get; set; }
        public int WidowPendingPityBonus { get; set; }
        public IReadOnlyList<LivingSlugInstance> ActiveSlugs { get; set; }
        public IReadOnlyList<ColumnBlessingKind> ColumnBlessings { get; set; }
        public IReadOnlyList<int> BreakerExpectedSequence { get; set; }
        public int[] ColumnShaveStacks { get; set; }
        public TemperedDrumSlot[] TemperedSlots { get; set; }
        public float LatentRatchetJamHeat { get; set; }
    }
}
