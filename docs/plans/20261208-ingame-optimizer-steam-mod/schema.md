# Schema Rationale: In-game single-machine optimizer (Steam mod)

## Scenarios this schema must support

1. **Add to the Bag.** In the game's backpack or in any machine, the player hovers a real module and clicks the wheel (or the backup key M). The module joins "My Bag" with a #number, and a toast says "Added to Bag #n". If it's in another machine, the Bag card shows which one.
2. **Remove from the Bag.** Clicking the wheel again on a module already in the Bag, or clicking ✕ on its card, removes it. Clicking the wheel on a non-module only shows "Only modules can go in the Bag", and the Bag is unchanged.
3. **The Bag follows the save.** Each save has its own Bag. Switching saves shows a different Bag; after restarting the game, the same save's Bag is still there with the same #numbers.
4. **Open the window.** The player hovers a machine and clicks the wheel (or the backup key M) to open that machine's optimizer window. The machine type, upgrade stage (which cells are blocked) and the modules currently in the machine are filled in automatically. The window first shows the current layout and current stats.
5. **Basic settings.** Each stat can be Auto (maximize), Target (a hard minimum, with a target %) or Off (not scored), and the three stats can be dragged into a rank order. Settings are remembered per machine type and apply to all saves; machine types never changed use the defaults from the website's `machineDefaults.ts`.
6. **Solve.** After pressing "Optimize", the candidates are the modules in this machine plus the modules in the Bag, minus those that can't go in this machine (other machines' machine-specific modules and special modules, by the same rules as the website's `fitsMachine` / `isSpecialModule`). Solving runs in the background, and the game must not freeze.
7. **See the result.** While solving, the layout tab, the comparison table and the stall countdown bar keep updating. When the stall timer runs out, Stop is pressed or the window is closed, solving ends and keeps the best layout. The result is display-only: layout cells are marked with #numbers, a placement list (#number, name, coordinates) sits beside it, and the player places modules by hand; nothing moves automatically.
8. **Stats match the website.** For the same layout, the Performance, Quality and Efficiency computed in the game must exactly equal the website's `calculateBoardStats`.
9. **Stops when the game updates or the developer blocks it.** When the mod is disabled, the background search must stop too; capabilities refused from 12/10 on (`threads`, `reflection-external`, `native`, `dynamic-code`) must not be used.

## ItemSnapshot / MachineSnapshot / PlacedSnapshot

**Serves scenario(s):** 1, 4, 6, 8, 9
**Why this shape:**

- Background threads can't touch Unity or game objects (scenario 9), so the main thread first copies the data it needs into these three plain data objects, and the background only reads them. This also means Core doesn't reference the game, and its tests run on Linux.
- The fields match the save's `saveItems` fields, because the save is the game objects serialized, and the website already has a full set of rules for reading it:
  - `Identifier`: for example `system_module_fineness`; identifies the module kind regardless of language (`ITEM_NAMES` in `saveImport.ts`).
  - `ShapeWidth`, `ShapeData`, `Blocks`: shape data.
  - `Tags`: the raw tags, including `BONUS_PERCENTAGE_*_INT`, effect strings and `MODULE_STUCK_TAG`. Tags aren't interpreted here; all of that is left to `ModuleDecoder`, so the rules live in one place.
- `ItemSnapshot.LocationPath`: where the module is now, for example `Inv. > Machine Bay 1 > Furnace 1`. Scenario 1 needs it to show "In Furnace 1" on the card.
- `MachineSnapshot.Tier`: the upgrade stage, which decides the blocked cells (scenario 4).
- `PlacedSnapshot`: cell and orientation of each module in the machine, used to show the current layout and as the search's starting point (scenarios 4, 7).

**Rejected alternatives:** serializing the whole save to JSON in the game and feeding it to the website's decoder. That would serialize the entire inventory each time, and the decoding rules would still have to be rewritten in C#.

## ModuleShapes

**Serves scenario(s):** 7, 8
**Why this shape:** each shape's orientations after rotating and flipping, copied from `PRECOMPUTED_ORIENTATIONS` in `utils.ts`; the orientation numbers must be exactly the website's. That way the reference data (golden) can be compared cell by cell, and orientations in the placement list match the website's codes.

