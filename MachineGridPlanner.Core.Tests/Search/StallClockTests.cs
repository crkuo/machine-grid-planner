using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Search
{
    // Scores here have one priority rank: [target, maximized, tiebreak]
    public class StallClockTests
    {
        private static TierScore S(double target, double maximized, double tiebreak = 0) => new TierScore(new[] { target, maximized, tiebreak });

        [Fact]
        public void StallsAfterHalfTheRunNeverUnderTwoOrOverFiveSeconds()
        {
            var clock = new StallClock(StallWindow.Default, startMs: 0);
            clock.Observe(S(0, 100), nowMs: 0);
            // Early on the 2 s floor applies
            Assert.False(clock.Due(1999));
            Assert.True(clock.Due(2000));

            // Progress at 6 s: half of 6 s is 3 s, so due at 6 + 3.x s (the threshold keeps growing with the run, up to 5 s)
            clock.Observe(S(0, 200), nowMs: 6000);
            Assert.False(clock.Due(9000));
            Assert.True(clock.Due(12000));

            // Late in a long run the 5 s ceiling applies
            clock.Observe(S(0, 400), nowMs: 60000);
            Assert.False(clock.Due(64999));
            Assert.True(clock.Due(65000));
        }

        [Fact]
        public void OnlySignificantProgressRestartsTheClock()
        {
            var clock = new StallClock(StallWindow.Default, startMs: 0);
            clock.Observe(S(-10000, 1000), nowMs: 0);
            // +0.4% of the maximized score: under MAX_PROGRESS_SHARE (0.5%)
            clock.Observe(S(-10000, 1004), nowMs: 1500);
            Assert.True(clock.Due(2000));
            // A better tiebreak alone never counts
            clock.Observe(S(-10000, 1000, 50), nowMs: 1900);
            Assert.True(clock.Due(2000));
            // Closing 10% of a target's gap is not enough (TARGET_PROGRESS_SHARE 20%)
            clock.Observe(S(-9000, 1000), nowMs: 1950);
            Assert.True(clock.Due(2000));
            // Closing 30% is
            clock.Observe(S(-7000, 1000), nowMs: 1990);
            Assert.False(clock.Due(2000));
            Assert.True(clock.Due(3990));
            // +1% of the maximized score is too
            clock.Observe(S(-7000, 1010), nowMs: 3000);
            Assert.False(clock.Due(3990));
        }

        [Fact]
        public void ProgressRunsFromZeroToOne()
        {
            var clock = new StallClock(StallWindow.Default, startMs: 0);
            clock.Observe(S(0, 100), nowMs: 0);
            Assert.Equal(0, clock.Progress(0));
            Assert.Equal(0.5, clock.Progress(1000), 6);
            Assert.Equal(1, clock.Progress(2000));
            Assert.Equal(1, clock.Progress(100000));
        }

        [Fact]
        public void TheWindowIsAParameter()
        {
            var clock = new StallClock(new StallWindow(minMs: 500, maxMs: 1000, afterShare: 0.5), startMs: 0);
            clock.Observe(S(0, 100), nowMs: 0);
            Assert.True(clock.Due(500));
            clock.Observe(S(0, 200), nowMs: 30000);
            Assert.True(clock.Due(31000));
        }

        [Fact]
        public void SignificantMatchesTheWebsite()
        {
            // A worse first changed tier is not progress
            Assert.False(StallClock.Significant(S(-1, 100), S(0, 0), 0.2));
            // Meeting a target is
            Assert.True(StallClock.Significant(S(0, 0), S(-100, 0), 0.2));
            // Any progress on a target with share 0
            Assert.True(StallClock.Significant(S(-99, 0), S(-100, 0), 0));
            // A maximized tier from zero needs 0.5% of max(whole, 1)
            Assert.True(StallClock.Significant(S(0, 0.005), S(0, 0), 0.2));
            Assert.False(StallClock.Significant(S(0, 0.004), S(0, 0), 0.2));
            Assert.False(StallClock.Significant(S(0, 0), S(0, 0), 0.2));
        }
    }
}
