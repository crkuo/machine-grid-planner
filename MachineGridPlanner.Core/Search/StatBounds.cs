using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Search
{
    /* Theoretical bounds, worked out without searching. A module's lower bound is its own stat; its upper bound adds every bonus it could
     * get: a fifth for Top Mount and Side Mount on their edge, and a tenth per Node touching it for a Receiver. Each Node gives a fifth of
     * the modules it could touch. The machine's upper limit fills the open cells with the best of these, counting cells but not shapes,
     * so no board goes past it (the game also rounds every bonus down)
     */
    public static class StatBounds
    {
        private const double MountShare = 0.20;
        private const double NodeShare = 0.20;
        private const double ReceiverShare = 0.10;
        private static readonly Dictionary<ModuleShape, int> Perimeters = new Dictionary<ModuleShape, int>();

        // The most each stat could reach on this machine, Performance, Quality, Efficiency
        public static double[] UpperLimits(SearchProblem problem)
        {
            var table = new ModuleTable(problem.Modules);
            var optional = Optional(problem).ToList();
            return Enumerable.Range(0, 3).Select(s => UpperLimit(problem, table, s, optional)).ToArray();
        }

        // The most a module could hold of stat s: its own value with every bonus it could get beside `nodes` Nodes
        public static double Upper(ModuleTable table, int module, int s, int nodes)
        {
            var own = table.Own(module, s);
            if (own <= 0) return own;
            var high = own;
            if (table.Top[module]) high += own * MountShare;
            if (table.Side[module]) high += own * MountShare;
            if (table.Receiver[module]) high += own * ReceiverShare * Math.Min(nodes, Perimeter(table.Shape[module]));
            return high;
        }

        // Modules the search may leave off the board: free, not required
        private static IEnumerable<int> Optional(SearchProblem problem) => problem.Free.Where(i => !problem.Required[i]);

        // Modules the board holds whatever happens: locked on it, or required
        private static IEnumerable<int> Mandatory(SearchProblem problem) =>
            Enumerable.Range(0, problem.Modules.Count).Where(i => problem.Fixed[i] || (problem.Required[i] && problem.Free.Contains(i)));

        /* The most stat s could reach with the mandatory modules and any of `optional`: for each number of Nodes placed (smallest first,
         * since they only take cells), the other modules fill the cells left by their upper bound per cell, the last one in part
         */
        private static double UpperLimit(SearchProblem problem, ModuleTable table, int s, IReadOnlyList<int> optional)
        {
            var open = 0;
            for (var c = 0; c < Board.CellCount; c++) if (problem.Start[c] != Board.Locked) open++;
            var mandatory = Mandatory(problem).ToList();
            var mandatoryCells = mandatory.Sum(i => table.Size[i]);
            var nodes = mandatory.Where(i => table.White[i]).Concat(optional.Where(i => table.White[i]).OrderBy(i => table.Size[i])).ToList();
            var fixedNodes = mandatory.Count(i => table.White[i]);
            var modules = optional.Where(i => !table.White[i]).ToList();

            var best = double.NegativeInfinity;
            var nodeCells = 0;
            for (var placed = fixedNodes; placed <= nodes.Count; placed++)
            {
                if (placed > fixedNodes) nodeCells += table.Size[nodes[placed - 1]];
                var cells = open - mandatoryCells - nodeCells;
                if (cells < 0 && placed > fixedNodes) break;
                cells = Math.Max(0, cells);

                var total = 0.0;
                var touched = new List<double>();
                foreach (var i in mandatory.Where(i => !table.White[i]))
                {
                    total += Upper(table, i, s, placed);
                    if (table.Own(i, s) > 0) touched.Add(table.Own(i, s));
                }
                foreach (var i in modules.Where(i => Upper(table, i, s, placed) > 0)
                             .OrderByDescending(i => Upper(table, i, s, placed) / table.Size[i]))
                {
                    if (cells <= 0) break;
                    var share = Math.Min(1.0, (double)cells / table.Size[i]);
                    total += Upper(table, i, s, placed) * share;
                    touched.Add(table.Own(i, s));
                    cells -= table.Size[i];
                }
                // Each Node gives a fifth of the most it could touch
                touched.Sort((a, b) => b.CompareTo(a));
                for (var k = 0; k < placed; k++)
                    total += NodeShare * touched.Take(Perimeter(table.Shape[nodes[k]])).Sum();
                best = Math.Max(best, total);
            }
            return best;
        }

        // How many cells touch the shape from outside: the most distinct neighbours it can have
        private static int Perimeter(ModuleShape shape)
        {
            lock (Perimeters)
            {
                if (Perimeters.TryGetValue(shape, out var known)) return known;
                var cells = ModuleShapes.Orientations(shape)[0].Cells;
                var own = new HashSet<(int, int)>(cells);
                var around = new HashSet<(int, int)>();
                foreach (var (x, y) in cells)
                    foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
                        if (!own.Contains((x + dx, y + dy))) around.Add((x + dx, y + dy));
                return Perimeters[shape] = around.Count;
            }
        }
    }
}
