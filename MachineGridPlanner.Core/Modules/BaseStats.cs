using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Modules
{
    // A module's stats before its effects (utils.ts getBaseStats), from its name, shape and color
    public static class BaseStats
    {
        public static Stats Of(ModuleShape shape, ModuleColor color, string displayName, MachineRules rules)
        {
            if (shape == ModuleShape.Node1x2) return new Stats(0, 0, 0);

            if (displayName.Contains("Neural Core Module (Uncapped)")) return new Stats(200, 100, -100);
            if (displayName.Contains("Neural Core Module (Capped)")) return new Stats(100, 50, -100);
            if (displayName.Contains("Alarm Transmitter Module")) return new Stats(0, 0, -50);
            if (displayName.Contains("(Junk Processing)")) return new Stats(0, 0, 0);
            if (displayName.Contains("(Blast)")) return new Stats(0, 0, -100);
            if (displayName.Contains("Streamlining Module")) return new Stats(8, -16, 25);
            var machineModule = rules.MachineModuleStats(displayName);
            if (machineModule.HasValue) return machineModule.Value;

            var size = SizeOf(shape);
            switch (color)
            {
                case ModuleColor.Red:
                    return size switch
                    {
                        Size.Three => new Stats(12, 0, 0),
                        Size.FourBase => new Stats(16, 0, 0),
                        Size.FourHigh => new Stats(36, 0, -44),
                        Size.Five => new Stats(45, 0, -55),
                        _ => new Stats(0, 0, 0),
                    };
                case ModuleColor.Yellow:
                    return size switch
                    {
                        Size.Three => new Stats(0, 6, 0),
                        Size.FourBase => new Stats(0, 8, 0),
                        Size.FourHigh => new Stats(-8, 25, -15),
                        Size.Five => new Stats(-10, 31, -18),
                        _ => new Stats(0, 0, 0),
                    };
                case ModuleColor.Green:
                    return size switch
                    {
                        Size.Three => new Stats(0, 0, 12),
                        Size.FourBase => new Stats(0, 0, 16),
                        Size.FourHigh => new Stats(-16, 0, 32),
                        Size.Five => new Stats(-20, 0, 40),
                        _ => new Stats(0, 0, 0),
                    };
                default:
                    return new Stats(0, 0, 0);
            }
        }

        private enum Size { Other, Three, FourBase, FourHigh, Five }

        private static Size SizeOf(ModuleShape shape) => shape switch
        {
            ModuleShape.L3 => Size.Three,
            ModuleShape.L4_Base or ModuleShape.T4_Base or ModuleShape.Square4_Base => Size.FourBase,
            ModuleShape.L4_High or ModuleShape.T4_High or ModuleShape.Square4_High => Size.FourHigh,
            ModuleShape.P5 or ModuleShape.C5 => Size.Five,
            _ => Size.Other,
        };
    }
}
