using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Mod.Storage
{
    /* The modules the player locked in their machines, by uid. Like the Bag it lives in the save (uids belong to one save) and is
     * written with the game's nightly save
     */
    public sealed class LockRepository
    {
        private const string Key = "locks";
        private readonly string modId;

        public LockRepository(string modId) => this.modId = modId;

        // None for a save that has none; a JSON error for one that cannot be read
        public HashSet<long> Load()
        {
            var json = ModHelper.GetModData(modId, Key);
            return string.IsNullOrEmpty(json) ? new HashSet<long>() : new HashSet<long>(JArray.Parse(json).Select(t => (long)t));
        }

        public void Save(HashSet<long> locked) => ModHelper.SetModData(modId, Key, new JArray(locked.OrderBy(u => u)).ToString(Newtonsoft.Json.Formatting.None));
    }
}
