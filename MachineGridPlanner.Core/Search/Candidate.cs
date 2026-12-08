using System.Collections.Generic;
using MachineGridPlanner.Core.Modules;

namespace MachineGridPlanner.Core.Search
{
    // A module the search may use, with what the window calls it and where the player finds it
    public sealed class Candidate
    {
        public Candidate(Module module, string label, long? uid, int? bagNumber, string locationPath, bool locationKnown, IReadOnlyList<int>? startCells)
        {
            Module = module;
            Label = label;
            Uid = uid;
            BagNumber = bagNumber;
            LocationPath = locationPath;
            LocationKnown = locationKnown;
            StartCells = startCells;
        }

        public Module Module { get; }
        // "#3" for a Bag module, "M1" for one in the machine that is not in the Bag: the same on the Layout, the list and the card
        public string Label { get; }
        public long? Uid { get; }
        public int? BagNumber { get; }
        public string LocationPath { get; }
        // False when the game no longer had it as the window opened (LocationPath is then where it was when added)
        public bool LocationKnown { get; }
        // The cells it covers in this machine now (null when it is elsewhere)
        public IReadOnlyList<int>? StartCells { get; }
    }
}
