// DEADPRESS 3-Line Art Bible:
// 1. Subterranean 1920s cast-iron print bunker bathed in one harsh overhead tungsten cone falling off into #080707 void.
// 2. Tarnished brass (#B08D57), pitted iron (#262321), and stained oak (#2E2118) anchor tactile mass; aged newsprint (#E8DEC8) carries legibility; censor red (#C1121F) and blood ink (#58090F) reserve shock.
// 3. Every frame snaps through a shared 640x360 pixel grid, 4x4 Bayer ordered dithering, and 5-bit shadow-weighted quantization so 3D hardware and 2D print art fuse into one cohesive plate.

using UnityEngine;

namespace Deadpress.Rendering
{
    public static class DeadpressPalette
    {
        public static readonly Color32 BunkerVoid32 = new Color32(0x08, 0x07, 0x07, 0xFF);
        public static readonly Color32 CharcoalIron32 = new Color32(0x16, 0x16, 0x18, 0xFF);
        public static readonly Color32 PittedIron32 = new Color32(0x26, 0x23, 0x21, 0xFF);
        public static readonly Color32 TarnishedBrass32 = new Color32(0xB0, 0x8D, 0x57, 0xFF);
        public static readonly Color32 DarkBrass32 = new Color32(0x5D, 0x49, 0x2C, 0xFF);
        public static readonly Color32 TungstenAmber32 = new Color32(0xE0, 0x9F, 0x3E, 0xFF);
        public static readonly Color32 LampHot32 = new Color32(0xF4, 0xC1, 0x6E, 0xFF);
        public static readonly Color32 AgedNewsprint32 = new Color32(0xE8, 0xDE, 0xC8, 0xFF);
        public static readonly Color32 CensorRed32 = new Color32(0xC1, 0x12, 0x1F, 0xFF);
        public static readonly Color32 BloodInk32 = new Color32(0x58, 0x09, 0x0F, 0xFF);
        public static readonly Color32 StainedOak32 = new Color32(0x2E, 0x21, 0x18, 0xFF);

        public static readonly Color BunkerVoid = BunkerVoid32;
        public static readonly Color CharcoalIron = CharcoalIron32;
        public static readonly Color PittedIron = PittedIron32;
        public static readonly Color TarnishedBrass = TarnishedBrass32;
        public static readonly Color DarkBrass = DarkBrass32;
        public static readonly Color TungstenAmber = TungstenAmber32;
        public static readonly Color LampHot = LampHot32;
        public static readonly Color AgedNewsprint = AgedNewsprint32;
        public static readonly Color CensorRed = CensorRed32;
        public static readonly Color BloodInk = BloodInk32;
        public static readonly Color StainedOak = StainedOak32;
    }
}
