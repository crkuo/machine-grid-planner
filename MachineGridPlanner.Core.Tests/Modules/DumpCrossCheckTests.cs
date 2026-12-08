using System;
using System.IO;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Modules
{
    /* Plan Step 16: what the mod reads off the game's items against what the game wrote to its save at the same moment. Put the F9
     * "dump snapshots" file (snapshots.json) and the save made just before it (any *.es3) in scratch/game/crosscheck/; without them the
     * test is skipped. Both sides go through ModuleDecoder and must give the same module for every uid
     */
    public class DumpCrossCheckTests
    {
        private static readonly string Folder = Path.Combine(RepoRoot(), "scratch", "game", "crosscheck");

        [CrossCheckFact]
        public void EveryDumpedModuleDecodesAsInTheSave()
        {
            var decoder = new ModuleDecoder(TestModules.Rules);
            var dump = JObject.Parse(File.ReadAllText(Path.Combine(Folder, "snapshots.json")));
            var save = Directory.GetFiles(Folder, "*.es3").Single();
            var saved = SaveFileItems.Read(File.ReadAllText(save))
                .Where(i => i["uniqueId"] != null && (long)i["uniqueId"]! != 0)
                .GroupBy(i => (long)i["uniqueId"]!).ToDictionary(g => g.Key, g => g.First());

            var dumped = ((JArray)dump["modules"]!).Cast<JObject>().Select(m => SaveItemJson.Parse((JObject)m["item"]!)).ToList();
            Assert.NotEmpty(dumped);
            var problems = dumped.Select(item =>
            {
                var uid = item.UniqueId!.Value;
                if (!saved.TryGetValue(uid, out var savedItem)) return $"#{uid} {item.Identifier}: not in the save";
                var live = decoder.Decode(item, stuck: false)?.ToString();
                var fromSave = decoder.Decode(SaveItemJson.Parse(savedItem), stuck: false)?.ToString();
                return live == fromSave ? null : $"#{uid}: game {live} / save {fromSave}";
            }).Where(p => p != null).ToList();
            Assert.True(problems.Count == 0, $"{problems.Count} of {dumped.Count} modules differ:\n" + string.Join("\n", problems));
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "MachineGridPlanner.sln"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("MachineGridPlanner.sln not found above the test assembly");
        }

        // Skipped unless scratch/game/crosscheck/ holds a dump and a save
        private sealed class CrossCheckFact : FactAttribute
        {
            public CrossCheckFact()
            {
                var ready = Directory.Exists(Folder) && File.Exists(Path.Combine(Folder, "snapshots.json")) && Directory.GetFiles(Folder, "*.es3").Length == 1;
                if (!ready) Skip = "Needs scratch/game/crosscheck/snapshots.json (F9 dump) and the save made with it (*.es3)";
            }
        }
    }
}
