using System;
using System.Collections.Generic;
using System.Linq;
using ModuleOptimizer.Core.Modules;
using ModuleOptimizer.Core.Shapes;
using ModuleOptimizer.Core.Boards;
using ModuleOptimizer.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModuleOptimizer.Core.Tests.Boards
{
    public class BoardStatsCalculatorTests
    {
        // Totals, every piece's stats and every count match what the website computed for the same board
        [Fact]
        public void MatchesGoldenBoards()
        {
            var failures = new List<string>();
            var boards = (JArray)Golden.Load("board-stats.json")["boards"]!;
            foreach (var (b, n) in boards.Select((b, n) => (b, n)))
            {
                var modules = ((JArray)b["pieces"]!).Select(p => PieceToModule((JObject)p)).ToList();
                var board = new Board(b["cells"]!.Select(c => (short)(int)c).ToArray());
                var pieceStats = new Core.Modules.Stats[modules.Count];
                var result = new BoardStatsCalculator(modules).Calculate(board, pieceStats);

                var e = b["expected"]!;
                var diffs = new List<string>();
                void Check(string field, double want, double got)
                {
                    if (want != got) diffs.Add($"{field} {got} (want {want})");
                }
                Check("P", (double)e["totals"]!["Performance"]!, result.Totals.Performance);
                Check("Q", (double)e["totals"]!["Quality"]!, result.Totals.Quality);
                Check("E", (double)e["totals"]!["Efficiency"]!, result.Totals.Efficiency);
                Check("nodeSides", (int)e["coveredNodeSides"]!, result.CoveredNodeSides);
                Check("negativeContacts", (int)e["negativeContactCount"]!, result.NegativeContactCount);
                Check("pieces", (int)e["placedPiecesCount"]!, result.PlacedPieces);
                Check("alarms", (int)e["placedAlarmsCount"]!, result.PlacedAlarms);
                Check("junk", (int)e["placedJunkCount"]!, result.PlacedJunk);
                Check("blast", (int)e["placedBlastCount"]!, result.PlacedBlast);
                var expectedPieces = (JArray)e["pieceStats"]!;
                for (var i = 0; i < expectedPieces.Count; i++)
                {
                    Check($"piece{i}.P", (double)expectedPieces[i]["Performance"]!, pieceStats[i].Performance);
                    Check($"piece{i}.Q", (double)expectedPieces[i]["Quality"]!, pieceStats[i].Quality);
                    Check($"piece{i}.E", (double)expectedPieces[i]["Efficiency"]!, pieceStats[i].Efficiency);
                }
                if (diffs.Count > 0) failures.Add($"board {n} (tier {b["tier"]}): {string.Join(", ", diffs)}");
            }
            Assert.True(failures.Count == 0, $"{failures.Count} of {boards.Count} boards differ:\n" + string.Join("\n", failures.Take(15)));
        }

        // The search calls Calculate constantly, so after the calculator is built a call allocates nothing
        [Fact]
        public void CalculateAllocatesNothing()
        {
            var b = (JObject)((JArray)Golden.Load("board-stats.json")["boards"]!).First(x => x["expected"]!["coveredNodeSides"]!.Value<int>() > 0
                && x["pieces"]!.Any(p => p["effects"]!.Any(e => (string)e! == "Negative Feedback")));
            var modules = ((JArray)b["pieces"]!).Select(p => PieceToModule((JObject)p)).ToList();
            var board = new Board(b["cells"]!.Select(c => (short)(int)c).ToArray());
            var calculator = new BoardStatsCalculator(modules);
            var pieceStats = new Core.Modules.Stats[modules.Count];
            calculator.Calculate(board, pieceStats);

            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 1000; i++) calculator.Calculate(board, pieceStats);
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        // A piece as the fixture lists it (the website's InventoryItem fields); a stuck one carries the stats the game saved on it
        private static Module PieceToModule(JObject p)
        {
            var shape = (ModuleShape)Enum.Parse(typeof(ModuleShape), (string)p["shape"]!);
            var color = (ModuleColor)Enum.Parse(typeof(ModuleColor), (string)p["color"]!);
            var name = (string)p["displayName"]!;
            var effects = p["effects"]!.Select(e => EffectNamed((string)e!)).ToArray();
            var values = p["effectValues"]!.Select(v => (int)v).ToArray();
            var stuck = p["isStuck"] != null && (bool)p["isStuck"]!;
            var baseStats = stuck
                ? new Core.Modules.Stats((double)p["baseStats"]!["Performance"]!, (double)p["baseStats"]!["Quality"]!, (double)p["baseStats"]!["Efficiency"]!)
                : BaseStats.Of(shape, color, name, TestModules.Rules);
            return new Module(null, shape, color, name, effects, values, isLocked: stuck, isStuck: stuck, baseStats: baseStats);
        }

        private static ItemEffect EffectNamed(string name) =>
            Enum.GetValues(typeof(ItemEffect)).Cast<ItemEffect>().Single(e => ItemEffects.Name(e) == name);
    }
}
