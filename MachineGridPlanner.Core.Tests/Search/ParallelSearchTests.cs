using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Tests.Support;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Search
{
    public class ParallelSearchTests
    {
        private static SearchProblem Problem(int copies)
        {
            var modules = new List<Module>();
            for (var i = 0; i < copies; i++)
            {
                modules.Add(TestModules.Make("Quality Module", ModuleShape.T4_Base, ModuleColor.Yellow, uid: 10 * i + 1));
                modules.Add(TestModules.Make("Efficiency Module", ModuleShape.Square4_Base, ModuleColor.Green, uid: 10 * i + 2));
                modules.Add(TestModules.Make("Node (Medium)", ModuleShape.Node1x2, ModuleColor.White, uid: 10 * i + 3));
                modules.Add(TestModules.Make("Refinement Module", ModuleShape.C5, ModuleColor.Yellow, uid: 10 * i + 4));
            }
            var settings = new ObjectiveSettings(new[] { StatMode.Off, StatMode.Auto, StatMode.Auto }, new double?[3], new[] { 1, 1, 1 });
            return new SearchProblem(modules, Board.WithLocked(TestModules.Rules.LockedCells(1)), settings, TestModules.Rules, "Furnace 1");
        }

        private static void Until(Func<bool> condition, int timeoutMs, TaskBackgroundRunner runner)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"Not within {timeoutMs} ms");
                Thread.Sleep(5);
                runner.Pump();
            }
        }

        // The record is the best any worker found: no worker's own best beats it
        [Fact]
        public void KeepsTheBestOfEveryWorker()
        {
            var runner = new TaskBackgroundRunner();
            var search = ParallelSearch.Start(Problem(4), workers: 4, runner, seed: 1, nowMs: 0);
            Until(() => search.Poll(1).Evaluated > 20000, 10000, runner);
            search.Stop();
            Until(() => runner.Running == 0, 2000, runner);
            var progress = search.Poll(2);
            Assert.True(progress.Finished);
            Assert.NotNull(progress.Best);
            Assert.All(search.WorkerBestScores, s => Assert.True(s.CompareTo(progress.BestScore!.Value) <= 0));
            BoardChecks.AssertValid(progress.Best!, search.Problem);
        }

        [Fact]
        public void StopsWithinTwoHundredMilliseconds()
        {
            var runner = new TaskBackgroundRunner();
            var search = ParallelSearch.Start(Problem(8), workers: 4, runner, seed: 1, nowMs: 0);
            Until(() => runner.Running == 4 && search.Poll(1).Evaluated > 0, 5000, runner);
            var clock = Stopwatch.StartNew();
            search.Stop();
            Until(() => runner.Running == 0, 1000, runner);
            Assert.True(clock.ElapsedMilliseconds < 200, $"took {clock.ElapsedMilliseconds} ms");
        }

        // When the game turns the mod off it cancels the work; the search ends with what it has
        [Fact]
        public void EndsWhenTheGameCancels()
        {
            var runner = new TaskBackgroundRunner();
            var search = ParallelSearch.Start(Problem(4), workers: 2, runner, seed: 1, nowMs: 0);
            Until(() => search.Poll(1).Evaluated > 0, 5000, runner);
            runner.DisableMod();
            Until(() => runner.Running == 0, 1000, runner);
            runner.Pump();
            // The game sends no onFinished for cancelled work; the search knows its workers have ended all the same
            Assert.Equal(0, runner.PostedToMainThread);
            var progress = search.Poll(2);
            Assert.True(progress.Finished);
            Assert.Null(progress.Error);
        }

        // No significant progress for the stall window: it stops by itself and says so
        [Fact]
        public void FinishesWhenStalled()
        {
            var runner = new TaskBackgroundRunner();
            var search = ParallelSearch.Start(Problem(1), workers: 2, runner, seed: 1, nowMs: 0);
            Until(() => search.Poll(0).Evaluated > 5000, 5000, runner);
            var now = 0L;
            Until(() => search.Poll(now += 1000).Finished, 5000, runner);
            var progress = search.Poll(now);
            Assert.True(progress.Stalled);
            Assert.Null(progress.Error);
            Assert.Equal(1, progress.StallProgress);
            Until(() => runner.Running == 0, 1000, runner);
        }

        // A worker that throws ends the search: the error reaches the window, the other workers stop, and the game still logs it
        [Fact]
        public void AFailingWorkerEndsTheSearchWithItsError()
        {
            var runner = new TaskBackgroundRunner();
            var search = ParallelSearch.Start(Problem(2), workers: 3, runner, seed: 1, nowMs: 0,
                beforeBatch: (worker, batch) => { if (worker == 1 && batch == 5) throw new InvalidOperationException("worker 1 broke"); });
            Until(() => runner.Running == 0, 2000, runner);
            var progress = search.Poll(1);
            Assert.True(progress.Finished);
            Assert.Equal("worker 1 broke", progress.Error?.Message);
            Assert.Contains(runner.Logged, e => e.Message == "worker 1 broke");
        }

        // A mod the game is not running gets no workers: that is an error for the caller, not a search that never ends
        [Fact]
        public void NoWorkerStartedIsAnError()
        {
            var runner = new TaskBackgroundRunner();
            runner.DisableMod();
            Assert.Throws<InvalidOperationException>(() => ParallelSearch.Start(Problem(1), workers: 2, runner, seed: 1, nowMs: 0));
        }

        // One worker gives exactly what one SearchSession gives with the same seed, tuning and iterations
        [Fact]
        public void OneWorkerIsOneSession()
        {
            var runner = new TaskBackgroundRunner();
            var problem = Problem(3);
            var search = ParallelSearch.Start(problem, workers: 1, runner, seed: 42, nowMs: 0);
            Until(() => search.Poll(1).Evaluated > 3000, 5000, runner);
            search.Stop();
            Until(() => runner.Running == 0, 1000, runner);
            var progress = search.Poll(2);
            var session = new SearchSession(problem, 42, SearchTuning.Presets[0]);
            session.Step((int)progress.Evaluated);
            Assert.Equal(0, session.BestScore.CompareTo(progress.BestScore!.Value));
        }

        // The mod may not start threads: Core leaves that to the runner the game gives it
        [Fact]
        public void CoreStartsNoThreads()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "MachineGridPlanner.Core"))) dir = dir.Parent;
            Assert.NotNull(dir);
            var sources = Directory.GetFiles(Path.Combine(dir!.FullName, "MachineGridPlanner.Core"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
            Assert.True(sources.Count() > 10, "Core sources not found");
            string[] banned = { "System.Threading.Tasks", "Task.Run", "new Thread", "ThreadPool", "Parallel.", "System.Threading.Timer", "new Timer" };
            var hits = sources.SelectMany(f => File.ReadAllLines(f).Select((line, i) => (f, i, line)))
                .Where(x => banned.Any(b => x.line.Contains(b)) && !x.line.TrimStart().StartsWith("//") && !x.line.TrimStart().StartsWith("*"))
                .Select(x => $"{Path.GetFileName(x.f)}:{x.i + 1}: {x.line.Trim()}").ToList();
            Assert.True(hits.Count == 0, string.Join("\n", hits));
        }
    }
}
