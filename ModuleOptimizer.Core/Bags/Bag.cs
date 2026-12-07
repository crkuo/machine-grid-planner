using System;
using System.Collections.Generic;
using System.Linq;
using ModuleOptimizer.Core.Modules;
using ModuleOptimizer.Core.Snapshots;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ModuleOptimizer.Core.Bags
{
    /* The player's Bag: the modules they picked to try in a machine, kept per save. #numbers only grow and are never handed out again,
     * so a number keeps naming the same module while the player places by it
     */
    public sealed class Bag
    {
        private const int FormatVersion = 1;

        private readonly ModuleDecoder decoder;
        private readonly List<BagEntry> entries = new List<BagEntry>();
        private readonly HashSet<long> uids = new HashSet<long>();
        private int nextNumber = 1;

        public Bag(ModuleDecoder decoder) => this.decoder = decoder;

        // In #number order
        public IReadOnlyList<BagEntry> Entries => entries;

        public bool Contains(long uid) => uids.Contains(uid);

        // Alt+click on an item at `locationPath`: adds it, removes it when it is in already, or says why not
        public BagAction Toggle(ItemSnapshot item, string locationPath)
        {
            var (decision, reason) = BagToggleRule.Decide(item, uids, decoder);
            switch (decision)
            {
                case BagToggleRule.Decision.Add:
                    var entry = new BagEntry(nextNumber++, item.UniqueId!.Value, item, locationPath);
                    entries.Add(entry);
                    uids.Add(entry.Uid);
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

        public string ToJson()
        {
            var o = new JObject
            {
                ["version"] = FormatVersion,
                ["nextNumber"] = nextNumber,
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
            if (o["version"]?.Type != JTokenType.Integer || (int)o["version"]! != FormatVersion)
                throw new FormatException($"The saved Bag has format {o["version"]}, not {FormatVersion}");
            var bag = new Bag(decoder) { nextNumber = Required<int>(o, "nextNumber") };
            foreach (var token in o["entries"] as JArray ?? throw new FormatException("The saved Bag has no entries list"))
            {
                if (!(token is JObject e) || !(e["item"] is JObject item)) throw new FormatException("A saved Bag entry is malformed");
                var entry = new BagEntry(Required<int>(e, "number"), Required<long>(e, "uid"), SaveItemJson.Parse(item), Required<string>(e, "location"));
                if (entry.Number >= bag.nextNumber || !bag.uids.Add(entry.Uid))
                    throw new FormatException($"Saved Bag entry #{entry.Number} repeats a uid or is past the next number");
                bag.entries.Add(entry);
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
