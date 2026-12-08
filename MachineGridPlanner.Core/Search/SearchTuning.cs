using System.Collections.Generic;

namespace MachineGridPlanner.Core.Search
{
    // Knobs of the search (engine.ts EngineTuning); the defaults are the website's
    public sealed class SearchTuning
    {
        public SearchTuning(int tournament = 4, int ruinMax = 3, int stagnationLimit = 150, int repackOneIn = 4, int swapOneIn = 6,
            int relayoutOneIn = 0, bool polish = true)
        {
            Tournament = tournament;
            RuinMax = ruinMax;
            StagnationLimit = stagnationLimit;
            RepackOneIn = repackOneIn;
            SwapOneIn = swapOneIn;
            RelayoutOneIn = relayoutOneIn;
            Polish = polish;
        }

        // How many pool entries a draw looks at before taking the best of them
        public int Tournament { get; }
        // Most pieces an ordinary ruin takes off the board
        public int RuinMax { get; }
        // Iterations without improvement before a big ruin
        public int StagnationLimit { get; }
        // One rebuild in so many moves the board's specials together (every stagnant one too)
        public int RepackOneIn { get; }
        // One iteration in so many swaps a module for a same-shape one off the board (0: never)
        public int SwapOneIn { get; }
        // One iteration in so many lifts the board's modules and lays them again in a new order (0: never)
        public int RelayoutOneIn { get; }
        // Near-target polish after each new record
        public bool Polish { get; }

        public static readonly SearchTuning Default = new SearchTuning();

        // The variants the website's parallel searches take in turn (parallel.ts PRESETS)
        public static readonly IReadOnlyList<SearchTuning> Presets = new[]
        {
            Default,
            new SearchTuning(relayoutOneIn: 6),
            new SearchTuning(swapOneIn: 3),
            new SearchTuning(tournament: 2),
            new SearchTuning(tournament: 8),
            new SearchTuning(ruinMax: 5),
            new SearchTuning(stagnationLimit: 80),
            new SearchTuning(stagnationLimit: 300),
            new SearchTuning(repackOneIn: 2),
        };
    }
}
