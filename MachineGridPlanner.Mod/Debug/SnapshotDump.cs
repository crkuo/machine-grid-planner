using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Mod.Game;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Mod.Debug
{
    /* F9 "Dump snapshots" (plan Step 16): every owned module and every machine with a bay, as the reader copies them, written to the
     * mod's data folder. DumpCrossCheckTests compares the file with a save written at the same time
     */
    public static class SnapshotDump
    {
        public const string FileName = "snapshots.json";

        public static string Write(string modId, GameInventoryReader reader, ModuleDecoder decoder)
        {
            var modules = new JArray();
            var machines = new JArray();
            foreach (var item in reader.OwnedById().Values)
            {
                var snapshot = reader.ReadItem(item);
                if (decoder.IsModule(snapshot))
                    modules.Add(new JObject { ["path"] = reader.LocationPath(item), ["item"] = SaveItemJson.Write(snapshot) });
                var machine = reader.ReadMachine(item);
                if (machine != null)
                    machines.Add(new JObject
                    {
                        ["uid"] = item.uniqueId,
                        ["name"] = machine.Name,
                        ["path"] = machine.LocationPath,
                        ["upgradeStage"] = machine.UpgradeStage,
                        ["modules"] = new JArray(machine.Modules.Select(p => new JObject
                        {
                            ["uid"] = p.Item.UniqueId,
                            ["identifier"] = p.Item.Identifier,
                            ["cells"] = new JArray(p.Cells),
                        })),
                    });
            }
            var dump = new JObject { ["modules"] = modules, ["machines"] = machines };
            ModHelper.WriteModDataFileText(modId, FileName, dump.ToString());
            return $"{modules.Count} modules, {machines.Count} machines";
        }
    }
}
