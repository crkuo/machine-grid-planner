using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;

namespace MachineGridPlanner.Core.Scoring
{
    /* Scores one machine's board the way the website's search does (engine.ts scoreInto and tiebreakOf, for one machine and v1's
     * basic settings). Tiers, most important first:
     *   [0, ranks)          target shortfall, one tier per priority rank: every target outranks every maximized stat
     *   [ranks, 2 * ranks)  maximized stats, one tier per priority rank
     *   [2 * ranks]         tiebreak: fewer pieces (or, held only to targets, less valuable ones), no overshoot, Overclocks and growing
     *                       Learning Algorithm modules held
     * Holds a marker buffer, so each search thread needs its own
     */
    public sealed class Objective
    {
        // Overclocks are worth placing even where their Performance is not needed (a Learning Algorithm one only grows while it sits in a
        // machine), so each earns a little more than the "fewer pieces" nudge costs; a Learning Algorithm one twice that
        public const double OverclockBonus = 8;
        // Any other Learning Algorithm module short of its cap (twice its best base stat) only trains in a machine too
        public const double LearningBonus = 6;
        // What a shortfall of one point below a target costs, against one point of a maximized stat
        private const double TargetShortfallWeight = 10000;
        private const double MaximizeScale = 10;
        // A maximized point of Efficiency is worth half, so Performance and Quality come first
        private static readonly double[] MaximizeWeight = { 1, 1, 0.5 };
        // Each placed piece costs this much in the tiebreak
        private const double PieceCost = 5;
        // What a Node is worth when a target-only machine counts what it holds
        private const double NodeValue = 3;
        // What each required module missing from the board costs, in the top tier: more than any target shortfall can
        private const double RequiredMissingWeight = 1e9;

        private readonly bool[] ignored = new bool[3];
        private readonly double?[] target = new double?[3];
        private readonly bool[] maximize = new bool[3];
        private readonly int[] tierOfStat = new int[3];
        private readonly int ranks;
        private readonly bool targetOnly;
        private readonly double[] heldValue;
        private readonly double[] holdBonus;
        private readonly bool[] learner;
        private readonly int[] seen;
        private readonly int[] requiredModules;
        private int stamp;

        // `required`: per module, whether the player requires it on the board
        public Objective(ObjectiveSettings settings, IReadOnlyList<Module> modules, MachineRules rules, IReadOnlyList<bool>? required = null)
        {
            requiredModules = required == null ? new int[0] : Enumerable.Range(0, modules.Count).Where(i => required[i]).ToArray();
            for (var s = 0; s < 3; s++)
            {
                ignored[s] = settings.Modes[s] == StatMode.Off;
                target[s] = settings.Modes[s] == StatMode.Target ? settings.Targets[s] : null;
                maximize[s] = settings.Modes[s] == StatMode.Auto;
            }
            var activeRanks = Enumerable.Range(0, 3).Where(s => !ignored[s]).Select(s => settings.Priority[s]).Distinct().OrderBy(r => r).ToList();
            if (activeRanks.Count == 0) activeRanks.Add(1);
            ranks = activeRanks.Count;
            for (var s = 0; s < 3; s++) tierOfStat[s] = ignored[s] ? -1 : activeRanks.IndexOf(settings.Priority[s]);
            targetOnly = Enumerable.Range(0, 3).Any(s => !ignored[s] && target[s].HasValue)
                && Enumerable.Range(0, 3).All(s => ignored[s] || !maximize[s]);

            var valueStats = Enumerable.Range(0, 3).Where(s => !ignored[s] && maximize[s]).ToArray();
            if (valueStats.Length == 0) valueStats = new[] { 0, 1, 2 };
            heldValue = new double[modules.Count];
            holdBonus = new double[modules.Count];
            learner = new bool[modules.Count];
            seen = new int[modules.Count];
            for (var i = 0; i < modules.Count; i++) ClassifyModule(modules[i], i, valueStats, rules);
        }

        public int TierCount => 2 * ranks + 1;

        public bool IsTargetOnly => targetOnly;

        // Whether stat s is scored at all, and its target (null when it has none)
        public bool Ignores(int s) => ignored[s];
        public double? TargetOf(int s) => target[s];
        public bool Maximizes(int s) => maximize[s];
        // The stat's priority rank among the scored ones, 0 first; -1 when ignored
        public int TierOf(int s) => tierOfStat[s];
        public int RankCount => ranks;

