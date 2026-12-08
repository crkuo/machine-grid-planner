using System;
using System.Collections.Generic;

namespace MachineGridPlanner.Core.Boards
{
    /* A machine's module bay on the 7x5 grid, row-major (index = y * 7 + x): each cell holds the index of the module on it in the
     * candidate list, Empty or Locked (the website's typedCore.ts encoding). Mutable, since the search rewrites boards constantly
     */
    public sealed class Board
    {
        public const int Width = 7;
        public const int Height = 5;
        public const int CellCount = Width * Height;
        public const short Empty = -1;
        public const short Locked = -2;

        private readonly short[] cells;

        public Board(IReadOnlyList<short> cells)
        {
            if (cells.Count != CellCount) throw new ArgumentException($"A board has {CellCount} cells, got {cells.Count}", nameof(cells));
            this.cells = new short[CellCount];
            for (var i = 0; i < CellCount; i++) this.cells[i] = cells[i];
        }

        // An empty bay with these cells locked
        public static Board WithLocked(IReadOnlyList<int> lockedCells)
        {
            var cells = new short[CellCount];
            for (var i = 0; i < CellCount; i++) cells[i] = Empty;
            foreach (var c in lockedCells) cells[c] = Locked;
            return new Board(cells);
        }

        public short this[int index]
        {
            get => cells[index];
            set => cells[index] = value;
        }

        public Board Clone() => new Board(cells);

        public void CopyFrom(Board other) => Array.Copy(other.cells, cells, CellCount);

        public bool SameAs(Board other)
        {
            for (var i = 0; i < CellCount; i++)
                if (cells[i] != other.cells[i]) return false;
            return true;
        }
    }
}
