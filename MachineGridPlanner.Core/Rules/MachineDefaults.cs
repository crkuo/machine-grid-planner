using System;

namespace MachineGridPlanner.Core.Rules
{
    // One yes/no per stat
    public readonly struct StatFlags : IEquatable<StatFlags>
    {
        public StatFlags(bool performance, bool quality, bool efficiency)
        {
            Performance = performance;
            Quality = quality;
            Efficiency = efficiency;
        }

        public bool Performance { get; }
        public bool Quality { get; }
        public bool Efficiency { get; }

        public bool Equals(StatFlags other) => Performance == other.Performance && Quality == other.Quality && Efficiency == other.Efficiency;
        public override bool Equals(object? obj) => obj is StatFlags other && Equals(other);
        public override int GetHashCode() => (Performance ? 1 : 0) | (Quality ? 2 : 0) | (Efficiency ? 4 : 0);
        public override string ToString() => $"P {Performance} Q {Quality} E {Efficiency}";
    }

    // A target per stat, in percent; null where the stat has none
    public readonly struct StatTargets : IEquatable<StatTargets>
    {
        public StatTargets(double? performance, double? quality, double? efficiency)
        {
            Performance = performance;
            Quality = quality;
            Efficiency = efficiency;
        }

        public double? Performance { get; }
        public double? Quality { get; }
        public double? Efficiency { get; }

        public bool Equals(StatTargets other) => Performance == other.Performance && Quality == other.Quality && Efficiency == other.Efficiency;
        public override bool Equals(object? obj) => obj is StatTargets other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Performance, Quality, Efficiency);
        public override string ToString() => $"P {Performance} Q {Quality} E {Efficiency}";
    }

    // What a machine type starts with (machineDefaults.ts): the stats it ignores, the targets it aims for, the stats it maximizes
    public sealed class MachineDefaults
    {
        public MachineDefaults(StatFlags ignore, StatTargets targets, StatFlags maximize)
        {
            Ignore = ignore;
            Targets = targets;
            Maximize = maximize;
        }

        public StatFlags Ignore { get; }
        public StatTargets Targets { get; }
        public StatFlags Maximize { get; }
    }
}
