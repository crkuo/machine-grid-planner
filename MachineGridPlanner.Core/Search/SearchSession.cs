using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Shapes;

namespace MachineGridPlanner.Core.Search
{
    /* One search over one machine's bay, ported from the website's engine (engine.ts runOptimizationEngine, its single-board path):
     * ruin and recreate. Each iteration takes a few pieces off the board and refills it from the pool, each new piece at its best cell
     * (the best of a few random candidates, DRAW_TOURNAMENT); now and then it swaps a piece for a same-shape one off the board, or lays
     * the board's pieces again in a new order. A board at least as good as the current one is kept; after StagnationLimit iterations
     * without gain a big ruin, and after a few of those a restart from the record. Near-misses on targets get a systematic polish.
     *
     * Runs only when Step is called, and only on the thread calling it; all randomness comes from the seed, so the same seed and the
     * same number of iterations give the same result however the iterations are split
     */
    public sealed class SearchSession
    {
        private const int MaxDraws = 192;
        private const int RepackStepLimit = 1024;
        private const int RestartAfterStagnations = 8;
        private const int FreshStartEvery = 4;
        // Lifts an Overclock or a growing learner over the fill's "adds nothing" bar without outranking anything that earns something
        private const double OverclockPlacementNudge = 0.001;
        // A required module goes wherever it fits, even where it lowers what the machine is scored on
        private const double RequiredPlacementNudge = 1e6;
        // How much harder the fill leans on a stat per priority rank above the least important
        private const double PriorityWeightStep = 4;
        // How much of a target's pull on the draw survives once the board meets it
        private const double TargetMetDrawScale = 0.25;
        private static readonly double[] MaximizeWeight = { 1, 1, 0.5 };
        // The website polishes at most every 12 ms; here every so many iterations, so the result does not depend on the clock
        private const int PolishEvery = 256;
        private const double PolishNear = 0.25;
        private const int PolishTop = 24;
        // The website gives the polish 60 ms a record; here a number of placement evaluations
        private const long PolishBudget = 1_000_000;
        private static readonly int[] NeighborDx = { 0, 0, -1, 1 };
        private static readonly int[] NeighborDy = { -1, 1, 0, 0 };

        private readonly SearchProblem problem;
        private readonly SearchTuning tuning;
        private readonly Random rng;
        private readonly ModuleTable table;
        private readonly Objective objective;
        private readonly BoardStatsCalculator calculator;
        private readonly PlacementEvaluator evaluator;

        private readonly bool[] isFixed;
        private readonly bool[] isPinned;
        private readonly bool[] learner;
        // Modules the player requires on the board: every fill puts the missing ones down first
        private readonly int[] required;
        private readonly int[] free;
        private readonly int[] pool;
        private readonly int[] poolOf;
        private readonly int[] poolOrder;
        private readonly ModuleShape[] poolShapes;
        private readonly int openCellCount;
        private readonly double[] baseWeights = new double[3];
        private readonly int[] targeted;
        private readonly double[][] drawValues;

        private readonly Board initial;
        private readonly Board current;
        private readonly Board test;
        private readonly Board best;
        private BoardStats currentStats;
        private BoardStats bestStats;
        private TierScore bestScore;
        private TierScore epochScore;

        // Scratch
        private readonly int[] placedMark;
        private readonly int[] consumedMark;
        private int markGen;
        private int consumedGen;
        private readonly int[] itemStamp;
        private int itemGen;
        private readonly List<int> pieces = new List<int>();
        private readonly bool[] removed;
        private readonly List<(int Item, List<int> Cells)> specials = new List<(int, List<int>)>();
        private readonly List<int> freeCells = new List<int>(Board.CellCount);
        private readonly bool[] infeasible = new bool[Enum.GetValues(typeof(ModuleShape)).Length];
        private int infeasibleCount;
        private readonly double[] cur = new double[3];
        private readonly double[] w = new double[3];
        private readonly double[] committed = new double[3];

        private int stagnationCounter;
        private int stagnationRuns;
        private int restarts;
        private TierScore? polishedAt;

