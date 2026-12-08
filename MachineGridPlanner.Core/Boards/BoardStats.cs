using MachineGridPlanner.Core.Modules;

namespace MachineGridPlanner.Core.Boards
{
    // What a board adds up to (useOptimizer.ts calculateBoardStats): the machine's stat totals and the counts the scoring uses
    public readonly struct BoardStats
    {
        public BoardStats(Stats totals, int coveredNodeSides, int negativeContactCount, int placedPieces, int placedAlarms,
            int placedJunk, int placedBlast)
        {
            Totals = totals;
            CoveredNodeSides = coveredNodeSides;
            NegativeContactCount = negativeContactCount;
            PlacedPieces = placedPieces;
            PlacedAlarms = placedAlarms;
            PlacedJunk = placedJunk;
            PlacedBlast = placedBlast;
        }

        public Stats Totals { get; }
        // Node cell sides touching another module (each side counted)
        public int CoveredNodeSides { get; }
        // Of those sides, the ones whose module only takes stats away
        public int NegativeContactCount { get; }
        public int PlacedPieces { get; }
        public int PlacedAlarms { get; }
        public int PlacedJunk { get; }
        public int PlacedBlast { get; }
    }
}
