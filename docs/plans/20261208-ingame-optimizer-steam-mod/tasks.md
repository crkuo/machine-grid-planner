# Tasks: In-game single-machine optimizer (Steam mod)

## Step 0 — Probe the game API and platform limits (spike, not TDD)
- [x] a: check whether the game is Mono or IL2CPP, and note the Managed folder's path
- [x] b: note the version of the game's bundled Newtonsoft.Json
- [x] c: print GameItem's fields with an F9 debug button (uniqueId, identifier, shape, tags, parent container)
- [x] d: read the cells, orientations and upgrade stage of a machine's modules with `MachineHelper.GetModuleInv`, and compare with the website's import of the same save
- [x] e: start 1, 2, 4 and 8 pure computation `RunInBackground` jobs at once and time each
- [x] f: confirm with `mod-scan` whether reading the CPU core count is blocked
- [x] g: test that the wheel button and M don't trigger the game's own actions (code already checked; see `docs/game-api.md`)
- [x] h: prototype a coloured 7×5 board with `CustomUIManager`
- [x] i: the minimal mod needs no capability in `mod-scan`
- [x] write the conclusions into `docs/game-api.md` and decide whether to continue

## Step 1 — .NET project skeleton (no features)
- [x] install the .NET 8 SDK (8.0.428, with the official `dotnet-install.sh`, into the uncommitted `.dotnet/`)
- [x] create `MachineGridPlanner.sln`, the three csproj files, `Directory.Build.props` and `.gitignore`
- [x] `dotnet build` succeeds (0 warnings, 0 errors); `dotnet test` runs 0 tests with exit code 0; `golden/` is copied to the test output folder

## Step 2 — Export the reference data from the website once (done; the website is unchanged)
- [x] the export ran the website's own code (the website's Vite, `SaveFileImporter.tsx` unchanged); the website repo was not changed
- [x] revert the earlier function extraction in the website repo
- [x] the export tool was deleted after use; this repo keeps no code that reads the website

## Step 3 — Frozen reference data (done)
- [x] `golden/orientations.json`, `decode.json` (2,011 entries), `decode-save.json` (182 modules + 36 items that look like modules), `board-stats.json` (300 boards)
- [x] `golden/bench.json`: the website's scores for 3 scenarios (3 runs × 10 seconds each)
- [x] `MachineGridPlanner.Core/Data/machine-rules.json`: 12 machine types, 49 module kinds, blocked cells, 41 item names
- [x] two runs give byte-identical output; never regenerated

## Step 4 — ModuleShapes
- [x] Red: `OrientationsMatchGolden`
- [x] Green: port `SHAPE_DEFINITIONS` and the orientation logic
- [x] Refactor: orientations computed once in the static constructor

## Step 5 — ItemSnapshot and ModuleDecoder
- [x] Red: `DecodeMatchesGolden`, `IsModuleRejectsChemModules`
- [x] Green: port the module decoding from the website's `SaveFileImporter.tsx`
- [x] Refactor: colour, shape and effect parsing each a private method

## Step 6 — MachineRules (with the data generation script)
- [x] Red: defaults, placement rules for machine-specific modules, blocked cells per upgrade stage and the Evaporator
- [x] Green: C# reads `Data/machine-rules.json` (already produced)
- [x] Refactor: `ITEM_NAMES` also comes from `MachineRules`

## Step 7 — BoardStatsCalculator
- [x] Red: `MatchesGoldenBoards` (300 boards)
- [x] Green: port `calculateBoardStats`, `computeItemStats` and `roundStat`
- [x] Refactor: one method per position effect; profile to confirm no new allocations

## Step 8 — ObjectiveSettings and Objective
- [x] Red: targets before maximizing, comparison in rank order, Off doesn't count, tie-breakers, JSON round trip
- [x] Green: port the tiered scoring (single board only)
- [x] Refactor: bonus constants together in `Objective`

## Step 9 — SearchSession (single-board search)
- [x] Red: same seed gives the same result, layout always valid, known optima found in small scenarios, continuing midway gives the same result
- [x] Green: port engine.ts's single-board path and `SearchTuning`
- [x] Refactor: removing, refilling and swapping each a method; randomness only from the constructor's seed
- [x] Bench: the 3 scenarios in `golden/bench.json` meet their targets, and maximized stats reach at least 98% of the website's median (Release, median of 5 runs; see plan.md)

## Step 10 — BestRecord and StallClock
- [x] Red: keeps the highest score when several threads offer at once; stall threshold and significant-improvement checks with a fake clock
- [x] Green: port `createStallClock` and `significant`; `BestRecord` uses a lock
- [x] Refactor: the stall time range becomes a `StallWindow` parameter

