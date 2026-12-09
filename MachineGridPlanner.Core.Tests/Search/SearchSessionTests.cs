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
    public class SearchSessionTests
    {
        private static ObjectiveSettings Settings(StatMode p, StatMode q, StatMode e, double? targetQ = null) =>
            new ObjectiveSettings(new[] { p, q, e }, new[] { null, targetQ, (double?)null }, new[] { 1, 1, 1 });

        private static List<Module> Many(int count, string name, ModuleShape shape, ModuleColor color) =>
            Enumerable.Range(0, count).Select(i => TestModules.Make(name, shape, color, uid: i + 1)).ToList();

        // A mixed inventory for a Furnace-like machine: Quality and Efficiency maximized
        private static SearchProblem Mixed(Board? start = null, List<Module>? extra = null)
        {
            var modules = new List<Module>();
            modules.AddRange(Many(4, "Quality Module", ModuleShape.T4_Base, ModuleColor.Yellow));
            modules.AddRange(Many(3, "Refinement Module", ModuleShape.C5, ModuleColor.Yellow));
            modules.AddRange(Many(3, "Efficiency Module", ModuleShape.Square4_Base, ModuleColor.Green));
            modules.AddRange(Many(2, "Eco Module", ModuleShape.P5, ModuleColor.Green));
            modules.AddRange(Many(4, "Node (Medium)", ModuleShape.Node1x2, ModuleColor.White));
            modules.AddRange(Many(2, "Performance Module", ModuleShape.L4_Base, ModuleColor.Red));
            if (extra != null) modules.AddRange(extra);
            return new SearchProblem(modules, start ?? Board.WithLocked(TestModules.Rules.LockedCells(1)),
                Settings(StatMode.Off, StatMode.Auto, StatMode.Auto), TestModules.Rules, "Furnace 1");
        }

        // A module the player requires goes on the board even when it adds nothing the machine is scored on
        [Fact]
        public void RequiredModulesEndUpOnTheBoard()
        {
            var basic = Mixed();
            var performance = basic.Modules.Count - 1;
            var withoutIt = new SearchSession(basic, seed: 5, SearchTuning.Default);
            withoutIt.Step(3000);
            Assert.DoesNotContain(Enumerable.Range(0, Board.CellCount), c => withoutIt.Best[c] == performance);

            var required = Enumerable.Range(0, basic.Modules.Count).Select(i => i == performance).ToArray();
            var problem = new SearchProblem(basic.Modules, basic.Start, basic.Settings, basic.Rules, basic.MachineName, required);
            var session = new SearchSession(problem, seed: 5, SearchTuning.Default);
            session.Step(3000);
            Assert.Contains(Enumerable.Range(0, Board.CellCount), c => session.Best[c] == performance);
            Assert.Contains(Enumerable.Range(0, Board.CellCount), c => session.BestForReport()[c] == performance);
        }

        [Fact]
        public void SameSeedSameResult()
        {
            var a = new SearchSession(Mixed(), seed: 7, SearchTuning.Default);
            var b = new SearchSession(Mixed(), seed: 7, SearchTuning.Default);
            a.Step(3000);
            b.Step(3000);
            Assert.True(a.Best.SameAs(b.Best));
            Assert.Equal(0, a.BestScore.CompareTo(b.BestScore));
        }

        [Fact]
        public void StoppingAndGoingOnChangesNothing()
        {
            var once = new SearchSession(Mixed(), seed: 11, SearchTuning.Default);
            once.Step(2000);
            var split = new SearchSession(Mixed(), seed: 11, SearchTuning.Default);
            split.Step(700);
            split.Step(1300);
            Assert.True(once.Best.SameAs(split.Best));
            Assert.Equal(once.Evaluated, split.Evaluated);
        }

        // Every board it reports is one the game would take: whole pieces in their own shapes, nothing on a locked cell, nothing twice
        [Fact]
        public void BoardsAreAlwaysValid()
        {
            var blast = TestModules.Make("Furnace Module (Blast)", ModuleShape.Line4, ModuleColor.Grey, uid: 900);
            var nutrifruit = TestModules.Make("Nutrifruit Hydroponic Module", ModuleShape.Line4, ModuleColor.Grey, uid: 901);
            var problem = Mixed(extra: new List<Module> { blast, nutrifruit });
            foreach (var tuning in SearchTuning.Presets)
            {
                var session = new SearchSession(problem, seed: 3, tuning);
                for (var round = 0; round < 20; round++)
                {
                    session.Step(100);
                    BoardChecks.AssertValid(session.Best, problem);
                    BoardChecks.AssertValid(session.Current, problem);
                }
                Assert.DoesNotContain(Enumerable.Range(0, Board.CellCount), c => session.Best[c] == problem.Modules.Count - 1);
            }
        }

        // Four 2x2 modules fill the Evaporator's 4x4 bay exactly
        [Fact]
        public void FillsABayThatCanBeFilled()
        {
            var modules = Many(4, "Quality Module", ModuleShape.Square4_Base, ModuleColor.Yellow);
            modules.AddRange(Many(3, "Quality Module", ModuleShape.L3, ModuleColor.Yellow));
            var problem = new SearchProblem(modules, Board.WithLocked(TestModules.Rules.LockedCells(0)),
                Settings(StatMode.Off, StatMode.Auto, StatMode.Off), TestModules.Rules, "Evaporator 1");
            var session = new SearchSession(problem, seed: 5, SearchTuning.Default);
            session.Step(3000);
            Assert.Equal(32, session.BestStats.Totals.Quality);
        }

        // Held only to a target, it meets it with the fewest and least valuable modules, without overshooting
        [Fact]
        public void MeetsATargetWithTheLeast()
        {
            var modules = Many(5, "Quality Module", ModuleShape.L3, ModuleColor.Yellow);
            modules.AddRange(Many(3, "Quality Module", ModuleShape.Square4_Base, ModuleColor.Yellow));
            modules.AddRange(Many(2, "Refinement Module", ModuleShape.C5, ModuleColor.Yellow));
            var problem = new SearchProblem(modules, Board.WithLocked(TestModules.Rules.LockedCells(3)),
                Settings(StatMode.Off, StatMode.Target, StatMode.Off, targetQ: 16), TestModules.Rules, "AgeWell 1");
            var session = new SearchSession(problem, seed: 9, SearchTuning.Default);
            session.Step(4000);
            Assert.Equal(16, session.BestStats.Totals.Quality);
            Assert.Equal(2, session.BestStats.PlacedPieces);
        }

        // A module stuck in the machine never moves (the game will not let it)
        [Fact]
        public void StuckModulesStayPut()
        {
            var stuck = TestModules.Make("Glitched Module", ModuleShape.Square4_Base, ModuleColor.Grey, uid: 950, stuck: true);
            var start = Board.WithLocked(TestModules.Rules.LockedCells(1));
            // The stuck module is the last one of the list Mixed builds; a 2x2 at (1,0) to (2,1)
            var index = (short)(Mixed().Modules.Count);
            var startCells = new[] { 1, 2, 8, 9 };
            foreach (var c in startCells) start[c] = index;
            var problem = Mixed(start, new List<Module> { stuck });
            var session = new SearchSession(problem, seed: 13, SearchTuning.Default);
            for (var round = 0; round < 10; round++)
            {
                session.Step(200);
                foreach (var c in startCells)
                {
                    Assert.Equal(index, session.Best[c]);
                    Assert.Equal(index, session.Current[c]);
                }
            }
        }

        // A module the player locks stays on the board even when the search would rather take it off
        [Fact]
        public void LockedModulesNeverLeave()
        {
            // A capped Neural Core costs 100 Efficiency for 50 Quality (Performance is Off here): the search takes it off unless it is locked
            var core = TestModules.Make("Neural Core Module (Capped)", ModuleShape.Square4_Base, ModuleColor.Purple, uid: 960);
            Assert.False(core.IsLocked);
            var index = (short)Mixed().Modules.Count;
            Board Start()
            {
                var start = Board.WithLocked(TestModules.Rules.LockedCells(1));
                foreach (var c in new[] { 1, 2, 8, 9 }) start[c] = index;
                return start;
            }
            bool OnBest(SearchSession s) => Enumerable.Range(0, Board.CellCount).Any(c => s.Best[c] == index);

            var free = new SearchSession(Mixed(Start(), new List<Module> { core }), seed: 13, SearchTuning.Default);
            free.Step(3000);
            Assert.False(OnBest(free));

            var locked = new SearchSession(Mixed(Start(), new List<Module> { core.Locked() }), seed: 13, SearchTuning.Default);
            for (var round = 0; round < 15; round++)
            {
                locked.Step(200);
                Assert.True(OnBest(locked));
            }
        }
    }
}
