using MachineGridPlanner.Core.Snapshots;

namespace MachineGridPlanner.Core.Bags
{
    /* One module in the player's Bag: its #number (what the Layout and the placement list call it), its uid (how the window finds the
     * real item again), the item as it was when added (the window may open far from it), and where it was
     */
    public sealed class BagEntry
    {
        public BagEntry(int number, long uid, ItemSnapshot snapshot, string locationPath)
        {
            Number = number;
            Uid = uid;
            Snapshot = snapshot;
            LocationPath = locationPath;
        }

        public int Number { get; }
        public long Uid { get; }
        public ItemSnapshot Snapshot { get; }
        public string LocationPath { get; }
    }
}
