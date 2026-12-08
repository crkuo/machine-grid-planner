using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Tests.Support;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Rules
{
    public class MachineRulesTests
    {
        private static readonly MachineRules Rules = TestModules.Rules;

        [Fact]
        public void FurnaceDefaultsIgnorePerformanceAndMaximizeTheRest()
        {
            var d = Rules.Defaults("Inv. > Machine Bay (Expanded) 1 > Furnace 2");
            Assert.Equal(new StatFlags(true, false, false), d.Ignore);
            Assert.Equal(new StatFlags(false, true, true), d.Maximize);
            Assert.Equal(new StatTargets(null, null, null), d.Targets);
        }

        [Fact]
        public void AlarmDefaultsAimForEveryTheftStopped()
        {
            var d = Rules.Defaults("Alarm System 1");
            Assert.Equal(new StatTargets(49, null, null), d.Targets);
            Assert.Equal(new StatFlags(false, true, true), d.Ignore);
        }

        [Fact]
        public void UnknownMachineIsAnError()
        {
            var e = Assert.Throws<System.ArgumentException>(() => Rules.Defaults("Coffee Maker 1"));
            Assert.Contains("Coffee Maker 1", e.Message);
        }

        [Fact]
        public void MachineModulesFitOnlyTheirMachine()
        {
            var nutrifruit = TestModules.Make("Nutrifruit Hydroponic Module", ModuleShape.Line4, ModuleColor.Grey);
            Assert.True(Rules.Fits(nutrifruit, "Old Hydroponic System 1"));
            Assert.False(Rules.Fits(nutrifruit, "Furnace 1"));

            var alarm = TestModules.Make("Alarm Transmitter Module", ModuleShape.Line4, ModuleColor.DarkRed);
            Assert.True(Rules.Fits(alarm, "Cryptographic Desequencer 1"));
            Assert.True(Rules.Fits(alarm, "Alarm System 1"));
            Assert.False(Rules.Fits(alarm, "Furnace 1"));

            var blast = TestModules.Make("Furnace Module (Blast)", ModuleShape.Line4, ModuleColor.Grey);
            Assert.True(Rules.Fits(blast, "Furnace 1"));
            Assert.False(Rules.Fits(blast, "Moisture Farm 1"));

            var performance = TestModules.Make("Performance Module", ModuleShape.L4_Base, ModuleColor.Red);
            Assert.True(Rules.Fits(performance, "Evaporator 1"));
        }

        [Fact]
        public void StuckModulesFitWhereTheyAre()
        {
            var stuckBlast = TestModules.Make("Furnace Module (Blast)", ModuleShape.Line4, ModuleColor.Grey, stuck: true);
            Assert.True(Rules.Fits(stuckBlast, "Moisture Farm 1"));
            Assert.True(Rules.IsSpecial(stuckBlast));
            Assert.True(Rules.IsSpecial(TestModules.Make("Melee Batch Module", ModuleShape.Line4, ModuleColor.Grey)));
            Assert.False(Rules.IsSpecial(TestModules.Make("Overclock Module", ModuleShape.P5, ModuleColor.Red)));
        }

        // Special means limited to certain machines, nothing else: being stuck does not make a module special
        [Fact]
        public void OnlyModulesLimitedToCertainMachinesAreSpecial()
        {
            Assert.False(Rules.IsSpecial(TestModules.Make("Performance Module", ModuleShape.Square4_Base, ModuleColor.Red, stuck: true)));
            Assert.True(Rules.IsSpecial(TestModules.Make("Alarm Transmitter Module", ModuleShape.Line4, ModuleColor.DarkRed)));
        }

        [Fact]
        public void LockedCellsFollowTheUpgradeStage()
        {
            int[] Locked(string machine, int? stage) => Rules.LockedCells(Rules.Tier(machine, stage)).ToArray();

            Assert.Equal(new[] { 0, 6, 10, 16, 17, 18, 24, 28, 34 }, Locked("Furnace 1", 0));
            Assert.Equal(new[] { 0, 6, 28, 34 }, Locked("Furnace 1", 1));
            Assert.Empty(Locked("Furnace 1", 2));
            // A stage the game never sets counts as not upgraded
            Assert.Equal(9, Locked("Furnace 1", null).Length);
            Assert.Equal(9, Locked("Furnace 1", 7).Length);
            // The Evaporator's bay is the top-left 4x4 and never upgrades
            var evaporator = Locked("Evaporator 1", 2);
            Assert.Equal(35 - 16, evaporator.Length);
            Assert.DoesNotContain(evaporator, c => c % 7 < 4 && c / 7 < 4);
        }

        [Fact]
        public void NamesComeFromIdentifiers()
        {
            Assert.Equal("AgeWell", Rules.NameOf("wine_rack"));
            Assert.Null(Rules.NameOf("not_a_thing"));
        }
    }
}
