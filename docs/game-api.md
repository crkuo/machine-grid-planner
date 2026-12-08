# Game API findings (plan Step 0)

Game version 0.46D (Steam build 26525552), checked on 2026-12-08. Sources:

- The official modding guide, `ModdingGuide.md` in `dragonpan2/probably-stolen-modding`, and its example mod `LearnerMod`.
- The game's decompiled `Assembly-CSharp.dll`. The decompiled code stays only on the local machine in `scratch/game/` and is never committed; this document records only conclusions and API names.

Status: ✅ confirmed　🔶 confirmed from the code, still to test in the game　⏳ not checked yet

## Step 0 checklist

| # | Item | Status | Conclusion |
|---|---|---|---|
| a | Mono or IL2CPP | ✅ | **Mono**. The game folder has `MonoBleedingEdge/` and `Probably Stolen_Data/Managed/`, and no `GameAssembly.dll`. Mods compile directly against the DLLs in `Managed/`. |
| b | Newtonsoft.Json version | ✅ | The game bundles **13.0.2** (plus Harmony 2.4.2). Core references 13.0.x without copying it on build. |
| c | Item fields | 🔶 | See "Items" below. |
| d | Cells of modules in a machine, upgrade stage | 🔶 | See "A machine's module grid" below. |
| e | Whether `RunInBackground` runs in parallel | 🔶 | Each call starts its own `Task.Run`, so it should run in parallel; the real speed-up has to be measured in the game. |
| f | Whether reading the CPU core count passes the scanner | ⏳ | Needs `mod-scan` in the game. |
| g | Whether Alt+left-click makes the game pick up the item | ✅ (clash) | **It clashes:** left Alt is the game's "quick move to storage", and Alt+click moves the item away. Also, **O is "show controls hints"**. See "Keys" below. |
| h | Whether `CustomUIManager` can draw the board | 🔶 | It has `BeginGrid(columns, cellWidth, cellHeight)`, `AddImage` and `BeginPanel(..., id)`, and elements support `SetImageColor`, `SetText` and `SetTooltip`. A coloured 7×5 grid should be possible; modules spanning cells and #labels on cells need a prototype. |
| i | `mod-scan` for the minimal mod | ⏳ | Needs to run in the game. |

## What a mod is

- A mod is a folder: `manifest.xml` plus DLLs. For local development it goes in the game folder's `Mods/<name>/`; Workshop mods are downloaded by Steam, and the loader scans both.
- Required in `manifest.xml`: `ID`, `Name`, `Author`, `ModVersion`, `Description`, `GameVersions`, `Prerequisites`, `Assemblies`, `Capabilities`.
- The entry point implements `IMod`: `Init(ModManifest)`, `OnEnable()`, `OnDisable()`. Logging uses `new ModLog(manifest)`.
- Dev tools: put an empty `dev.txt` in the game folder and restart; F8 is the console (where `mod-scan` runs), F9 the debug menu, and a mod can add its own buttons (`ModHelper.AddDebugFunction`).
- The game's log: `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log`. There's also `mod-audit.log`, which records which mods loaded each time, their approval state and declared capabilities.

## Items (`GameItem`)

| Data needed | API |
|---|---|
| uid | `uniqueId` (**int**; 0 means not assigned yet) |
| Kind | `identifier` (for example `system_module_fineness`) |
| Name | `name`, `GetDisplayName()` |
| Tags | `state.dict`: `Dictionary<string, TagState>`; `IsTag(key)`, `GetTagReadonly(key)` |
| One tag's value | `TagState`: `identifier`, `valueString`, `valueInt`, `valueBool`, `valueEnabled` (plus float, long, double) |
| Shape (unrotated) | `shape`: `width`, `height`, `GetLocal(x, y)` |
| Shape as placed in a grid | `modifiedShape`: `minX`, `minY` (top-left), `orientation`, `flipped`, `Get(globalX, globalY)` (1 means occupied) |
| Location | `parentInventory` → `GetParentItem()`; walking up builds the path |

The save's `_keys` / `_values` are `state.dict` serialized, so `ItemSnapshot` copies straight from `state.dict` and `ModuleDecoder` needs no change. Stuck modules are recognized by `MODULE_STUCK_TAG`, as on the website.

