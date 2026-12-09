using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Bags;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Scoring;
using MachineGridPlanner.Core.Search;
using MachineGridPlanner.Core.Shapes;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Search
{
    public class CandidatePoolTests
    {
        private const string Furnace = "Furnace 1";
        private static readonly MachineRules Rules = TestModules.Rules;
        private static readonly ModuleDecoder Decoder = new ModuleDecoder(Rules);

        // Items from the fixtures, each with its own uid, decoded as loose modules
        private static readonly List<(ItemSnapshot Item, Module Module)> Items = LoadItems();

        private static List<(ItemSnapshot, Module)> LoadItems()
        {
            long uid = 1_000_000;
            return new[] { "decode-save.json", "decode.json" }
                .SelectMany(f => (JArray)Golden.Load(f)["cases"]!)
                .Select(c => SaveItemJson.Parse((JObject)c["item"]!))
                .Select(i => WithUid(i, i.UniqueId ?? uid++))
                .Select(i => (i, Decoder.Decode(i, stuck: false)))
                .Where(x => x.Item2 != null)
                .Select(x => (x.i, x.Item2!))
                .ToList();
        }

        private static ItemSnapshot WithUid(ItemSnapshot i, long uid) => new ItemSnapshot(uid, i.Identifier, i.Name, i.ItemTypes, i.Keys, i.Values, i.Shape);

        private static ItemSnapshot WithStuckTag(ItemSnapshot i) => new ItemSnapshot(i.UniqueId, i.Identifier, i.Name, i.ItemTypes,
            i.Keys.Concat(new[] { "MODULE_STUCK_TAG" }).ToList(),
            Enumerable.Range(0, i.Keys.Count).Select(k => k < i.Values.Count ? i.Values[k] : null)
                .Concat(new[] { new TagValue("MODULE_STUCK_TAG", "", null, null, true) }).ToList(), i.Shape);

        private static IEnumerable<ItemSnapshot> Find(Func<Module, bool> which) => Items.Where(x => which(x.Module)).Select(x => x.Item);

        private static readonly Func<Module, bool> Ordinary = m => Rules.Fits(m, Furnace) && !Rules.IsSpecial(m) && m.Shape == ModuleShape.Square4_Base;

        // A 2x2 module with its top-left cell at `cell`
        private static PlacedSnapshot At(ItemSnapshot item, int cell) => new PlacedSnapshot(item, new[] { cell, cell + 1, cell + 7, cell + 8 });

        // Upgraded twice: the whole 7x5 bay is open
        private static MachineSnapshot Machine(params PlacedSnapshot[] placed) => new MachineSnapshot(Furnace, "Base > Furnace 1", upgradeStage: 2, placed);

        private static CurrentItem? Nowhere(long uid) => null;

        [Fact]
        public void AModuleInTheMachineAndTheBagCountsOnce()
        {
            var item = Find(Ordinary).First();
            var bag = new Bag(Decoder);
            bag.Toggle(item, "Base > Furnace 1");
            var pool = CandidatePool.Build(Machine(At(item, 0)), bag, Rules, Decoder, Nowhere);
            var only = Assert.Single(pool.Candidates);
            Assert.Equal("#1", only.Label);
            Assert.Equal(new[] { 0, 1, 7, 8 }, only.StartCells);
            Assert.Equal(0, pool.Start[0]);
        }

        [Fact]
        public void LeavesOutWhatThisMachineCannotTake()
        {
            var ordinary = Find(Ordinary).First();
            var otherMachines = Find(m => !Rules.Fits(m, Furnace)).First();
            var special = Find(m => Rules.IsSpecial(m) && !Rules.Fits(m, Furnace)).First();
            var bag = new Bag(Decoder);
            foreach (var i in new[] { ordinary, otherMachines, special }) bag.Toggle(i, "Player");
            var pool = CandidatePool.Build(Machine(), bag, Rules, Decoder, Nowhere);
            Assert.Equal(new[] { "#1" }, pool.Candidates.Select(c => c.Label));
        }

        // A shortlisted module limited to certain machines can come into one of them, free to be placed
        [Fact]
        public void ShortlistedSpecialModulesCanGoIntoTheirOwnMachine()
        {
            var furnaceOnly = Find(m => m.DisplayName.Contains("Junk Processing")).First();
            var bag = new Bag(Decoder);
            bag.Toggle(furnaceOnly, "Shelf");
            var pool = CandidatePool.Build(Machine(), bag, Rules, Decoder, Nowhere);
            Assert.Equal("#1", Assert.Single(pool.Candidates).Label);
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)));
            Assert.Equal(new[] { 0 }, problem.Free);
        }

        // One already in this machine stays in it: the search may move it around the bay, never out
        [Fact]
        public void SpecialModulesInThisMachineStayInIt()
        {
            var furnaceOnly = Find(m => m.DisplayName.Contains("Junk Processing")).First();
            var pool = CandidatePool.Build(Machine(new PlacedSnapshot(furnaceOnly, new[] { 0, 1, 2, 3 })), new Bag(Decoder), Rules, Decoder, Nowhere);
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)));
            Assert.True(problem.Fixed[0]);
            Assert.True(CandidatePool.IsLockedHere(pool.Candidates[0], null));
        }

        // The lock on a machine's own module is the player's to lift: clicking it frees it, so the search may take it out
        [Fact]
        public void APlayerCanUnlockASpecialModuleInThisMachine()
        {
            var furnaceOnly = WithUid(Find(m => m.DisplayName.Contains("Junk Processing")).First(), 77);
            var pool = CandidatePool.Build(Machine(new PlacedSnapshot(furnaceOnly, new[] { 0, 1, 2, 3 })), new Bag(Decoder), Rules, Decoder, Nowhere);
            var toggled = new HashSet<long> { 77 };
            Assert.False(CandidatePool.IsLockedHere(pool.Candidates[0], toggled));
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)), toggled);
            Assert.False(problem.Fixed[0]);
            Assert.Equal(new[] { 0 }, problem.Free);
        }

        // A stuck module stays put whatever the player clicks: the game will not move it
        [Fact]
        public void AStuckModuleCannotBeUnlocked()
        {
            var stuck = WithUid(WithStuckTag(Find(Ordinary).First()), 78);
            var pool = CandidatePool.Build(Machine(At(stuck, 9)), new Bag(Decoder), Rules, Decoder, Nowhere);
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)), new HashSet<long> { 78 });
            Assert.True(problem.Pinned[0]);
        }

        // Shortlisted modules the player requires are marked in the search problem, found by uid
        [Fact]
        public void RequiredModulesAreMarkedInTheProblem()
        {
            var items = Find(Ordinary).Take(2).ToArray();
            var bag = new Bag(Decoder);
            foreach (var i in items) bag.Toggle(i, "Shelf");
            var pool = CandidatePool.Build(Machine(), bag, Rules, Decoder, Nowhere);
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)), required: new HashSet<long> { items[1].UniqueId!.Value });
            Assert.Equal(new[] { false, true }, problem.Required);
        }

        // A module stuck in this machine stays a candidate, pinned to where it is
        [Fact]
        public void KeepsModulesStuckInThisMachine()
        {
            var stuck = WithStuckTag(Find(Ordinary).First());
            var pool = CandidatePool.Build(Machine(At(stuck, 9)), new Bag(Decoder), Rules, Decoder, Nowhere);
            var c = Assert.Single(pool.Candidates);
            Assert.True(c.Module.IsStuck);
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)));
            Assert.True(problem.Pinned[0]);
        }

        [Fact]
        public void MachineModulesOutsideTheBagAreNumberedByCell()
        {
            var items = Find(Ordinary).Take(3).ToArray();
            var bag = new Bag(Decoder);
            bag.Toggle(items[1], "Base > Furnace 1");
            // Top-left cells 16, 2 and 4: in reading order 2 (M1), 4 (#1, in the Bag), 16 (M2)
            var pool = CandidatePool.Build(Machine(At(items[0], 16), At(items[2], 2), At(items[1], 4)), bag, Rules, Decoder, Nowhere);
            Assert.Equal(new[] { "M1", "#1", "M2" }, pool.Candidates.Select(c => c.Label));
            Assert.Equal(new[] { items[2].UniqueId, items[1].UniqueId, items[0].UniqueId }, pool.Candidates.Select(c => c.Uid));
        }

        // A Bag module elsewhere: the latest copy and place when the game still has it, the saved one marked unknown when not
        [Fact]
        public void BagModulesUseTheirLatestCopy()
        {
            var items = Find(Ordinary).Take(3).ToArray();
            var bag = new Bag(Decoder);
            foreach (var i in items) bag.Toggle(i, "Shelf");
            var moved = items[0];
            var stuckElsewhere = WithStuckTag(items[2]);
            CurrentItem? Lookup(long uid) =>
                uid == moved.UniqueId ? new CurrentItem(moved, "Base > Furnace 2", stuckInMachine: false)
                : uid == stuckElsewhere.UniqueId ? new CurrentItem(stuckElsewhere, "Base > AgeWell 1", stuckInMachine: true)
                : (CurrentItem?)null;
            var pool = CandidatePool.Build(Machine(), bag, Rules, Decoder, Lookup);
            // #3 is stuck in another machine: it cannot come here
            Assert.Equal(new[] { "#1", "#2" }, pool.Candidates.Select(c => c.Label));
            Assert.Equal("Base > Furnace 2", pool.Candidates[0].LocationPath);
            Assert.True(pool.Candidates[0].LocationKnown);
            Assert.Equal("Shelf", pool.Candidates[1].LocationPath);
            Assert.False(pool.Candidates[1].LocationKnown);
        }

        // The player can leave out every shortlisted module that sits in another machine; ones lying elsewhere are always used
        [Fact]
        public void ModulesInOtherMachinesCanBeLeftOut()
        {
            var items = Find(Ordinary).Take(3).ToArray();
            var bag = new Bag(Decoder);
            foreach (var i in items) bag.Toggle(i, "Shelf");
            CurrentItem? Lookup(long uid) =>
                uid == items[0].UniqueId ? new CurrentItem(items[0], "Base > Furnace 2", stuckInMachine: false, inMachine: true)
                : uid == items[1].UniqueId ? new CurrentItem(items[1], "Base > Shelf", stuckInMachine: false)
                : (CurrentItem?)null;

            var everything = CandidatePool.Build(Machine(), bag, Rules, Decoder, Lookup);
            Assert.Equal(new[] { "#1", "#2", "#3" }, everything.Candidates.Select(c => c.Label));

            var pool = CandidatePool.Build(Machine(), bag, Rules, Decoder, Lookup, useModulesInOtherMachines: false);
            Assert.Equal(new[] { "#2", "#3" }, pool.Candidates.Select(c => c.Label));
        }

        // Modules already in this machine are its own, whatever the switch says
        [Fact]
        public void ThisMachinesModulesStayCandidates()
        {
            var item = Find(Ordinary).First();
            var bag = new Bag(Decoder);
            bag.Toggle(item, "Base > Furnace 1");
            CurrentItem? Lookup(long uid) => new CurrentItem(item, "Base > Furnace 1", stuckInMachine: false, inMachine: true);
            var pool = CandidatePool.Build(Machine(At(item, 0)), bag, Rules, Decoder, Lookup, useModulesInOtherMachines: false);
            Assert.Equal("#1", Assert.Single(pool.Candidates).Label);
        }

        // Something in the bay that is not a module keeps its cells: the search must not put anything there
        [Fact]
        public void NonModulesInTheBayBlockTheirCells()
        {
            var stranger = new ItemSnapshot(77, "apple", "Apple", new string[0], new string[0], new TagValue?[0], null);
            var pool = CandidatePool.Build(Machine(new PlacedSnapshot(stranger, new[] { 20, 21 })), new Bag(Decoder), Rules, Decoder, Nowhere);
            Assert.Empty(pool.Candidates);
            Assert.Equal(Board.Locked, pool.Start[20]);
            Assert.Equal(Board.Locked, pool.Start[21]);
        }

        // The player's lock keeps a module of the machine on its board; a lock on a module that is not in the machine does nothing
        [Fact]
        public void PlayerLocksKeepModulesInTheMachine()
        {
            var ordinary = Find(Ordinary).Take(3).ToList();
            var bag = new Bag(Decoder);
            bag.Toggle(ordinary[2], "Base");
            var pool = CandidatePool.Build(Machine(At(ordinary[0], 0), At(ordinary[1], 3)), bag, Rules, Decoder, Nowhere);
            var locked = new HashSet<long> { ordinary[0].UniqueId!.Value, ordinary[2].UniqueId!.Value };
            var problem = pool.ToProblem(ObjectiveSettings.FromDefaults(Rules.Defaults(Furnace)), locked);
            Assert.Equal(new[] { true, false, false }, problem.Fixed);
            Assert.Equal(new[] { 1, 2 }, problem.Free);
        }

        // The bay the game reports wins over the stage's layout: a furnace without a stage tag can still have an upgraded bay
        [Fact]
        public void TheBaysOwnBlockedCellsWin()
        {
            var machine = new MachineSnapshot(Furnace, "Base > Furnace 1", upgradeStage: null, new PlacedSnapshot[0], blockedCells: new[] { 0, 6, 28, 34 });
            var pool = CandidatePool.Build(machine, new Bag(Decoder), Rules, Decoder, Nowhere);
            var locked = Enumerable.Range(0, Board.CellCount).Where(c => pool.Start[c] == Board.Locked).ToList();
            Assert.Equal(new[] { 0, 6, 28, 34 }, locked);
        }

        [Fact]
        public void LockedCellsFollowTheUpgradeStage()
        {
            var pool = CandidatePool.Build(new MachineSnapshot(Furnace, "Base > Furnace 1", upgradeStage: 0, new PlacedSnapshot[0]),
                new Bag(Decoder), Rules, Decoder, Nowhere);
            var locked = Enumerable.Range(0, Board.CellCount).Where(c => pool.Start[c] == Board.Locked).ToList();
            Assert.Equal(new[] { 0, 6, 10, 16, 17, 18, 24, 28, 34 }, locked);
        }

        [Fact]
        public void ACellOutsideTheBayIsAnError()
        {
            var item = Find(Ordinary).First();
            Assert.Throws<ArgumentException>(() =>
                CandidatePool.Build(Machine(new PlacedSnapshot(item, new[] { 34, 35 })), new Bag(Decoder), Rules, Decoder, Nowhere));
        }
    }
}
