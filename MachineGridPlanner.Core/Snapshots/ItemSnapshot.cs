using System;
using System.Collections.Generic;

namespace MachineGridPlanner.Core.Snapshots
{
    /* An item as the optimizer sees it: the fields the decoder reads, copied off the game's item on the main thread (or read from a
     * save), so the search can run on a background thread without touching game objects. Tags are kept the way the game stores
     * them, a list of keys and a list of values side by side
     */
    public sealed class ItemSnapshot
    {
        public ItemSnapshot(long? uniqueId, string? identifier, string? name, IReadOnlyList<string> itemTypes,
            IReadOnlyList<string> keys, IReadOnlyList<TagValue?> values, ItemShape? shape)
        {
            UniqueId = uniqueId;
            Identifier = identifier;
            Name = name;
            ItemTypes = itemTypes ?? throw new ArgumentNullException(nameof(itemTypes));
            Keys = keys ?? throw new ArgumentNullException(nameof(keys));
            Values = values ?? throw new ArgumentNullException(nameof(values));
            Shape = shape;
        }

        public long? UniqueId { get; }
        public string? Identifier { get; }
        public string? Name { get; }
        public IReadOnlyList<string> ItemTypes { get; }
        public IReadOnlyList<string> Keys { get; }
        // Can be shorter than Keys; a value can also name its own key (Identifier) instead of sitting at the key's index
        public IReadOnlyList<TagValue?> Values { get; }
        public ItemShape? Shape { get; }
    }

    // One tag value. Every field is optional, as in a save
    public sealed class TagValue
    {
        public TagValue(string? identifier, string? text, int? number, bool? flag, bool? enabled)
        {
            Identifier = identifier;
            Text = text;
            Number = number;
            Flag = flag;
            Enabled = enabled;
        }

        public string? Identifier { get; }
        public string? Text { get; }
        public int? Number { get; }
        public bool? Flag { get; }
        public bool? Enabled { get; }
    }

    // The item's cells as the game stores them: row-major, Width cells a row, 1 for a filled cell
    public sealed class ItemShape
    {
        public ItemShape(int? width, IReadOnlyList<int>? data)
        {
            Width = width;
            Data = data;
        }

        public int? Width { get; }
        public IReadOnlyList<int>? Data { get; }
    }
}
