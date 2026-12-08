namespace MachineGridPlanner.Core.Search
{
    // How long without significant progress counts as stalled: `afterShare` of the time the run has taken, kept between minMs and maxMs
    public sealed class StallWindow
    {
        public StallWindow(long minMs, long maxMs, double afterShare)
        {
            MinMs = minMs;
            MaxMs = maxMs;
            AfterShare = afterShare;
        }

        public long MinMs { get; }
        public long MaxMs { get; }
        public double AfterShare { get; }

        // The website's (stall.ts STALL_MIN_MS, STALL_MAX_MS, STALL_AFTER_SHARE); Step 19 tunes it for the game
        public static readonly StallWindow Default = new StallWindow(2000, 5000, 0.5);

        public double ThresholdMs(long runMs) => System.Math.Min(MaxMs, System.Math.Max(MinMs, runMs * AfterShare));
    }
}
