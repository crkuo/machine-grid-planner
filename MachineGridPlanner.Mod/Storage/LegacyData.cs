namespace MachineGridPlanner.Mod.Storage
{
    /* The mod was called "Module Optimizer" with the ID module_optimizer until 2026-12-08. Its data moves over to the new ID once:
     * the Bag and locks stored in each save (moved when that save is loaded) and the settings file shared by every save.
     * The game lets a mod read another ID's data; it only refuses writes into another mod's data folder, so the old file stays
     */
    public static class LegacyData
    {
        public const string OldId = "module_optimizer";

        // Moves every key the old ID stored in the loaded save to the new ID, unless the new ID already has it. Returns how many moved
        public static int AdoptSaveData(string newId)
        {
            var moved = 0;
            foreach (var key in ModHelper.GetModDataKeys(OldId))
            {
                if (!ModHelper.HasModData(newId, key))
                {
                    ModHelper.SetModData(newId, key, ModHelper.GetModData(OldId, key));
                    moved++;
                }
                ModHelper.RemoveModData(OldId, key);
            }
            return moved;
        }

        // The old ID's copy of a shared data file, or null when there is none
        public static string? OldDataFile(string fileName) =>
            ModHelper.ModDataFileExists(OldId, fileName) ? ModHelper.ReadModDataFileText(OldId, fileName) : null;
    }
}
