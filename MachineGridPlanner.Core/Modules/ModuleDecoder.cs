using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Snapshots;

namespace MachineGridPlanner.Core.Modules
{
    /* Turns an item into a module the optimizer can place, as the website's save importer does (SaveFileImporter.tsx, the module loop
     * and getShapeFromData), checked case by case against golden/decode*.json. Where the item sits is the caller's business: whether
     * it is stuck in a machine comes in as `stuck`, and a module inside a locked crate must not be passed in at all
     */
    public sealed class ModuleDecoder
    {
        private readonly MachineRules rules;

        public ModuleDecoder(MachineRules rules) => this.rules = rules ?? throw new ArgumentNullException(nameof(rules));

        // Whether the item is a module the player could add to the Bag (a loose one: a stuck module never leaves its machine)
        public bool IsModule(ItemSnapshot item) => Decode(item, stuck: false) != null;

        // The module, or null when the item is not one the optimizer places
        public Module? Decode(ItemSnapshot item, bool stuck)
        {
            var name = rules.NameOf(item.Identifier) ?? item.Name ?? "";
            var nameLower = name.ToLowerInvariant();
            if (!LooksLikeModule(item, nameLower) && !stuck) return null;
            if (TagOn(item, "ITEM_BEHIND_LOCK_TAG")) return null;

            var machineModule = rules.IsMachineModuleName(name);
            var color = ColorOf(nameLower, machineModule);
            // Only nodes are plain white: other items that say "module" (the Blender's chem modules...) are not optimizer pieces
            if (color == ModuleColor.White && !nameLower.Contains("node"))
            {
                if (!stuck) return null;
                color = ModuleColor.Grey;
            }

            var highTier = IsHighTier(nameLower);
            var shape = ShapeOf(item, highTier, machineModule);
            if (shape == null) return null;

            var effects = EffectsOf(item);
            var performance = IntValue(item, "BONUS_PERCENTAGE_PERFORMANCE_INT");
            var quality = IntValue(item, "BONUS_PERCENTAGE_QUALITY_INT");
            var efficiency = IntValue(item, "BONUS_PERCENTAGE_EFFICIENCY_INT");
            var computedBase = BaseStats.Of(shape.Value, color, name, rules);
            var values = EffectValuesOf(effects, color, computedBase, performance, quality, efficiency);

            return new Module(
                uid: item.UniqueId,
                shape: shape.Value,
                color: color,
                displayName: name,
                effects: effects,
                effectValues: values,
                isLocked: stuck || rules.IsSpecialName(name),
                isStuck: stuck,
                // A stuck module's stats are the ones the game saved on it
                baseStats: stuck ? new Stats(performance ?? 0, quality ?? 0, efficiency ?? 0) : computedBase);
        }

        // Whether a module in a machine is stuck there (the game will not let it out): its MODULE_STUCK_TAG is on
        public static bool HasStuckTag(ItemSnapshot item) => TagOn(item, "MODULE_STUCK_TAG");

        private static bool LooksLikeModule(ItemSnapshot item, string nameLower)
        {
            var allKeys = (string.Join(" ", item.Keys) + " " + string.Join(" ", item.Values.Select(v => v?.Text ?? ""))).ToUpperInvariant();
            var types = string.Join(" ", item.ItemTypes).ToUpperInvariant();
            var tagged = allKeys.Contains("MODULE") || (allKeys.Contains("BONUS_PERCENTAGE_PERFORMANCE_INT") && types.Contains("MODULE"));
            var named = nameLower.Contains("module") || nameLower.Contains("node") || nameLower.Contains("core")
                || nameLower.Contains("alarm transmitter module") || nameLower.Contains("(junk processing)") || nameLower.Contains("(blast)");
            var broken = nameLower.Contains("ruined") || nameLower.Contains("corrupted");
            return tagged && named && !broken && !nameLower.Contains("extractor") && !nameLower.Contains("expansion");
        }

        private static bool IsHighTier(string nameLower) =>
            nameLower.Contains("overclock") || nameLower.Contains("refinement") || nameLower.Contains("eco")
            || nameLower.Contains("streamlining") || nameLower.Contains("uncapped");

        private static ModuleColor ColorOf(string nameLower, bool machineModule)
        {
            if (machineModule) return ModuleColor.Grey;
            if (nameLower.Contains("performance") || nameLower.Contains("overclock")) return ModuleColor.Red;
            if (nameLower.Contains("quality") || nameLower.Contains("refinement")) return ModuleColor.Yellow;
            if (nameLower.Contains("efficiency") || nameLower.Contains("eco") || nameLower.Contains("streamlining")) return ModuleColor.Green;
            if (nameLower.Contains("neural core")) return ModuleColor.Purple;
            if (nameLower.Contains("alarm transmitter")) return ModuleColor.DarkRed;
            if (nameLower.Contains("(junk processing)") || nameLower.Contains("(blast)")) return ModuleColor.Grey;
            return ModuleColor.White;
        }

