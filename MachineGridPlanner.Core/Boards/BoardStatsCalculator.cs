using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Modules;

namespace MachineGridPlanner.Core.Boards
{
    /* Adds up a board the way the website does (useOptimizer.ts calculateBoardStats), checked against golden/board-stats.json.
     * Built once per candidate list with each module's own stats worked out up front; Calculate then allocates nothing, since the
     * search calls it constantly. Holds working buffers, so each search thread needs its own
     */
    public sealed class BoardStatsCalculator
    {
        private static readonly int[] NeighborDx = { 1, -1, 0, 0 };
        private static readonly int[] NeighborDy = { 0, 0, 1, -1 };

        private readonly Piece[] pieces;

        // Per call, indexed by module: where it sits and what touches it
        private readonly bool[] placed;
        private readonly int[] minX;
        private readonly int[] minY;
        private readonly int[] adjacentNodes;
        private readonly int[] order;
        private readonly int[] seenStamp;
        private readonly int[] nodeNeighborStart;
        private readonly int[] nodeNeighborCount;
        private readonly int[] nodeNeighbors;
        private int stamp;

        public BoardStatsCalculator(IReadOnlyList<Module> modules)
        {
            pieces = modules.Select(m => new Piece(m)).ToArray();
            var n = pieces.Length;
            placed = new bool[n];
            minX = new int[n];
            minY = new int[n];
            adjacentNodes = new int[n];
            order = new int[n];
            seenStamp = new int[n];
            nodeNeighborStart = new int[n];
            nodeNeighborCount = new int[n];
            // A node has at most 2 cells, so at most 6 distinct neighbours
            nodeNeighbors = new int[Math.Max(1, n) * 6];
        }

        // Each module's own stats after its effects
        public Stats InternalOf(int module) => pieces[module].Internal;

        /* The board's totals and counts. When `pieceStats` is given (one slot per module), each placed module's final stats go in its
         * slot; slots of modules not on the board are left as they are
         */
        public BoardStats Calculate(Board board, Stats[]? pieceStats = null)
        {
            var placedCount = Collect(board);
            var nodeSides = 0;
            var negativeContacts = 0;
            CountNodeContacts(board, placedCount, ref nodeSides, ref negativeContacts);

            double totalP = 0, totalQ = 0, totalE = 0;
            int alarms = 0, junk = 0, blast = 0;
            for (var k = 0; k < placedCount; k++)
            {
                var m = order[k];
                var piece = pieces[m];
                if (piece.IsAlarm) alarms++;
                if (piece.IsJunk) junk++;
                if (piece.IsBlast) blast++;

                var final = piece.IsNode ? NodeStats(m) : ModuleStats(board, m);
                if (pieceStats != null) pieceStats[m] = final;
                totalP += final.Performance;
                totalQ += final.Quality;
                totalE += final.Efficiency;
            }
            return new BoardStats(new Stats(totalP, totalQ, totalE), nodeSides, negativeContacts, placedCount, alarms, junk, blast);
        }

        // Which modules are on the board, in the order their first cell comes, with each one's top-left corner
        private int Collect(Board board)
        {
            Array.Clear(placed, 0, placed.Length);
            var count = 0;
            for (var i = 0; i < Board.CellCount; i++)
            {
                int m = board[i];
                if (m < 0) continue;
                var x = i % Board.Width;
                var y = i / Board.Width;
                if (!placed[m])
                {
                    placed[m] = true;
                    order[count++] = m;
                    minX[m] = x;
                    minY[m] = y;
                    adjacentNodes[m] = 0;
                    nodeNeighborCount[m] = 0;
                }
                else
                {
                    if (x < minX[m]) minX[m] = x;
                    if (y < minY[m]) minY[m] = y;
                }
            }
            return count;
        }

        /* Every node's distinct neighbouring modules (nodes do not count), each neighbour told how many nodes touch it, and per node
         * cell side touching a module: one covered side, and a negative contact when that module only takes stats away
         */
        private void CountNodeContacts(Board board, int placedCount, ref int nodeSides, ref int negativeContacts)
        {
            var used = 0;
            for (var k = 0; k < placedCount; k++)
            {
                var node = order[k];
                if (!pieces[node].IsNode) continue;
                nodeNeighborStart[node] = used;
                var mark = ++stamp;
                for (var i = 0; i < Board.CellCount; i++)
                {
                    if (board[i] != node) continue;
                    for (var d = 0; d < 4; d++)
                    {
                        var adj = NeighborAt(board, i, d);
                        if (adj < 0 || pieces[adj].IsNode) continue;
                        if (seenStamp[adj] != mark)
                        {
                            seenStamp[adj] = mark;
                            nodeNeighbors[used++] = adj;
                            nodeNeighborCount[node]++;
                            adjacentNodes[adj]++;
                        }
                        nodeSides++;
                        if (pieces[adj].OnlyNegative) negativeContacts++;
                    }
                }
            }
        }

