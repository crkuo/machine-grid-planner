using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Snapshots
{
    // Reads an item the way a save (Easy Save 3 JSON) writes it: the golden fixtures and the Step 16 cross-check use this format
    public static class SaveItemJson
    {
        public static ItemSnapshot Parse(JObject item)
        {
            var shape = item["itemShape"] as JObject;
            return new ItemSnapshot(
                uniqueId: item["uniqueId"]?.Type == JTokenType.Integer ? (long?)item["uniqueId"] : null,
                identifier: Text(item["identifier"]),
                name: Text(item["name"]),
                itemTypes: Strings(item["itemTypes"]),
                keys: Strings(item["_keys"]),
                values: (item["_values"] as JArray)?.Select(ParseValue).ToList() ?? new List<TagValue?>(),
                shape: shape == null ? null : new ItemShape(
                    shape["<width>k__BackingField"]?.Type == JTokenType.Integer ? (int?)shape["<width>k__BackingField"] : null,
                    (shape["data"] as JArray)?.Select(d => (int)d).ToList()));
        }

        // The other way round: Parse(Write(item)) gives the same item (the Bag stores its snapshots this way)
        public static JObject Write(ItemSnapshot item)
        {
            var o = new JObject();
            if (item.UniqueId.HasValue) o["uniqueId"] = item.UniqueId.Value;
            if (item.Identifier != null) o["identifier"] = item.Identifier;
            if (item.Name != null) o["name"] = item.Name;
            o["itemTypes"] = new JArray(item.ItemTypes);
            o["_keys"] = new JArray(item.Keys);
            o["_values"] = new JArray(item.Values.Select(WriteValue));
            if (item.Shape != null)
            {
                var shape = new JObject();
                if (item.Shape.Width.HasValue) shape["<width>k__BackingField"] = item.Shape.Width.Value;
                if (item.Shape.Data != null) shape["data"] = new JArray(item.Shape.Data);
                o["itemShape"] = shape;
            }
            return o;
        }

        private static JToken WriteValue(TagValue? value)
        {
            if (value == null) return JValue.CreateNull();
            var v = new JObject();
            if (value.Identifier != null) v["<identifier>k__BackingField"] = value.Identifier;
            if (value.Text != null) v["internalValueString"] = value.Text;
            if (value.Number.HasValue) v["valueInt"] = value.Number.Value;
            if (value.Flag.HasValue) v["valueBool"] = value.Flag.Value;
            if (value.Enabled.HasValue) v["valueEnabled"] = value.Enabled.Value;
            return v;
        }

        private static TagValue? ParseValue(JToken token)
        {
            if (!(token is JObject v)) return null;
            return new TagValue(
                identifier: Text(v["<identifier>k__BackingField"]),
                text: Text(v["internalValueString"]),
                number: v["valueInt"]?.Type == JTokenType.Integer ? (int?)v["valueInt"] : null,
                flag: v["valueBool"]?.Type == JTokenType.Boolean ? (bool?)v["valueBool"] : null,
                enabled: v["valueEnabled"]?.Type == JTokenType.Boolean ? (bool?)v["valueEnabled"] : null);
        }

        private static string? Text(JToken? token) => token?.Type == JTokenType.String ? (string?)token : null;

        private static List<string> Strings(JToken? token) =>
            (token as JArray)?.Where(t => t.Type == JTokenType.String).Select(t => (string)t!).ToList() ?? new List<string>();
    }
}
