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
        DecreeSlip = 13
    }

    /// <summary>
    /// Collider metadata tagging diegetic 3D controls across all three bunker stations.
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
        public string hoverTitle = string.Empty;
        public string hoverDetail = string.Empty;
    }
}
