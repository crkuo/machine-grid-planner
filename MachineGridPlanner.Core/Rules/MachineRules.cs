using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Core.Rules
{
    /* The game's rules the optimizer follows, read from Data/machine-rules.json (exported once from the website on 2026-12-08 and
     * maintained by hand since): item names by identifier, the machine-only modules and their stats, and per machine type its
     * defaults, which modules fit it and which cells its bay lacks
     */
    public sealed class MachineRules
    {
        private const string ResourceName = "MachineGridPlanner.Core.Data.machine-rules.json";

        private readonly Dictionary<string, string> itemNames;
        private readonly Dictionary<string, Stats> machineModuleStats;
        // Machine types in the order their name keyword is looked for
        private readonly List<MachineType> machines;
        // The machine types a module's name limits it to; a module not listed fits every machine
        private readonly Dictionary<string, string[]> fitsByName;
        private readonly Dictionary<int, int[]> lockedCells;

        private MachineRules(JObject data)
        {
            itemNames = ((JObject)data["itemNames"]!).Properties().ToDictionary(p => p.Name, p => (string)p.Value!);
            var modules = (JArray)data["modules"]!;
            machineModuleStats = modules
                .Where(m => (bool)m["machineModule"]!)
                .ToDictionary(m => (string)m["displayName"]!, m => StatsOf(m["baseStats"]!));
            fitsByName = modules
                .Where(m => m["fits"]!.Type == JTokenType.Array)
                .ToDictionary(m => (string)m["displayName"]!, m => m["fits"]!.Select(t => (string)t!).ToArray());
            machines = ((JArray)data["machines"]!).Select(m => new MachineType(
                (string)m["type"]!,
                (string)m["keyword"]!,
                new MachineDefaults(FlagsOf(m["ignore"]!), TargetsOf(m["targets"]!), FlagsOf(m["maximize"]!)))).ToList();
            lockedCells = ((JObject)data["lockedCells"]!).Properties()
                .ToDictionary(p => int.Parse(p.Name), p => p.Value.Select(c => (int)c).ToArray());
        }

        private sealed class MachineType
        {
            public MachineType(string type, string keyword, MachineDefaults defaults)
            {
                Type = type;
                Keyword = keyword;
                Defaults = defaults;
            }

            public string Type { get; }
            public string Keyword { get; }
            public MachineDefaults Defaults { get; }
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

        // The machine's type ("Furnace") from its name or path ("Inv. > Machine Bay (Expanded) 1 > Furnace 2"); null for no known machine
        public string? TypeOf(string machineName) => Find(machineName)?.Type;

        // What the machine starts with; a name no machine type matches is an error, since only machines with a module bay get here
        public MachineDefaults Defaults(string machineName) =>
            (Find(machineName) ?? throw new ArgumentException($"No machine type matches \"{machineName}\"", nameof(machineName))).Defaults;

        /* Whether the module can go into the machine (constants.ts fitsMachine): a stuck module stays wherever it is; the Alarm
         * Transmitter, Blast and Junk Processing modules and the machine-only ones go only into their own machines
         */
        public bool Fits(Module module, string machineName)
        {
            if (module.IsStuck) return true;
            var only = LimitedTo(module.DisplayName);
            if (only == null) return true;
            var name = LastSegment(machineName);
            return machines.Any(m => only.Contains(m.Type) && name.Contains(m.Keyword));
        }

        /* A module limited to certain machines (IsSpecialName). One already in a machine stays in it until the player unlocks it; a shortlisted one may come into
         * a machine that takes it. Being stuck is not special: the decoder pins stuck modules on its own
         */
        public bool IsSpecial(Module module) => IsSpecialName(module.DisplayName);

        /* The bay's layout (SaveFileImporter.tsx machineTier): the Evaporator's 4x4 is tier 0; any other machine is its upgrade stage
         * (MODULE_UPGRADE_STAGE_INT, 0 to 2) plus one, and tier 1 when the stage is missing or out of range
         */
        public int Tier(string machineName, int? upgradeStage)
        {
            if (TypeOf(machineName) == "Evaporator") return 0;
            return upgradeStage.HasValue && upgradeStage.Value >= 0 && upgradeStage.Value <= 2 ? upgradeStage.Value + 1 : 1;
        }

        // The cells of the 7x5 grid the tier's bay does not have, row-major (index = y * 7 + x)
        public IReadOnlyList<int> LockedCells(int tier) =>
            lockedCells.TryGetValue(tier, out var cells) ? cells : throw new ArgumentOutOfRangeException(nameof(tier), tier, "Tiers are 0 to 3");

        private string[]? LimitedTo(string displayName)
        {
            if (displayName.Contains("Alarm Transmitter Module")) return fitsByName["Alarm Transmitter Module"];
            if (displayName.Contains("(Blast)") || displayName.Contains("(Junk Processing)")) return fitsByName["Furnace Module (Blast)"];
            return IsMachineModuleName(displayName) ? fitsByName[displayName] : null;
        }

        private MachineType? Find(string machineName)
        {
            var name = LastSegment(machineName);
            return machines.FirstOrDefault(m => name.Contains(m.Keyword));
        }

        private static string LastSegment(string machineName)
        {
            var parts = machineName.Split(new[] { " > " }, StringSplitOptions.None);
            return parts[parts.Length - 1].ToLowerInvariant();
        }

        private static StatFlags FlagsOf(JToken f) => new StatFlags((bool)f["Performance"]!, (bool)f["Quality"]!, (bool)f["Efficiency"]!);

        private static StatTargets TargetsOf(JToken t) =>
            new StatTargets((double?)t["Performance"], (double?)t["Quality"], (double?)t["Efficiency"]);

        private static Stats StatsOf(JToken s) => new Stats((double)s["Performance"]!, (double)s["Quality"]!, (double)s["Efficiency"]!);
    }
}
