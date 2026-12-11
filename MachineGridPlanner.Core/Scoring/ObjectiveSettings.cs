using System;
using System.Linq;
using MachineGridPlanner.Core.Rules;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Scoring
{
    // What the player wants from a stat: as much as possible, a target to reach, or nothing
    public enum StatMode { Auto, Target, Off }

    /* The player's settings for a machine type (v1's basic settings: no steps or summed stats). Index 0 is Performance, 1 Quality,
     * 2 Efficiency. Priority is a rank, 1 first: a lower rank's stats outrank a higher rank's, stats sharing a rank count together
     */
    public sealed class ObjectiveSettings
    {
        public ObjectiveSettings(StatMode[] modes, double?[] targets, int[] priority, double?[]? unitTargets = null)
        {
            unitTargets ??= new double?[3];
            if (modes.Length != 3 || targets.Length != 3 || priority.Length != 3 || unitTargets.Length != 3)
                throw new ArgumentException("Settings have one entry per stat, three in all");
            for (var s = 0; s < 3; s++)
            {
                if (modes[s] == StatMode.Target && !targets[s].HasValue) throw new ArgumentException($"Stat {s} is on Target without a target");
                if (priority[s] < 1) throw new ArgumentException($"Stat {s} has priority {priority[s]}; ranks start at 1");
            }
            Modes = (StatMode[])modes.Clone();
            Targets = (double?[])targets.Clone();
            Priority = (int[])priority.Clone();
            UnitTargets = (double?[])unitTargets.Clone();
        }

        public StatMode[] Modes { get; }
        // Only read for a stat on Target
        public double?[] Targets { get; }
        public int[] Priority { get; }
        /* A target the player typed in the machine's own units (Rules.UnitTargets), kept as typed; Targets holds the percent it comes
         * to, which is what the search uses. None for a target typed in percent
         */
        public double?[] UnitTargets { get; }

        // A machine type's defaults: ignored stats Off, a target where there is one, the rest Auto; every stat at rank 1
        public static ObjectiveSettings FromDefaults(MachineDefaults defaults)
        {
            var ignore = new[] { defaults.Ignore.Performance, defaults.Ignore.Quality, defaults.Ignore.Efficiency };
            var targets = new[] { defaults.Targets.Performance, defaults.Targets.Quality, defaults.Targets.Efficiency };
            var maximize = new[] { defaults.Maximize.Performance, defaults.Maximize.Quality, defaults.Maximize.Efficiency };
            var modes = Enumerable.Range(0, 3).Select(s =>
                ignore[s] ? StatMode.Off : targets[s].HasValue ? StatMode.Target : maximize[s] ? StatMode.Auto : StatMode.Off).ToArray();
            return new ObjectiveSettings(modes, targets.Select((t, s) => modes[s] == StatMode.Target ? t : null).ToArray(), new[] { 1, 1, 1 });
        }

        public string ToJson() => new JObject
        {
            ["modes"] = new JArray(Modes.Select(m => m.ToString())),
            ["targets"] = new JArray(Targets.Select(t => t.HasValue ? new JValue(t.Value) : JValue.CreateNull())),
            ["priority"] = new JArray(Priority),
            ["unitTargets"] = new JArray(UnitTargets.Select(t => t.HasValue ? new JValue(t.Value) : JValue.CreateNull())),
        }.ToString(Newtonsoft.Json.Formatting.None);

        public static ObjectiveSettings FromJson(string json)
        {
            var o = JObject.Parse(json);
            return new ObjectiveSettings(
                o["modes"]!.Select(m => (StatMode)Enum.Parse(typeof(StatMode), (string)m!)).ToArray(),
                o["targets"]!.Select(t => t.Type == JTokenType.Null ? (double?)null : (double)t).ToArray(),
                o["priority"]!.Select(p => (int)p).ToArray(),
                // Settings saved before unit targets have none
                o["unitTargets"]?.Select(t => t.Type == JTokenType.Null ? (double?)null : (double)t).ToArray());
        }
    }
}
