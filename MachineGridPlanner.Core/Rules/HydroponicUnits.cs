using System;

namespace MachineGridPlanner.Core.Rules
{
    /* The Hydroponic System's units (MachineUnits has its energy). Each total is truncated to a whole percent first, as the game does
     *   growth a day   work a day at base 8, performance ratio 2 (MachineUnits.WorkPerDay)
     *   harvest        HydroponicHelper.GetHarvestCount: the seed's harvest x (1 + (Q / 2) / 100) (quality ratio 2)
     */
    public static class HydroponicUnits
    {
        public const string MachineType = "Hydroponic System";
        private const int BaseGrowth = 8, PerformanceRatio = 2, QualityRatio = 2;

        public static int GrowthPerDay(double performance) => MachineUnits.WorkPerDay(BaseGrowth, PerformanceRatio, Whole(performance));

        // The harvest as a percent of the seed's own
        public static int HarvestPercent(double quality) => 100 + Whole(quality) / QualityRatio;

        private static int Whole(double percent) => (int)Math.Truncate(percent);
    }
}