        public SearchSession(SearchProblem problem, int seed, SearchTuning tuning)
        {
            this.problem = problem;
            this.tuning = tuning;
            rng = new Random(seed);
            table = new ModuleTable(problem.Modules);
            objective = new Objective(problem.Settings, problem.Modules, problem.Rules, problem.Required);
            calculator = new BoardStatsCalculator(problem.Modules);
            evaluator = new PlacementEvaluator(table, objective);

            var n = problem.Modules.Count;
            isFixed = problem.Fixed.ToArray();
            isPinned = problem.Pinned.ToArray();
            learner = Enumerable.Range(0, n).Select(objective.IsLearner).ToArray();
            required = Enumerable.Range(0, n).Where(i => problem.Required[i]).ToArray();
            free = problem.Free.ToArray();
            pool = SearchPool.Build(free, table, objective);
            poolOf = Enumerable.Repeat(-1, n).ToArray();
            for (var i = 0; i < pool.Length; i++) poolOf[pool[i]] = i;
            poolOrder = Enumerable.Range(0, pool.Length).ToArray();
            poolShapes = pool.Select(it => table.Shape[it]).Distinct().ToArray();
            placedMark = new int[pool.Length];
            consumedMark = new int[pool.Length];
            itemStamp = new int[n];
            removed = new bool[n];

            initial = problem.Start.Clone();
            for (var c = 0; c < Board.CellCount; c++) if (initial[c] != Board.Locked) openCellCount++;
            for (var s = 0; s < 3; s++)
            {
                if (objective.Ignores(s)) continue;
                var weight = (objective.Maximizes(s) ? 10 * MaximizeWeight[s] : 0) + (objective.TargetOf(s).HasValue ? 15 : 0);
                baseWeights[s] = weight * Boost(s);
            }
            targeted = Enumerable.Range(0, 3).Where(s => objective.TargetOf(s).HasValue).ToArray();
            drawValues = Enumerable.Range(0, 1 << targeted.Length).Select(DrawValuesFor).ToArray();

            current = initial.Clone();
            test = initial.Clone();
            best = initial.Clone();
            currentStats = calculator.Calculate(current);
            bestStats = currentStats;
            bestScore = objective.Score(best, bestStats);
            epochScore = bestScore;
        }

        public long Evaluated { get; private set; }

        // The best board so far (a copy) and how it scores
        public Board Best => best.Clone();
        public BoardStats BestStats => bestStats;
        public TierScore BestScore => bestScore;
        // The board the search is working from (a copy)
        public Board Current => current.Clone();

        public Objective Objective => objective;

        public void Step(int iterations)
        {
            for (var i = 0; i < iterations; i++) Iterate();
        }

        /* The best board as it should be shown (engine.ts flushUpdate and its final clean-up): a machine held only to targets gives back
         * modules weaker ones can replace, and Learning Algorithm Overclocks left over go into free cells, since they only grow in a machine
         */
        public Board BestForReport() => ForReport(best);

        // The same for any board of this problem (the parallel search reports the best of all its sessions)
        public Board ForReport(Board found)
        {
            var board = found.Clone();
            Downgrade(board);
            AddSpareLearningOverclocks(board);
            return board;
        }

        private void Iterate()
        {
            var isStagnant = stagnationCounter >= tuning.StagnationLimit;
            var special = !isStagnant && (
                (tuning.SwapOneIn > 0 && rng.NextDouble() * tuning.SwapOneIn < 1 && TrySwap()) ||
                (tuning.RelayoutOneIn > 0 && rng.NextDouble() * tuning.RelayoutOneIn < 1 && TryRelayout()));
            if (!special) Rebuild(isStagnant);

            var testStats = calculator.Calculate(test);
            var testScore = objective.Score(test, testStats);
            var ordering = testScore.CompareTo(epochScore);
            var improved = ordering > 0;
            if (improved || (ordering == 0 && rng.NextDouble() > 0.5))
            {
                if (improved) epochScore = testScore;
                current.CopyFrom(test);
                currentStats = testStats;
                if (improved)
                {
                    stagnationCounter = 0;
                    if (testScore.CompareTo(bestScore) > 0)
                    {
                        bestScore = testScore;
                        best.CopyFrom(current);
                        bestStats = currentStats;
                    }
                }
                else stagnationCounter++;
            }
            else stagnationCounter++;

            if (isStagnant) AfterStagnation();
            Evaluated++;
            if (tuning.Polish && Evaluated % PolishEvery == 0) PolishNearTargets();
        }

