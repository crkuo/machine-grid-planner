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

        // The harvest grows by Q/2 percent, the half dropped toward zero
        [Theory]
        [InlineData(0, 100)]
        [InlineData(1, 100)]
        [InlineData(2, 101)]
        [InlineData(51, 125)]
        [InlineData(-3, 99)]
        public void HarvestPercent(double quality, int percent) => Assert.Equal(percent, HydroponicUnits.HarvestPercent(quality));

    }
}