        // The shape from the item's cells; null when the item has no cells at all
        private static ModuleShape? ShapeOf(ItemSnapshot item, bool highTier, bool machineModule)
        {
            var data = item.Shape?.Data;
            var width = item.Shape?.Width;
            if (data == null || width == null) return null;

            var cells = new List<(int X, int Y)>();
            for (var i = 0; i < data.Count; i++)
                if (data[i] == 1) cells.Add((i % width.Value, i / width.Value));
            var blocks = cells.Count;

            // Two cells is a node, except for the 1x2 machine modules (Dream Cap Nightmare, Smuggler)
            if (machineModule && blocks == 2) return ModuleShape.Line2;
            if (blocks <= 2) return ModuleShape.Node1x2;
            return ModuleShapes.ShapeOf(cells, highTier) ?? blocks switch
            {
                3 => ModuleShape.L3,
                4 => highTier ? ModuleShape.L4_High : ModuleShape.L4_Base,
                _ => ModuleShape.P5,
            };
        }

        // The two effect slots; when neither slot tag names one, the first two effects found anywhere in the item's tags
        private static ItemEffect[] EffectsOf(ItemSnapshot item)
        {
            var first = ParseEffect(TextValue(item, "MODULE_EFFECT1_TAG"));
            var second = ParseEffect(TextValue(item, "MODULE_EFFECT2_TAG"));
            if (first != ItemEffect.None || second != ItemEffect.None) return new[] { first, second };

            var found = item.Keys.Concat(item.Values.Select(v => v?.Text ?? ""))
                .Select(tag => ParseEffect(tag.ToUpperInvariant()))
                .Where(e => e != ItemEffect.None)
                .Distinct()
                .Take(2)
                .ToList();
            return new[] { found.Count > 0 ? found[0] : ItemEffect.None, found.Count > 1 ? found[1] : ItemEffect.None };
        }

        private static ItemEffect ParseEffect(string? tag)
        {
            if (string.IsNullOrEmpty(tag)) return ItemEffect.None;
            if (tag!.Contains("PREMIUM")) return ItemEffect.Premium;
            if (tag.Contains("INFERIOR")) return ItemEffect.Inferior;
            if (tag.Contains("OVERVOLTED")) return ItemEffect.Overcharged;
            if (tag.Contains("DEGRADING")) return ItemEffect.Degrading;
            if (tag.Contains("NEGATIVE_FEEDBACK")) return ItemEffect.NegativeFeedback;
            if (tag.Contains("RECEIVER")) return ItemEffect.Receiver;
            if (tag.Contains("SIDE_MOUNT")) return ItemEffect.SideMount;
            if (tag.Contains("TOP_MOUNT")) return ItemEffect.TopMount;
            if (tag.Contains("LEARN")) return ItemEffect.LearningAlgorithm;
            return ItemEffect.None;
        }

        /* A Learning Algorithm's or Degrading's strength is the module's own stat as the game saved it (the one its color raises);
         * any other effect's is twice the largest positive base stat
         */
        private static int[] EffectValuesOf(ItemEffect[] effects, ModuleColor color, Stats computedBase, int? performance, int? quality, int? efficiency)
        {
            int? primary = color switch
            {
                ModuleColor.Red or ModuleColor.Purple => performance,
                ModuleColor.Yellow => quality,
                ModuleColor.Green => efficiency,
                _ => null,
            };
            var saved = primary.HasValue ? Math.Abs(primary.Value) : 0;
            var maxPositive = Math.Max(Math.Max(Math.Max(computedBase.Performance, 0), Math.Max(computedBase.Quality, 0)), Math.Max(computedBase.Efficiency, 0));
            var doubled = (int)Math.Floor(maxPositive * 2);
            return effects.Select(e => e == ItemEffect.LearningAlgorithm || e == ItemEffect.Degrading ? saved : doubled).ToArray();
        }

        // Whether a tag is on: listed in the keys, its value not disabled
        private static bool TagOn(ItemSnapshot item, string key)
        {
            var i = IndexOf(item.Keys, key);
            if (i == -1) return false;
            var value = i < item.Values.Count ? item.Values[i] : null;
            return value?.Enabled != false;
        }

        /* A tag's string, upper-cased: the value at the key's index, or else the first value that names the key itself. A value at the
         * index wins even when it is empty, as on the website
         */
        private static string? TextValue(ItemSnapshot item, string key)
        {
            var i = IndexOf(item.Keys, key);
            if (i != -1 && i < item.Values.Count && item.Values[i] != null) return item.Values[i]!.Text?.ToUpperInvariant();
            var named = item.Values.FirstOrDefault(v => v?.Identifier == key);
            return string.IsNullOrEmpty(named?.Text) ? "" : named!.Text!.ToUpperInvariant();
        }

        // A tag's number, found the same way as TextValue
        private static int? IntValue(ItemSnapshot item, string key)
        {
            var i = IndexOf(item.Keys, key);
            if (i != -1 && i < item.Values.Count && item.Values[i] != null) return item.Values[i]!.Number;
            return item.Values.FirstOrDefault(v => v?.Identifier == key)?.Number;
        }

        private static int IndexOf(IReadOnlyList<string> keys, string key)
        {
            for (var i = 0; i < keys.Count; i++)
                if (keys[i] == key) return i;
            return -1;
        }
    }
}