## ModuleDecoder

**Serves scenario(s):** 1, 2, 6, 8
**Why this shape:** two methods:

- `Decode(ItemSnapshot) → Module`: decodes colour, shape, effect and effect value, stuck flag and base stats.
- `IsModule(ItemSnapshot)`: whether an item is a module.

The rules come from the module-decoding section of `SaveFileImporter.tsx`, lines 268–440. On the website this code sits in a React component's closure and can't be called on its own, so the reference data was exported by wrapping that component unchanged into a function; the results are frozen in `golden/decode*.json`, and the C# port is compared entry by entry (scenario 8; see "Frozen reference data" below).
`IsModule` is also what `BagToggleRule` uses to decide "is this a module" (scenario 2), so that check exists in one place only.

## Module

**Serves scenario(s):** 6, 7, 8
**Why this shape:**

- `Uid`: the game's `uniqueId` for each item. The Bag uses it to recognize the same item (scenarios 2, 3), and the placement list uses it to map to the #number.
- `BaseStats` and `Effects` are stored separately: Node, Receiver, Side Mount, Top Mount and Negative Feedback depend on neighbours or the board's edge, so they can only be computed in `BoardStatsCalculator`.
- `IsSpecial`: scenario 6's exclusion rule is applied once when building candidates; the solver doesn't check it again.

## MachineRules

**Serves scenario(s):** 4, 5, 6
**Why this shape:** `machine-rules.json` was exported once from the website's code and is maintained by hand in this repo from then on. It contains:

- Each machine type's default settings: `defaultIgnoreStats`, `defaultTargetStats`, `defaultMaximizeStats`.
- Which machine-specific modules fit which machines (`fitsMachine`).
- The blocked cells per upgrade stage (`initializeBoard`), and the Evaporator's 4×4 board.

C# only reads this file; no rules are hard-coded.

**Rejected alternatives:** translating `machineDefaults.ts` (823 lines) into C# by hand. Every website change would then need to be mirrored.

## Bag / BagEntry / BagToggleRule

**Serves scenario(s):** 1, 2, 3
**Why this shape:**

