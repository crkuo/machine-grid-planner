using System;
using System.Collections.Generic;
using System.Linq;

namespace ModuleOptimizer.Core.Shapes
{
    // One way to lay a shape on the grid: its cells relative to the first one, the anchor (0, 0), in row-major order
    public sealed class Orientation
    {
        public Orientation(IReadOnlyList<(int Dx, int Dy)> cells) => Cells = cells;

        public IReadOnlyList<(int Dx, int Dy)> Cells { get; }
    }

    /* Every distinct orientation of every shape, in the website's order (utils.ts generateAllOffsets): for each of four quarter turns,
     * the shape as it is and then mirrored, a repeat of an earlier one skipped. The order matters: a layout names a piece's
     * orientation by its index here, as the website does
     */
    public static class ModuleShapes
    {
        // Each shape's cells as a grid of rows (constants.ts SHAPE_DEFINITIONS)
        private static readonly Dictionary<ModuleShape, int[][]> Definitions = new Dictionary<ModuleShape, int[][]>
        {
            [ModuleShape.Node1x2] = new[] { new[] { 1 }, new[] { 1 } },
            [ModuleShape.L3] = new[] { new[] { 1, 0 }, new[] { 1, 1 } },
            [ModuleShape.L4_Base] = new[] { new[] { 1, 0 }, new[] { 1, 0 }, new[] { 1, 1 } },
            [ModuleShape.T4_Base] = new[] { new[] { 1, 1, 1 }, new[] { 0, 1, 0 } },
            [ModuleShape.Square4_Base] = new[] { new[] { 1, 1 }, new[] { 1, 1 } },
            [ModuleShape.L4_High] = new[] { new[] { 1, 0 }, new[] { 1, 0 }, new[] { 1, 1 } },
            [ModuleShape.T4_High] = new[] { new[] { 1, 1, 1 }, new[] { 0, 1, 0 } },
            [ModuleShape.Square4_High] = new[] { new[] { 1, 1 }, new[] { 1, 1 } },
            [ModuleShape.P5] = new[] { new[] { 1, 1 }, new[] { 1, 1 }, new[] { 1, 0 } },
            [ModuleShape.C5] = new[] { new[] { 1, 1 }, new[] { 1, 0 }, new[] { 1, 1 } },
            [ModuleShape.Line4] = new[] { new[] { 1, 1, 1, 1 } },
            [ModuleShape.Line2] = new[] { new[] { 1, 1 } },
        };

        private static readonly Dictionary<ModuleShape, IReadOnlyList<Orientation>> All =
            Definitions.ToDictionary(d => d.Key, d => AllOrientations(d.Value));

        public static IReadOnlyList<Orientation> Orientations(ModuleShape shape) =>
            All.TryGetValue(shape, out var orientations) ? orientations : throw new ArgumentOutOfRangeException(nameof(shape), shape, "Unknown shape");

        private static IReadOnlyList<Orientation> AllOrientations(int[][] grid)
        {
            var result = new List<Orientation>();
            void AddIfNew(int[][] g)
            {
                var cells = AnchoredCells(g);
                if (!result.Any(o => o.Cells.SequenceEqual(cells))) result.Add(new Orientation(cells));
            }

            var current = grid;
            for (var turn = 0; turn < 4; turn++)
            {
                AddIfNew(current);
                AddIfNew(Mirror(current));
                current = RotateClockwise(current);
            }
            return result;
        }

        // The filled cells relative to the leftmost cell of the top row, sorted by row then column (utils.ts matrixToOffsets)
        private static (int Dx, int Dy)[] AnchoredCells(int[][] grid)
        {
            var cells = new List<(int X, int Y)>();
            for (var y = 0; y < grid.Length; y++)
                for (var x = 0; x < grid[y].Length; x++)
                    if (grid[y][x] != 0) cells.Add((x, y));

            var minY = cells.Min(c => c.Y);
            var minX = cells.Where(c => c.Y == minY).Min(c => c.X);
            return cells.Select(c => (c.X - minX, c.Y - minY)).OrderBy(c => c.Item2).ThenBy(c => c.Item1).ToArray();
        }

        // Row r of the result is column r of the grid read from the bottom up (utils.ts rotateMatrix)
        private static int[][] RotateClockwise(int[][] grid) =>
            Enumerable.Range(0, grid[0].Length).Select(col => grid.Select(row => row[col]).Reverse().ToArray()).ToArray();

        private static int[][] Mirror(int[][] grid) => grid.Select(row => row.Reverse().ToArray()).ToArray();
    }
}
