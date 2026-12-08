using MachineGridPlanner.Core.Modules;
using UnityEngine;

namespace MachineGridPlanner.Mod.UI
{
    // The window's colours, from layout-design.png (itself taken from the game's machine windows)
    internal static class Palette
    {
        public static readonly Color EmptyCell = Hex(0x2E262E);
        public static readonly Color LockedCell = Hex(0x171217);
        public static readonly Color CellText = Hex(0x231C23);
        public static readonly Color Selected = Hex(0x3E544F);
        public static readonly Color Mint = Hex(0x9FC2B5);
        public static readonly Color Text = Hex(0xE0DAD5);
        public static readonly Color Dim = Hex(0xB3CBC2);
        public static readonly Color Warn = Hex(0xC47959);
        // The light inner edge of the design's inset frames (layout-design.png)
        public static readonly Color Edge = Hex(0x76646F);

        // Toned-down module colours, as the website draws them
        public static Color Of(ModuleColor color) => color switch
        {
            ModuleColor.Red => Hex(0xE08068),
            ModuleColor.Yellow => Hex(0xD9B44A),
            ModuleColor.Green => Hex(0x86B85A),
            ModuleColor.Purple => Hex(0x9A78C0),
            ModuleColor.DarkRed => Hex(0xA0503F),
            ModuleColor.Grey => Hex(0x8E8A8E),
            _ => Hex(0xE0DAD5),
        };

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
    }
}
