using System;
using System.Collections.Generic;

namespace ModuleOptimizer.Core.Snapshots
{
    // A machine as the window opened it: what it is, how far it is upgraded, and what sits in its bay. Copied on the main thread
    public sealed class MachineSnapshot
    {
        public MachineSnapshot(string name, string locationPath, int? upgradeStage, IReadOnlyList<PlacedSnapshot> modules)
        {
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
        public CurrentItem(ItemSnapshot item, string locationPath, bool stuckInMachine)
        {
            Item = item ?? throw new ArgumentNullException(nameof(item));
            LocationPath = locationPath ?? throw new ArgumentNullException(nameof(locationPath));
            StuckInMachine = stuckInMachine;
        }

        public ItemSnapshot Item { get; }
        public string LocationPath { get; }
        // Stuck in some machine: it cannot be taken out, so it is no candidate anywhere else
        public bool StuckInMachine { get; }
    }
}
