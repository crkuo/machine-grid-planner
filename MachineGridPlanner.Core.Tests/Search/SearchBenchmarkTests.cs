using System;
using System.Diagnostics;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace MachineGridPlanner.Core.Tests.Search
{
    /* The website's search, 3 runs of 10 s on the real save's modules, against 5 runs of the same search here (golden/bench.json): the
     * median run must meet every target the website met and reach 98% of the website's median on the maximized stats. A single run is
     * too noisy to judge by (on furnace-auto the website itself made 2865 once and 2970 twice). Not a unit test: it takes 150 s and
     * depends on the machine's speed. Run in Release, as the mod ships:
     *   dotnet test MachineGridPlanner.Core.Tests -c Release --filter "Category=Bench"
     */
    [Trait("Category", "Bench")]
    public class SearchBenchmarkTests
    {
        private const double Seconds = 10;
        private const double Share = 0.98;
        private const int Runs = 5;
        private readonly ITestOutputHelper output;

        public SearchBenchmarkTests(ITestOutputHelper output) => this.output = output;

        public static TheoryData<string> Scenarios()
        {
            var data = new TheoryData<string>();
            foreach (var s in (JArray)Golden.Load("bench.json")["scenarios"]!) data.Add((string)s["name"]!);
            return data;
        }

#if DEBUG
        [Theory(Skip = "Benchmark: run in Release (dotnet test -c Release --filter Category=Bench); a Debug build searches about four times slower")]
#else
        [Theory]
#endif
        [MemberData(nameof(Scenarios))]
        public void ReachesTheWebsitesScore(string name)
        {
            var bench = Golden.Load("bench.json");
            var scenario = ((JArray)bench["scenarios"]!).Single(s => (string)s["name"]! == name);
            var modules = ((JArray)bench["inventory"]!).Select(i => TestModules.FromWebsiteItem((JObject)i)).ToList();
            var settings = SettingsOf(scenario);
            var problem = new SearchProblem(modules, Board.WithLocked(TestModules.Rules.LockedCells((int)scenario["tier"]!)), settings,
                TestModules.Rules, (string)scenario["machineType"]!);

            var runs = Enumerable.Range(1, Runs).Select(seed =>
            {
                var session = new SearchSession(problem, seed, SearchTuning.Default);
                var clock = Stopwatch.StartNew();
                while (clock.Elapsed.TotalSeconds < Seconds) session.Step(256);
                var t = session.BestStats.Totals;
                output.WriteLine($"{name} seed {seed}: {session.Evaluated:N0} iterations; P {t.Performance} Q {t.Quality} E {t.Efficiency} -> {session.BestScore}");
                return session;
            }).ToList();
            var objective = runs[0].Objective;
            var myScore = runs.Select(r => r.BestScore).OrderBy(x => x).ElementAt(Runs / 2);

            // The website's runs, scored the same way; the tiebreak tier is left out (it needs the website's boards)
            var websiteScores = ((JArray)scenario["runs"]!).Select(r => objective.Score(Board.WithLocked(new int[0]),
                new BoardStats(StatsOf(r["totals"]!), 0, 0, 0, 0, 0, 0))).ToList();
            foreach (var r in (JArray)scenario["runs"]!) output.WriteLine($"  website {r["totals"]!.ToString(Newtonsoft.Json.Formatting.None)}");

            var ranks = (objective.TierCount - 1) / 2;
            for (var t = 0; t < ranks; t++)
            {
                // Targets: met in every run wherever the website met them in every run
                if (websiteScores.All(w => w[t] == 0))
                    Assert.True(runs.All(r => r.BestScore[t] == 0), $"target tier {t} missed in {runs.Count(r => r.BestScore[t] != 0)} of {Runs} runs");
                // Maximized stats: at least 98% of the website's median
                var median = websiteScores.Select(w => w[ranks + t]).OrderBy(v => v).ElementAt(websiteScores.Count / 2);
                var bar = median - (1 - Share) * Math.Abs(median);
                Assert.True(myScore[ranks + t] >= bar, $"maximized tier {t}: {myScore[ranks + t]}, the website's median {median}, the bar {bar}");
            }
        }

        private static ObjectiveSettings SettingsOf(JToken scenario)
        {
            string[] keys = { "Performance", "Quality", "Efficiency" };
            var modes = keys.Select(k => (bool)scenario["ignore"]![k]! ? StatMode.Off
                : scenario["targets"]![k]!.Type != JTokenType.Null ? StatMode.Target
                : (bool)scenario["maximize"]![k]! ? StatMode.Auto : StatMode.Off).ToArray();
            var targets = keys.Select((k, s) => modes[s] == StatMode.Target ? (double?)scenario["targets"]![k] : null).ToArray();
            return new ObjectiveSettings(modes, targets, new[] { 1, 1, 1 });
        }

        private static Stats StatsOf(JToken t) => new Stats((double)t["Performance"]!, (double)t["Quality"]!, (double)t["Efficiency"]!);
    }
}
