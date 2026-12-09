using MachineGridPlanner.Core.Rules;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Rules
{
    // Values worked out by hand from the game's code (ModuleHelper.ApplyBasicModuleEffect, HydroponicHelper.GetHarvestCount)
    public class HydroponicUnitsTests
    {
        // 8 + (8P/2)/100: one more a day per full 25%; a small loss already costs one, as the game truncates 7.04 to 7
        [Theory]
        [InlineData(0, 8)]
        [InlineData(24, 8)]
        [InlineData(24.9, 8)]
        [InlineData(25, 9)]
        [InlineData(50, 10)]
        [InlineData(100, 12)]
        [InlineData(-24, 7)]
        [InlineData(-25, 7)]
        [InlineData(-26, 6)]
        public void GrowthPerDay(double performance, int growth) => Assert.Equal(growth, HydroponicUnits.GrowthPerDay(performance));

        // 8 - 8E/100: one less a day per full 12.5%, never below 1
        [Theory]
        [InlineData(0, 8)]
        [InlineData(12, 8)]
        [InlineData(12.9, 8)]
        [InlineData(13, 7)]
        [InlineData(25, 6)]
        [InlineData(87.5, 2)]
        [InlineData(100, 1)]
        [InlineData(150, 1)]
        [InlineData(-13, 9)]
        public void EnergyPerDay(double efficiency, int energy) => Assert.Equal(energy, HydroponicUnits.EnergyPerDay(efficiency));

        // The harvest grows by Q/2 percent, the half dropped toward zero
        [Theory]
        [InlineData(0, 100)]
        [InlineData(1, 100)]
        [InlineData(2, 101)]
        [InlineData(51, 125)]
        [InlineData(-3, 99)]
        public void HarvestPercent(double quality, int percent) => Assert.Equal(percent, HydroponicUnits.HarvestPercent(quality));

        // base + base x (Q/2)/100, a half rounded up
        [Theory]
        [InlineData(4, 0, 4)]
        [InlineData(3, 32, 3)]
        [InlineData(3, 34, 4)]
        [InlineData(2, 50, 3)]
        [InlineData(1, 200, 2)]
        public void HarvestCount(int baseHarvest, double quality, int count) => Assert.Equal(count, HydroponicUnits.HarvestCount(baseHarvest, quality));

        [Theory]
        [InlineData(40, 8, 5)]
        [InlineData(40, 9, 5)]
        [InlineData(40, 10, 4)]
        [InlineData(1, 8, 1)]
        public void DaysToGrow(int work, int growth, int days) => Assert.Equal(days, HydroponicUnits.DaysToGrow(work, growth));

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void NeverGrowsWithoutGrowth(int growth) => Assert.Null(HydroponicUnits.DaysToGrow(40, growth));
    }
}
