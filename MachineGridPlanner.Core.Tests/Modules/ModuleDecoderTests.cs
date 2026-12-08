using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Core.Tests.Support;
using Newtonsoft.Json.Linq;
using Xunit;

namespace MachineGridPlanner.Core.Tests.Modules
{
    public class ModuleDecoderTests
    {
        private static readonly ModuleDecoder Decoder = new ModuleDecoder(MachineRules.Load());

        public static IEnumerable<object[]> Fixtures() => new[] { new object[] { "decode.json" }, new object[] { "decode-save.json" } };

        // Every item decodes to what the website's importer made of it, or to nothing where it made nothing
        [Theory]
        [MemberData(nameof(Fixtures))]
        public void DecodeMatchesGolden(string fixture)
        {
            var failures = new List<string>();
            foreach (var c in (JArray)Golden.Load(fixture)["cases"]!)
            {
                var item = SaveItemJson.Parse((JObject)c["item"]!);
                var module = Decoder.Decode(item, (bool)c["stuck"]!);
                var problem = Difference(c["expected"] as JObject, module);
                if (problem != null) failures.Add($"{c["name"]}: {problem}");
            }
            Assert.True(failures.Count == 0, $"{failures.Count} of the cases differ:\n" + string.Join("\n", failures.Take(20)));
        }

        // A Blender chem module says "module" in its name and tags but is no optimizer piece
        [Fact]
        public void IsModuleRejectsChemModules()
        {
            var chem = SaveItemJson.Parse(JObject.Parse(@"{
                ""identifier"": ""blender_module_acid"", ""name"": ""Acid Chem Module"", ""uniqueId"": 7,
                ""itemTypes"": [""MODULE""], ""_keys"": [""MODULE_TYPE_TAG""], ""_values"": [{ ""internalValueString"": ""CHEM"" }],
                ""itemShape"": { ""<width>k__BackingField"": 2, ""data"": [1, 1, 1, 1] }
            }"));
            var performance = SaveItemJson.Parse(JObject.Parse(@"{
                ""identifier"": ""system_module_performance"", ""uniqueId"": 8, ""itemTypes"": [""MODULE""],
                ""_keys"": [""BONUS_PERCENTAGE_PERFORMANCE_INT""], ""_values"": [{ ""valueInt"": 16 }],
                ""itemShape"": { ""<width>k__BackingField"": 2, ""data"": [1, 0, 1, 0, 1, 1] }
            }"));

            Assert.False(Decoder.IsModule(chem));
            Assert.True(Decoder.IsModule(performance));
        }

        private static string? Difference(JObject? expected, Module? actual)
        {
            if (expected == null) return actual == null ? null : $"decoded as {actual.DisplayName}, the website made nothing";
            if (actual == null) return "decoded as nothing";

            var diffs = new List<string>();
            void Check(string field, object? want, object? got)
            {
                if (!Equals(want, got)) diffs.Add($"{field} {got} (want {want})");
            }
            Check("color", (string)expected["color"]!, actual.Color.ToString());
            Check("shape", (string)expected["shape"]!, actual.Shape.ToString());
            Check("name", (string)expected["displayName"]!, actual.DisplayName);
            Check("effect1", (string)expected["effects"]![0]!, ItemEffects.Name(actual.Effects[0]));
            Check("effect2", (string)expected["effects"]![1]!, ItemEffects.Name(actual.Effects[1]));
            Check("value1", (double)expected["effectValues"]![0]!, (double)actual.EffectValues[0]);
            Check("value2", (double)expected["effectValues"]![1]!, (double)actual.EffectValues[1]);
            Check("locked", (bool)expected["isLocked"]!, actual.IsLocked);
            Check("uid", (long?)expected["uid"], actual.Uid);
            var stuck = expected["isStuck"] != null && (bool)expected["isStuck"]!;
            Check("stuck", stuck, actual.IsStuck);
            if (stuck)
            {
                var b = expected["baseStats"]!;
                Check("base", ((double)b["Performance"]!, (double)b["Quality"]!, (double)b["Efficiency"]!),
                    (actual.BaseStats.Performance, actual.BaseStats.Quality, actual.BaseStats.Efficiency));
            }
            return diffs.Count == 0 ? null : string.Join(", ", diffs);
        }
    }
}
