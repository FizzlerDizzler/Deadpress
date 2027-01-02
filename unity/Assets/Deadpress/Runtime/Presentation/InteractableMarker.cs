using Deadpress.Core;
using UnityEngine;

namespace Deadpress.Presentation
{
    public enum InteractableKind
    {
        None = 0,
        Clamp = 1,
        Lever = 2,
        CycleGearLever = 3,
        EarlyDispatchPlunger = 4,
        GuillotineFinger = 5,
        ShopUpgrade = 6,
        ShopTypeDie = 7,
        AdvanceEditionLever = 8,
        UnassignedDie = 9,
        DrumGraftSocket = 10,
        ProstheticMold = 11,
        CrucibleStumpTarget = 12,
        DecreeSlip = 13,
        SundrySlot = 14,
        ShopSundry = 15,
        DispatchLane = 16,
        BreakerFuseSocket = 17,
        BreakerOverrideSwitch = 18,
        ShiftLoadoutPlaque = 19,
        EndlessOvertimeLever = 20,
        ColumnBlessingButton = 21,
        DualGraftTarget = 22,
        IndexingRatchetPin = 23,
        CrucibleMatrixFile = 24,
        CrucibleTemperButton = 25,
        SubDeskWireSlip = 26
    }

    /// <summary>
    /// Collider metadata tagging diegetic 3D controls across all four bunker stations.
    /// </summary>
    public sealed class InteractableMarker : MonoBehaviour
    {
        public InteractableKind kind = InteractableKind.None;
        public int columnIndex = -1;
        public int slotIndex = -1;
        public HandSide handSide = HandSide.Left;
        public int digitIndex = -1;
        public string itemId = string.Empty;
        public ProstheticKind prostheticKind = ProstheticKind.None;
        public SundryId sundryId = SundryId.KeroseneFlask;
        public int sundrySlotIndex = -1;
        public int fuseSlotIndex = -1;
        public ShiftLoadoutId loadoutId = ShiftLoadoutId.NightDeskStandard;
        public ColumnBlessingKind blessingKind = ColumnBlessingKind.None;
        public DrumCellTemperKind temperKind = DrumCellTemperKind.None;
        public string hoverTitle = string.Empty;
        public string hoverDetail = string.Empty;
    }
}