        // What a module is worth when a machine held only to targets counts what it holds (engine.ts `value`)
        public double ValueOf(int module) => heldValue[module];

        // A Learning Algorithm module (not an Overclock) still short of its cap: it only trains while it sits in a machine
        public bool IsLearner(int module) => learner[module];

        // Whether every target is met
        public bool MeetsTargets(Stats totals)
        {
            for (var s = 0; s < 3; s++)
                if (!ignored[s] && target[s].HasValue && Value(totals, s) < target[s]!.Value) return false;
            return true;
        }

        public TierScore Score(Board board, BoardStats stats)
        {
            var tiers = new double[TierCount];
            var totals = stats.Totals;
            for (var s = 0; s < 3; s++)
            {
                var ti = tierOfStat[s];
                if (ti < 0) continue;
                var v = Value(totals, s);
                if (target[s].HasValue && v < target[s]!.Value) tiers[ti] -= (target[s]!.Value - v) * TargetShortfallWeight;
                if (maximize[s]) tiers[ti + ranks] += v * MaximizeWeight[s] * MaximizeScale;
            }
            // Kept in the top tier rather than a tier of its own: the stall clock reads the tiers' layout
            tiers[0] -= MissingRequired(board) * RequiredMissingWeight;
            tiers[2 * ranks] = -Tiebreak(board, stats);
            return new TierScore(tiers);
        }

        public bool IsRequired(int module) => Array.IndexOf(requiredModules, module) >= 0;

        private int MissingRequired(Board board)
        {
            if (requiredModules.Length == 0) return 0;
            var mark = ++stamp;
            for (var c = 0; c < Board.CellCount; c++)
                if (board[c] >= 0) seen[board[c]] = mark;
            return requiredModules.Count(m => seen[m] != mark);
        }

        public static double Value(Stats totals, int s) => s == 0 ? totals.Performance : s == 1 ? totals.Quality : totals.Efficiency;

        // What a board costs in the tiebreak (lower is better)
        private double Tiebreak(Board board, BoardStats stats)
        {
            double overshoot = 0;
            for (var s = 0; s < 3; s++)
            {
                if (ignored[s] || !target[s].HasValue || maximize[s]) continue;
                var v = Value(stats.Totals, s);
                if (v > target[s]!.Value) overshoot += v - target[s]!.Value;
            }
            var mark = ++stamp;
            double held = 0, bonus = 0;
            for (var c = 0; c < Board.CellCount; c++)
            {
                int a = board[c];
                if (a < 0 || seen[a] == mark) continue;
                seen[a] = mark;
                if (!learner[a]) held += heldValue[a];
                bonus += holdBonus[a];
            }
            return targetOnly ? held + overshoot - bonus : stats.PlacedPieces * PieceCost + overshoot - bonus;
        }

        /* A module's worth when a target-only machine counts what it holds (Nodes a little; specials and Overclocks nothing), and its
         * holding bonus (Overclocks; Learning Algorithm modules still short of their cap)
         */
        private void ClassifyModule(Module module, int i, int[] valueStats, MachineRules rules)
        {
            // Stuck modules count nothing either, as on the website
            var special = module.IsStuck || rules.IsSpecial(module);
            if (module.DisplayName.Contains("Overclock"))
            {
                holdBonus[i] = module.Effects.Contains(ItemEffect.LearningAlgorithm) ? OverclockBonus * 2 : OverclockBonus;
                return;
            }
            var learning = Array.IndexOf(module.Effects.ToArray(), ItemEffect.LearningAlgorithm);
            if (learning >= 0 && !special)
            {
                var b = module.BaseStats;
                var cap = Math.Floor(Math.Max(Math.Max(0, b.Performance), Math.Max(b.Quality, b.Efficiency)) * 2);
                if (module.EffectValues[learning] < cap)
                {
                    learner[i] = true;
                    holdBonus[i] = LearningBonus;
                }
            }
            if (special) return;
            if (module.Color == ModuleColor.White)
            {
                heldValue[i] = NodeValue;
                return;
            }
            var own = ItemStats.Internal(module);
            heldValue[i] = valueStats.Sum(s => Math.Max(0, Value(own, s)));
        }
    }
}
