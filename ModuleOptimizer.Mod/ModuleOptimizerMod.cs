using System;
using ModuleOptimizer.Core.Bags;
using ModuleOptimizer.Core.Modules;
using ModuleOptimizer.Core.Rules;
using ModuleOptimizer.Mod.Debug;
using ModuleOptimizer.Mod.Game;
using ModuleOptimizer.Mod.Controls;
using ModuleOptimizer.Mod.Storage;
using ModuleOptimizer.Mod.UI;
using UnityEngine;

namespace ModuleOptimizer.Mod
{
    /* The mod's entry point. The endpoints, where exceptions are caught, logged in full and shown to the player, are the key handler,
     * the game hooks and the F9 buttons; nothing below them catches
     */
    public sealed class ModuleOptimizerMod : IMod
    {
        public const string Id = "module_optimizer";
        private const string SpareKeyPref = Id + ".spare_key";

        private ModLog log = null!;
        private MachineRules rules = null!;
        private ModuleDecoder decoder = null!;
        private GameInventoryReader reader = null!;
        private BagRepository bags = null!;
        private Toast toast = null!;
        private GameObject? host;
        private KeyCode spareKey = KeyCode.M;
        // Null until a run is loaded, and when the save's Bag could not be read (so it is never overwritten)
        private Bag? bag;

        public void Init(ModManifest manifest)
        {
            log = new ModLog(manifest);
            rules = MachineRules.Load();
            decoder = new ModuleDecoder(rules);
            reader = new GameInventoryReader(rules);
            bags = new BagRepository(Id, decoder);
            toast = new Toast(Id);
            spareKey = (KeyCode)PlayerPrefs.GetInt(SpareKeyPref, (int)KeyCode.M);
            log.Log("Loaded");
        }

        public void OnEnable()
        {
            host = new GameObject(Id);
            UnityEngine.Object.DontDestroyOnLoad(host);
            var watcher = host.AddComponent<InputWatcher>();
            watcher.SpareKey = () => spareKey;
            watcher.OnPressed = () => Endpoint("key", OnKey);
            watcher.OnFrame = () => toast.Tick();

            ModHook.OnGameLoadedInit += OnGameLoaded;
            ModHelper.AddGameOptionKeyBind(Id, ModHelper.OPTION_SECTION_KEYBIND, "spare_key",
                () => "Module Optimizer: add to Bag / open", () => spareKey,
                k => { spareKey = k; PlayerPrefs.SetInt(SpareKeyPref, (int)k); },
                () => "Hover a module (add to or remove from your Bag) or a machine (open the optimizer). The wheel click does the same.");
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_MODDING, "Module Optimizer: dump snapshots",
                () => Endpoint("dump", () => toast.Show("Dump: " + SnapshotDump.Write(Id, reader, decoder))));
            // The scanner's report (what F8 mod-scan prints) into the log, where it can be read back
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_MODDING, "Module Optimizer: scan",
                () => Endpoint("scan", () => log.Log("SCAN\n" + ModSecurityDebug.Scan(Id))));
            log.Log("Enabled");
        }

        public void OnDisable()
        {
            ModHook.OnGameLoadedInit -= OnGameLoaded;
            ModHelper.RemoveGameOptions(Id);
            toast.Close();
            if (host != null) UnityEngine.Object.Destroy(host);
            bag = null;
            log.Log("Disabled");
        }

        private void OnGameLoaded() => Endpoint("load", () =>
        {
            bag = null;
            bag = bags.Load();
            log.Log($"Bag loaded: {bag.Entries.Count} modules");
        });

        private void OnKey()
        {
            var item = HoverTracker.ItemUnderMouse();
            if (item != null && reader.HasModuleBay(item)) { OpenMachine(item); return; }
            if (item != null) { ToggleBag(item); return; }
            var machine = HoverTracker.WindowOwnerUnderMouse(reader.HasModuleBay);
            if (machine != null) OpenMachine(machine);
        }

        private void ToggleBag(GameItem item)
        {
            if (bag == null) { toast.Show("Bag 還沒載入（請先載入存檔）"); return; }
            var location = reader.LocationPath(item);
            var action = bag.Toggle(reader.ReadItem(item), location);
            if (action.Kind != BagActionKind.Rejected) bags.Save(bag);
            log.Log($"Bag {action} for {item.identifier} uid {item.uniqueId} at {location}; Bag holds {bag.Entries.Count}");
            toast.Show(Describe(action));
        }

        // Step 18 opens the optimizer window here; until then it shows what the window would start from
        private void OpenMachine(GameItem machine)
        {
            var snapshot = reader.ReadMachine(machine)!;
            log.Log($"Machine {snapshot.Name} at {snapshot.LocationPath}: stage {snapshot.UpgradeStage?.ToString() ?? "none"}, {snapshot.Modules.Count} items in the bay");
            toast.Show($"{snapshot.Name}：機器內 {snapshot.Modules.Count} 個物品");
        }

        private static string Describe(BagAction action)
        {
            switch (action.Kind)
            {
                case BagActionKind.Added: return $"已加入 Bag #{action.Number}";
                case BagActionKind.Removed: return $"已移出 Bag（#{action.Number}）";
                default: return action.Reason == BagRejectReason.NotAModule ? "只能加入模組" : "這個模組還沒有編號，無法加入";
            }
        }

        private void Endpoint(string what, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                log.Error($"{what} failed: {e}");
                toast.Show($"Module Optimizer 發生錯誤（{what}）：{e.Message}");
            }
        }
    }
}
