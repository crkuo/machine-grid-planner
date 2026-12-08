using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Scoring;

namespace MachineGridPlanner.Core.Search
{
    // Where a parallel search stands, for the window
    public sealed class SearchProgress
    {
        public SearchProgress(Board? best, BoardStats stats, TierScore? bestScore, long evaluated, double stallProgress, bool stalled, bool finished,
            System.Exception? error)
        {
            Best = best;
            Stats = stats;
            BestScore = bestScore;
            Evaluated = evaluated;
            StallProgress = stallProgress;
            Stalled = stalled;
            Finished = finished;
            Error = error;
        }

        // The best board so far (null before the first); once finished, as it should be shown (SearchSession.ForReport)
        public Board? Best { get; }
        public BoardStats Stats { get; }
        // How the search scored its best board
        public TierScore? BestScore { get; }
        // Iterations of every worker together
        public long Evaluated { get; }
        // 0 right after significant progress, 1 when the stall ends the search
        public double StallProgress { get; }
        // It ended because it stopped getting anywhere (not stopped by the player or the game)
        public bool Stalled { get; }
        // Every worker has ended: Best will not change any more
        public bool Finished { get; }
        // The first exception a worker threw (it also ended the search); the window shows it, the game has logged it
        public System.Exception? Error { get; }
    }
}
