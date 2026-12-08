using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Snapshots;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Bags
{
    /* The player's Bag: the modules they picked to try in a machine, kept per save. #numbers only grow and are never handed out again,
     * so a number keeps naming the same module while the player places by it
     */
    public sealed class Bag
    {
        // 2: no nextNumber, since numbers are reused. 1 (with nextNumber) is still read
        private const int FormatVersion = 2;

        private readonly ModuleDecoder decoder;
        private readonly List<BagEntry> entries = new List<BagEntry>();
        private readonly HashSet<long> uids = new HashSet<long>();

        public Bag(ModuleDecoder decoder) => this.decoder = decoder;

        // In #number order
        public IReadOnlyList<BagEntry> Entries => entries;

        public bool Contains(long uid) => uids.Contains(uid);

        // The key on an item at `locationPath`: adds it under the smallest free number, removes it when it is in already, or says why not
        public BagAction Toggle(ItemSnapshot item, string locationPath)
        {
            var (decision, reason) = BagToggleRule.Decide(item, uids, decoder);
            switch (decision)
            {
                case BagToggleRule.Decision.Add:
                    var entry = new BagEntry(SmallestFreeNumber(), item.UniqueId!.Value, item, locationPath);
                    Insert(entry);
                    return BagAction.Added(entry.Number);
                case BagToggleRule.Decision.Remove:
                    var number = entries.Single(e => e.Uid == item.UniqueId!.Value).Number;
                    Remove(number);
                    return BagAction.Removed(number);
                default:
                    return BagAction.Rejected(reason);
            }
        }

        // The card's ✕; false when no entry has that number
        public bool Remove(int number)
        {
            var index = entries.FindIndex(e => e.Number == number);
            if (index < 0) return false;
            uids.Remove(entries[index].Uid);
            entries.RemoveAt(index);
            return true;
        }

        // Entries stay in number order, so the smallest free number is the first gap
        private int SmallestFreeNumber()
        {
            var number = 1;
            foreach (var e in entries)
            {
                if (e.Number != number) break;
                number++;
            }
            return number;
        }

        private void Insert(BagEntry entry)
        {
            var at = entries.FindIndex(e => e.Number > entry.Number);
            entries.Insert(at < 0 ? entries.Count : at, entry);
            uids.Add(entry.Uid);
        }

        public string ToJson()
        {
            var o = new JObject
            {
                ["version"] = FormatVersion,
                ["entries"] = new JArray(entries.Select(e => new JObject
                {
                    ["number"] = e.Number,
                    ["uid"] = e.Uid,
                    ["location"] = e.LocationPath,
                    ["item"] = SaveItemJson.Write(e.Snapshot),
                })),
            };
            return o.ToString(Formatting.None);
        }

        // Throws FormatException on anything but what ToJson writes
        public static Bag FromJson(string json, ModuleDecoder decoder)
        {
            JObject o;
            try { o = JObject.Parse(json); }
            catch (JsonException e) { throw new FormatException("The saved Bag is not JSON: " + e.Message, e); }
            var version = o["version"]?.Type == JTokenType.Integer ? (int)o["version"]! : 0;
            if (version != 1 && version != FormatVersion)
                throw new FormatException($"The saved Bag has format {o["version"]}, not 1 or {FormatVersion}");
            // Format 1 kept the next number to hand out; every saved number had to be below it
            var limit = version == 1 ? Required<int>(o, "nextNumber") : int.MaxValue;
            var bag = new Bag(decoder);
            foreach (var token in o["entries"] as JArray ?? throw new FormatException("The saved Bag has no entries list"))
            {
                if (!(token is JObject e) || !(e["item"] is JObject item)) throw new FormatException("A saved Bag entry is malformed");
                var entry = new BagEntry(Required<int>(e, "number"), Required<long>(e, "uid"), SaveItemJson.Parse(item), Required<string>(e, "location"));
                if (entry.Number < 1 || entry.Number >= limit || bag.uids.Contains(entry.Uid) || bag.entries.Any(x => x.Number == entry.Number))
                    throw new FormatException($"Saved Bag entry #{entry.Number} repeats a number or a uid, or is out of range");
                bag.Insert(entry);
            }
            return bag;
        }

        private static T Required<T>(JObject o, string key)
        {
            var token = o[key];
            if (token == null || token.Type == JTokenType.Null) throw new FormatException($"The saved Bag lacks \"{key}\"");
            try { return token.ToObject<T>()!; }
            catch (Exception e) when (e is JsonException || e is ArgumentException || e is InvalidCastException)
            {
                throw new FormatException($"The saved Bag's \"{key}\" is not a {typeof(T).Name}", e);
            }
        }
    }
}