        // A node gives a fifth of what its neighbours have, rounded once over the sum
        private Stats NodeStats(int node)
        {
            double p = 0, q = 0, e = 0;
            var start = nodeNeighborStart[node];
            for (var j = 0; j < nodeNeighborCount[node]; j++)
            {
                var own = pieces[nodeNeighbors[start + j]].Internal;
                p += own.Performance;
                q += own.Quality;
                e += own.Efficiency;
            }
            return new Stats(ItemStats.RoundStat(p * 0.20), ItemStats.RoundStat(q * 0.20), ItemStats.RoundStat(e * 0.20));
        }

        // A module's own stats with its position bonuses (Side Mount, Top Mount, Receiver) and what Negative Feedback takes in
        private Stats ModuleStats(Board board, int m)
        {
            var piece = pieces[m];
            var p = piece.Internal.Performance;
            var q = piece.Internal.Quality;
            var e = piece.Internal.Efficiency;

            double bonusP = 0, bonusQ = 0, bonusE = 0;
            if (minX[m] == 0 && piece.HasSideMount) AddShare(p, q, e, 0.20, ref bonusP, ref bonusQ, ref bonusE);
            if (minY[m] == 0 && piece.HasTopMount) AddShare(p, q, e, 0.20, ref bonusP, ref bonusQ, ref bonusE);
            if (piece.HasReceiver)
            {
                bonusP += ItemStats.RoundStat(p * 0.10 * adjacentNodes[m]);
                bonusQ += ItemStats.RoundStat(q * 0.10 * adjacentNodes[m]);
                bonusE += ItemStats.RoundStat(e * 0.10 * adjacentNodes[m]);
            }
            p += bonusP;
            q += bonusQ;
            e += bonusE;

            if (piece.NegativeFeedbackSlots > 0) AbsorbNegatives(board, m, ref p, ref q, ref e);
            return new Stats(ItemStats.RoundStat(p), ItemStats.RoundStat(q), ItemStats.RoundStat(e));
        }

        private static void AddShare(double p, double q, double e, double share, ref double bonusP, ref double bonusQ, ref double bonusE)
        {
            bonusP += ItemStats.RoundStat(p * share);
            bonusQ += ItemStats.RoundStat(q * share);
            bonusE += ItemStats.RoundStat(e * share);
        }

        /* Negative Feedback takes a quarter of its distinct neighbours' negative stats, truncated per slot, once per slot that has it
         * (the game's ModuleEffectHelper)
         */
        private void AbsorbNegatives(Board board, int m, ref double p, ref double q, ref double e)
        {
            double negP = 0, negQ = 0, negE = 0;
            var mark = ++stamp;
            for (var i = 0; i < Board.CellCount; i++)
            {
                if (board[i] != m) continue;
                for (var d = 0; d < 4; d++)
                {
                    var adj = NeighborAt(board, i, d);
                    if (adj < 0 || adj == m || pieces[adj].IsNode || seenStamp[adj] == mark) continue;
                    seenStamp[adj] = mark;
                    var own = pieces[adj].Internal;
                    if (own.Performance < 0) negP += own.Performance;
                    if (own.Quality < 0) negQ += own.Quality;
                    if (own.Efficiency < 0) negE += own.Efficiency;
                }
            }
            var slots = pieces[m].NegativeFeedbackSlots;
            p += slots * Math.Truncate(negP / 4);
            q += slots * Math.Truncate(negQ / 4);
            e += slots * Math.Truncate(negE / 4);
        }

        // The module on the cell next to `cell` in direction d, or -1 for an edge, an empty cell or a locked one
        private static int NeighborAt(Board board, int cell, int d)
        {
            var nx = cell % Board.Width + NeighborDx[d];
            var ny = cell / Board.Width + NeighborDy[d];
            if (nx < 0 || nx >= Board.Width || ny < 0 || ny >= Board.Height) return -1;
            return board[ny * Board.Width + nx];
        }

        // What never changes about a module while it moves around the board
        private sealed class Piece
        {
            public Piece(Module module)
            {
                Internal = ItemStats.Internal(module);
                IsNode = module.Color == ModuleColor.White;
                HasSideMount = module.Effects.Contains(ItemEffect.SideMount);
                HasTopMount = module.Effects.Contains(ItemEffect.TopMount);
                HasReceiver = module.Effects.Contains(ItemEffect.Receiver);
                NegativeFeedbackSlots = module.Effects.Count(e => e == ItemEffect.NegativeFeedback);
                var p = ItemStats.RoundStat(Internal.Performance);
                var q = ItemStats.RoundStat(Internal.Quality);
                var e = ItemStats.RoundStat(Internal.Efficiency);
                OnlyNegative = p <= 0 && q <= 0 && e <= 0 && (p < 0 || q < 0 || e < 0);
                IsAlarm = module.DisplayName.Contains("Alarm Transmitter");
                IsJunk = module.DisplayName.Contains("Junk Processing");
                IsBlast = module.DisplayName.Contains("(Blast)");
            }

            public Stats Internal { get; }
            public bool IsNode { get; }
            public bool HasSideMount { get; }
            public bool HasTopMount { get; }
            public bool HasReceiver { get; }
            public int NegativeFeedbackSlots { get; }
            public bool OnlyNegative { get; }
            public bool IsAlarm { get; }
            public bool IsJunk { get; }
            public bool IsBlast { get; }
        }
    }
}
