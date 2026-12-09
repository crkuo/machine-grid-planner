using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Presentation;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Core.Tests.Support;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Presentation
{
    public class ResultPresenterTests
    {
        private static BoardStats StatsOf(double p, double q, double e) => new BoardStats(new Stats(p, q, e), 0, 0, 0, 0, 0, 0);

        // The website's formatStatValue: truncated, a plus sign when positive
        [Theory]
        [InlineData(12.9, "+12%")]
        [InlineData(-3.7, "-3%")]
        [InlineData(0, "0%")]
        [InlineData(0.5, "0%")]
        [InlineData(-0.5, "0%")]
        [InlineData(250, "+250%")]
        public void FormatsStatsLikeTheWebsite(double value, string text) => Assert.Equal(text, ResultPresenter.FormatStat(value));

        private const string Hydroponic = "Hydroponic System";

        // A Hydroponic System's stats in its own units: no modules against +50% / +51% / +25%, growing a 40-progress seed of 3
        [Fact]
        public void ShowsAHydroponicSystemInItsOwnUnits()
        {
            var seed = new SeedSnapshot("Nutrifruit Seed", requiredProgress: 40, baseHarvest: 3);
            var readout = ResultPresenter.Units(Hydroponic, StatsOf(0, 0, 0), StatsOf(50, 51, 25), seed);
            Assert.Equal(new[] { "growth", "harvest", "energy" }, readout.Rows.Select(r => r.Key));
            Assert.Equal(new double?[] { 8, 100, 8 }, readout.Rows.Select(r => r.Now));
            Assert.Equal(new double?[] { 10, 125, 6 }, readout.Rows.Select(r => r.After));
            Assert.Same(seed, readout.Seed);
            Assert.Equal((5, 4), (readout.Days!.Now, readout.Days.After));
            Assert.Equal((3, 4), (readout.Harvest!.Now, readout.Harvest.After));
        }

        [Fact]
        public void HasNoCycleWithoutASeed()
        {
            var readout = ResultPresenter.Units(Hydroponic, StatsOf(0, 0, 0), StatsOf(50, 51, 25), seed: null);
            Assert.Equal(3, readout.Rows.Count);
            Assert.Null(readout.Days);
            Assert.Null(readout.Harvest);
        }

        // A machine set back so far it makes no progress never finishes its seed
        [Fact]
        public void ACycleWithoutGrowthNeverEnds()
        {
            var readout = ResultPresenter.Units(Hydroponic, StatsOf(-400, 0, 0), StatsOf(0, 0, 0), new SeedSnapshot("Seed", 40, 1));
            Assert.Equal((null, 5), (readout.Days!.Now, readout.Days.After));
        }

        [Fact]
        public void ReadsOtherMachinesTooWithTheirFormats()
        {
            var readout = ResultPresenter.Units("Water Purifier", StatsOf(0, 0, 0), StatsOf(100, 0, 25), seed: null);
            var purify = readout.Rows[0];
            Assert.Equal(("purify", 53.7, 107.5, 1), (purify.Key, purify.Now!.Value, purify.After!.Value, purify.Decimals));
            Assert.Equal((4.0, 3.0), (readout.Rows[1].Now!.Value, readout.Rows[1].After!.Value));
            Assert.Null(readout.Seed);
            Assert.Empty(ResultPresenter.Units(null, StatsOf(0, 0, 0), StatsOf(0, 0, 0), null).Rows);
        }

        [Fact]
        public void ComparesTheThreeStatsInPriorityOrder()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Auto, StatMode.Target, StatMode.Off }, new double?[] { null, 20, null }, new[] { 2, 1, 3 });
            var rows = ResultPresenter.Comparison(StatsOf(10, 15.5, -4), StatsOf(30.2, 21, -9), settings);
            Assert.Equal(new[] { 1, 0, 2 }, rows.Select(r => r.Stat));
            var quality = rows[0];
            Assert.Equal("+15%", quality.CurrentText);
            Assert.Equal("+21%", quality.BestText);
            Assert.Equal(StatMode.Target, quality.Mode);
            Assert.Equal(20, quality.Target);
            Assert.Equal(new[] { "+10%", "+30%" }, new[] { rows[1].CurrentText, rows[1].BestText });
            Assert.Null(rows[1].Target);
            Assert.Equal(StatMode.Off, rows[2].Mode);
        }

        [Fact]
        public void ListsTargetsAndWhetherTheyAreMet()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Target, StatMode.Target, StatMode.Auto }, new double?[] { 50, 20, 99 }, new[] { 1, 1, 1 });
            var targets = ResultPresenter.Targets(StatsOf(40, 20, 0), settings);
            Assert.Equal(new[] { (0, 50.0, false), (1, 20.0, true) }, targets.Select(t => (t.Stat, t.Target, t.Met)));
        }

        // In reading order of each module's top-left cell, with its label, name, (x,y) and orientation
        [Fact]
        public void ListsPlacementsInReadingOrder()
        {
            var square = TestModules.Make("Efficiency Module", ModuleShape.Square4_Base, ModuleColor.Green, uid: 1);
            var line = TestModules.Make("Node (Medium)", ModuleShape.Node1x2, ModuleColor.White, uid: 2);
            var unused = TestModules.Make("Quality Module", ModuleShape.T4_Base, ModuleColor.Yellow, uid: 3);
            var candidates = new List<Candidate>
            {
                new Candidate(square, "#4", 1, 4, "Shelf", true, null),
                new Candidate(line, "M1", 2, null, "Base > Furnace 1", true, null),
                new Candidate(unused, "#5", 3, 5, "Shelf", true, null),
            };
            var board = Board.WithLocked(new int[0]);
            // The square at (3,2)-(4,3); the node standing upright at (5,0)-(5,1)
            foreach (var c in new[] { 17, 18, 24, 25 }) board[c] = 0;
            foreach (var c in new[] { 5, 12 }) board[c] = 1;
            var rows = ResultPresenter.Placements(board, candidates);
            Assert.Equal(new[] { "M1", "#4" }, rows.Select(r => r.Label));
            Assert.Equal((5, 0), (rows[0].X, rows[0].Y));
            Assert.Equal((3, 2), (rows[1].X, rows[1].Y));
            Assert.Equal("Node (Medium)", rows[0].Name);
            Assert.Equal("(5,0)", rows[0].Position);
            var upright = ModuleShapes.Orientations(ModuleShape.Node1x2)[rows[0].Orientation];
            Assert.Equal(new[] { 0, 0 }, upright.Xs);
            Assert.Equal(new[] { 0, 1 }, upright.Ys);
        }
    }
}
