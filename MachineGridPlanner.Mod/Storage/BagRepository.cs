using MachineGridPlanner.Core.Bags;
using MachineGridPlanner.Core.Modules;

namespace MachineGridPlanner.Mod.Storage
{
    /* The Bag lives in the save (ModHelper.SetModData): one Bag a save slot, written with the game's nightly save. Only usable while a
     * run is loaded, and read from ModHook.OnGameLoadedEarly on: the game fires OnGameLoadedInit before it reads the save
     */
    public sealed class BagRepository
    {
        private const string Key = "bag";
        private readonly string modId;
        private readonly ModuleDecoder decoder;

        public BagRepository(string modId, ModuleDecoder decoder)
        {
            this.modId = modId;
            this.decoder = decoder;
        }

        // An empty Bag for a save that has none; FormatException (from Bag.FromJson) for one that cannot be read
        public Bag Load()
        {
            var json = ModHelper.GetModData(modId, Key);
            return string.IsNullOrEmpty(json) ? new Bag(decoder) : Bag.FromJson(json, decoder);
        }

        public void Save(Bag bag) => ModHelper.SetModData(modId, Key, bag.ToJson());
    }
}
