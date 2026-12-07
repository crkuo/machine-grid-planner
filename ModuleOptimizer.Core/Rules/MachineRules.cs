using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModuleOptimizer.Core.Modules;
using Newtonsoft.Json.Linq;

namespace ModuleOptimizer.Core.Rules
{
    /* The game's rules the optimizer follows, read from Data/machine-rules.json (exported once from the website on 2026-12-08 and
     * maintained by hand since): item names by identifier, the machine-only modules and their stats, and per machine type its
     * defaults, which modules fit it and which cells its bay lacks
     */
    public sealed class MachineRules
    {
        private const string ResourceName = "ModuleOptimizer.Core.Data.machine-rules.json";

        private readonly Dictionary<string, string> itemNames;
        private readonly Dictionary<string, Stats> machineModuleStats;

        private MachineRules(JObject data)
        {
            itemNames = ((JObject)data["itemNames"]!).Properties().ToDictionary(p => p.Name, p => (string)p.Value!);
            machineModuleStats = ((JArray)data["modules"]!)
                .Where(m => (bool)m["machineModule"]!)
                .ToDictionary(m => (string)m["displayName"]!, m => StatsOf(m["baseStats"]!));
        }

        public static MachineRules Load()
        {
            using var stream = typeof(MachineRules).Assembly.GetManifestResourceStream(ResourceName)
                ?? throw new InvalidOperationException($"Embedded resource {ResourceName} is missing from the build");
            using var reader = new StreamReader(stream);
            return new MachineRules(JObject.Parse(reader.ReadToEnd()));
        }

        // The English name for a game identifier, or null when the identifier is not one the optimizer knows
        public string? NameOf(string? identifier) =>
            identifier != null && itemNames.TryGetValue(identifier, out var name) ? name : null;

        // A module only one kind of machine takes (Nutrifruit, Metal Printer...), by its exact name
        public bool IsMachineModuleName(string displayName) => machineModuleStats.ContainsKey(displayName);

        public Stats? MachineModuleStats(string displayName) =>
            machineModuleStats.TryGetValue(displayName, out var stats) ? stats : (Stats?)null;

        /* A module the optimizer leaves where it is unless the player says otherwise (useOptimizer.ts isSpecialModule, without the stuck
         * case, which is the decoder's): the Alarm Transmitter, the Furnace's Junk Processing and Blast modules, machine-only modules
         */
        public bool IsSpecialName(string displayName) =>
            displayName.Contains("Alarm Transmitter") || displayName.Contains("Junk Processing") || displayName.Contains("(Blast)")
            || IsMachineModuleName(displayName);

        private static Stats StatsOf(JToken s) => new Stats((double)s["Performance"]!, (double)s["Quality"]!, (double)s["Efficiency"]!);
    }
}
