using System;
using System.Collections.Generic;

namespace MachineGridPlanner.Core.Snapshots
{
    // A machine as the window opened it: what it is, how far it is upgraded, and what sits in its bay. Copied on the main thread
    public sealed class MachineSnapshot
    {
        public MachineSnapshot(string name, string locationPath, int? upgradeStage, IReadOnlyList<PlacedSnapshot> modules,
            IReadOnlyList<int>? blockedCells = null, SeedSnapshot? seed = null)
        {
            BlockedCells = blockedCells;
            Seed = seed;
            Name = name ?? throw new ArgumentNullException(nameof(name));
            LocationPath = locationPath ?? throw new ArgumentNullException(nameof(locationPath));
            UpgradeStage = upgradeStage;
            Modules = modules ?? throw new ArgumentNullException(nameof(modules));
        }

        // Its name with its number, e.g. "Furnace 1": MachineRules reads the type off it
        public string Name { get; }
        public string LocationPath { get; }
        public int? UpgradeStage { get; }
        public IReadOnlyList<PlacedSnapshot> Modules { get; }
        /* The bay's missing cells as the game reports them (row-major, 7 a row), when known. They win over the layout the upgrade stage
         * implies: the stage tag can be missing (a furnace in the player's save has none) while the bay is what the player sees
         */
        public IReadOnlyList<int>? BlockedCells { get; }
        // The seed in a Hydroponic System, when it has one
        public SeedSnapshot? Seed { get; }
    }

    // An item in the bay and the cells it covers (row-major, 7 a row)
    public sealed class PlacedSnapshot
    {
        public PlacedSnapshot(ItemSnapshot item, IReadOnlyList<int> cells)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            Cells = cells ?? throw new ArgumentNullException(nameof(cells));
        }

        public ItemSnapshot Item { get; }
        public IReadOnlyList<int> Cells { get; }
    }

    // Where the game has a Bag module now, when the window opens
    public sealed class CurrentItem
    {
        public CurrentItem(ItemSnapshot item, string locationPath, bool stuckInMachine, string? displayName = null, bool inMachine = false)
        {
            InMachine = inMachine;
            DisplayName = displayName;
            Item = item ?? throw new ArgumentNullException(nameof(item));
            LocationPath = locationPath ?? throw new ArgumentNullException(nameof(locationPath));
            StuckInMachine = stuckInMachine;
        }

        public ItemSnapshot Item { get; }
        // The game's name for the item as it shows it now, in the game's language (none when not read from the game)
        public string? DisplayName { get; }
        public string LocationPath { get; }
        // Stuck in some machine: it cannot be taken out, so it is no candidate anywhere else
        public bool StuckInMachine { get; }
        // In some machine's bay (this one or another): the player may choose to leave it there
        public bool InMachine { get; }
    }
}