- `BagEntry` has four fields: `Number` (#number), `Uid`, `Snapshot` (the ItemSnapshot at the time it was added) and `LocationPath`.
- **Why store a snapshot:** when the window opens, the player may be somewhere else and a Bag module may not be readable, so its data is stored when it's added. Opening the window looks up the current item by uid and, if found, refreshes the snapshot and location (handled by `CandidatePool`).
- **#numbers only go up and aren't reused after removal:** while the player places modules, a #number must keep pointing at the same module (scenarios 3, 7). (Later changed at the user's request to reuse the smallest free number; see plan Step 17.)
- `BagToggleRule.Decide` returns only three outcomes: added, removed, or rejected (with a reason). Deciding is separate from storing, so every branch can be tested outside the game.
- `Bag.ToJson` / `FromJson`: use the game's bundled Newtonsoft.Json. The official guide says that library can be used directly, but a mod must not ship its own copy.

## CandidatePool / Candidate

**Serves scenario(s):** 1, 6, 7
**Why this shape:** `Build(machine, bag, rules)` works in this order:

1. Merge the machine's modules and the Bag's modules; one uid counts once (a Bag module may also be in this machine).
2. Leave out modules that can't go in this machine, by `MachineRules.Fits` and `IsSpecial`.
3. Give each candidate a display label: Bag modules use their #number; modules in the machine that aren't in the Bag use `M1`, `M2`….

Labels are decided here in one place, so layout cells, the placement list and Bag cards agree (scenario 7).

## BoardStatsCalculator

**Serves scenario(s):** 7, 8
**Why this shape:** a line-by-line translation of `calculateBoardStats` in `useOptimizer.ts` (line 229) and `computeItemStats` / `roundStat` in `utils.ts`, including the way integers are truncated. Correctness is checked against 300 random layouts in `golden/board-stats.json` and the stats the website computed for them.

## ObjectiveSettings / Objective

**Serves scenario(s):** 5, 6
**Why this shape:**

- `ObjectiveSettings` has three fields: `Priority` (the order of the three stats), `Modes` (Auto, Target or Off per stat) and `Targets` (the target % in Target mode). That's scenario 5's "basic settings". The website's job/breakpoint settings (seeds, chips, ageing days, water level) are out of scope for this version.
- `Objective.Score` returns a tiered score:
  1. First, how well targets are met, in rank order.
  2. Then the stats to maximize, in rank order.
  3. If those are equal, minor criteria (fewer modules wins; Overclock and Learning modules get a small bonus).

  The order is the scoring described at the top of `engine.ts`, limited to one board.

## SearchSession

**Serves scenario(s):** 6, 7
**Why this shape:**

- `Step(iterations)` runs one stretch and returns to the caller. Background work must be able to check for cancellation at any time (scenario 9), and the main loop hands new records to `BestRecord` between stretches.
- The constructor takes `seed` and `tuning`: the same seed gives a fixed result, so tests can make exact assertions; different tunings send several parallel searches down different paths, as the website's `PRESETS` in `parallel.ts` do.
- The search method follows `engine.ts`'s single-board part: remove part of the layout and refill it, place the best of a few candidates, swap same-shape modules, tear down a large part when stalled, and restart from the best record. Parts only multi-board search needs (borrowing across boards, migration) aren't ported; see "Out of scope" in the plan.

## BestRecord

**Serves scenario(s):** 6, 7
**Why this shape:** several background searches report results at the same time. `Offer` compares scores under one lock and only accepts something better than the current record; `Snapshot` lets the main thread read the latest best. Score comparison lives in this one place.

## StallClock

**Serves scenario(s):** 7
**Why this shape:** a port of `createStallClock` and `significant` from `stall.ts`. The stall threshold is half the time elapsed since the start, at least 2 seconds and at most 5. Whether the game needs a longer range is decided after testing, so it's a configurable parameter.

- `Progress(now)`: how full the stall countdown bar is.
- `Due(now)`: the stall timer has run out, and solving ends by itself.

The caller passes the time in, so tests use a fake clock.

## IBackgroundRunner / ParallelSearch

**Serves scenario(s):** 6, 9
**Why this shape:**

- **Core can't start threads itself:** Core's DLL ships with the mod and is scanned too, and `Task.Run` would be refused. So Core only defines the `IBackgroundRunner` interface; the implementation lives in the Mod (`ModBackgroundRunner` calls `ModHelper.RunInBackground`), and the tests have their own version using `Task.Run`, since the test project never ships.
- `ParallelSearch.Start(..., workers, runner)`: starts N `SearchSession`s, each with its own seed and tuning; the loop does `Step`, `Offer` to `BestRecord`, and checks for cancellation; the main thread uses `StallClock` to decide when to stop.
- The default N depends on Step 0's tests: whether several `RunInBackground` jobs really run in parallel, and whether reading the CPU core count is blocked by the scanner.

## ResultPresenter / ComparisonRow / PlacementRow

**Serves scenario(s):** 7
**Why this shape:** turns "current stats, best stats, settings, candidate labels" into the data the window shows:

- Each comparison row: stat, current, optimized, mode, target.
- Each placement row: #number, name, coordinates (x,y), orientation.

These are pure functions, so what's shown can be tested outside the game; `OptimizerWindow` only draws the data.

## MachineGridPlannerMod

**Serves scenario(s):** 1–7, 9
**Why this shape:** the `IMod` entry point the official loader requires. It only registers hooks, creates `InputWatcher` and reads settings, with no logic of its own.
Per CLAUDE.md's error-handling rule, these are the mod's endpoints: hotkey handling, window button callbacks, and `onFinished` after background work. Exceptions are caught only there, the full message goes to ModLog, and it shows in the window's status line or a toast. Core always lets errors propagate and never swallows them.

## HoverTracker

**Serves scenario(s):** 1, 2, 4
**Why this shape:** at the moment of the key press it calls the game's public `RenderHandler.RaycastElement<GameItem>(Input.mousePosition)`, which is how the game's own quick moves find the item under the mouse, without waiting for a tooltip. The fallback is to remember the last item from `ModHook.OnCreateTooltip`. Neither changes the game's existing screens (the official guide doesn't support modifying existing UI).

