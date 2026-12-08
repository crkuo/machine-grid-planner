using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MachineGridPlanner.Core.Scoring;

namespace MachineGridPlanner.Core.Search
{
    /* The modules the fill draws from (useOptimizer.ts buildSearchPool): a module is dropped when others of the same shape and the same
     * placement-dependent effects are at least as good on every stat that scores, keeping enough per group to fill a board. Nodes and
     * Overclocks always stay
     */
    public static class SearchPool
    {
        // A 35-cell board holds at most 17 pieces (the 2-cell Node is the smallest)
        private const int KeepPerGroup = 18;

        public static int[] Build(IReadOnlyList<int> free, ModuleTable table, Objective objective)
        {
            var scored = Enumerable.Range(0, 3).Where(s => !objective.Ignores(s) && (objective.Maximizes(s) || objective.TargetOf(s).HasValue)).ToArray();
            if (scored.Length == 0) return free.ToArray();

            var kept = new List<int>();
            var groupOrder = new List<string>();
            var groups = new Dictionary<string, (List<string> Order, Dictionary<string, List<int>> Buckets)>();
            foreach (var it in free)
            {
                if (table.White[it] || table.Overclock[it])
                {
                    kept.Add(it);
                    continue;
                }
                var groupKey = $"{table.Shape[it]}|{table.Signature[it]}";
                var tupleKey = string.Join(",", scored.Select(s => table.Own(it, s).ToString("R", CultureInfo.InvariantCulture)));
                if (!groups.TryGetValue(groupKey, out var group))
                {
                    group = (new List<string>(), new Dictionary<string, List<int>>());
                    groups[groupKey] = group;
                    groupOrder.Add(groupKey);
                }
                if (!group.Buckets.TryGetValue(tupleKey, out var bucket))
                {
                    group.Buckets[tupleKey] = bucket = new List<int>();
                    group.Order.Add(tupleKey);
                }
                bucket.Add(it);
            }

            foreach (var key in groupOrder)
            {
                var (order, buckets) = groups[key];
                var parsed = order.Select(t => buckets[t][0]).Select(it => scored.Select(s => table.Own(it, s)).ToArray()).ToList();
                var frontier = new List<int>();
                var rest = new List<int>();
                for (var i = 0; i < order.Count; i++)
                {
                    var dominated = Enumerable.Range(0, order.Count).Any(j => j != i && Dominates(parsed[j], parsed[i]));
                    (dominated ? rest : frontier).AddRange(buckets[order[i]]);
                }
                kept.AddRange(frontier);
                for (var i = 0; i < rest.Count && frontier.Count + i < KeepPerGroup; i++) kept.Add(rest[i]);
            }
            return kept.ToArray();
        }

        private static bool Dominates(double[] a, double[] b)
        {
            var strictlyBetter = false;
            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] < b[i]) return false;
                if (a[i] > b[i]) strictlyBetter = true;
            }
            return strictlyBetter;
        }
    }
}
