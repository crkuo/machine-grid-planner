using MachineGridPlanner.Mod;

namespace MachineGridPlanner.Mod.UI
{
    /* The mod's texts in the game's language: Localization/<locale>.csv (en, zh), English when the game's language has no file.
     * Missing keys come back as the key itself, with a warning in the log
     */
    public static class Loc
    {
        public static string T(string key, params object[] args) => ModHelper.GetLocalized(MachineGridPlannerMod.Id, key, args);

        // The game's language code, to notice a change while a window is open
        public static string Code => ModHelper.GetCurrentLocale()?.Identifier.Code ?? "en";
    }
}
