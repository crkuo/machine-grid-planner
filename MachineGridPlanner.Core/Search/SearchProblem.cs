using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Scoring;

namespace MachineGridPlanner.Core.Search
{
    /* One machine to optimize: the modules the search may use (a board cell holds an index into Modules), the bay as it is now, and what
     * the player wants. Shared read-only by every search thread
     */
    public sealed class SearchProblem
    {
        // `required`: per module, whether the player requires it on the board (none when null)
        public SearchProblem(IReadOnlyList<Module> modules, Board start, ObjectiveSettings settings, MachineRules rules, string machineName,
            IReadOnlyList<bool>? required = null)
        {
            if (required != null && required.Count != modules.Count)
                throw new ArgumentException($"{required.Count} required flags for {modules.Count} modules", nameof(required));
            Required = required?.ToArray() ?? new bool[modules.Count];
            Modules = modules ?? throw new ArgumentNullException(nameof(modules));
            Start = start.Clone();
            Settings = settings;
            Rules = rules;
            MachineName = machineName;

            var onStart = new bool[modules.Count];
            for (var c = 0; c < Board.CellCount; c++)
            {
                int m = start[c];
                if (m >= modules.Count) throw new ArgumentException($"Cell {c} holds module {m}, past the {modules.Count} given", nameof(start));
                if (m >= 0) onStart[m] = true;
            }
            Fixed = modules.Select((m, i) => onStart[i] && m.IsLocked).ToArray();
            Pinned = modules.Select((m, i) => Fixed[i] && m.IsStuck).ToArray();
            Free = Enumerable.Range(0, modules.Count).Where(i => !modules[i].IsLocked && rules.Fits(modules[i], machineName)).ToArray();
        }

        public IReadOnlyList<Module> Modules { get; }
        // Modules the player requires on the board: the score puts them above every target and stat
        public IReadOnlyList<bool> Required { get; }
        public Board Start { get; }
        public ObjectiveSettings Settings { get; }
        public MachineRules Rules { get; }
        public string MachineName { get; }

        // On the board from the start and locked to it (stuck, or a module only this machine takes): may move around it, never leaves
        public IReadOnlyList<bool> Fixed { get; }
        // Stuck in the machine: the game will not move it, so neither does the search (the website lets it move within its board)
        public IReadOnlyList<bool> Pinned { get; }
        // Modules the search may put on the board or take off it
        public IReadOnlyList<int> Free { get; }
    }
}
