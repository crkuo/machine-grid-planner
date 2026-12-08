using System.Collections.Generic;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Scoring;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Mod.Storage
{
    /* The player's settings, one per machine type and shared by every save: a file in the mod's own data folder (no capability needed).
     * A type never changed shows the website's defaults for it
     */
    public sealed class SettingsRepository
    {
        private const string FileName = "settings.json";
        private readonly string modId;
        private readonly MachineRules rules;
        private Dictionary<string, string>? byType;

        public SettingsRepository(string modId, MachineRules rules)
        {
            this.modId = modId;
            this.rules = rules;
        }

        public ObjectiveSettings Load(string machineName)
        {
            var type = rules.TypeOf(machineName) ?? machineName;
            return All().TryGetValue(type, out var json) ? ObjectiveSettings.FromJson(json) : ObjectiveSettings.FromDefaults(rules.Defaults(machineName));
        }

        public void Save(string machineName, ObjectiveSettings settings)
        {
            var all = All();
            all[rules.TypeOf(machineName) ?? machineName] = settings.ToJson();
            var file = new JObject();
            foreach (var pair in all) file[pair.Key] = JObject.Parse(pair.Value);
            ModHelper.WriteModDataFileText(modId, FileName, file.ToString());
        }

        // Read once; a damaged file is an error for the caller, not silently replaced
        private Dictionary<string, string> All()
        {
            if (byType != null) return byType;
            byType = new Dictionary<string, string>();
            var text = ModHelper.ReadModDataFileText(modId, FileName);
            if (string.IsNullOrEmpty(text))
            {
                // First start under the new ID: take over the settings saved under the old one
                text = LegacyData.OldDataFile(FileName);
                if (!string.IsNullOrEmpty(text)) ModHelper.WriteModDataFileText(modId, FileName, text);
            }
            if (!string.IsNullOrEmpty(text))
                foreach (var pair in JObject.Parse(text).Properties()) byType[pair.Name] = pair.Value.ToString(Newtonsoft.Json.Formatting.None);
            return byType;
        }
    }
}
