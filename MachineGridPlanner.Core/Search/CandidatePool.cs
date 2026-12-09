using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Bags;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Snapshots;

namespace MachineGridPlanner.Core.Search
{
    /* What one machine's search may use: the modules in its bay, then the Bag's modules this machine can take. A module in both counts
     * once, under its Bag number. The bay as it is now becomes the search's starting board
     */
    public sealed class CandidatePool
    {
        private readonly MachineRules rules;

        private CandidatePool(string machineName, IReadOnlyList<Candidate> candidates, Board start, MachineRules rules)
        {
            MachineName = machineName;
            Candidates = candidates;
            Start = start;
            this.rules = rules;
        }

        public string MachineName { get; }
        // The bay's modules in reading order of their top-left cell, then the Bag's in #number order
        public IReadOnlyList<Candidate> Candidates { get; }
        // The bay now: a cell holds an index into Candidates
        public Board Start { get; }

        // `locked`: uids the player locked in their machine. Only a module in this machine can be kept in it; other uids are ignored
        // `locked`: uids kept where they are in this machine; `required`: uids that must be on the board
        public SearchProblem ToProblem(ObjectiveSettings settings, IReadOnlyCollection<long>? locked = null, IReadOnlyCollection<long>? required = null) =>
            new SearchProblem(Candidates.Select(c => IsLockedHere(c, locked) ? c.Module.Locked() : c.Module.IsStuck ? c.Module : c.Module.Unlocked()).ToList(),
                Start, settings, rules, MachineName, Candidates.Select(c => IsRequired(c, required)).ToList());

        public static bool IsRequired(Candidate candidate, IReadOnlyCollection<long>? required) =>
            required != null && candidate.Uid.HasValue && required.Contains(candidate.Uid.Value);

        /* Whether a module in this machine stays in it. `locked` holds the modules the player clicked: an ordinary module is locked by a
         * click, a module only this machine takes (locked by the decoder) is locked until clicked. Stuck modules stay whatever this says
         */
        public static bool IsLockedHere(Candidate candidate, IReadOnlyCollection<long>? locked) =>
            candidate.StartCells != null
            && (candidate.Uid.HasValue && locked != null && locked.Contains(candidate.Uid.Value)) != LockedByDefault(candidate);

        // A module only this machine takes, already in it: kept there unless the player unlocks it
        private static bool LockedByDefault(Candidate candidate) =>
            candidate.StartCells != null && candidate.Module.IsLocked && !candidate.Module.IsStuck;

        // Throws ArgumentException when the bay's cells do not make sense (off the bay, overlapping, on a locked cell).
        // `useModulesInOtherMachines` false leaves out every Bag module that sits in another machine's bay
        public static CandidatePool Build(MachineSnapshot machine, Bag bag, MachineRules rules, ModuleDecoder decoder,
            Func<long, CurrentItem?> currentItemByUid, bool useModulesInOtherMachines = true)
        {
            var start = Board.WithLocked(machine.BlockedCells ?? rules.LockedCells(rules.Tier(machine.Name, machine.UpgradeStage)));
            var candidates = new List<Candidate>();
            var counted = new HashSet<long>();
            var machineNumber = 0;

            foreach (var placed in machine.Modules.OrderBy(p => CheckedCells(p).Min()))
            {
                var stuck = ModuleDecoder.HasStuckTag(placed.Item);
                var module = decoder.Decode(placed.Item, stuck);
                foreach (var c in placed.Cells)
                    if (start[c] != Board.Empty) throw new ArgumentException($"Cell {c} of {machine.Name} is taken twice or locked", nameof(machine));
                if (module == null)
                {
                    // Not something the optimizer places, but it takes up room
                    foreach (var c in placed.Cells) start[c] = Board.Locked;
                    continue;
                }
                var uid = placed.Item.UniqueId;
                int? bagNumber = uid.HasValue && bag.Contains(uid.Value) ? bag.Entries.First(e => e.Uid == uid.Value).Number : (int?)null;
                if (uid.HasValue) counted.Add(uid.Value);
                foreach (var c in placed.Cells) start[c] = (short)candidates.Count;
                candidates.Add(new Candidate(module, Label(bagNumber, ref machineNumber), uid, bagNumber, machine.LocationPath, true, placed.Cells.ToArray()));
            }

            foreach (var entry in bag.Entries)
            {
                if (counted.Contains(entry.Uid)) continue;
                var current = currentItemByUid(entry.Uid);
                if (current != null && current.StuckInMachine) continue;
                if (!useModulesInOtherMachines && IsInAnotherMachine(current)) continue;
                var module = decoder.Decode(current?.Item ?? entry.Snapshot, stuck: false);
                if (module == null || !rules.Fits(module, machine.Name)) continue;
                // The decoder locks special modules to the machine they are in; coming from elsewhere, this one is free to be placed
                if (module.IsLocked) module = module.Unlocked();
                candidates.Add(new Candidate(module, Label(entry.Number, ref machineNumber), entry.Uid, entry.Number,
                    current?.LocationPath ?? entry.LocationPath, current != null, null));
            }
            return new CandidatePool(machine.Name, candidates, start, rules);
        }

        // For a Bag module not in this machine (those are counted from the bay first): in some other machine's bay
        public static bool IsInAnotherMachine(CurrentItem? current) => current != null && current.InMachine;

        private static IReadOnlyList<int> CheckedCells(PlacedSnapshot placed)
        {
            if (placed.Cells.Count == 0 || placed.Cells.Any(c => c < 0 || c >= Board.CellCount))
                throw new ArgumentException($"{placed.Item.Name} covers cells off the bay: {string.Join(",", placed.Cells)}");
            return placed.Cells;
        }

        // A Bag module goes by its #number; one only in the machine by M1, M2... in reading order
        private static string Label(int? bagNumber, ref int machineNumber) => bagNumber.HasValue ? $"#{bagNumber.Value}" : $"M{++machineNumber}";
    }
}