## Step 11 — IBackgroundRunner and ParallelSearch
- [x] Red: takes the best of the workers, stops within 200 ms after Stop, ends by itself on stall, progress goes through the main thread, a single worker gives a fixed result
- [x] Green: implement the worker loop, rotating through `PRESETS`
- [x] Refactor: no Task, Thread or ThreadPool in Core (asserted by a test)

## Step 12 — Bag and BagToggleRule
- [x] Red: numbers increase and aren't reused, a second press removes, non-modules are rejected, the location is kept, JSON round trip
- [x] Green: implement
- [x] Refactor: removal only by uid or number

## Step 13 — CandidatePool
- [x] Red: one uid counted once, modules that don't fit left out, stuck modules kept and fixed, M1/M2 labels, latest snapshot used
- [x] Green: implement
- [x] Refactor: label generation in its own method

## Step 14 — ResultPresenter
- [x] Red: comparison table, placement list order and coordinates, text for targets met
- [x] Green: implement
- [x] Refactor: number formatting in one place

## Step 15 — Mod entry point and loading (verifiable only in the game)
- [x] write manifest.xml, `MachineGridPlannerMod` and `ModBackgroundRunner`
- [x] `mod-scan` needs no capability and shows no DEPRECATED lines (2026-12-08: on first enable the game reviewed it with the full rules, `trust=Match caps=none`; the packaged version's full scan in Step 20 also reported declared none, detected none)
- [x] after enabling and restarting the game, ModLog shows the mod loaded

## Step 16 — GameInventoryReader
- [x] Red: write `DumpCrossCheckTests` (decode a game dump and a save from the same moment with `ModuleDecoder` and compare item by item; skipped without the files)
- [x] Green: implement the reading per `game-api.md`, and add the F9 "Dump snapshots" button
- [x] Refactor: the game's API names appear only in this file
- [x] run the cross-check once with a real save, all matching (2026-12-08: save 13, an in-game dump of 185 modules and 37 machines, all matching)

## Step 17 — Adding to and removing from the Bag (HoverTracker, InputWatcher, Toast, BagRepository)
- [x] implement HoverTracker, InputWatcher, Toast and BagRepository
- [x] manual list 1–7 all pass (2026-12-08: 1–4 passed; 4a's M key and 7 were folded into Step 18's tests; 5 and 6 passed once the Bag was read after the save is loaded: sleep to save, restart and load, logged as "Bag loaded: 41 modules", window showing My Bag (41))

## Step 18 — Window and settings (OptimizerWindow, SettingsRepository)
- [x] implement the window per `layout-design.png` (in-game look to be confirmed)
- [x] implement SettingsRepository
- [ ] manual checks for scenarios 4 and 5
- [x] added at the user's request: click the board to lock, batch add from a box selection (confirmed in the game), shrink/expand with opacity, English and Chinese
- [x] confirmed in the game: the compact window's new size and centred slider, the toast title, column widths in English (confirmed by the user on 2026-12-08)

## Step 19 — Wiring up the search (start, stop, live updates)
- [ ] connect CandidatePool → ParallelSearch → ResultPresenter
- [ ] exceptions caught only at endpoints, messages shown in the status line
- [ ] FPS doesn't drop; stall, Stop, closing the window and disabling the mod all stop the search
- [ ] run the 3 scenarios of `bench.json` in the game and meet Step 9's bar; adjust StallWindow and the worker count if needed

## Step 20 — Packaging and publishing to the Steam Workshop
- [ ] confirm the original author's repo license allows redistribution, or get consent (checked 2026-12-08: neither the original repo nor Razboy20's fork has a LICENSE, and `package.json` has no license field, so all rights are reserved by default; the user needs the original author's consent)
- [x] write `build/package.sh` (bash, since building already happens on Linux), `build/workshop.vdf.template` and `preview.png` (drawn by `tools/icons/draw_preview.py`); the package includes `Textures/Items/` and `Localization/`; the manifest has `<GameVersions>0.46D</GameVersions>`
- [x] write this repo's README (the website repo isn't changed by this plan)
- [x] rename the mod to Machine Grid Planner (ID `machine_grid_planner`), importing the old ID's Bag, locks and settings once
- [ ] upload with steamcmd; subscribe from another account and run the lists of Steps 17–19 once

## Verification
- [ ] nothing in this repo reads or changes the website repo
- [ ] `dotnet test --filter "Category!=Bench"` all green
- [ ] Bench reaches at least 98% of the website's scores
- [ ] in-game `mod-scan` shows no capability, and the manual lists of Steps 17–19 all pass
