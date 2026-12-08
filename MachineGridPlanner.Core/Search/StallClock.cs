using MachineGridPlanner.Core.Scoring;

namespace MachineGridPlanner.Core.Search
{
    /* When a search has stopped getting anywhere (the website's stall.ts createStallClock): Observe every new record, Due says when no
     * significant progress came for long enough, Progress how far along that wait is. Time is passed in, so it runs on any clock.
     * Used on the main thread only
     */
    public sealed class StallClock
    {
        // Significant on a target tier: at least this share of what it was missing
        public const double TargetProgressShare = 0.2;
        // Significant on a maximized tier: at least this share of the whole maximized score
        public const double MaxProgressShare = 0.005;

        private readonly StallWindow window;
        private readonly long startedAt;
        private long progressAt;
        private TierScore? mark;

        public StallClock(StallWindow window, long startMs)
        {
            this.window = window;
            startedAt = startMs;
            progressAt = startMs;
        }

        public void Observe(TierScore score, long nowMs)
        {
            if (mark.HasValue && !Significant(score, mark.Value, TargetProgressShare)) return;
            mark = score;
            progressAt = nowMs;
        }

        public bool Due(long nowMs) => nowMs - progressAt >= Threshold(nowMs);

        // 0 right after progress, 1 once Due
        public double Progress(long nowMs) => System.Math.Min(1, System.Math.Max(0, (nowMs - progressAt) / Threshold(nowMs)));

        private double Threshold(long nowMs) => window.ThresholdMs(nowMs - startedAt);

        /* The first tier that changed moved up by enough: `targetShare` of what a target tier was missing (0: any progress on a target),
         * or MaxProgressShare of the whole maximized score. A change in the tiebreak alone is never significant (stall.ts significant)
         */
        public static bool Significant(TierScore tiers, TierScore reference, double targetShare)
        {
            var targetTiers = (tiers.Length - 1) / 2;
            for (var i = 0; i < tiers.Length; i++)
            {
                if (tiers[i] == reference[i]) continue;
                if (i == tiers.Length - 1 || tiers[i] < reference[i]) return false;
                if (i < targetTiers) return tiers[i] - reference[i] >= targetShare * System.Math.Abs(reference[i]);
                double whole = 0;
                for (var k = targetTiers; k < tiers.Length - 1; k++) whole += System.Math.Abs(reference[k]);
                return tiers[i] - reference[i] >= MaxProgressShare * System.Math.Max(whole, 1);
            }
            return false;
        }
    }
}
