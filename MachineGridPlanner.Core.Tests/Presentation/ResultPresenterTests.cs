using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Presentation;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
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

        // A Hydroponic System's stats in its own units: no modules against +50% / +51% / +25%
        [Fact]
        public void ShowsAHydroponicSystemInItsOwnUnits()
        {
            var rows = ResultPresenter.Units(Hydroponic, StatsOf(0, 0, 0), StatsOf(50, 51, 25));
            Assert.Equal(new[] { "growth", "harvest", "energy" }, rows.Select(r => r.Key));
            Assert.Equal(new double[] { 8, 100, 8 }, rows.Select(r => r.Now));
            Assert.Equal(new double[] { 10, 125, 6 }, rows.Select(r => r.After));
        }

        [Fact]
        public void ReadsOtherMachinesTooWithTheirFormats()
        {
            var rows = ResultPresenter.Units("Water Purifier", StatsOf(0, 0, 0), StatsOf(100, 0, 25));
            Assert.Equal(("purify", 53.7, 107.5, 1), (rows[0].Key, rows[0].Now, rows[0].After, rows[0].Decimals));
            Assert.Equal((4.0, 3.0), (rows[1].Now, rows[1].After));
            Assert.Empty(ResultPresenter.Units(null, StatsOf(0, 0, 0), StatsOf(0, 0, 0)));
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

        // A stat on Target says whether the board shown meets it; other stats have no verdict
        [Fact]
        public void SaysWhetherEachTargetIsMet()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Target, StatMode.Target, StatMode.Auto }, new double?[] { 50, 20, 99 }, new[] { 1, 1, 1 });
            var rows = ResultPresenter.Comparison(StatsOf(0, 0, 0), StatsOf(40, 20, 0), settings);
            Assert.Equal(new bool?[] { false, true, null }, rows.Select(r => r.Met));
        }

        // With the unit switch on, a stat whose reading comes from it alone is shown in that reading: now, best and the target
        [Fact]
        public void ShowsEachStatInItsReadingWhenAsked()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Target, StatMode.Auto, StatMode.Off }, new double?[] { 200, null, null }, new[] { 1, 2, 3 });
            var rows = ResultPresenter.Comparison(StatsOf(100, 20, -342), StatsOf(200, 30, 0), settings, "DNA Manipulator", inUnits: true);
            Assert.Equal(new[] { "work", "success", "energy" }, rows.Select(r => r.Unit!.Key));
            Assert.Equal(new double[] { 15, 10, 53 }, rows.Select(r => r.CurrentUnit));
            Assert.Equal(new double[] { 20, 15, 12 }, rows.Select(r => r.BestUnit));
            Assert.Equal(new double?[] { 20, null, null }, rows.Select(r => r.TargetUnit));
            Assert.True(rows[2].Unit!.LowerIsBetter);
        }

        // A target typed in units shows as typed, not as what its percent comes to
        [Fact]
        public void ATargetTypedInUnitsShowsAsTyped()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Target, StatMode.Auto, StatMode.Auto }, new double?[] { 200, null, null }, new[] { 1, 1, 1 },
                new double?[] { 19.5, null, null });
            var row = ResultPresenter.Comparison(StatsOf(0, 0, 0), StatsOf(0, 0, 0), settings, "DNA Manipulator", inUnits: true).First(r => r.Stat == 0);
            Assert.Equal(19.5, row.TargetUnit);
        }

        // Off, or a stat with no reading of its own (Mirage appeal comes from two stats), stays in percent
        [Fact]
        public void StaysInPercentWithoutAReadingOfItsOwn()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Auto, StatMode.Auto, StatMode.Auto }, new double?[] { null, null, null }, new[] { 1, 1, 1 });
            var mirage = ResultPresenter.Comparison(StatsOf(0, 0, 0), StatsOf(0, 0, 0), settings, "Mirage Projector", inUnits: true);
            Assert.Equal(new[] { false, false, true }, mirage.Select(r => r.Unit != null));
            Assert.All(ResultPresenter.Comparison(StatsOf(0, 0, 0), StatsOf(0, 0, 0), settings, "DNA Manipulator"), r => Assert.Null(r.Unit));
        }

        // The readings no single stat row can show: those worked out from two stats
        [Fact]
        public void ListsTheReadingsOfTwoStatsApart()
        {
            Assert.Equal(new[] { "appeal" }, ResultPresenter.SharedUnits("Mirage Projector", StatsOf(0, 0, 0), StatsOf(40, 60, 0)).Select(r => r.Key));
            Assert.Equal(new[] { "energy" }, ResultPresenter.SharedUnits("AgeWell", StatsOf(0, 0, 0), StatsOf(0, 0, 0)).Select(r => r.Key));
            Assert.Empty(ResultPresenter.SharedUnits("DNA Manipulator", StatsOf(0, 0, 0), StatsOf(0, 0, 0)));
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
