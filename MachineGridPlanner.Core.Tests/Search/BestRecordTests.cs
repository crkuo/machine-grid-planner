using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Search
{
    public class BestRecordTests
    {
        private static TierScore S(double v) => new TierScore(new[] { v, 0.0 });

        private static Board BoardMarked(int value)
        {
            var board = Board.WithLocked(new int[0]);
            board[0] = (short)value;
            return board;
        }

        private static BoardStats StatsOf(double p) => new BoardStats(new Stats(p, 0, 0), 0, 0, 1, 0, 0, 0);

        [Fact]
        public void KeepsTheBestAndRefusesWorse()
        {
            var record = new BestRecord();
            Assert.Null(record.Snapshot());
            Assert.True(record.Offer(BoardMarked(1), StatsOf(1), S(10)));
            Assert.False(record.Offer(BoardMarked(2), StatsOf(2), S(5)));
            Assert.False(record.Offer(BoardMarked(3), StatsOf(3), S(10)));
            var best = record.Snapshot()!;
            Assert.Equal(1, best.Board[0]);
            Assert.Equal(1, best.Stats.Totals.Performance);
            Assert.Equal(0, best.Score.CompareTo(S(10)));
        }

        // The record holds its own copy: a worker reusing its board afterwards changes nothing
        [Fact]
        public void HoldsACopy()
        {
            var record = new BestRecord();
            var board = BoardMarked(1);
            record.Offer(board, StatsOf(1), S(10));
            board[0] = 7;
            Assert.Equal(1, record.Snapshot()!.Board[0]);
            record.Snapshot()!.Board[0] = 9;
            Assert.Equal(1, record.Snapshot()!.Board[0]);
        }

        [Fact]
        public async Task ManyThreadsKeepTheHighest()
        {
            var record = new BestRecord();
            var offers = Enumerable.Range(0, 8).Select(t => Task.Run(() =>
            {
                for (var i = 0; i < 2000; i++) record.Offer(BoardMarked(t * 2000 + i), StatsOf(i), S((i * 7919 + t * 104729) % 16001));
            })).ToArray();
            await Task.WhenAll(offers);
            var best = record.Snapshot()!;
            var highest = Enumerable.Range(0, 8).SelectMany(t => Enumerable.Range(0, 2000).Select(i => (i * 7919 + t * 104729) % 16001)).Max();
            Assert.Equal(highest, best.Score[0]);
            // The board is the one offered with that score
            var t0 = best.Board[0] / 2000;
            var i0 = best.Board[0] % 2000;
            Assert.Equal(highest, (i0 * 7919 + t0 * 104729) % 16001);
            Assert.Equal(i0, best.Stats.Totals.Performance);
        }
    }
}
