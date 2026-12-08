using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Support
{
    public static class BoardChecks
    {
        // Every module on the board covers exactly the cells of one of its orientations, none of them locked, and is allowed there
        public static void AssertValid(Board board, SearchProblem problem)
        {
            var start = problem.Start;
            var cellsOf = new Dictionary<int, List<int>>();
            for (var c = 0; c < Board.CellCount; c++)
            {
                if (start[c] == Board.Locked) Assert.Equal(Board.Locked, board[c]);
                int m = board[c];
                if (m == Board.Locked) Assert.Equal(Board.Locked, start[c]);
                if (m < 0) continue;
                if (!cellsOf.TryGetValue(m, out var list)) cellsOf[m] = list = new List<int>();
                list.Add(c);
            }
            foreach (var pair in cellsOf)
            {
                var module = problem.Modules[pair.Key];
                var anchor = pair.Value[0];
                var matches = ModuleShapes.Orientations(module.Shape).Any(o =>
                    o.Count == pair.Value.Count && Enumerable.Range(0, o.Count).All(i =>
                        anchor % Board.Width + o.Xs[i] >= 0 && anchor % Board.Width + o.Xs[i] < Board.Width
                        && pair.Value[i] == anchor + o.Ys[i] * Board.Width + o.Xs[i]));
                Assert.True(matches, $"{module.DisplayName} (module {pair.Key}) covers cells {string.Join(",", pair.Value)}, not one of its shapes");
                var wasOnStart = Enumerable.Range(0, Board.CellCount).Any(c => start[c] == pair.Key);
                Assert.True(wasOnStart || problem.Rules.Fits(module, problem.MachineName) && !problem.Rules.IsSpecial(module),
                    $"{module.DisplayName} was put on a {problem.MachineName}");
            }
        }
    }
}
