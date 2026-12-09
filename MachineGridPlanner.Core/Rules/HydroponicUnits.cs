using System;

namespace MachineGridPlanner.Core.Rules
{
    /* The Hydroponic System's units (MachineUnits has its energy). Each total is truncated to a whole percent first, as the game does
     *   growth a day   work a day at base 8, performance ratio 2 (MachineUnits.WorkPerDay)
     *   harvest        HydroponicHelper.GetHarvestCount: base + base x (Q / 2) / 100, a half rounded away from zero (quality ratio 2)
     *   a cycle        MachineProgressHelper adds the day's growth until the seed's required progress is reached
     */
    public static class HydroponicUnits
    {
        public const string MachineType = "Hydroponic System";
        private const int BaseGrowth = 8, PerformanceRatio = 2, QualityRatio = 2;

        public static int GrowthPerDay(double performance) => MachineUnits.WorkPerDay(BaseGrowth, PerformanceRatio, Whole(performance));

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
