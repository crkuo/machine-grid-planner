using System;

namespace MachineGridPlanner.Core.Scoring
{
    // A board's score as a list of tiers, compared most important first; higher is better
    public readonly struct TierScore : IComparable<TierScore>
    {
        private readonly double[] tiers;

        public TierScore(double[] tiers) => this.tiers = tiers;

        public static TierScore Lowest(int length)
        {
            var t = new double[length];
            for (var i = 0; i < length; i++) t[i] = double.NegativeInfinity;
            return new TierScore(t);
        }

        public int Length => tiers.Length;

        public double this[int tier] => tiers[tier];

        public int CompareTo(TierScore other)
        {
            if (other.tiers.Length != tiers.Length) throw new ArgumentException("Scores from different objectives cannot be compared");
            for (var i = 0; i < tiers.Length; i++)
                if (tiers[i] != other.tiers[i]) return tiers[i] < other.tiers[i] ? -1 : 1;
            return 0;
        }

        public override string ToString() => string.Join(" | ", tiers);
    }
}