        private void AfterStagnation()
        {
            stagnationCounter = 0;
            // Strong modules held by a machine that only has to meet targets go back while the search can still use them
            if (Downgrade(current)) currentStats = calculator.Calculate(current);
            if (++stagnationRuns < RestartAfterStagnations) return;
            stagnationRuns = 0;
            epochScore = TierScore.Lowest(objective.TierCount);
            current.CopyFrom(best);
            currentStats = bestStats;
            // Now and then back to the board it started from instead of the record
            if (++restarts % FreshStartEvery == 0)
            {
                current.CopyFrom(initial);
                currentStats = calculator.Calculate(current);
            }
        }

        // ---- ruin and recreate

        private void Rebuild(bool isStagnant)
        {
            test.CopyFrom(current);
            markGen++;
            pieces.Clear();
            specials.Clear();
            var g = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = test[c];
                if (a < 0 || isPinned[a]) continue;
                if (isFixed[a])
                {
                    var k = specials.FindIndex(e => e.Item == a);
                    if (k < 0) specials.Add((a, new List<int> { c }));
                    else specials[k].Cells.Add(c);
                    continue;
                }
                if (itemStamp[a] != g) { itemStamp[a] = g; pieces.Add(a); }
            }
            if (pieces.Count > 0)
            {
                var removeCount = isStagnant
                    ? Math.Max(1, (int)Math.Floor(pieces.Count * (0.5 + rng.NextDouble() * 0.4)))
                    : (int)Math.Floor(rng.NextDouble() * Math.Min(tuning.RuinMax, pieces.Count)) + 1;
                Shuffle(pieces, pieces.Count);
                for (var i = 0; i < removeCount; i++) removed[pieces[i]] = true;
                for (var c = 0; c < Board.CellCount; c++)
                {
                    int a = test[c];
                    if (a < 0) continue;
                    if (removed[a]) test[c] = Board.Empty;
                    else if (poolOf[a] >= 0) placedMark[poolOf[a]] = markGen;
                }
                for (var i = 0; i < removeCount; i++) removed[pieces[i]] = false;
            }
            else MarkPlaced(test);
            consumedGen++;
            Fill(test, isStagnant);
        }

