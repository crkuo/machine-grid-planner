using System.Threading;
using ModuleOptimizer.Core.Boards;
using ModuleOptimizer.Core.Scoring;

namespace ModuleOptimizer.Core.Search
{
    /* Several independent searches of one machine at once, each with its own seed and tuning (the website's parallel.ts PRESETS in turn),
     * all offering their best to one record. The main thread calls Poll (every frame or so): it reads the record, runs the stall clock and
     * ends the search when it stalls. The website's migration (a search stuck below the record restarting from it after 5 s) is left out:
     * the stall clock ends a single-machine search within 5 s of its last progress anyway
     */
    public sealed class ParallelSearch
    {
        // Iterations between a worker's checks for cancellation and offers to the record (about 1-2 ms on a desktop CPU)
        private const int Batch = 256;

        private readonly BestRecord record = new BestRecord();
        private readonly StallClock stall;
        private readonly SearchSession reporter;
        private readonly long[] evaluated;
        private readonly TierScore?[] workerBest;
        private readonly object workerGate = new object();
        private volatile bool stopRequested;
        private bool stalled;
        private SearchProgress? final;

        private ParallelSearch(SearchProblem problem, int workers, long nowMs)
        {
            Problem = problem;
            WorkerCount = workers;
            stall = new StallClock(StallWindow.Default, nowMs);
            reporter = new SearchSession(problem, 0, SearchTuning.Default);
            evaluated = new long[workers];
            workerBest = new TierScore?[workers];
        }

        public SearchProblem Problem { get; }
        public int WorkerCount { get; }
        // Workers whose end has reached the main thread
        public int FinishedWorkers { get; private set; }

        // Each worker's own best so far
        public TierScore[] WorkerBestScores
        {
            get
            {
                lock (workerGate)
                {
                    var scores = new System.Collections.Generic.List<TierScore>();
                    foreach (var s in workerBest) if (s.HasValue) scores.Add(s.Value);
                    return scores.ToArray();
                }
            }
        }

        // Call on the main thread
        public static ParallelSearch Start(SearchProblem problem, int workers, IBackgroundRunner runner, int seed, long nowMs)
        {
            if (workers < 1) throw new System.ArgumentOutOfRangeException(nameof(workers), workers, "At least one worker");
            var search = new ParallelSearch(problem, workers, nowMs);
            for (var i = 0; i < workers; i++)
            {
                var index = i;
                var session = new SearchSession(problem, seed + i, SearchTuning.Presets[i % SearchTuning.Presets.Count]);
                runner.Run(token => search.Work(index, session, token), () => search.FinishedWorkers++);
            }
            return search;
        }

        // Ends every worker after its current batch
        public void Stop() => stopRequested = true;

        // Call on the main thread
        public SearchProgress Poll(long nowMs)
        {
            if (final != null) return final;
            var snapshot = record.Snapshot();
            if (snapshot != null && !stalled)
            {
                stall.Observe(snapshot.Score, nowMs);
                if (stall.Due(nowMs))
                {
                    stalled = true;
                    Stop();
                }
            }
            long total = 0;
            for (var i = 0; i < evaluated.Length; i++) total += Interlocked.Read(ref evaluated[i]);
            var stallProgress = stalled ? 1 : snapshot == null ? 0 : stall.Progress(nowMs);

            if (FinishedWorkers < WorkerCount)
                return new SearchProgress(snapshot?.Board, snapshot?.Stats ?? default, snapshot?.Score, total, stallProgress, stalled, false);

            Board? shown = null;
            BoardStats stats = default;
            if (snapshot != null)
            {
                shown = reporter.ForReport(snapshot.Board);
                stats = new BoardStatsCalculator(Problem.Modules).Calculate(shown);
            }
            final = new SearchProgress(shown, stats, snapshot?.Score, total, stallProgress, stalled, true);
            return final;
        }

        private void Work(int index, SearchSession session, CancellationToken token)
        {
            TierScore? offered = null;
            while (!stopRequested && !token.IsCancellationRequested)
            {
                session.Step(Batch);
                Interlocked.Exchange(ref evaluated[index], session.Evaluated);
                var score = session.BestScore;
                if (offered.HasValue && score.CompareTo(offered.Value) <= 0) continue;
                offered = score;
                lock (workerGate) workerBest[index] = score;
                record.Offer(session.Best, session.BestStats, score);
            }
        }
    }
}
