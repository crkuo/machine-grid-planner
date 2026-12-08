using System.Linq;
using MachineGridPlanner.Core.Bags;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Bags
{
    public class BagTests
    {
        private static readonly ModuleDecoder Decoder = new ModuleDecoder(MachineRules.Load());

        // Real modules and non-modules from the save, with their uids
        private static ItemSnapshot[] SaveItems(bool modules) => ((JArray)Golden.Load("decode-save.json")["cases"]!)
            .Where(c => (c["expected"]!.Type != JTokenType.Null) == modules)
            .Select(c => SaveItemJson.Parse((JObject)c["item"]!))
            .Where(i => i.UniqueId.HasValue)
            .ToArray();

        private static ItemSnapshot WithoutUid(ItemSnapshot i) => new ItemSnapshot(null, i.Identifier, i.Name, i.ItemTypes, i.Keys, i.Values, i.Shape);

        [Fact]
        public void ReusesTheSmallestFreeNumber()
        {
            var items = SaveItems(modules: true);
            var bag = new Bag(Decoder);
            Assert.Equal(BagAction.Added(1), bag.Toggle(items[0], "Furnace 1"));
            Assert.Equal(BagAction.Added(2), bag.Toggle(items[1], "Player"));
            Assert.Equal(BagAction.Added(3), bag.Toggle(items[2], "Player"));
            Assert.True(bag.Remove(2));
            Assert.False(bag.Remove(2));
            // The freed #2 goes to the next module added; the others keep theirs
            Assert.Equal(BagAction.Added(2), bag.Toggle(items[3], "Player"));
            Assert.Equal(BagAction.Added(4), bag.Toggle(items[4], "Player"));
            Assert.Equal(new[] { 1, 2, 3, 4 }, bag.Entries.Select(e => e.Number));
            // Removed and added again, a module gets the smallest free number back
            Assert.Equal(BagAction.Removed(1), bag.Toggle(items[0], "Furnace 1"));
            Assert.Equal(BagAction.Added(1), bag.Toggle(items[0], "Furnace 1"));
        }

        // Bags saved before numbers were reused (format 1, with nextNumber) still load
        [Fact]
        public void ReadsTheFirstFormat()
        {
            var item = SaveItemJson.Write(SaveItems(modules: true)[0]).ToString(Newtonsoft.Json.Formatting.None);
            var bag = Bag.FromJson("{\"version\":1,\"nextNumber\":4,\"entries\":[{\"number\":3,\"uid\":" + SaveItems(modules: true)[0].UniqueId +
                ",\"location\":\"x\",\"item\":" + item + "}]}", Decoder);
            Assert.Equal(new[] { 3 }, bag.Entries.Select(e => e.Number));
            Assert.Equal(BagAction.Added(1), bag.Toggle(SaveItems(modules: true)[1], "Player"));
        }

        [Fact]
        public void ToggleTwiceRemoves()
        {
            var item = SaveItems(modules: true)[0];
            var bag = new Bag(Decoder);
            Assert.Equal(BagAction.Added(1), bag.Toggle(item, "Player"));
            Assert.Equal(BagAction.Removed(1), bag.Toggle(item, "Player"));
            Assert.Empty(bag.Entries);
        }

        [Fact]
        public void RejectsWhatItCannotUse()
        {
            var bag = new Bag(Decoder);
            foreach (var other in SaveItems(modules: false))
                Assert.Equal(BagAction.Rejected(BagRejectReason.NotAModule), bag.Toggle(other, "Player"));
            // Without a uid it could not find the module again, nor tell two copies apart
            Assert.Equal(BagAction.Rejected(BagRejectReason.NoUniqueId), bag.Toggle(WithoutUid(SaveItems(modules: true)[0]), "Player"));
            Assert.Empty(bag.Entries);
        }

        [Fact]
        public void KeepsWhereTheModuleWas()
        {
            var item = SaveItems(modules: true)[0];
            var bag = new Bag(Decoder);
            bag.Toggle(item, "Base/Furnace 1");
            var entry = bag.Entries.Single();
            Assert.Equal("Base/Furnace 1", entry.LocationPath);
            Assert.Equal(item.UniqueId, entry.Uid);
            Assert.Same(item, entry.Snapshot);
            Assert.True(bag.Contains(item.UniqueId!.Value));
        }

        [Fact]
        public void JsonRoundTrip()
        {
            var items = SaveItems(modules: true);
            var bag = new Bag(Decoder);
            for (var i = 0; i < 12; i++) bag.Toggle(items[i], $"Shelf {i}");
            bag.Remove(5);
            bag.Remove(12);
            var restored = Bag.FromJson(bag.ToJson(), Decoder);
            Assert.Equal(bag.ToJson(), restored.ToJson());
            Assert.Equal(bag.Entries.Select(e => (e.Number, e.Uid, e.LocationPath)), restored.Entries.Select(e => (e.Number, e.Uid, e.LocationPath)));
            // The snapshots decode to the same modules
            foreach (var (a, b) in bag.Entries.Zip(restored.Entries))
                Assert.Equal(Decoder.Decode(a.Snapshot, false)!.ToString(), Decoder.Decode(b.Snapshot, false)!.ToString());
            // The freed numbers survive too: #5 is the smallest
            Assert.Equal(BagAction.Added(5), restored.Toggle(items[20], "Player"));
        }

        // A damaged saved Bag is reported, not quietly emptied
        [Theory]
        [InlineData("not json")]
        [InlineData("{\"version\":3,\"entries\":[]}")]
        [InlineData("{\"version\":1,\"entries\":[]}")]
        [InlineData("{\"version\":2}")]
        [InlineData("{\"version\":2,\"entries\":[{\"number\":0,\"uid\":5,\"location\":\"x\",\"item\":{}}]}")]
        [InlineData("{\"version\":2,\"entries\":[{\"number\":1,\"uid\":5,\"location\":\"x\",\"item\":{}},{\"number\":1,\"uid\":6,\"location\":\"x\",\"item\":{}}]}")]
        [InlineData("{\"version\":1,\"nextNumber\":3,\"entries\":[{\"number\":1,\"uid\":5,\"location\":\"x\",\"item\":{}},{\"number\":2,\"uid\":5,\"location\":\"x\",\"item\":{}}]}")]
        [InlineData("{\"version\":1,\"nextNumber\":1,\"entries\":[{\"number\":1,\"uid\":5,\"location\":\"x\",\"item\":{}}]}")]
        public void DamagedJsonIsAnError(string json) => Assert.Throws<System.FormatException>(() => Bag.FromJson(json, Decoder));

        [Fact]
        public void SaveItemJsonWritesWhatItReads()
        {
            foreach (var c in (JArray)Golden.Load("decode-save.json")["cases"]!)
            {
                var item = SaveItemJson.Parse((JObject)c["item"]!);
                var again = SaveItemJson.Parse(SaveItemJson.Write(item));
                Assert.Equal(SaveItemJson.Write(item).ToString(), SaveItemJson.Write(again).ToString());
                var m1 = Decoder.Decode(item, (bool)c["stuck"]!);
                var m2 = Decoder.Decode(again, (bool)c["stuck"]!);
                Assert.Equal(m1?.ToString(), m2?.ToString());
            }
        }
    }
}
