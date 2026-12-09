using System;

namespace MachineGridPlanner.Core.Rules
{
    /* What the Hydroponic System's stat totals mean in the game's own units, as the game computes them. The game sums the modules into
     * whole percents, so each total is truncated first
     *   growth a day   ModuleHelper.ApplyBasicModuleEffect: (int)(8 + (8 x P / 2) / 100f), performance ratio 2
     *   energy a day   the same: 8 - 8 x E / 100, at least 1 (the Hydroponic System has no efficiency ratio)
     *   harvest        HydroponicHelper.GetHarvestCount: base + base x (Q / 2) / 100, a half rounded away from zero (quality ratio 2)
     *   a cycle        MachineProgressHelper adds the day's growth until the seed's required progress is reached
     */
    public static class HydroponicUnits
    {
        public const string MachineType = "Hydroponic System";
        private const int BaseGrowth = 8, BaseEnergy = 8, PerformanceRatio = 2, QualityRatio = 2;

        public static int GrowthPerDay(double performance) =>
            (int)(BaseGrowth + (float)(BaseGrowth * Whole(performance) / PerformanceRatio) / 100f);

        public static int EnergyPerDay(double efficiency) => Math.Max(1, BaseEnergy - BaseEnergy * Whole(efficiency) / 100);

        // The harvest as a percent of the seed's own
        public static int HarvestPercent(double quality) => 100 + Whole(quality) / QualityRatio;

        public static int HarvestCount(int baseHarvest, double quality) =>
            (int)Math.Round(baseHarvest + baseHarvest * ((Whole(quality) / QualityRatio) / 100.0), MidpointRounding.AwayFromZero);

        // Days a cycle of `work` progress takes; null when the machine makes no progress at all
        public static int? DaysToGrow(int work, int growthPerDay) =>
            growthPerDay <= 0 ? (int?)null : (work + growthPerDay - 1) / growthPerDay;

        private static int Whole(double percent) => (int)Math.Truncate(percent);
    }
}
