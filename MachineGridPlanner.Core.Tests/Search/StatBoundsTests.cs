using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Tests.Support;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Search
{
    public class StatBoundsTests
    {
        private static readonly ObjectiveSettings AllAuto =
            new ObjectiveSettings(new[] { StatMode.Auto, StatMode.Auto, StatMode.Auto }, new double?[3], new[] { 1, 1, 1 });

        private static ObjectiveSettings PerformanceTarget(double target) =>
            new ObjectiveSettings(new[] { StatMode.Target, StatMode.Off, StatMode.Off }, new double?[] { target, null, null }, new[] { 1, 1, 1 });

        private static Module Red(ModuleShape shape, long uid, ItemEffect effect = ItemEffect.None) =>
            TestModules.Make("Performance Module", shape, ModuleColor.Red, uid, effect);

        private static Module Node(long uid) => TestModules.Make("Node (Medium)", ModuleShape.Node1x2, ModuleColor.White, uid);

        private static Board Open(int cells) => Board.WithLocked(Enumerable.Range(cells, Board.CellCount - cells).ToArray());

        private static SearchProblem Problem(ObjectiveSettings settings, Board start, params Module[] modules) =>
            new SearchProblem(modules.ToList(), start, settings, TestModules.Rules, "Furnace 1");

        [Fact]
        public void TheLimitIsTheSumWhenEverythingFits()
        {
            var limits = StatBounds.UpperLimits(Problem(AllAuto, Open(35), Red(ModuleShape.L4_Base, 1), Red(ModuleShape.L4_Base, 2), Red(ModuleShape.L3, 3)));
            Assert.Equal(16 + 16 + 12, limits[0], 6);
            Assert.Equal(0, limits[1], 6);
        }

        // Four open cells hold one four-cell module: the strongest
        [Fact]
        public void OpenCellsCapTheLimit()
        {
            var limits = StatBounds.UpperLimits(Problem(AllAuto, Open(4), Red(ModuleShape.L4_Base, 1), Red(ModuleShape.Square4_High, 2)));
            Assert.Equal(36, limits[0], 6);
        }

        [Fact]
        public void ATopMountCountsItsFifth()
        {
            var limits = StatBounds.UpperLimits(Problem(AllAuto, Open(35), Red(ModuleShape.L4_Base, 1, ItemEffect.TopMount)));
            Assert.Equal(16 * 1.2, limits[0], 6);
        }

        [Fact]
        public void ANodeAddsAFifthOfWhatItTouches()
        {
            var limits = StatBounds.UpperLimits(Problem(AllAuto, Open(35), Red(ModuleShape.L4_Base, 1), Node(2)));
            Assert.Equal(16 * 1.2, limits[0], 6);
        }

        // With no room left for the Node, it adds nothing
        [Fact]
        public void ANodeNeedsCellsOfItsOwn()
        {
            var limits = StatBounds.UpperLimits(Problem(AllAuto, Open(4), Red(ModuleShape.L4_Base, 1), Node(2)));
            Assert.Equal(16, limits[0], 6);
        }

        // An upper bound: no board the search finds goes past it
        [Fact]
        public void NoSearchedBoardGoesPastTheLimit()
        {
            var modules = new List<Module>();
            long uid = 1;
            foreach (var shape in new[] { ModuleShape.L3, ModuleShape.L4_Base, ModuleShape.Square4_High, ModuleShape.P5 })
                for (var i = 0; i < 3; i++) modules.Add(Red(shape, uid++, i == 0 ? ItemEffect.TopMount : i == 1 ? ItemEffect.SideMount : ItemEffect.None));
            for (var i = 0; i < 4; i++) modules.Add(TestModules.Make("Quality Module", ModuleShape.T4_High, ModuleColor.Yellow, uid++));
            for (var i = 0; i < 4; i++) modules.Add(Node(uid++));
            var problem = new SearchProblem(modules, Board.WithLocked(TestModules.Rules.LockedCells(1)), AllAuto, TestModules.Rules, "Furnace 1");
            var limits = StatBounds.UpperLimits(problem);
            var session = new SearchSession(problem, seed: 3, SearchTuning.Default);
            session.Step(4000);
            var t = session.BestStats.Totals;
            Assert.True(t.Performance <= limits[0], $"P {t.Performance} > {limits[0]}");
            Assert.True(t.Quality <= limits[1], $"Q {t.Quality} > {limits[1]}");
            Assert.True(t.Efficiency <= limits[2], $"E {t.Efficiency} > {limits[2]}");
        }

        /* Held only to a target, the score counts what the board holds plus any overshoot: two L3s meet 24 exactly and hold 24, where
         * the Square4_High would hold 36 and overshoot by 12, so the search leaves the strong module alone
         */
        [Fact]
        public void TheSearchMeetsATargetWithTheWeakestModules()
        {
            var modules = new[]
            {
                Red(ModuleShape.Square4_High, 1), Red(ModuleShape.L3, 2), Red(ModuleShape.L3, 3), Red(ModuleShape.L3, 4),
                Red(ModuleShape.L4_Base, 5), Red(ModuleShape.L4_Base, 6),
            };
            var problem = Problem(PerformanceTarget(24), Open(35), modules);
            var session = new SearchSession(problem, seed: 2, SearchTuning.Default);
            session.Step(3000);
            Assert.Equal(24, session.BestStats.Totals.Performance);
            Assert.DoesNotContain(Enumerable.Range(0, Board.CellCount), c => session.Best[c] == 0);
        }
    }
}
