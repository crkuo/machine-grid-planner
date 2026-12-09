using System;

namespace MachineGridPlanner.Core.Snapshots
{
    // The seed in a Hydroponic System's seed slot: what a cycle of it takes and gives before any module
    public sealed class SeedSnapshot
    {
        public SeedSnapshot(string name, int requiredProgress, int baseHarvest)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            if (requiredProgress < 1) throw new ArgumentOutOfRangeException(nameof(requiredProgress), requiredProgress, "A cycle needs some progress");
            RequiredProgress = requiredProgress;
            BaseHarvest = baseHarvest;
        }

        // In the game's language
        public string Name { get; }
        // HydroponicHelper.GetRequiredProgress: its plant's work with its traits (a fruiting cycle's for an established perennial)
        public int RequiredProgress { get; }
        // HydroponicHelper.GetBaseHarvestQuantity: its plant's harvest with its traits, before Quality
        public int BaseHarvest { get; }
    }
}
