using System;
using System.Collections.Generic;
using System.Linq;

namespace MachineGridPlanner.Core.Shapes
{
    // One way to lay a shape on the grid: its cells relative to the first one, the anchor (0, 0), in row-major order
    public sealed class Orientation
    {
        public Orientation(IReadOnlyList<(int Dx, int Dy)> cells)
        {
            Cells = cells;
            Count = cells.Count;
            Xs = cells.Select(c => c.Dx).ToArray();
            Ys = cells.Select(c => c.Dy).ToArray();
            MinX = Xs.Min();
            MaxX = Xs.Max();
            MinY = Ys.Min();
            MaxY = Ys.Max();
        }

        public IReadOnlyList<(int Dx, int Dy)> Cells { get; }

        // The same cells as flat arrays, and their extent, for the search's placement loops
        public int Count { get; }
        public int[] Xs { get; }
        public int[] Ys { get; }
        public int MinX { get; }
        public int MaxX { get; }
        public int MinY { get; }
        public int MaxY { get; }

        // Whether the shape fits on the 7x5 grid with its anchor at (x, y)
        public bool InBounds(int x, int y) => x + MinX >= 0 && x + MaxX <= 6 && y + MinY >= 0 && y + MaxY <= 4;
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

        // The order the website lists the shapes in (SHAPE_DEFINITIONS): a cell pattern two shapes share goes to the first
        private static readonly ModuleShape[] DefinitionOrder =
        {
            ModuleShape.Node1x2, ModuleShape.L3, ModuleShape.L4_Base, ModuleShape.T4_Base, ModuleShape.Square4_Base, ModuleShape.L4_High,
            ModuleShape.T4_High, ModuleShape.Square4_High, ModuleShape.P5, ModuleShape.C5, ModuleShape.Line4, ModuleShape.Line2,
        };

        public static IReadOnlyList<Orientation> Orientations(ModuleShape shape) =>
            All.TryGetValue(shape, out var orientations) ? orientations : throw new ArgumentOutOfRangeException(nameof(shape), shape, "Unknown shape");

        /* The shape whose orientation has these cells, wherever they sit (SaveFileImporter.tsx getShapeFromData). The _Base and _High
         * shapes share their cells, so `highTier` (from the module's name) picks between them; null when no shape has these cells
         */
        /* Which of the shape's orientations covers `cells` (board cell indices, 7 a row, in reading order) when anchored on the first of
         * them; -1 when none does
         */
        public static int OrientationIndexOf(ModuleShape shape, IReadOnlyList<int> cells)
        {
            if (cells.Count == 0) return -1;
            var anchor = cells[0];
            var orientations = Orientations(shape);
            for (var k = 0; k < orientations.Count; k++)
            {
                var o = orientations[k];
                if (o.Count != cells.Count || !o.InBounds(anchor % 7, anchor / 7)) continue;
                var matches = true;
                for (var i = 0; i < o.Count && matches; i++) matches = cells[i] == anchor + o.Ys[i] * 7 + o.Xs[i];
                if (matches) return k;
            }
            return -1;
        }

        public static ModuleShape? ShapeOf(IReadOnlyCollection<(int X, int Y)> cells, bool highTier)
        {
            var wanted = Normalized(cells);
            foreach (var shape in DefinitionOrder)
            {
                if (!All[shape].Any(o => Normalized(o.Cells).SequenceEqual(wanted))) continue;
                var name = shape.ToString();
                if (name.Contains("Base") && highTier) continue;
                if (name.Contains("High") && !highTier) continue;
                return shape;
            }
            return null;
        }

        // Moved so the smallest x and y are 0, sorted by row then column
        private static (int X, int Y)[] Normalized(IEnumerable<(int X, int Y)> cells)
        {
            var list = cells.ToList();
            var minX = list.Min(c => c.X);
            var minY = list.Min(c => c.Y);
            return list.Select(c => (c.X - minX, c.Y - minY)).OrderBy(c => c.Item2).ThenBy(c => c.Item1).ToArray();
        }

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
