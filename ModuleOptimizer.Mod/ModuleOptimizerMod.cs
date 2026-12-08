using System;
using System.Collections.Generic;
using System.Linq;
using ModuleOptimizer.Core.Bags;
using ModuleOptimizer.Core.Modules;
using ModuleOptimizer.Core.Rules;
using ModuleOptimizer.Core.Snapshots;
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
        private OptimizerWindow optimizer = null!;
        private GameObject? host;
        private KeyCode spareKey = KeyCode.M;
        // Null until a run is loaded, and when the save's Bag could not be read (so it is never overwritten)
        private Bag? bag;
        // The modules locked in their machines; null like the Bag until a run is loaded
        private HashSet<long>? locks;
        private LockRepository lockRepo = null!;

        public void Init(ModManifest manifest)
        {
            log = new ModLog(manifest);
            rules = MachineRules.Load();
            decoder = new ModuleDecoder(rules);
            reader = new GameInventoryReader(rules);
            bags = new BagRepository(Id, decoder);
            toast = new Toast(Id);
            lockRepo = new LockRepository(Id);
            optimizer = new OptimizerWindow(Id, rules, decoder, new SettingsRepository(Id, rules), bags, new ModBackgroundRunner(Id),
                () => bag, () => locks, () => lockRepo.Save(locks!), Endpoint, message => log.Log(message));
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
            watcher.OnFrame = () =>
            {
                toast.Tick();
                Endpoint("search", optimizer.Tick);
            };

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
            optimizer.CloseAll();
            if (host != null) UnityEngine.Object.Destroy(host);
            bag = null;
            locks = null;
            log.Log("Disabled");
        }

        private void OnGameLoaded() => Endpoint("load", () =>
        {
            optimizer.CloseAll();
            bag = null;
            locks = null;
            bag = bags.Load();
            locks = lockRepo.Load();
            log.Log($"Bag loaded: {bag.Entries.Count} modules, {locks.Count} locked");
        });

        private void OnKey()
        {
            var selected = GameSelection.Items();
            if (selected.Count > 0) { AddSelectionToBag(selected); return; }
            var item = HoverTracker.ItemUnderMouse();
            if (item != null && IsSupportedMachine(item)) { OpenMachine(item); return; }
            // Storage and machines the rules do not cover (a tape player) have a grid too, but nothing to optimize
            if (item != null && reader.HasModuleBay(item)) { toast.Show($"{reader.MachineName(item)} 不在支援的機器清單"); return; }
            if (item != null) { ToggleBag(item); return; }
            var machine = HoverTracker.WindowOwnerUnderMouse(IsSupportedMachine);
            if (machine != null) OpenMachine(machine);
        }

        // A box selection goes into the Bag in one go: only adds (a module already in the Bag stays), non-modules are skipped
        private void AddSelectionToBag(IReadOnlyList<GameItem> items)
        {
            if (bag == null) { toast.Show("Bag 還沒載入（請先載入存檔）"); return; }
            int added = 0, already = 0, skipped = 0;
            foreach (var item in items)
            {
                if (bag.Contains(item.uniqueId)) { already++; continue; }
                var action = bag.Toggle(reader.ReadItem(item), reader.LocationPath(item));
                if (action.Kind == BagActionKind.Added) added++;
                else skipped++;
            }
            if (added > 0)
            {
                bags.Save(bag);
                optimizer.BagChanged();
            }
            log.Log($"Bag selection of {items.Count}: {added} added, {already} already in, {skipped} not modules; Bag holds {bag.Entries.Count}");
            toast.Show($"已加入 {added} 個模組" + (already > 0 ? $"，{already} 個已在 Bag" : "") + (skipped > 0 ? $"，略過 {skipped} 個非模組" : ""));
        }

        private bool IsSupportedMachine(GameItem item) => rules.NameOf(item.identifier) != null && reader.HasModuleBay(item);

        private void ToggleBag(GameItem item)
        {
            if (bag == null) { toast.Show("Bag 還沒載入（請先載入存檔）"); return; }
            var location = reader.LocationPath(item);
            var action = bag.Toggle(reader.ReadItem(item), location);
            if (action.Kind != BagActionKind.Rejected)
            {
                bags.Save(bag);
                optimizer.BagChanged();
            }
            log.Log($"Bag {action} for {item.identifier} uid {item.uniqueId} at {location}; Bag holds {bag.Entries.Count}");
            toast.Show(Describe(action));
        }

        private void OpenMachine(GameItem machine)
        {
            var snapshot = reader.ReadMachine(machine)!;
            log.Log($"Machine {snapshot.Name} at {snapshot.LocationPath}: stage {snapshot.UpgradeStage?.ToString() ?? "none"}, {snapshot.Modules.Count} items in the bay");
            // The bay the game reports is used; a layout the rules disagree with is worth knowing about
            var expected = rules.LockedCells(rules.Tier(snapshot.Name, snapshot.UpgradeStage));
            if (snapshot.BlockedCells != null && !snapshot.BlockedCells.SequenceEqual(expected))
                log.Log($"Warning: {snapshot.Name}'s bay blocks {string.Join(",", snapshot.BlockedCells)}; its stage implies {string.Join(",", expected)}");
            var owned = reader.OwnedById();
            optimizer.Open(snapshot, uid => owned.TryGetValue(uid, out var item) ? Current(item) : null);
        }

        private CurrentItem Current(GameItem item)
        {
            var snapshot = reader.ReadItem(item);
            return new CurrentItem(snapshot, reader.LocationPath(item), reader.IsStuckInMachine(item, snapshot));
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
