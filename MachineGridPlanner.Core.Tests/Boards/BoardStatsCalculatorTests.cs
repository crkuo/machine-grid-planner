using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Boards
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
                var modules = ((JArray)b["pieces"]!).Select(p => TestModules.FromWebsiteItem((JObject)p)).ToList();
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
            var modules = ((JArray)b["pieces"]!).Select(p => TestModules.FromWebsiteItem((JObject)p)).ToList();
            var board = new Board(b["cells"]!.Select(c => (short)(int)c).ToArray());
            var calculator = new BoardStatsCalculator(modules);
            var pieceStats = new Core.Modules.Stats[modules.Count];
            calculator.Calculate(board, pieceStats);

            // The runtime recompiling hot code (tiered JIT) now and then allocates a little on this thread; the calculation itself never
            // does, so some round of a thousand must come out at zero
            var rounds = Enumerable.Range(0, 5).Select(_ =>
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 1000; i++) calculator.Calculate(board, pieceStats);
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }).ToList();
            Assert.True(rounds.Min() == 0, $"bytes allocated per round: {string.Join(", ", rounds)}");
        }
    }
}
