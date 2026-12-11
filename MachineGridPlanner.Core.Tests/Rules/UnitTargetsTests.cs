using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Rules
{
    // Percents worked out by hand from MachineUnits' formulas: the smallest whole percent whose reading meets the target
    public class UnitTargetsTests
    {
        [Theory]
        [InlineData("DNA Manipulator", 0, 20, 200)]
        [InlineData("DNA Manipulator", 0, 19.5, 200)]
        [InlineData("DNA Manipulator", 1, 10, 20)]
        [InlineData("DNA Manipulator", 2, 6, 50)]
        [InlineData("Evaporator", 0, 450, 50)]
        [InlineData("Evaporator", 1, 80, 80)]
        [InlineData("Water Purifier", 0, 60, 12)]
        [InlineData("Hydroponic System", 1, 125, 50)]
        [InlineData("Hydroponic System", 0, 10, 50)]
        [InlineData("Alarm System", 0, 76, 25)]
        [InlineData("Deal Maker", 1, 15, 50)]
        public void TheSmallestPercentThatMeetsTheTarget(string machineType, int stat, double unitTarget, int percent) =>
            Assert.Equal(percent, UnitTargets.ToPercent(machineType, stat, unitTarget));

        // Energy is the one reading where less is better: the target is a most, and a weak Efficiency is fine as long as it reaches it
        [Fact]
        public void EnergyIsAMost()
        {
            var energy = UnitTargets.For("DNA Manipulator", 2)!;
            Assert.True(energy.LowerIsBetter);
            Assert.Equal(-108, UnitTargets.ToPercent("DNA Manipulator", 2, 24));
            Assert.Equal(-91, UnitTargets.ToPercent("DNA Manipulator", 2, 22.9));
        }

        // Energy never drops below 1 and the distillate share never passes 100%: no percent reaches these
        [Theory]
        [InlineData("DNA Manipulator", 2, 0)]
        [InlineData("Evaporator", 1, 101)]
        [InlineData("Alarm System", 0, 102)]
        public void ATargetNoPercentReaches(string machineType, int stat, double unitTarget) =>
            Assert.Null(UnitTargets.ToPercent(machineType, stat, unitTarget));

        // Readings worked out from two stats, and machines without units, keep their targets in percent
        [Theory]
        [InlineData("Mirage Projector", 0)]
        [InlineData("Mirage Projector", 1)]
        [InlineData("AgeWell", 0)]
        [InlineData("AgeWell", 2)]
        [InlineData("Deal Maker", 2)]
        [InlineData("Water Purifier", 1)]
        [InlineData("Some Machine", 0)]
        [InlineData(null, 0)]
        public void NoUnitTarget(string? machineType, int stat) => Assert.Null(UnitTargets.For(machineType, stat));

        [Fact]
        public void TheReadingAtAPercent()
        {
            Assert.Equal(20, UnitTargets.ReadingAt("DNA Manipulator", 0, 200));
            Assert.Equal(53, UnitTargets.ReadingAt("DNA Manipulator", 2, -342));
            Assert.Equal(60.2, UnitTargets.ReadingAt("Water Purifier", 0, 12), 6);
        }

        // Each unit target names the one stat its reading comes from: no other stat may change it
        [Fact]
        public void EveryUnitTargetComesFromItsStatAlone()
        {
            string[] machines = { "Water Purifier", "Furnace", "Moisture Farm", "AgeWell", "Mirage Projector", "Cryptographic Desequencer",
                "Hydroponic System", "DNA Manipulator", "3D Printer", "Deal Maker", "Evaporator", "Alarm System" };
            double[] values = { -150, -40, 0, 33, 120, 400 };
            foreach (var machine in machines)
                for (var stat = 0; stat < 3; stat++)
                {
                    var target = UnitTargets.For(machine, stat);
                    if (target == null) continue;
                    foreach (var own in values)
                    {
                        var readings = (from a in values from b in values select Read(machine, target.Key, stat, own, a, b)).Distinct().ToList();
                        Assert.True(readings.Count == 1, $"{machine} {target.Key} changes with a stat other than {stat}");
                    }
                }
        }

        private static double Read(string machine, string key, int stat, double own, double a, double b)
        {
            var stats = stat switch
            {
                0 => new Stats(own, a, b),
                1 => new Stats(a, own, b),
                _ => new Stats(a, b, own),
            };
            return MachineUnits.Read(machine, stats).Single(r => r.Key == key).Value;
        }
    }
}
