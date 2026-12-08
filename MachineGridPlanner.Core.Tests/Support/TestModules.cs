using System;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Shapes;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Tests.Support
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

        // A module as the website's fixtures write one (its InventoryItem fields); a stuck one carries the stats the game saved on it
        public static Module FromWebsiteItem(JObject p)
        {
            var shape = (ModuleShape)Enum.Parse(typeof(ModuleShape), (string)p["shape"]!);
            var color = (ModuleColor)Enum.Parse(typeof(ModuleColor), (string)p["color"]!);
            var name = (string)p["displayName"]!;
            var effects = p["effects"]!.Select(e => EffectNamed((string)e!)).ToArray();
            var values = p["effectValues"]!.Select(v => (int)v).ToArray();
            var stuck = p["isStuck"] != null && (bool)p["isStuck"]!;
            var baseStats = stuck
                ? new Stats((double)p["baseStats"]!["Performance"]!, (double)p["baseStats"]!["Quality"]!, (double)p["baseStats"]!["Efficiency"]!)
                : BaseStats.Of(shape, color, name, Rules);
            return new Module(null, shape, color, name, effects, values, isLocked: stuck || Rules.IsSpecialName(name), isStuck: stuck, baseStats: baseStats);
        }

        public static ItemEffect EffectNamed(string name) =>
            Enum.GetValues(typeof(ItemEffect)).Cast<ItemEffect>().Single(e => ItemEffects.Name(e) == name);
    }
}
