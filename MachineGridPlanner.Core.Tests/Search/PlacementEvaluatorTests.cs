using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Tests.Support;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Search
{
    public class PlacementEvaluatorTests
    {
        private const double Target = 50;

        // Performance held to a target the board is one point short of, so every placement below gains the same capped point
        private static (PlacementEvaluator Evaluator, List<Module> Modules) Near(params Module[] modules)
        {
            var list = modules.ToList();
            var settings = new ObjectiveSettings(new[] { StatMode.Target, StatMode.Off, StatMode.Off }, new double?[] { Target, null, null }, new[] { 1, 1, 1 });
            var objective = new Objective(settings, list, TestModules.Rules);
            return (new PlacementEvaluator(new ModuleTable(list), objective), list);
        }

        private static double At(PlacementEvaluator evaluator, int module, ModuleShape shape, int x, int y) =>
            evaluator.Evaluate(module, x, y, ModuleShapes.Orientations(shape)[0], Board.WithLocked(new int[0]), true,
                1, 1, 1, Target - 1, 0, 0, false);

        private static Module Performance(long uid, ItemEffect effect = ItemEffect.None) =>
            TestModules.Make("Performance Module", ModuleShape.Square4_Base, ModuleColor.Red, uid, effect);

        // Once a target caps what a placement earns, a Top Mount module still goes where its bonus counts
        [Fact]
        public void ATopMountModulePrefersTheTopRow()
        {
            var (evaluator, _) = Near(Performance(1, ItemEffect.TopMount));
            Assert.True(At(evaluator, 0, ModuleShape.Square4_Base, 2, 0) > At(evaluator, 0, ModuleShape.Square4_Base, 2, 2));
        }

        [Fact]
        public void ASideMountModulePrefersTheLeftColumn()
        {
            var (evaluator, _) = Near(Performance(1, ItemEffect.SideMount));
            Assert.True(At(evaluator, 0, ModuleShape.Square4_Base, 0, 2) > At(evaluator, 0, ModuleShape.Square4_Base, 2, 2));
        }

        // Other modules keep off the edges a mount module could use, so taking the top-left first does not crowd it out
        [Fact]
        public void OrdinaryModulesLeaveTheEdgesToMountModules()
        {
            var (evaluator, _) = Near(Performance(1), Performance(2, ItemEffect.TopMount), Performance(3, ItemEffect.SideMount));
            var inside = At(evaluator, 0, ModuleShape.Square4_Base, 2, 2);
            Assert.True(inside > At(evaluator, 0, ModuleShape.Square4_Base, 2, 0));
            Assert.True(inside > At(evaluator, 0, ModuleShape.Square4_Base, 0, 2));
        }

        // Without mount modules in the pool, the edges cost nothing
        [Fact]
        public void WithoutMountModulesTheEdgesAreFree()
        {
            var (evaluator, _) = Near(Performance(1), Performance(2));
            Assert.Equal(At(evaluator, 0, ModuleShape.Square4_Base, 2, 2), At(evaluator, 0, ModuleShape.Square4_Base, 2, 0));
        }
    }
}
