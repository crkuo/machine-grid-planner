using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Search
{
    /* How good one placement looks to the fill (typedCore.ts evalPlacement, for v1's basic settings): the stats it adds with its node
     * contacts, edges, receiver and negative feedback, weighed by what the machine wants. Leaves the stat change in DeltaP/Q/E. Holds a
     * buffer, so each search thread needs its own
     */
    public sealed class PlacementEvaluator
    {
        private static readonly int[] NeighborDx = { 0, 0, -1, 1 };
        private static readonly int[] NeighborDy = { -1, 1, 0, 0 };

        private readonly ModuleTable table;
        private readonly Objective objective;
        private readonly int[] neighbors = new int[32];
        // Whether any module could use the top row or the left column for its Top Mount or Side Mount bonus
        private readonly bool anyTop;
        private readonly bool anySide;

        /* Tiebreaks for the edges, small beside the stats: a target caps what a placement earns, and ordinary modules earn the same
         * anywhere, so without them the first free cell (the top-left) wins and the top row fills before a mount module comes up
         */
        private const double MountBonusUsed = 0.04;
        private const double EdgeCellTaken = 0.01;

        public PlacementEvaluator(ModuleTable table, Objective objective)
        {
            this.table = table;
            this.objective = objective;
            for (var i = 0; i < table.Count; i++)
            {
                if (table.White[i]) continue;
                anyTop |= table.Top[i];
                anySide |= table.Side[i];
            }
        }

        public double DeltaP { get; private set; }
        public double DeltaQ { get; private set; }
        public double DeltaE { get; private set; }
        // Evaluations so far (the polish budgets by it)
        public long Count { get; private set; }

        public double Delta(int stat) => stat == 0 ? DeltaP : stat == 1 ? DeltaQ : DeltaE;

        /* The placement of module `it` in orientation `o` anchored at (x, y): -Infinity when it does not fit, about -10000 when it touches
         * nothing on a board that is not empty or adds nothing the machine wants (unless zeroScoreOk), otherwise its weighted gain
         */
        public double Evaluate(int it, int x, int y, Orientation o, Board board, bool boardIsEmpty,
            double w0, double w1, double w2, double c0, double c1, double c2, bool zeroScoreOk)
        {
            Count++;
            if (!o.InBounds(x, y)) return double.NegativeInfinity;
            var isWhite = table.White[it];
            var pureNegative = table.PureNegative[it];
            var nf = table.NegativeFeedback[it];

            var connected = false;
            var negativeContacts = 0;
            var nc = 0;
            var topCells = 0;
            var leftCells = 0;
            for (var i = 0; i < o.Count; i++)
            {
                var px = x + o.Xs[i];
                var py = y + o.Ys[i];
                if (board[py * Board.Width + px] != Board.Empty) return double.NegativeInfinity;
                if (px == 0 || px == 6 || py == 0 || py == 4) connected = true;
                if (py == 0) topCells++;
                if (px == 0) leftCells++;
                for (var d = 0; d < 4; d++)
                {
                    var nx = px + NeighborDx[d];
                    var ny = py + NeighborDy[d];
                    if (nx < 0 || nx >= Board.Width || ny < 0 || ny >= Board.Height) continue;
                    int a = board[ny * Board.Width + nx];
                    if (a < 0) continue;
                    connected = true;
                    var aWhite = table.White[a];
                    if (isWhite) { if (!aWhite && table.PureNegative[a]) negativeContacts++; }
                    else if (pureNegative && aWhite) negativeContacts++;
                    var seen = false;
                    for (var k = 0; k < nc; k++) if (neighbors[k] == a) { seen = true; break; }
                    if (!seen) neighbors[nc++] = a;
                }
            }
            if (!connected && !boardIsEmpty) return -10000;

            double dp = 0, dq = 0, de = 0, np = 0, nq = 0, ne = 0;
            var adjacentNodes = 0;
            for (var k = 0; k < nc; k++)
            {
                var a = neighbors[k];
                var aWhite = table.White[a];
                if (!isWhite && aWhite)
                {
                    adjacentNodes++;
                    dp += ItemStats.RoundStat(table.IP[it] * 0.20); dq += ItemStats.RoundStat(table.IQ[it] * 0.20); de += ItemStats.RoundStat(table.IE[it] * 0.20);
                }
                else if (isWhite && !aWhite)
                {
                    dp += ItemStats.RoundStat(table.IP[a] * 0.20); dq += ItemStats.RoundStat(table.IQ[a] * 0.20); de += ItemStats.RoundStat(table.IE[a] * 0.20);
                }
                if (nf > 0 && !aWhite)
                {
                    if (table.IP[a] < 0) np += table.IP[a];
                    if (table.IQ[a] < 0) nq += table.IQ[a];
                    if (table.IE[a] < 0) ne += table.IE[a];
                }
            }

            double myP = table.IP[it], myQ = table.IQ[it], myE = table.IE[it];
            double bp = 0, bq = 0, be = 0;
            if (table.Side[it] && x + o.MinX == 0) { bp += ItemStats.RoundStat(myP * 0.20); bq += ItemStats.RoundStat(myQ * 0.20); be += ItemStats.RoundStat(myE * 0.20); }
            if (table.Top[it] && y + o.MinY == 0) { bp += ItemStats.RoundStat(myP * 0.20); bq += ItemStats.RoundStat(myQ * 0.20); be += ItemStats.RoundStat(myE * 0.20); }
            if (table.Receiver[it])
            {
                bp += ItemStats.RoundStat(myP * 0.10 * adjacentNodes); bq += ItemStats.RoundStat(myQ * 0.10 * adjacentNodes); be += ItemStats.RoundStat(myE * 0.10 * adjacentNodes);
            }
            myP += bp; myQ += bq; myE += be;
            if (nf > 0)
            {
                myP += nf * System.Math.Truncate(np / 4); myQ += nf * System.Math.Truncate(nq / 4); myE += nf * System.Math.Truncate(ne / 4);
            }
            dp += ItemStats.RoundStat(myP); dq += ItemStats.RoundStat(myQ); de += ItemStats.RoundStat(myE);
            DeltaP = dp; DeltaQ = dq; DeltaE = de;

            var statScore = ScoreStat(0, dp, c0, w0) + ScoreStat(1, dq, c1, w1) + ScoreStat(2, de, c2, w2);
            var tiebreakers = adjacentNodes * 0.05 - negativeContacts * 1000 + EdgeTiebreak(it, topCells, leftCells);
            if (statScore < 0 || (statScore == 0 && !zeroScoreOk)) return -10000 + tiebreakers;
            return statScore + tiebreakers;
        }

        // A mount module on its edge gains a little; any other module on an edge some mount module could use loses a little per cell
        private double EdgeTiebreak(int it, int topCells, int leftCells)
        {
            double t = 0;
            if (table.Top[it]) { if (topCells > 0) t += MountBonusUsed; }
            else if (anyTop) t -= EdgeCellTaken * topCells;
            if (table.Side[it]) { if (leftCells > 0) t += MountBonusUsed; }
            else if (anySide) t -= EdgeCellTaken * leftCells;
            return t;
        }

        // What a change of `d` in stat s is worth from `current`: up to a target it counts fully, past one only if maximized
        private double ScoreStat(int s, double d, double current, double w)
        {
            if (objective.Ignores(s) || d == 0) return 0;
            var target = objective.TargetOf(s);
            var maximize = objective.Maximizes(s);
            if (target.HasValue && !maximize)
            {
                var t = target.Value;
                var after = current + d;
                if (current >= t && after >= t) return 0;
                if (current >= t && after < t) return d * w * 100;
                return after <= t ? d * w : (t - current) * w;
            }
            if (target.HasValue)
            {
                var t = target.Value;
                var after = current + d;
                if (current >= t) return d * w;
                return after <= t ? d * w * 10 : (t - current) * w * 10 + (after - t) * w;
            }
            return maximize ? d * w : 0;
        }
    }
}