## A machine's module grid

- `MachineHelper.GetModuleInv(machine)` returns a `GameGridInventory`; `childItems` are the items in the grid. **Note:** it casts `GetBodyStorage(item, 1)` straight to `GameGridInventory`, so it throws `InvalidCastException` for items whose second storage isn't a grid (found in Steps 15–17 when the F9 dump walked every item). The mod uses `MachineHelper.GetBodyStorage(item, 1) as GameGridInventory` instead.
- The cells an item occupies: within `modifiedShape.minX..maxX` and `minY..maxY`, the cells where `modifiedShape.Get(x, y) != 0`. That gives `PlacedSnapshot.Cells` directly, without working out rotations.
- Upgrade stage: the machine's tag `MODULE_UPGRADE_STAGE_INT` (0, 1, 2). The grid's own shape is in `GameGridInventory.inventoryShape`. The game's three sets of blocked cells (`"1"` means blocked):
  - Stage 0: `10000010001000001110000010001000001` (blocks 0, 6, 10, 16, 17, 18, 24, 28, 34)
  - Stage 1: `10000010000000000000000000001000001` (blocks 0, 6, 28, 34)
  - Stage 2: all open

  These match the blocked cells exported from the website into `machine-rules.json` exactly.
- While a machine is running, its grid is locked (`LOCKED_WORKING_TAG`); we only read, so it doesn't matter.

## Which item is under the mouse

The game itself finds the item under the mouse with `RenderHandler.RaycastElement<GameItem>(Input.mousePosition)` (a public static method; the quick moves work this way). Calling it once at the moment of the key press is enough, with no need to wait for a tooltip. It's reading a game type, so no capability is needed; to be confirmed with `mod-scan`.

Fallback: `ModHook.OnCreateTooltipEarly` / `OnCreateTooltipLate` (parameters `RichTextBuilder, GameItem`), fired when the game builds an item tooltip, to remember the last item.

## Keys

The game's default bindings (`KeyBindHelper`; players can change them in the options):

| Key | Use |
|---|---|
| E / Q | Rotate |
| F, middle mouse button | Flip |
| R | Reset orientation |
| Right mouse button | Secondary click |
| Delete | Discard |
| S | Sort menu |
| Left Ctrl | Quick move to backpack |
| Left Shift | Quick move to showcase |
| **Left Alt** | **Quick move to storage** |
| P | Pin mode |
| K | Open options |
| **O** | **Show controls hints** |
| Space | Next dialogue line |
| B | Call the next customer |

While dragging, holding Alt means "take one" and Shift "take half". Quick moves work by holding a modifier (Ctrl, Shift, Alt) and clicking an item; the item moves when the mouse is released. So **Ctrl, Shift and Alt plus left-click are all taken**.

Keys that never appear in the game's code: **M, N, J, I, U, W**, and F1, F3–F7, F10–F12 (F8 and F9 are the dev tools).

