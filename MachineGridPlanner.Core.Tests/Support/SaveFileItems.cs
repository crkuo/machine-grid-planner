using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Tests.Support
{
    /* The items of a game save (.es3), read the way the website's importer reads them (saveImport.ts readSaveInventory): the save as a
     * whole is not valid JSON, but each inventory (mainInvJSON, showcaseInvJSON, backInvJSON) is a JSON string holding JSON with a
     * saveItems array. Chinese saves can escape typographic quotes, which JSON does not allow; those escapes are dropped
     */
    public static class SaveFileItems
    {
        private static readonly string[] Inventories = { "mainInvJSON", "showcaseInvJSON", "backInvJSON" };

        public static IReadOnlyList<JObject> Read(string saveText)
        {
            var items = new List<JObject>();
            foreach (var key in Inventories)
            {
                var inner = InventoryString(saveText, key);
                if (inner == null) continue;
                var inventory = JObject.Parse(Repair(inner));
                items.AddRange(((JArray?)inventory["saveItems"] ?? throw new FormatException($"No saveItems in {key}")).Cast<JObject>());
            }
            return items;
        }

        private static string? InventoryString(string text, string key)
        {
            var at = text.IndexOf($"\"{key}\"", StringComparison.Ordinal);
            if (at < 0) return null;
            var start = text.IndexOf(':', at) + 1;
            while (start < text.Length && char.IsWhiteSpace(text[start])) start++;
            if (text[start] != '"') throw new FormatException($"{key} is not a string");
            var end = start + 1;
            for (; end < text.Length; end++)
            {
                if (text[end] == '\\') end++;
                else if (text[end] == '"') break;
            }
            return JToken.Parse(Repair(text.Substring(start, end - start + 1))).Value<string>();
        }

        private static string Repair(string json) => Regex.Replace(json, @"\\([\s\S])", m => "“”‘’".Contains(m.Groups[1].Value) ? m.Groups[1].Value : m.Value);
    }
}