## InputWatcher

**Serves scenario(s):** 1, 2, 4
**Why this shape:** a MonoBehaviour the mod attaches itself, which checks keys in `Update`:

- Wheel button: reads the game's `KeyBindHelper.GetKeyDown(KeyBindHelper.FLIP_ITEM_ALT)` and skips while an item is being dragged (`ItemMouseDragHandler.current.IsDraggingItem`), since that's flipping. If the player rebinds flip to another key, we follow.
- Backup key (default M): registered in the official key settings so the player can rebind it. The wheel is already taken by flip, so it can't be the mod's key setting.
- On a module it adds to or removes from the Bag; on a machine it opens the window; the mouse can't point at both at once.

**Rejected alternatives:** Alt, Ctrl or Shift+left-click (the game's quick moves to storage, backpack and showcase); O (show controls hints); right-click and Ctrl+right-click (the game always opens the item menu, which would then have to be closed).

When `KeyBindHelper.SuppressHotkeys` is true (the player is rebinding keys), checks are skipped. Checking in the mod's own component needs no `threads` capability.

## GameInventoryReader

**Serves scenario(s):** 1, 4, 6, 8
**Why this shape:** the only place that reads game item fields, copying a `GameItem` into a snapshot. Modules in a machine are read through `MachineHelper.GetModuleInv(item)`, and the location path is built from the parent containers. When the game updates, only this file changes.

## BagRepository / SettingsRepository

**Serves scenario(s):** 3, 5
**Why this shape:** they store in different places because the two kinds of data have different scopes:

- `BagRepository`: `ModHelper.SetModData`. The data follows the save (scenario 3) and is written with the nightly save; a Bag is only a few KB, within the size the official guide recommends.
- `SettingsRepository`: `ModHelper.WriteModDataFileText`. Shared by all saves (scenario 5), and it needs no `files` capability.

## ModBackgroundRunner

**Serves scenario(s):** 6, 9
**Why this shape:** the in-game implementation of `IBackgroundRunner`, calling `ModHelper.RunInBackground` and `RunOnMainThread`. When the mod is disabled, the game sends the cancellation signal and drops the callbacks, as the official rules require.

## OptimizerWindow / Toast

**Serves scenario(s):** 1, 2, 4, 5, 7
**Why this shape:** the window is built with the official `CustomUIManager`, laid out per `diagrams/layout-design.png`. Whether coloured modules spanning several cells of the 7×5 board can be drawn with the official kit depends on Step 0's tests; if not, it falls back to `UnityEngine.UI`, which needs no extra capability, kept inside the window so its interface doesn't change.
`Toast` is a small window on the overlay layer that closes itself with `ModHelper.Delay`.

## Frozen reference data: golden/ and machine-rules.json

**Serves scenario(s):** 4, 5, 6, 8
**Why this shape:**

- The two repos are fully cut apart (the user's request): this repo keeps no code that reads the website. The reference data was exported from the website once on 2026-12-08, committed here and frozen. From then on the C# port is the authority for the rules.
- The export ran the website's own code rather than a copy: stats came from the website's `calculateBoardStats`, and module decoding wrapped `SaveFileImporter.tsx` unchanged into a function, since decoding lives in a React component with no function that can be called on its own. So what's frozen is what the website actually produced at the time.
- For the decoding cases, each item formed a save of its own for the import component. That way each result maps to exactly one item, and `stuck` is decided by the component itself, so the C# decoder gets the same input as the website.
- `bench.json` was frozen too: Step 9's "reach 98% of the website's score" needs the website's scores, and once the repos are cut apart the website's engine can't be run.

**Rejected alternatives:**
- Extracting decoding into a pure function in the website repo: done and verified to keep behaviour unchanged, but it changes the website repo, which the user didn't want.
- Keeping the export tool in this repo (pointed at the website with `--site`): data could be re-exported when the website changes its rules, but the two repos would stay linked, and the user chose to cut them apart completely.
- Keeping a separate copy of the TypeScript code in this repo as the baseline: the copy itself could be wrong, which defeats the comparison.
