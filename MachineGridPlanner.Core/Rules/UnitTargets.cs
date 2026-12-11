using System;
using System.Linq;
using MachineGridPlanner.Core.Modules;

namespace MachineGridPlanner.Core.Rules
{
    /* A target set in the machine's own units rather than as a stat percent: "Progress 20 /day" rather than "Performance +200%".
     * Only a reading worked out from one stat alone (UnitReading.Uses) can be a target, so that the stat to raise is clear: Mirage appeal
     * and the AgeWell's and Deal Maker's energy come from two stats and keep their targets in percent. Energy is the one reading where less is better.
     * The search still works in percent: a unit target becomes the smallest whole percent whose reading meets it. A reading only rises
     * (energy only falls) as its stat rises, so a binary search finds that percent
     */
    public static class UnitTargets
    {
        // Far past any stat a machine can reach, both ways
        private const int Lowest = -1000, Highest = 20000;

        // The unit stat s can be targeted in on this machine: the reading worked out from s alone; none when its target stays in percent
        public static UnitTarget? For(string? machineType, int stat)
        {
            if (stat < 0 || stat > 2) throw new ArgumentOutOfRangeException(nameof(stat), stat, "Stats are 0 Performance, 1 Quality, 2 Efficiency");
            var reading = MachineUnits.Read(machineType, default).SingleOrDefault(r => Enumerable.Range(0, 3).All(s => r.Uses(s) == (s == stat)));
            return reading == null ? null : new UnitTarget(reading.Key, reading.Decimals, reading.Signed, reading.Key == MachineUnits.Energy);
        }

        // The reading stat s gives at this percent
        public static double ReadingAt(string machineType, int stat, double percent) => Reading(machineType, KeyOf(machineType, stat), stat, percent).Value;

        // The smallest whole percent of stat s whose reading meets the target; none when no percent does
        public static int? ToPercent(string machineType, int stat, double unitTarget)
        {
            var target = For(machineType, stat) ?? throw new ArgumentException($"{machineType} has no unit target for stat {stat}", nameof(stat));
            bool Meets(int percent)
            {
                var value = ReadingAt(machineType, stat, percent);
                return target.LowerIsBetter ? value <= unitTarget : value >= unitTarget;
            }
            if (!Meets(Highest)) return null;
            int low = Lowest, high = Highest;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                if (Meets(middle)) high = middle;
                else low = middle + 1;
            }
            return low;
        }

        private static string KeyOf(string machineType, int stat) =>
            For(machineType, stat)?.Key ?? throw new ArgumentException($"{machineType} has no unit target for stat {stat}", nameof(stat));

        // The reading comes from this stat alone, so the other two are left at 0
        private static UnitReading Reading(string machineType, string key, int stat, double percent)
        {
            var stats = new Stats(stat == 0 ? percent : 0, stat == 1 ? percent : 0, stat == 2 ? percent : 0);
            return MachineUnits.Read(machineType, stats).Single(r => r.Key == key);
        }
    }

    // A unit a stat's target can be set in: MachineUnits' key, how it is shown, and whether the target is a most (energy) or a least
    public sealed class UnitTarget
    {
        public UnitTarget(string key, int decimals, bool signed, bool lowerIsBetter)
        {
            Key = key;
            Decimals = decimals;
            Signed = signed;
            LowerIsBetter = lowerIsBetter;
        }

        public string Key { get; }
        public int Decimals { get; }
        public bool Signed { get; }
        public bool LowerIsBetter { get; }
    }
}
