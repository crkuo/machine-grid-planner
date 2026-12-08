using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MachineGridPlanner.Mod.Storage
{
    /* A set of module uids kept in the save under one key: the modules locked in their machines ("locks") and the shortlisted
     * modules the player chose to leave in the machine they sit in ("kept_in_machine"). Uids belong to one save, so like the
     * shortlist these live in it and are written with the game's nightly save
     */
    public sealed class UidSetRepository
    {
        public const string Locks = "locks";
        public const string KeptInMachine = "kept_in_machine";

        private readonly string modId;
        private readonly string key;

        public UidSetRepository(string modId, string key)
        {
            this.modId = modId;
            this.key = key;
        }

        // Empty for a save that has none; a JSON error for one that cannot be read
        public HashSet<long> Load()
        {
            var json = ModHelper.GetModData(modId, key);
            return string.IsNullOrEmpty(json) ? new HashSet<long>() : new HashSet<long>(JArray.Parse(json).Select(t => (long)t));
        }

        public void Save(HashSet<long> uids) => ModHelper.SetModData(modId, key, new JArray(uids.OrderBy(u => u)).ToString(Newtonsoft.Json.Formatting.None));
    }
}
