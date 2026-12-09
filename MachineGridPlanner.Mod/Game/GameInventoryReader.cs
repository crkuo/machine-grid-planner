using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Snapshots;

namespace MachineGridPlanner.Mod.Game
{
    /* The one place that reads the game's items (docs/game-api.md), copying them into the snapshots Core works on. Main thread only.
     * Tags are copied from state.dict as they are, disabled ones included, because a save does the same: a machine's upgrade stage can
     * sit in a disabled tag and still hold (the printer of save 13 has stage 2 there)
     */
    public sealed class GameInventoryReader
    {
        private const string UpgradeStageTag = "MODULE_UPGRADE_STAGE_INT";
        private const int BoardWidth = 7;
        private readonly MachineRules rules;

        public GameInventoryReader(MachineRules rules) => this.rules = rules;

        public ItemSnapshot ReadItem(GameItem item)
        {
            var keys = new List<string>();
            var values = new List<TagValue?>();
            var dict = item.state?.dict;
            if (dict != null)
                foreach (var pair in dict)
                {
                    keys.Add(pair.Key);
                    var t = pair.Value;
                    values.Add(t == null ? null : new TagValue(t.identifier, t.valueString, t.valueInt, t.valueBool, t.valueEnabled));
                }
            return new ItemSnapshot(item.uniqueId == 0 ? (long?)null : item.uniqueId, item.identifier, item.name,
                item.itemTypes?.ToList() ?? new List<string>(), keys, values, ReadShape(item.shape));
        }

        // Null when the item has no module bay
        public MachineSnapshot? ReadMachine(GameItem machine)
        {
            var bay = ModuleBay(machine);
            if (bay == null) return null;
            var placed = new List<PlacedSnapshot>();
            foreach (var child in bay.childItems)
                placed.Add(new PlacedSnapshot(ReadItem(child), CellsOf(child.modifiedShape)));
            return new MachineSnapshot(MachineName(machine), PathIncluding(machine), UpgradeStage(machine), placed, BlockedCells(bay), Seed(machine));
        }

        // The seed in a Hydroponic System's seed slot (MachineHydroponic.GetInputSlot, with its cast checked); null for any other machine
        private static SeedSnapshot? Seed(GameItem machine)
        {
            if (!machine.IsTag(MachineHydroponic.HYDROPONIC_MACHINE_TAG)) return null;
            var seed = (MachineHelper.GetBodyStorage(machine, 3) as GameSlotInventory)?.childItem;
            if (seed == null) return null;
            return new SeedSnapshot(SeedName(seed), HydroponicHelper.GetRequiredProgress(seed), HydroponicHelper.GetBaseHarvestQuantity(seed));
        }

        /* A seed that started growing has the game's status written into its name (MachineHydroponic: mech_hydroponic_growing_prefix
         * around the old name, "正在生長：…"). The template is filled with a marker to learn what goes before and after the name
         */
        private static string SeedName(GameItem seed)
        {
            const string Marker = "\u0001";
            var name = DisplayName(seed);
            var template = LocHelper.GetLocalizedMechanic("mech_hydroponic_growing_prefix", Marker);
            var at = template.IndexOf(Marker, System.StringComparison.Ordinal);
            if (at < 0) return name;
            string before = template.Substring(0, at), after = template.Substring(at + Marker.Length);
            return name.Length > before.Length + after.Length && name.StartsWith(before, System.StringComparison.Ordinal) &&
                name.EndsWith(after, System.StringComparison.Ordinal)
                ? name.Substring(before.Length, name.Length - before.Length - after.Length)
                : name;
        }

        public bool HasModuleBay(GameItem item) => ModuleBay(item) != null;

        /* MachineHelper.GetModuleInv casts the second body storage to a grid without checking, and throws on the many items whose second
         * storage is something else; this is the same lookup with the cast checked
         */
        private static GameGridInventory? ModuleBay(GameItem item) => MachineHelper.GetBodyStorage(item, 1) as GameGridInventory;

        // Where the item sits, outermost first, e.g. "Hyper-tech Storage > 3D Printer" (in the game's language)
        public string LocationPath(GameItem item)
        {
            var parts = new List<string>();
            var inventory = item.parentInventory;
            for (var depth = 0; inventory != null && depth < 32; depth++)
            {
                var parent = inventory.GetParentItem();
                if (parent == null) break;
                parts.Add(DisplayName(parent));
                inventory = parent.parentInventory;
            }
            parts.Reverse();
            return string.Join(" > ", parts);
        }

        // The machine's own place, itself last: what a module in its bay shows as its location
        public string PathIncluding(GameItem item)
        {
            var outer = LocationPath(item);
            return outer.Length > 0 ? outer + " > " + DisplayName(item) : DisplayName(item);
        }

        // A module stuck in a machine's bay cannot be taken out, so the optimizer cannot move it elsewhere
        public bool IsStuckInMachine(GameItem item, ItemSnapshot snapshot) => IsInMachine(item) && ModuleDecoder.HasStuckTag(snapshot);

        // In some machine's bay
        public static bool IsInMachine(GameItem item) => item.parentInventory != null && MachineHelper.IsModuleBay(item.parentInventory);

        // Every item the player owns, by unique id
        public Dictionary<long, GameItem> OwnedById()
        {
            var byId = new Dictionary<long, GameItem>();
            if (PlayerStore.Instance == null) return byId;
            foreach (var item in PlayerStore.Instance.FindAllItem())
                if (item != null && item.uniqueId != 0) byId[item.uniqueId] = item;
            return byId;
        }

        // The English name Core's rules know the machine by ("3D Printer"), or what the game shows when the rules do not know it
        public string MachineName(GameItem machine) => rules.NameOf(machine.identifier) ?? DisplayName(machine);

        public static string DisplayName(GameItem item) => item.GetDisplayName() ?? item.identifier ?? "?";

        private static int? UpgradeStage(GameItem machine)
        {
            var dict = machine.state?.dict;
            return dict != null && dict.TryGetValue(UpgradeStageTag, out var tag) && tag != null ? tag.valueInt : (int?)null;
        }

        // The 7x5 cells the bay does not have: outside its shape (the Evaporator's is 4x4) or marked 1 in it
        private static IReadOnlyList<int> BlockedCells(GameGridInventory bay)
        {
            var shape = bay.inventoryShape;
            var blocked = new List<int>();
            for (var y = 0; y < 5; y++)
                for (var x = 0; x < BoardWidth; x++)
                    if (shape == null || x >= shape.width || y >= shape.height || shape.GetLocal(x, y) != 0) blocked.Add(y * BoardWidth + x);
            return blocked;
        }

        private static ItemShape? ReadShape(GridShape? shape)
        {
            if (shape == null) return null;
            var data = new List<int>(shape.width * shape.height);
            for (var y = 0; y < shape.height; y++)
                for (var x = 0; x < shape.width; x++)
                    data.Add(shape.GetLocal(x, y));
            return new ItemShape(shape.width, data);
        }

        // The bay cells the item covers, row-major with 7 a row (the game has already applied rotation and flip)
        private static IReadOnlyList<int> CellsOf(GridShape shape)
        {
            var cells = new List<int>();
            for (var y = shape.minY; y <= shape.maxY; y++)
                for (var x = shape.minX; x <= shape.maxX; x++)
                    if (shape.Get(x, y) != 0) cells.Add(y * BoardWidth + x);
            return cells;
        }
    }
}