        private void MarkPlaced(Board board)
        {
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = board[c];
                if (a >= 0 && poolOf[a] >= 0) placedMark[poolOf[a]] = markGen;
            }
        }

        private void Fill(Board board, bool isStagnant)
        {
            Array.Copy(baseWeights, w, 3);
            RebuildFreeCells(board);
            var boardIsEmpty = freeCells.Count == openCellCount;
            SetCurrentTotals(board);

            // Specials first: now and then all together in a new arrangement, otherwise each offered a better cell with the others standing still
            var repacked = specials.Count > 0 && (isStagnant || rng.NextDouble() * tuning.RepackOneIn < 1) && RepackSpecials(board);
            if (repacked)
            {
                boardIsEmpty = false;
                SetCurrentTotals(board);
            }
            else
            {
                foreach (var (item, cells) in specials)
                {
                    var home = HomeOrientation(item, cells);
                    var anchor = cells[0];
                    foreach (var c in cells) { board[c] = Board.Empty; freeCells.Add(c); }
                    PlaceBestFit(item, board, boardIsEmpty, home == null ? ((int, int, Orientation)?)null : (anchor % Board.Width, anchor / Board.Width, home));
                    boardIsEmpty = false;
                    SetCurrentTotals(board);
                }
            }

            PlaceMissingRequired(board, ref boardIsEmpty);

            // Which targets the accepted board already meets picks the draw table
            var metMask = 0;
            for (var i = 0; i < targeted.Length; i++)
                if (Objective.Value(currentStats.Totals, targeted[i]) >= objective.TargetOf(targeted[i])!.Value) metMask |= 1 << i;
            var values = drawValues[metMask];

            Array.Clear(infeasible, 0, infeasible.Length);
            infeasibleCount = 0;
            foreach (var shape in poolShapes) if (!ShapeFitsAnywhere(shape, board)) MarkInfeasible(shape);

            var p = pool.Length;
            var drawn = 0;
            while (drawn < p && drawn < MaxDraws && infeasibleCount < poolShapes.Length)
            {
                // Best of a few random candidates; the losers stay in the undrawn part of the permutation
                var remaining = p - drawn;
                var swapAt = drawn + rng.Next(remaining);
                for (var k = 1; k < tuning.Tournament && k < remaining; k++)
                {
                    var alt = drawn + rng.Next(remaining);
                    if (values[poolOrder[alt]] > values[poolOrder[swapAt]]) swapAt = alt;
                }
                var pi = poolOrder[swapAt];
                poolOrder[swapAt] = poolOrder[drawn];
                poolOrder[drawn] = pi;
                drawn++;

                if (placedMark[pi] == markGen || consumedMark[pi] == consumedGen) continue;
                var it = pool[pi];
                var itShape = table.Shape[it];
                if (infeasible[(int)itShape]) continue;
                if (freeCells.Count < table.Size[it]) { MarkInfeasible(itShape); continue; }
                if (PlaceBestFit(it, board, boardIsEmpty, null))
                {
                    boardIsEmpty = false;
                    consumedMark[pi] = consumedGen;
                    // Only steers the rest of this fill; the board is scored exactly afterwards
                    cur[0] += committed[0]; cur[1] += committed[1]; cur[2] += committed[2];
                }
                else MarkInfeasible(itShape);
            }
        }

        // Before the draw, so a required module is not left until the board has no room for it
        private void PlaceMissingRequired(Board board, ref bool boardIsEmpty)
        {
            foreach (var it in required)
            {
                if (Enumerable.Range(0, Board.CellCount).Any(c => board[c] == it)) continue;
                if (!PlaceBestFit(it, board, boardIsEmpty, null)) continue;
                boardIsEmpty = false;
                if (poolOf[it] >= 0) consumedMark[poolOf[it]] = consumedGen;
                cur[0] += committed[0]; cur[1] += committed[1]; cur[2] += committed[2];
            }
        }

        private void MarkInfeasible(ModuleShape shape)
        {
            if (infeasible[(int)shape]) return;
            infeasible[(int)shape] = true;
            infeasibleCount++;
        }

        private void SetCurrentTotals(Board board)
        {
            var t = calculator.Calculate(board).Totals;
            cur[0] = t.Performance; cur[1] = t.Quality; cur[2] = t.Efficiency;
        }

        // Commits `it` at its best placement among the free cells; `incumbent` is where a moved special stood. False when nothing fits
        private bool PlaceBestFit(int it, Board board, bool boardIsEmpty, (int X, int Y, Orientation O)? incumbent)
        {
            var orientations = table.Orientations[it];
            var bestX = -1;
            var bestY = -1;
            Orientation? bestO = null;
            var bestValue = incumbent.HasValue ? double.NegativeInfinity : 0.0001;
            double d0 = 0, d1 = 0, d2 = 0;
            var nudge = objective.IsRequired(it) ? RequiredPlacementNudge : table.Overclock[it] || learner[it] ? OverclockPlacementNudge : 0;
            var zeroOk = nudge > 0;
            if (incumbent.HasValue)
            {
                var (ix, iy, io) = incumbent.Value;
                var s = evaluator.Evaluate(it, ix, iy, io, board, boardIsEmpty, w[0], w[1], w[2], cur[0], cur[1], cur[2], zeroOk);
                if (!double.IsNegativeInfinity(s))
                {
                    bestValue = s + nudge;
                    d0 = evaluator.DeltaP; d1 = evaluator.DeltaQ; d2 = evaluator.DeltaE;
                    bestX = ix; bestY = iy; bestO = io;
                }
            }
            for (var c = 0; c < freeCells.Count; c++)
            {
                var x = freeCells[c] % Board.Width;
                var y = freeCells[c] / Board.Width;
                for (var k = 0; k < orientations.Count; k++)
                {
                    var o = orientations[k];
                    if (!o.InBounds(x, y)) continue;
                    var s = evaluator.Evaluate(it, x, y, o, board, boardIsEmpty, w[0], w[1], w[2], cur[0], cur[1], cur[2], zeroOk) + nudge;
                    if (s > bestValue && !double.IsNegativeInfinity(s))
                    {
                        bestValue = s;
                        d0 = evaluator.DeltaP; d1 = evaluator.DeltaQ; d2 = evaluator.DeltaE;
                        bestX = x; bestY = y; bestO = o;
                    }
                }
            }
            if (bestO == null) return false;
            Put(board, bestX, bestY, bestO, it);
            CompactFreeCells(board);
            committed[0] = d0; committed[1] = d1; committed[2] = d2;
            return true;
        }

        // The orientation a placed module stands in, anchored on its first cell
        private Orientation? HomeOrientation(int item, List<int> cells)
        {
            var k = ModuleShapes.OrientationIndexOf(table.Shape[item], cells);
            return k < 0 ? null : table.Orientations[item][k];
        }

        // Lifts every special and puts them all back in one random arrangement; false, board unchanged, if none turns up in time
        private bool RepackSpecials(Board board)
        {
            foreach (var (_, cells) in specials) foreach (var c in cells) board[c] = Board.Empty;
            var order = specials.Select(sp => sp.Item).ToList();
            Shuffle(order, order.Count);
            var steps = 0;

            bool PlaceFrom(int k)
            {
                if (k == order.Count) return true;
                var it = order[k];
                var options = new List<(int X, int Y, Orientation O)>();
                for (var c = 0; c < Board.CellCount; c++)
                {
                    if (board[c] != Board.Empty) continue;
                    var x = c % Board.Width;
                    var y = c / Board.Width;
                    foreach (var o in table.Orientations[it]) if (Fits(board, x, y, o)) options.Add((x, y, o));
                }
                Shuffle(options, options.Count);
                foreach (var (x, y, o) in options)
                {
                    if (++steps > RepackStepLimit) return false;
                    Put(board, x, y, o, it);
                    if (PlaceFrom(k + 1)) return true;
                    Put(board, x, y, o, Board.Empty);
                }
                return false;
            }

            if (PlaceFrom(0))
            {
                RebuildFreeCells(board);
                return true;
            }
            for (var c = 0; c < Board.CellCount; c++) if (board[c] >= 0 && isFixed[board[c]] && !isPinned[board[c]]) board[c] = Board.Empty;
            foreach (var (item, cells) in specials) foreach (var c in cells) board[c] = (short)item;
            return false;
        }

        // ---- other moves

        // A module on the board trades places with an unused one of the same shape (the cheap move for "which module goes here")
        private bool TrySwap()
        {
            var g = ++itemGen;
            pieces.Clear();
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = current[c];
                if (a < 0 || itemStamp[a] == g) continue;
                itemStamp[a] = g;
                if (isFixed[a] || table.White[a]) continue;
                pieces.Add(a);
            }
            if (pieces.Count == 0) return false;
            var piece = pieces[rng.Next(pieces.Count)];
            var shape = table.Shape[piece];
            var partner = -1;
            var seen = 0;
            foreach (var b in pool)
            {
                if (b == piece || itemStamp[b] == g || table.Shape[b] != shape || isFixed[b] || table.White[b]) continue;
                if (rng.NextDouble() * ++seen < 1) partner = b;
            }
            if (partner == -1) return false;
            test.CopyFrom(current);
            for (var c = 0; c < Board.CellCount; c++) if (test[c] == piece) test[c] = (short)partner;
            return true;
        }

        // The board's own modules lifted and put back one by one in a new random order, each at its best cell
        private bool TryRelayout()
        {
            test.CopyFrom(current);
            pieces.Clear();
            var g = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = test[c];
                if (a < 0 || isFixed[a]) continue;
                if (itemStamp[a] != g) { itemStamp[a] = g; pieces.Add(a); }
                test[c] = Board.Empty;
            }
            if (pieces.Count < 2) return false;
            Shuffle(pieces, pieces.Count);
            RebuildFreeCells(test);
            var boardIsEmpty = freeCells.Count == openCellCount;
            SetCurrentTotals(test);
            Array.Copy(baseWeights, w, 3);
            foreach (var it in pieces.ToArray())
            {
                if (!PlaceBestFit(it, test, boardIsEmpty, null)) continue;
                boardIsEmpty = false;
                cur[0] += committed[0]; cur[1] += committed[1]; cur[2] += committed[2];
            }
            return true;
        }

        /* A machine held only to targets swaps its modules for weaker unused ones of the same shape while every target stays met
         * (engine.ts downgradeTargetMachines). True when it changed the board
         */
        private bool Downgrade(Board board)
        {
            if (!objective.IsTargetOnly) return false;
            var g = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++) if (board[c] >= 0) itemStamp[board[c]] = g;
            var spare = free.Where(it => !isFixed[it] && !table.White[it] && itemStamp[it] != g).ToList();
            var own = new List<int>();
            var og = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = board[c];
                if (a >= 0 && !isFixed[a] && !table.White[a] && !objective.IsRequired(a) && itemStamp[a] != og) { itemStamp[a] = og; own.Add(a); }
            }
            own = own.OrderByDescending(objective.ValueOf).ToList();
            var changed = false;
            foreach (var piece in own)
            {
                var candidates = spare.Where(q => table.Shape[q] == table.Shape[piece] && objective.ValueOf(q) < objective.ValueOf(piece))
                    .OrderBy(objective.ValueOf).ToList();
                foreach (var cand in candidates)
                {
                    Replace(board, piece, cand);
                    if (objective.MeetsTargets(calculator.Calculate(board).Totals))
                    {
                        spare.Remove(cand);
                        spare.Add(piece);
                        changed = true;
                        break;
                    }
                    Replace(board, cand, piece);
                }
            }
            return changed;
        }

        /* Learning Algorithm Overclocks only grow in a machine, so unused ones go into free cells of the reported board, a spot touching no
         * Node preferred; not when the machine has an Efficiency target, which an Overclock lowers
         */
        private void AddSpareLearningOverclocks(Board board)
        {
            if (objective.TargetOf(2).HasValue && !objective.Ignores(2)) return;
            var g = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++) if (board[c] >= 0) itemStamp[board[c]] = g;
            foreach (var it in free)
            {
                if (!table.Overclock[it] || !problem.Modules[it].Effects.Contains(ItemEffect.LearningAlgorithm) || itemStamp[it] == g) continue;
                (int X, int Y, Orientation O, int Nodes)? spot = null;
                for (var c = 0; c < Board.CellCount; c++)
                {
                    var x = c % Board.Width;
                    var y = c / Board.Width;
                    foreach (var o in table.Orientations[it])
                    {
                        if (!Fits(board, x, y, o)) continue;
                        var nodes = NodesAround(board, x, y, o);
                        if (spot == null || nodes < spot.Value.Nodes) spot = (x, y, o, nodes);
                    }
                }
                if (spot == null) continue;
                Put(board, spot.Value.X, spot.Value.Y, spot.Value.O, it);
                itemStamp[it] = g;
            }
        }

        private int NodesAround(Board board, int x, int y, Orientation o)
        {
            var nodes = 0;
            for (var i = 0; i < o.Count; i++)
            {
                for (var d = 0; d < 4; d++)
                {
                    var nx = x + o.Xs[i] + NeighborDx[d];
                    var ny = y + o.Ys[i] + NeighborDy[d];
                    if (nx < 0 || nx >= Board.Width || ny < 0 || ny >= Board.Height) continue;
                    int a = board[ny * Board.Width + nx];
                    if (a >= 0 && table.White[a]) nodes++;
                }
            }
            return nodes;
        }

        // ---- near-target polish (engine.ts polishNearTargets)

        private sealed class PolishMove
        {
            public int Lifted = -1;
            public int It = -1;
            public int X;
            public int Y;
            public Orientation? O;
            public int It2 = -1;
            public int X2;
            public int Y2;
            public Orientation? O2;
            public double Gain;

            public PolishMove Copy() => (PolishMove)MemberwiseClone();
        }

        private readonly List<PolishMove> polishMoves = new List<PolishMove>();

        /* When the record misses a target by a little, the last points usually need one exact exchange that random rebuilds rarely hit:
         * every spare module in every free spot after taking off nothing or any one module, plus the best second module after the best
         * first; the best few are scored in full and the best that beats the record is kept
         */
        private void PolishNearTargets()
        {
            if (polishedAt.HasValue && polishedAt.Value.CompareTo(bestScore) == 0) return;
            var budgetEnd = evaluator.Count + PolishBudget;
            var improved = true;
            while (improved)
            {
                improved = false;
                for (var s = 0; s < 3 && !improved; s++)
                {
                    var target = objective.TargetOf(s);
                    if (objective.Ignores(s) || !target.HasValue) continue;
                    var v = Objective.Value(bestStats.Totals, s);
                    if (v >= target.Value || target.Value - v > PolishNear * Math.Max(Math.Abs(target.Value), 100)) continue;
                    if (PolishTarget(s, budgetEnd)) improved = true;
                    else if (evaluator.Count > budgetEnd)
                    {
                        polishedAt = bestScore;
                        return;
                    }
                }
            }
            polishedAt = bestScore;
        }

        private bool PolishTarget(int s, long budgetEnd)
        {
            var g = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++) if (best[c] >= 0) itemStamp[best[c]] = g;
            var reps = new List<int>();
            var seenClasses = new HashSet<int>();
            foreach (var it in pool)
            {
                if (isFixed[it] || itemStamp[it] == g || !seenClasses.Add(table.ClassOf[it])) continue;
                reps.Add(it);
            }
            var lifts = new List<int> { -1 };
            var lg = ++itemGen;
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = best[c];
                if (a < 0 || isFixed[a] || itemStamp[a] == lg) continue;
                itemStamp[a] = lg;
                lifts.Add(a);
            }

            var valueNow = Objective.Value(bestStats.Totals, s);
            polishMoves.Clear();
            var board = best.Clone();
            var two = new PolishMove();
            foreach (var a in lifts)
            {
                if (evaluator.Count > budgetEnd) return false;
                board.CopyFrom(best);
                if (a >= 0) Replace(board, a, Board.Empty);
                var baseValue = a >= 0 ? Objective.Value(calculator.Calculate(board).Totals, s) : valueNow;
                ScanAdds(s, board, reps, a, baseValue, valueNow);
                // One out, two in: the best first module, then the best second next to it
                var g1 = BestAdd(s, board, reps, -1, two, second: false);
                if (double.IsNegativeInfinity(g1)) continue;
                Put(board, two.X, two.Y, two.O!, two.It);
                var g2 = BestAdd(s, board, reps, two.It, two, second: true);
                if (!double.IsNegativeInfinity(g2) && baseValue + g1 + g2 > valueNow)
                {
                    var move = two.Copy();
                    move.Lifted = a;
                    move.Gain = baseValue + g1 + g2 - valueNow;
                    KeepMove(move);
                }
            }

            var bestTry = bestScore;
            Board? pick = null;
            foreach (var mv in polishMoves)
            {
                board.CopyFrom(best);
                if (mv.Lifted >= 0) Replace(board, mv.Lifted, Board.Empty);
                if (!Fits(board, mv.X, mv.Y, mv.O!)) continue;
                Put(board, mv.X, mv.Y, mv.O!, mv.It);
                if (mv.It2 >= 0)
                {
                    if (!Fits(board, mv.X2, mv.Y2, mv.O2!)) continue;
                    Put(board, mv.X2, mv.Y2, mv.O2!, mv.It2);
                }
                var stats = calculator.Calculate(board);
                var score = objective.Score(board, stats);
                if (score.CompareTo(bestTry) > 0)
                {
                    bestTry = score;
                    pick = board.Clone();
                }
            }
            if (pick == null) return false;
            // The search carries on from where it is; it meets the record at its next restart
            best.CopyFrom(pick);
            bestStats = calculator.Calculate(best);
            bestScore = bestTry;
            return true;
        }

        // Every placement that gains on stat s after lifting `lifted` goes to the shortlist
        private void ScanAdds(int s, Board board, List<int> reps, int lifted, double baseValue, double valueNow)
        {
            var empty = IsEmpty(board);
            foreach (var it in reps)
            {
                for (var c = 0; c < Board.CellCount; c++)
                {
                    if (board[c] != Board.Empty) continue;
                    var x = c % Board.Width;
                    var y = c / Board.Width;
                    foreach (var o in table.Orientations[it])
                    {
                        var r = evaluator.Evaluate(it, x, y, o, board, empty, 0, 0, 0, 0, 0, 0, true);
                        if (r <= -9000) continue;
                        var gain = baseValue + evaluator.Delta(s) - valueNow;
                        if (gain <= 0) continue;
                        KeepMove(new PolishMove { Lifted = lifted, It = it, X = x, Y = y, O = o, Gain = gain });
                    }
                }
            }
        }

        // The single best placement for stat s, into `out`'s first or second slot; its gain, or -Infinity when nothing fits
        private double BestAdd(int s, Board board, List<int> reps, int skip, PolishMove move, bool second)
        {
            var empty = IsEmpty(board);
            var bestGain = double.NegativeInfinity;
            foreach (var it in reps)
            {
                if (it == skip) continue;
                for (var c = 0; c < Board.CellCount; c++)
                {
                    if (board[c] != Board.Empty) continue;
                    var x = c % Board.Width;
                    var y = c / Board.Width;
                    foreach (var o in table.Orientations[it])
                    {
                        var r = evaluator.Evaluate(it, x, y, o, board, empty, 0, 0, 0, 0, 0, 0, true);
                        if (r <= -9000) continue;
                        var gain = evaluator.Delta(s);
                        if (gain <= bestGain) continue;
                        bestGain = gain;
                        if (second) { move.It2 = it; move.X2 = x; move.Y2 = y; move.O2 = o; }
                        else { move.It = it; move.X = x; move.Y = y; move.O = o; }
                    }
                }
            }
            return bestGain;
        }

        private void KeepMove(PolishMove move)
        {
            if (polishMoves.Count >= PolishTop && move.Gain <= polishMoves[polishMoves.Count - 1].Gain) return;
            var i = polishMoves.Count;
            while (i > 0 && polishMoves[i - 1].Gain < move.Gain) i--;
            polishMoves.Insert(i, move);
            if (polishMoves.Count > PolishTop) polishMoves.RemoveAt(polishMoves.Count - 1);
        }

        // ---- helpers

        private double[] DrawValuesFor(int mask)
        {
            var weights = new double[3];
            for (var s = 0; s < 3; s++)
            {
                if (objective.Ignores(s)) continue;
                var v = objective.Maximizes(s) ? 10 * MaximizeWeight[s] : 0;
                var ti = Array.IndexOf(targeted, s);
                if (ti != -1) v += 15 * ((mask & (1 << ti)) != 0 ? TargetMetDrawScale : 1);
                weights[s] = v * Boost(s);
            }
            var values = new double[pool.Length];
            var stated = new List<double>();
            for (var i = 0; i < pool.Length; i++)
            {
                var it = pool[i];
                if (table.White[it] || table.Size[it] == 0) continue;
                values[i] = (table.IP[it] * weights[0] + table.IQ[it] * weights[1] + table.IE[it] * weights[2]) / table.Size[it];
                stated.Add(values[i]);
            }
            // Nodes are worth what they add beside other modules, which only the placement sees; the median draws them like an ordinary module
            if (stated.Count > 0)
            {
                stated.Sort();
                var median = stated[stated.Count >> 1];
                for (var i = 0; i < pool.Length; i++) if (table.White[pool[i]]) values[i] = median;
            }
            return values;
        }

        private double Boost(int s)
        {
            var tier = objective.TierOf(s);
            return tier < 0 ? 1 : Math.Pow(PriorityWeightStep, objective.RankCount - 1 - tier);
        }

        private void RebuildFreeCells(Board board)
        {
            freeCells.Clear();
            for (var c = 0; c < Board.CellCount; c++) if (board[c] == Board.Empty) freeCells.Add(c);
            Shuffle(freeCells, freeCells.Count);
        }

        private void CompactFreeCells(Board board)
        {
            var kept = 0;
            for (var c = 0; c < freeCells.Count; c++) if (board[freeCells[c]] == Board.Empty) freeCells[kept++] = freeCells[c];
            freeCells.RemoveRange(kept, freeCells.Count - kept);
        }

        private bool ShapeFitsAnywhere(ModuleShape shape, Board board)
        {
            foreach (var c in freeCells)
            {
                var x = c % Board.Width;
                var y = c / Board.Width;
                foreach (var o in ModuleShapes.Orientations(shape)) if (Fits(board, x, y, o)) return true;
            }
            return false;
        }

        private static bool Fits(Board board, int x, int y, Orientation o)
        {
            if (!o.InBounds(x, y)) return false;
            for (var i = 0; i < o.Count; i++) if (board[(y + o.Ys[i]) * Board.Width + x + o.Xs[i]] != Board.Empty) return false;
            return true;
        }

        private static void Put(Board board, int x, int y, Orientation o, int value)
        {
            for (var i = 0; i < o.Count; i++) board[(y + o.Ys[i]) * Board.Width + x + o.Xs[i]] = (short)value;
        }

        private static void Replace(Board board, int from, int to)
        {
            for (var c = 0; c < Board.CellCount; c++) if (board[c] == from) board[c] = (short)to;
        }

        private static bool IsEmpty(Board board)
        {
            for (var c = 0; c < Board.CellCount; c++) if (board[c] >= 0) return false;
            return true;
        }

        private void Shuffle<T>(IList<T> list, int count)
        {
            for (var i = count - 1; i > 0; i--)
            {
                var j = rng.Next(i + 1);
                var tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
