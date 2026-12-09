using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Bags;
using MachineGridPlanner.Core.Modules;
using MachineGridPlanner.Core.Rules;
using MachineGridPlanner.Core.Snapshots;
using MachineGridPlanner.Mod.Debug;
using MachineGridPlanner.Mod.Game;
using MachineGridPlanner.Mod.Controls;
using MachineGridPlanner.Mod.Storage;
using MachineGridPlanner.Mod.UI;
using UnityEngine;

namespace MachineGridPlanner.Mod
{
    /* The mod's entry point. The endpoints, where exceptions are caught, logged in full and shown to the player, are the key handler,
     * the game hooks and the F9 buttons; nothing below them catches
     */
    public sealed class MachineGridPlannerMod : IMod
    {
        public const string Id = "machine_grid_planner";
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
        private UidSetRepository lockRepo = null!;
        // Shortlisted modules the player requires on the board; null like the shortlist until a run is loaded
        private HashSet<long>? required;
        private UidSetRepository requiredRepo = null!;

        public void Init(ModManifest manifest)
        {
            log = new ModLog(manifest);
            rules = MachineRules.Load();
            decoder = new ModuleDecoder(rules);
            reader = new GameInventoryReader(rules);
            bags = new BagRepository(Id, decoder);
            toast = new Toast(Id);
            lockRepo = new UidSetRepository(Id, UidSetRepository.Locks);
            requiredRepo = new UidSetRepository(Id, UidSetRepository.Required);
            optimizer = new OptimizerWindow(Id, rules, decoder, new SettingsRepository(Id, rules), bags, new ModBackgroundRunner(Id),
                () => bag, () => locks, () => lockRepo.Save(locks!), () => required, () => requiredRepo.Save(required!),
                new StorageMarkers(() => reader.OwnedById()), Endpoint, message => log.Log(message));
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

            ModHook.OnGameLoadedInit += OnGameLoading;
            ModHook.OnGameLoadedEarly += OnGameLoaded;
            ModHook.OnNewGameStarted += OnNewGame;
            ModHelper.AddGameOptionKeyBind(Id, ModHelper.OPTION_SECTION_KEYBIND, "spare_key",
                () => Loc.T("keybind_name"), () => spareKey,
                k => { spareKey = k; PlayerPrefs.SetInt(SpareKeyPref, (int)k); },
                () => Loc.T("keybind_desc"));
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_MODDING, "Machine Grid Planner: dump snapshots",
                () => Endpoint("dump", () => toast.Show("Dump: " + SnapshotDump.Write(Id, reader, decoder))));
            // The scanner's report (what F8 mod-scan prints) into the log, where it can be read back
            ModHelper.AddDebugFunction(Id, ModHelper.DEBUG_CATEGORY_MODDING, "Machine Grid Planner: scan",
                () => Endpoint("scan", () => log.Log("SCAN\n" + ModSecurityDebug.Scan(Id))));
            log.Log("Enabled");
        }

        public void OnDisable()
        {
            ModHook.OnGameLoadedInit -= OnGameLoading;
            ModHook.OnGameLoadedEarly -= OnGameLoaded;
            ModHook.OnNewGameStarted -= OnNewGame;
            ModHelper.RemoveGameOptions(Id);
            toast.Close();
            optimizer.Close();
            if (host != null) UnityEngine.Object.Destroy(host);
            bag = null;
            locks = null;
            required = null;
            log.Log("Disabled");
        }

        /* The game fires OnGameLoadedInit before it reads the save (PlayerStore.LoadGame: the hook, then ES3.LoadInto), so the mod
         * data is not there yet: reading the Bag there gave an empty one after every sleep. Drop the old run's Bag there, and read
         * the save's in OnGameLoadedEarly, which fires right after the save is read
         */
        private void OnGameLoading() => Endpoint("loading", () =>
        {
            optimizer.Close();
            bag = null;
            locks = null;
            required = null;
        });

        private void OnGameLoaded() => Endpoint("load", LoadBag);

        // A new run has no save to read: an empty Bag (and no locks) from its own empty store
        private void OnNewGame(string scenario) => Endpoint("new game", LoadBag);

        private void LoadBag()
        {
            var adopted = LegacyData.AdoptSaveData(Id);
            if (adopted > 0) log.Log($"Moved {adopted} saved entries from the old ID {LegacyData.OldId}");
            bag = bags.Load();
            locks = lockRepo.Load();
            required = requiredRepo.Load();
            log.Log($"Bag loaded: {bag.Entries.Count} modules, {locks.Count} locked, {required.Count} required");
        }

        private void OnKey()
        {
            var selected = GameSelection.Items();
            if (selected.Count > 0) { AddSelectionToBag(selected); return; }
            var item = HoverTracker.ItemUnderMouse();
            if (item != null && IsSupportedMachine(item)) { OpenMachine(item); return; }
            // Storage and machines the rules do not cover (a tape player) have a grid too, but nothing to optimize
            if (item != null && reader.HasModuleBay(item)) { toast.Show(Loc.T("machine_not_supported", GameInventoryReader.DisplayName(item))); return; }
            if (item != null) { ToggleBag(item); return; }
            var machine = HoverTracker.WindowOwnerUnderMouse(IsSupportedMachine);
            if (machine != null) OpenMachine(machine);
        }

        // A box selection goes into the Bag in one go: only adds (a module already in the Bag stays), non-modules are skipped
        private void AddSelectionToBag(IReadOnlyList<GameItem> items)
        {
            if (bag == null) { toast.Show(Loc.T("bag_not_loaded")); return; }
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
            toast.Show(Loc.T("batch_added", added) + (already > 0 ? Loc.T("batch_already", already) : "") + (skipped > 0 ? Loc.T("batch_skipped", skipped) : ""));
        }

        private bool IsSupportedMachine(GameItem item) => rules.NameOf(item.identifier) != null && reader.HasModuleBay(item);

        private void ToggleBag(GameItem item)
        {
            if (bag == null) { toast.Show(Loc.T("bag_not_loaded")); return; }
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
            return new CurrentItem(snapshot, reader.LocationPath(item), reader.IsStuckInMachine(item, snapshot), GameInventoryReader.DisplayName(item),
                GameInventoryReader.IsInMachine(item));
        }

        private static string Describe(BagAction action)
        {
            switch (action.Kind)
            {
                case BagActionKind.Added: return Loc.T("bag_added", action.Number!);
                case BagActionKind.Removed: return Loc.T("bag_removed", action.Number!);
                default: return Loc.T(action.Reason == BagRejectReason.NotAModule ? "bag_not_module" : "bag_no_id");
            }
        }

        private void Endpoint(string what, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                log.Error($"{what} failed: {e}");
                toast.Show(Loc.T("error", what, e.Message));
            }
        }
    }
}
