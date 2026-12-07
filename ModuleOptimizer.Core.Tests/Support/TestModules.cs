using ModuleOptimizer.Core.Modules;
using ModuleOptimizer.Core.Rules;
using ModuleOptimizer.Core.Shapes;

namespace ModuleOptimizer.Core.Tests.Support
{
    // Modules built by hand for tests, with the base stats the rules give them
    public static class TestModules
    {
        public static readonly MachineRules Rules = MachineRules.Load();

        public static Module Make(string name, ModuleShape shape, ModuleColor color, long uid = 1,
            ItemEffect effect1 = ItemEffect.None, ItemEffect effect2 = ItemEffect.None, int value1 = 0, int value2 = 0, bool stuck = false)
        {
            var baseStats = BaseStats.Of(shape, color, name, Rules);
            return new Module(uid, shape, color, name, new[] { effect1, effect2 }, new[] { value1, value2 },
                isLocked: stuck || Rules.IsSpecialName(name), isStuck: stuck, baseStats: baseStats);
        }
    }
}