**Wheel button (recommended):** the middle mouse button is bound to `flip_item_alt` (flip), which only acts **while dragging an item** (the drag branch of `ItemMouseDragHandler`); with nothing in hand, the game ignores it entirely. So "hover an item and click the wheel with nothing in hand" is free and opens no menu. Detect it with `KeyBindHelper.GetKeyDown(KeyBindHelper.FLIP_ITEM_ALT)` and skip when `ItemMouseDragHandler.current.IsDraggingItem` is true (that's flipping). If the player rebinds flip to another key, our action follows that key. The middle button is already used by flip, so it can't be the mod's own key setting (registering it is refused), which is why a rebindable keyboard key is offered as a backup.

**Ctrl+right-click (candidate):** right-click (`secondary_click`) on an item opens the item menu, regardless of whether Ctrl, Shift or Alt is held, so Ctrl+right-click opens the menu too; nothing else in the game uses Ctrl+right-click. The menu has a public close method, `ItemContextHandler.current.Stop()`, so a mod could close it after detecting Ctrl+right-click (calling the game's public method, no Harmony). To confirm in the game: whether the menu flashes, and the timing of closing it (after the game opens it, for example the next frame). Detecting right-click should use `KeyBindHelper.GetKeyDown(KeyBindHelper.SECONDARY_CLICK)` so a rebound right-click is followed too.

A mod can put its own hotkey in the game's key settings with `ModHelper.AddGameOptionKeyBind(modId, ModHelper.OPTION_SECTION_KEYBIND, ...)`, and players can rebind it; it can't be Escape or the left mouse button, and it can't duplicate another binding. Polling must skip while `KeyBindHelper.SuppressHotkeys` is true (the player is rebinding keys).

## Background work

- `ModHelper.RunInBackground(modId, Action<CancellationToken> work, Action onFinished = null) → bool`: each call uses one `Task.Run`, so several calls run in parallel on the thread pool. When the mod isn't running it returns false and does nothing.
- **`onFinished` is only queued to the main thread when `work` ends normally and wasn't cancelled.** If `work` throws, the game logs an error line and stops, without calling `onFinished`; it's not called on cancellation either.
- `ModHelper.RunOnMainThread(modId, action)`: queues onto the main thread, at most 256 per frame.
- Mods can't start their own threads, timers or `Task.Run` (refused from 12/10).

**Effect on Step 11 (fixed; see plan.md Step 11):** `ParallelSearch` counted finished workers through `onFinished`, so once a worker threw or was cancelled, `Finished` never became true. Workers now record their own end (`finally`) and any exception, which `Poll` reports to the window; `IBackgroundRunner.Run` returns bool. The test runner `TaskBackgroundRunner` behaves like the game: no `onFinished` on exception or cancellation.

## Storing data

- Bag (one per save): `ModHelper.SetModData(modId, key, string)` / `GetModData(modId, key, fallback)`. Written with the nightly save; writes from the main menu have no effect. **Read it from `ModHook.OnGameLoadedEarly`:** the official guide says it can be read from `OnGameLoadedInit` on, but `PlayerStore.LoadGame` fires `OnGameLoadedInit` before `ES3.LoadInto("playerStore")`, so reading in Init gets nothing (seen in the game: the Bag showed 0 after sleeping, though the save had it). `OnGameLoadedEarly` fires after the save is read; a new game fires `OnNewGameStarted`.
- A mod may read another mod ID's data (`GetModData`, `ReadModDataFileText`); it may only write into its own data folder. The rename from `module_optimizer` to `machine_grid_planner` relies on this to import the old data once.
- Settings (shared by all saves): `ModHelper.WriteModDataFileText(modId, relativePath, text)` / `ReadModDataFileText`, written to the mod's own folder under the save folder; no `files` capability needed.

## Windows

- `CustomUIManager.Window(id, title, layer)` starts a window; chain elements, then `Show()`. `UseMachineryStyle()` gives it the machine window look.
- Layout: `BeginRow`, `BeginColumn`, `BeginPanel(width, height, ..., id)`, `BeginGrid(columns, cellWidth, cellHeight, spacing)`, `BeginScroll`, `BeginTabs` / `BeginTab`.
- Elements: `AddLabel`, `AddHeader`, `AddButton`, `AddImage`, `AddToggle`, `AddSlider`, `AddInput`, `AddDropdown`, `AddProgressBar` and more; elements with an `id` can be updated later through `window.Get(id)` (`SetText`, `SetImageColor`, `SetProgress`, `SetTooltip`, `SetVisible`).
- Windows on the scene layer are destroyed with the scene; rebuild them after `ModHook.OnGameLoadedNormal` when needed.

## Step 0 in-game tests (2026-12-08, 0.46D, Ryzen 7 9800X3D)

Run in the game with a throwaway test mod (`scratch/spike-mod/`, not committed).

- **c Item data ✅:** hovering a module and pressing a key, `RaycastElement<GameItem>` returns the item in 0.1–0.3 ms. `uniqueId`, `identifier`, name, `shape`, `modifiedShape` and `state.dict` can all be read; tag names and values match the save (for example `BONUS_PERCENTAGE_PERFORMANCE_INT` int=45), so `ModuleDecoder` needs no change. Names are the game's original text (Simplified Chinese in the save, for example 超频模组), not the Traditional text a translation mod displays. Walking up `parentInventory` gives "3D打印机#11188 < 超科技儲藏區#55511".
- **d Machines 🔶:** modules inside a machine can be read, and the path points at their machine. But when the mouse is on an empty spot of a **machine window** (not on a module), `RaycastElement<GameItem>` returns nothing: it hits the window itself, not an item. Using the hit node's `FindParentWindow().parentItems` to find the window's machine instead was confirmed in round two.
- **e Parallel ✅:** running the same pure computation job 1, 2, 4 and 8 times at once with `RunInBackground`, the wall-clock time was about 360 ms every time (350 ms per job), so all 8 jobs really ran at once on different cores.
- **f CPU core count ✅:** `Environment.ProcessorCount` and `SystemInfo.processorCount` both return 16. When the mod was enabled, the game's scan reported `caps=none`, `trust=Match`, so nothing used needs a capability; in round two the mod called `ModSecurityDebug.Scan` itself (what `mod-scan` runs), with the result `declared: none`, `detected: none`, "manifest covers everything detected".
- **g Keys ✅:** with nothing in hand, the wheel and M only trigger our detection; holding an item, clicking the wheel has `IsDraggingItem` true (it flips as usual, and we skip).
- **h Windows ✅ (approach settled):** a `UseMachineryStyle()` window looks like the game's machine windows, and `BeginGrid(7, …)` lays out a 7×5 grid with centred `#n` labels. But a **panel** (`BeginPanel`) has a dark sprite and `SetImageColor` multiplies, so tinted panels come out dark and dirty; a **sprite-less image** (`AddImage(null)`) tints accurately and brightly. So the board's coloured cells use images, or `UnityEngine.UI` Images placed directly under `CurrentContainer` (which can draw a module spanning cells as one block). `UnityEngine.UI` is a capability-free namespace.
- **i Scan ✅:** as above; everything the test mod used (`RunInBackground`, `RaycastElement`, `EventSystem.RaycastAll`, its own `MonoBehaviour` with `DontDestroyOnLoad`, `Stopwatch`, `ModHelper` file reads and writes, `CustomUIManager`) needs no capability. `mod-scan` only prints to the F8 console, not to the log.
- **d Machines (round three):** hovering a **machine item in storage** and pressing M, `GetModuleInv` reads the module grid directly (even with the machine window closed): in the grid shape `inventoryShape`, `1` is a blocked cell, and the cells modules occupy can be computed (for example the alarm's transmitter module occupies (1,0)–(1,3)). The alarm has no `MODULE_UPGRADE_STAGE_INT` tag (read as -1), so blocked cells must follow `inventoryShape`, not just the upgrade stage. When the mouse is on an empty cell or the title bar of a **machine window**, `RaycastElement<GameItem>` is empty, but the hit node's `TreeNodeRender.FindParentWindow().parentItems` is that machine (round four: 3D printer #7807); non-machine windows such as storage have empty `parentItems`. So "the machine under the mouse" is found by first checking whether the hit item itself has a module grid, and otherwise the `parentItems` of the window holding the hit node.
- **d Compared with the save ✅:** for the 7 modules in 3D printer #7807, the `minX`, `minY`, orientation and flip read in the game are identical to save 13 (day 118).
- **The upgrade stage must be read from `state.dict`:** the printer's `MODULE_UPGRADE_STAGE_INT` value is 2, but the tag is **disabled** (`valueEnabled=false`). `GameItem.IsTag` only recognizes enabled tags, so it says there's none; the website and the save read the value directly. The mod reads the value from `state.dict` the same way the save does (as `ItemSnapshot` already copies it), never with `IsTag`. Stage 2 maps to the fully open grid, matching the game's `inventoryShape`. The alarm has no such tag, but it isn't something the optimizer handles.
- **Left for Step 17:** drawing modules spanning cells as one block (`UnityEngine.UI` Images under `CurrentContainer`), and the font for Chinese text in our window (the log warns that the `OfficeCodePro` font lacks Chinese characters; the source isn't clear yet).

**Step 0 conclusion: go ahead.** Both c and d can read the data; the parallel search can use several cores, with the worker count following `Environment.ProcessorCount`; the mod needs no capability at all; the controls are the wheel plus M as a backup.
