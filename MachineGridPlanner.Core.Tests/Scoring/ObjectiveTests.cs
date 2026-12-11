using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Tests.Support;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Scoring
{
    public class ObjectiveTests
    {
        private static readonly Module Quality = TestModules.Make("Quality Module", ModuleShape.Square4_Base, ModuleColor.Yellow);
        private static readonly Module Performance = TestModules.Make("Performance Module", ModuleShape.L4_Base, ModuleColor.Red);
        private static readonly Module Overclock = TestModules.Make("Overclock Module", ModuleShape.P5, ModuleColor.Red);
        private static readonly Module LearningQuality = TestModules.Make("Quality Module", ModuleShape.L3, ModuleColor.Yellow,
            effect1: ItemEffect.LearningAlgorithm, value1: 7);

        private static ObjectiveSettings Settings(StatMode p, StatMode q, StatMode e, double? targetP = null, double? targetQ = null,
            int rankP = 1, int rankQ = 1, int rankE = 1) =>
            new ObjectiveSettings(new[] { p, q, e }, new[] { targetP, targetQ, null }, new[] { rankP, rankQ, rankE });

        // The board holding these modules (one cell each: the score only asks which modules a board holds) and its stats
        private static TierScore Score(ObjectiveSettings settings, IReadOnlyList<Module> modules, double p, double q, double e, params int[] onBoard)
        {
            var board = Board.WithLocked(new int[0]);
            for (var k = 0; k < onBoard.Length; k++) board[k] = (short)onBoard[k];
            var stats = new BoardStats(new Stats(p, q, e), 0, 0, onBoard.Length, 0, 0, 0);
            return new Core.Scoring.Objective(settings, modules, TestModules.Rules).Score(board, stats);
        }

        // A module the player requires outweighs every target and stat: a board without it loses to any board with it
        [Fact]
        public void ARequiredModuleOnTheBoardBeatsEverythingElse()
        {
            var modules = new[] { Quality, Performance };
            var settings = Settings(StatMode.Off, StatMode.Target, StatMode.Off, targetQ: 16);
            var objective = new Core.Scoring.Objective(settings, modules, TestModules.Rules, required: new[] { false, true });
            TierScore ScoreOf(double q, params int[] onBoard)
            {
                var board = Board.WithLocked(new int[0]);
                for (var k = 0; k < onBoard.Length; k++) board[k] = (short)onBoard[k];
                return objective.Score(board, new BoardStats(new Stats(0, q, 0), 0, 0, onBoard.Length, 0, 0, 0));
            }
            Assert.True(ScoreOf(0, 1).CompareTo(ScoreOf(16, 0)) > 0);
            Assert.True(ScoreOf(16, 0, 1).CompareTo(ScoreOf(0, 1)) > 0);
        }

        [Fact]
        public void MeetingATargetBeatsMaximizingMore()
        {
            var modules = new[] { Quality, Quality, Performance, Performance, Performance };
            var settings = Settings(StatMode.Auto, StatMode.Target, StatMode.Off, targetQ: 16);
            var meets = Score(settings, modules, 0, 16, 0, 0, 1);
            var maximizes = Score(settings, modules, 48, 8, 0, 0, 2, 3, 4);
            Assert.True(meets.CompareTo(maximizes) > 0);
        }

        [Fact]
        public void StatsCountInPriorityOrder()
        {
            var modules = new[] { Performance, Quality };
            var performanceFirst = Settings(StatMode.Auto, StatMode.Auto, StatMode.Off, rankP: 1, rankQ: 2);
            Assert.True(Score(performanceFirst, modules, 50, 0, 0, 0).CompareTo(Score(performanceFirst, modules, 40, 100, 0, 0)) > 0);

            var qualityFirst = Settings(StatMode.Auto, StatMode.Auto, StatMode.Off, rankP: 2, rankQ: 1);
            Assert.True(Score(qualityFirst, modules, 40, 100, 0, 0).CompareTo(Score(qualityFirst, modules, 50, 0, 0, 0)) > 0);
        }

        [Fact]
        public void AStatSetOffDoesNotCount()
        {
            var modules = new[] { Performance };
            var settings = Settings(StatMode.Auto, StatMode.Off, StatMode.Off);
            Assert.Equal(0, Score(settings, modules, 16, -50, -90, 0).CompareTo(Score(settings, modules, 16, 30, 40, 0)));
        }

        [Fact]
        public void FewerPiecesWinOnEqualStats()
        {
            var modules = new[] { Quality, Quality, Quality };
            var settings = Settings(StatMode.Off, StatMode.Auto, StatMode.Off);
            Assert.True(Score(settings, modules, 0, 16, 0, 0, 1).CompareTo(Score(settings, modules, 0, 16, 0, 0, 1, 2)) > 0);
        }

        // An Overclock earns more than the piece costs, a still-growing Learning Algorithm module too (engine.ts OVERCLOCK_BONUS, LEARNING_BONUS)
        [Fact]
        public void OverclocksAndLearnersAreWorthHolding()
        {
            var settings = Settings(StatMode.Off, StatMode.Auto, StatMode.Off);
            var withOverclock = new[] { Quality, Overclock };
            Assert.True(Score(settings, withOverclock, 0, 8, 0, 0, 1).CompareTo(Score(settings, withOverclock, 0, 8, 0, 0)) > 0);

            var withLearner = new[] { Quality, LearningQuality };
            Assert.True(Score(settings, withLearner, 0, 8, 0, 0, 1).CompareTo(Score(settings, withLearner, 0, 8, 0, 0)) > 0);
        }

        // A machine held only to targets keeps the least valuable modules that meet them, and does not overshoot
        [Fact]
        public void TargetOnlyMachinesHoldTheLeast()
        {
            var big = TestModules.Make("Refinement Module", ModuleShape.P5, ModuleColor.Yellow);
            var modules = new[] { Quality, Quality, big };
            var settings = Settings(StatMode.Off, StatMode.Target, StatMode.Off, targetQ: 16);
            Assert.True(Score(settings, modules, 0, 16, 0, 0, 1).CompareTo(Score(settings, modules, -10, 31, -18, 2)) > 0);
        }

        [Fact]
        public void SettingsSurviveJson()
        {
            var settings = Settings(StatMode.Target, StatMode.Auto, StatMode.Off, targetP: 49, rankP: 2, rankQ: 1, rankE: 3);
            var back = ObjectiveSettings.FromJson(settings.ToJson());
            Assert.Equal(settings.Modes, back.Modes);
            Assert.Equal(settings.Targets, back.Targets);
            Assert.Equal(settings.Priority, back.Priority);
        }

        // A target typed in the machine's units keeps what the player typed, next to the percent the search uses
        [Fact]
        public void UnitTargetsSurviveJson()
        {
            var settings = new ObjectiveSettings(new[] { StatMode.Target, StatMode.Auto, StatMode.Target }, new double?[] { 200, null, 50 },
                new[] { 1, 1, 1 }, new double?[] { 20, null, null });
            var back = ObjectiveSettings.FromJson(settings.ToJson());
            Assert.Equal(new double?[] { 20, null, null }, back.UnitTargets);
            Assert.Equal(settings.Targets, back.Targets);
        }

        // Settings saved before unit targets had none
        [Fact]
        public void OldSettingsHaveNoUnitTargets()
        {
            var back = ObjectiveSettings.FromJson("{\"modes\":[\"Target\",\"Auto\",\"Off\"],\"targets\":[49,null,null],\"priority\":[1,1,1]}");
            Assert.Equal(new double?[] { null, null, null }, back.UnitTargets);
        }

        [Fact]
        public void DefaultsBecomeSettings()
        {
            var alarm = ObjectiveSettings.FromDefaults(TestModules.Rules.Defaults("Alarm System 1"));
            Assert.Equal(new[] { StatMode.Target, StatMode.Off, StatMode.Off }, alarm.Modes);
            Assert.Equal(49, alarm.Targets[0]);
            var furnace = ObjectiveSettings.FromDefaults(TestModules.Rules.Defaults("Furnace 1"));
            Assert.Equal(new[] { StatMode.Off, StatMode.Auto, StatMode.Auto }, furnace.Modes);
            Assert.Equal(new[] { 1, 1, 1 }, furnace.Priority);
        }
    }
}
