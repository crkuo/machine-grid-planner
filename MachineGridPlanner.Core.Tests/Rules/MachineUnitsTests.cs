using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Rules
{
    // Values worked out by hand from the game's code; see MachineUnits for where each formula comes from
    public class MachineUnitsTests
    {
        private static double Value(string machineType, string key, double p, double q, double e) =>
            MachineUnits.Read(machineType, new Stats(p, q, e)).Single(r => r.Key == key).Value;

        [Theory]
        [InlineData("Water Purifier", 0, 4)]
        [InlineData("Water Purifier", 25, 3)]
        [InlineData("Furnace", 13, 7)]
        [InlineData("Moisture Farm", 17, 5)]
        [InlineData("Mirage Projector", 0, 16)]
        [InlineData("Cryptographic Desequencer", 10, 9)]
        [InlineData("Hydroponic System", 12.9, 8)]
        [InlineData("Hydroponic System", 13, 7)]
        [InlineData("Hydroponic System", 100, 1)]
        [InlineData("Hydroponic System", -13, 9)]
        [InlineData("DNA Manipulator", 9, 11)]
        [InlineData("3D Printer", 50, 4)]
        [InlineData("Evaporator", 100, 1)]
        [InlineData("Alarm System", -25, 5)]
        public void EnergyADay(string machineType, double efficiency, int energy) =>
            Assert.Equal(energy, Value(machineType, MachineUnits.Energy, 0, 0, efficiency));

        // AgeWell: both ratios 2, and Performance lowers energy too, each step truncated on its own
        [Theory]
        [InlineData(0, 0, 24)]
        [InlineData(1, 0, 23)]
        [InlineData(0, 8, 24)]
        [InlineData(0, 9, 23)]
        [InlineData(50, 50, 12)]
        [InlineData(300, 300, 1)]
        public void AgeWellEnergy(double efficiency, double performance, int energy) =>
            Assert.Equal(energy, Value("AgeWell", MachineUnits.Energy, performance, 0, efficiency));

        // Deal Maker: Efficiency and Performance are added before the cut
        [Theory]
        [InlineData(10, 10, 20)]
        [InlineData(3, 0, 25)]
        [InlineData(2, 2, 24)]
        public void DealMakerEnergy(double efficiency, double performance, int energy) =>
            Assert.Equal(energy, Value("Deal Maker", MachineUnits.Energy, performance, 0, efficiency));

        [Theory]
        [InlineData("Cryptographic Desequencer", 50, 49)]
        [InlineData("DNA Manipulator", 19, 10)]
        [InlineData("DNA Manipulator", 20, 11)]
        [InlineData("3D Printer", 50, 36)]
        [InlineData("3D Printer", -200, 0)]
        [InlineData("Hydroponic System", 25, 9)]
        public void WorkADay(string machineType, double performance, int work)
        {
            var key = machineType == "Hydroponic System" ? MachineUnits.Growth : MachineUnits.Work;
            Assert.Equal(work, Value(machineType, key, performance, 0, 0));
        }

        [Theory]
        [InlineData(0, 850)]
        [InlineData(10, 935)]
        [InlineData(-150, 0)]
        public void MoistureFarmWater(double performance, int ml) => Assert.Equal(ml, Value("Moisture Farm", MachineUnits.Water, performance, 0, 0));

        // A full 6 L jug of near-clean water: (25 + 6000 x 0.003) x 1.25 = 53.75 ml, +1% per 1%, to the tenth below
        [Theory]
        [InlineData(0, 53.7)]
        [InlineData(100, 107.5)]
        [InlineData(-100, 0)]
        public void PurifierCleans(double performance, double ml) => Assert.Equal(ml, Value("Water Purifier", MachineUnits.Purify, performance, 0, 0), 6);

        [Theory]
        [InlineData(8, 10, 107)]
        [InlineData(0, 0, 100)]
        [InlineData(0, -500, 0)]
        public void MirageAppeal(double performance, double quality, int percent) =>
            Assert.Equal(percent, Value("Mirage Projector", MachineUnits.Appeal, performance, quality, 0));

        [Theory]
        [InlineData("DNA Manipulator", 7, MachineUnits.Success, 3)]
        [InlineData("3D Printer", 10, MachineUnits.Print, 2)]
        [InlineData("Deal Maker", 25, MachineUnits.Bargain, 12)]
        [InlineData("Deal Maker", -200, MachineUnits.Bargain, 0)]
        [InlineData("Evaporator", 120, MachineUnits.Distill, 100)]
        [InlineData("Evaporator", -5, MachineUnits.Distill, 0)]
        [InlineData("Hydroponic System", 51, MachineUnits.Harvest, 125)]
        public void QualityUnits(string machineType, double quality, string key, int value) =>
            Assert.Equal(value, Value(machineType, key, 0, quality, 0));

        [Theory]
        [InlineData(50, 450)]
        [InlineData(-150, 0)]
        public void EvaporatorVolume(double performance, int ml) => Assert.Equal(ml, Value("Evaporator", MachineUnits.Evaporate, performance, 0, 0));

        // The game rolls 0-99 against its shown chance (50 + P) + 1
        [Theory]
        [InlineData(0, 51)]
        [InlineData(49, 100)]
        [InlineData(60, 100)]
        [InlineData(-60, 1)]
        public void AlarmStopsTheft(double performance, int percent) => Assert.Equal(percent, Value("Alarm System", MachineUnits.Theft, performance, 0, 0));

        [Fact]
        public void ReadsEachMachineInStatOrderWithEnergyLast()
        {
            var keys = MachineUnits.Read("Hydroponic System", new Stats(0, 0, 0)).Select(r => r.Key);
            Assert.Equal(new[] { MachineUnits.Growth, MachineUnits.Harvest, MachineUnits.Energy }, keys);
            Assert.Equal(new[] { MachineUnits.Energy }, MachineUnits.Read("Furnace", new Stats(0, 0, 0)).Select(r => r.Key));
        }

        [Fact]
        public void KnowsNothingOfAnUnknownMachine() => Assert.Empty(MachineUnits.Read(null, new Stats(0, 0, 0)));

        // The stats (0 Performance, 1 Quality, 2 Efficiency) each reading is worked out from
        [Theory]
        [InlineData("Water Purifier", MachineUnits.Purify, new[] { 0 })]
        [InlineData("Moisture Farm", MachineUnits.Water, new[] { 0 })]
        [InlineData("AgeWell", MachineUnits.Energy, new[] { 0, 2 })]
        [InlineData("Mirage Projector", MachineUnits.Appeal, new[] { 0, 1 })]
        [InlineData("Mirage Projector", MachineUnits.Energy, new[] { 2 })]
        [InlineData("Cryptographic Desequencer", MachineUnits.Work, new[] { 0 })]
        [InlineData("Hydroponic System", MachineUnits.Growth, new[] { 0 })]
        [InlineData("Hydroponic System", MachineUnits.Harvest, new[] { 1 })]
        [InlineData("DNA Manipulator", MachineUnits.Success, new[] { 1 })]
        [InlineData("3D Printer", MachineUnits.Print, new[] { 1 })]
        [InlineData("Deal Maker", MachineUnits.Bargain, new[] { 1 })]
        [InlineData("Deal Maker", MachineUnits.Energy, new[] { 0, 2 })]
        [InlineData("Evaporator", MachineUnits.Evaporate, new[] { 0 })]
        [InlineData("Evaporator", MachineUnits.Distill, new[] { 1 })]
        [InlineData("Alarm System", MachineUnits.Theft, new[] { 0 })]
        [InlineData("Furnace", MachineUnits.Energy, new[] { 2 })]
        public void KnowsWhichStatsEachReadingUses(string machineType, string key, int[] stats)
        {
            var reading = MachineUnits.Read(machineType, new Stats(0, 0, 0)).Single(r => r.Key == key);
            Assert.Equal(stats, Enumerable.Range(0, 3).Where(reading.Uses));
        }

        [Fact]
        public void MarksBonusesAsSignedAndThePurifierWithATenth()
        {
            Assert.True(MachineUnits.Read("DNA Manipulator", new Stats(0, 0, 0)).Single(r => r.Key == MachineUnits.Success).Signed);
            Assert.Equal(1, MachineUnits.Read("Water Purifier", new Stats(0, 0, 0)).Single(r => r.Key == MachineUnits.Purify).Decimals);
        }
    }
}
