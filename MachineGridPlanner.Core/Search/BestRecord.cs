using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Scoring;

namespace MachineGridPlanner.Core.Search
{
    /* The best board any search thread has found: workers Offer theirs, the main thread takes a Snapshot. Holds its own copies, so a
     * worker may go on changing the board it offered
     */
    public sealed class BestRecord
    {
        private readonly object gate = new object();
        private Board? board;
        private BoardStats stats;
        private TierScore score;

        // True when it beats the record, which it then becomes
        public bool Offer(Board candidate, BoardStats candidateStats, TierScore candidateScore)
        {
            lock (gate)
            {
                if (board != null && candidateScore.CompareTo(score) <= 0) return false;
                board = candidate.Clone();
                stats = candidateStats;
                score = candidateScore;
                return true;
            }
        }

        // A copy of the record, or null before any offer
        public Entry? Snapshot()
        {
            lock (gate) return board == null ? null : new Entry(board.Clone(), stats, score);
        }

        public sealed class Entry
        {
            public Entry(Board board, BoardStats stats, TierScore score)
            {
                Board = board;
                Stats = stats;
                Score = score;
            }

            public Board Board { get; }
            public BoardStats Stats { get; }
            public TierScore Score { get; }
        }
    }
}
