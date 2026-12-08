# Plan: In-game single-machine optimizer (Steam mod)

## Context

**Problem.** The current workflow takes a detour: save in the game, import the `.es3` save into the website and solve, export a string, then go back to the game and apply it with a separate mod, Module Optimizer Import. This plan moves the whole "read modules → solve → see the result" loop into the game, with no saving, importing or exporting.

**Decisions confirmed** (settled with the user; see the scenario list in `schema.md`):

- **A new mod in its own repo:** `~/ps-assembler` (this repo), built on the game's official mod loader and published through the Steam Workshop. It doesn't build on Module Optimizer Import (its source isn't available).
- **Fully cut off from the website repo.** Nothing in this repo's code, tools or tests depends on the website or changes it. The rules are ported from the website: `grid-optimizer/...` paths in this plan refer to the website's source and are only a reference while translating to C#. Reference data, machine rules and the benchmark were exported from the website once on 2026-12-08, committed here and then frozen. From then on the C# port is the authority for the rules; if the website changes its rules later, the in-game version doesn't follow automatically. All other paths are in this repo.
- **Version 1 handles one machine only.** Hover a machine and click the mouse wheel (with nothing in hand) to open that machine's window.
- **Results are displayed only; modules are never moved automatically.** The layout marks each module with its #number, and the player places them by hand.
- **"My Bag" is recorded by the mod, per save.** In the game, the player hovers a real module and clicks the wheel to add it to or remove it from the Bag. Modules in other machines can be added too; the card shows which machine they're in.
- **Candidate modules** = the modules in this machine + the modules in the Bag.
- **Settings:** each stat can be Auto, Target or Off, with a target %, and the three stats can be ranked. Settings are recorded per machine type, not per save.
- **Look:** follows `diagrams/layout-design.png` (v4). The palette and controls come from the user's reference screenshot `assets/image.png`.

**Platform limits.** From the official modding guide: `ModdingGuide.md` in github.com/dragonpan2/probably-stolen-modding, read on 2026-12-08.

- **Background work:** from the 2026-12-10 game update, the loader refuses four capabilities: `threads`, `reflection-external`, `native` and `dynamic-code`. Background work can only use `ModHelper.RunInBackground` and `RunOnMainThread`; when a mod is disabled, the game cancels that work.
- **Windows:** a mod's own windows are built with `CustomUIManager`. Changing the game's existing screens (for example adding a button to a machine window) isn't officially supported.
- **Storage:** per-save data uses `ModHelper.SetModData`; files shared by all saves use `WriteModDataFileText`, which needs no `files` capability.
- **Keys (changed after reading the game's code in Step 0; see `docs/game-api.md`):** the original Alt+left-click and O both clash with the game (left Alt is "quick move to storage", O is "show controls hints"; Ctrl/Shift+left-click are also quick moves, and right-click is the item menu). Changed to **hover an item and click the mouse wheel**: the game only uses the wheel button to flip an item while dragging it, and it does nothing when the hand is empty. On a module it adds to or removes from the Bag; on a machine it opens the window. The wheel is already bound to flip, so it can't go into the key settings; a rebindable keyboard key is provided as a backup, default **M** (unused by the game). The item under the mouse comes from the game's `RenderHandler.RaycastElement<GameItem>`.
- **Libraries:** the game's bundled `Newtonsoft.Json` can be called directly, but a mod must not ship its own copy.

**Open questions.** Step 0 answers these by testing in the game; every later step follows Step 0's conclusions:

1. Whether the game is compiled with Mono or IL2CPP.
2. Which fields a live `GameItem` actually has, and their names.
3. Whether several `RunInBackground` jobs really run in parallel on several cores.
4. Whether reading the CPU core count is blocked by the scanner.
5. Whether the keys clash with the game's own controls (checked: see "Keys" above).
6. Whether the official window kit can draw coloured modules spanning several cells on a 7×5 board.

**License (must be handled before publishing).** This repo has no LICENSE file, and scoring logic such as `calculateBoardStats` comes from the original author's code. Development can go ahead, but before publishing to the Workshop in Step 20, the original author's repo license must allow redistribution, or the author must agree.

**Out of scope** (later):

- Joint solving across several machines. `engine.ts` already supports several boards sharing one module pool (borrowing across boards, swapping same-shape modules), so it's mostly interface work later; this time only the single-board part is ported.
- Applying a layout automatically.
- The website's per-job targets and thresholds (job/breakpoint, for example seeds, chips, ageing days, water level).
- The only change to the website this time was Step 2: extracting module decoding into its own function, with the website's behaviour unchanged.

![flowchart](diagrams/flowchart.png)
![class diagram](diagrams/class-diagram.png)
![layout design](diagrams/layout-design.png)

**Project layout** (the two packages in the class diagram):

```
ps-assembler/ (this repo)
├── MachineGridPlanner.sln
├── Directory.Build.props            # reads PS_MANAGED_DIR, the game's Managed folder
├── MachineGridPlanner.Core/            # netstandard2.1; no game references, no threads
├── MachineGridPlanner.Core.Tests/      # net8.0 + xUnit; runs on Linux
├── MachineGridPlanner.Mod/             # netstandard2.1; references the game DLLs (Private=false)
│   └── manifest.xml
├── golden/                          # reference data produced by the website (committed)
├── tools/diagrams/                  # scripts that draw the design and the wireframe
├── scratch/                         # scratch space (not committed)
└── docs/
    ├── game-api.md                  # Step 0's conclusions
    └── plans/                       # this plan
```

---

## Step 0 — Probe the game API and platform limits (spike, not TDD)

File(s): `scratch/spike-mod/` (throwaway, not committed), `docs/game-api.md` (committed)
Module/interface: no product code; the output is the conclusions in `game-api.md`.

Write a minimal mod, put it in the game's `Mods/`, and check each item below. Record the actual API names, limits and numbers for each in `game-api.md`.

| # | To check | How | Decides |
|---|---|---|---|
| a | Mono or IL2CPP; path of the Managed folder | Look for `Probably Stolen_Data/Managed/Assembly-CSharp.dll` in the game folder | How `Directory.Build.props` is set up |
| b | Version of the game's bundled `Newtonsoft.Json` | Read the version of `Managed/Newtonsoft.Json.dll` | Which version Core references |
| c | `GameItem` fields: uniqueId, identifier, name, shape width and data, tag-reading API, parent container | Add an F9 debug button that prints the hovered item to ModLog | How `GameInventoryReader` is written |
| d | Cells and orientations of modules in a machine; the machine's upgrade stage | Read a machine that holds modules with `MachineHelper.GetModuleInv`, then compare with the website's import of the same save | How `MachineSnapshot` is produced |
| e | Whether `RunInBackground` runs in parallel | Start 1, 2, 4 and 8 pure computation jobs at once and time each | How many workers `ParallelSearch` starts by default |
| f | Whether reading the CPU core count (`Environment.ProcessorCount` or `SystemInfo.processorCount`) passes the scanner | Run `mod-scan` from F8 | Whether the worker count can follow the core count |
| g | Whether the wheel button and M trigger the game's own actions | Try them (code already checked: the wheel does nothing with an empty hand, M is unused) | Confirms the wheel plus M as a backup |
| h | Whether `CustomUIManager` can draw a coloured 7×5 board, modules spanning cells, and #labels | Build a prototype from the design | Whether `OptimizerWindow` uses the official kit or falls back to `UnityEngine.UI` |
| i | `mod-scan` result for the minimal mod | Run `mod-scan` from F8 | Confirms no capability is needed |

**Go/no-go:** if c or d can't read the data, stop and report to the user. If e can't run in parallel, `ParallelSearch` is still written as planned, with 1 worker. If h isn't possible, use `UnityEngine.UI`.

**Results (2026-12-08):** all done; conclusions and numbers are in `docs/game-api.md`, "Step 0 in-game tests". What affects later steps:
- Steps 15–16: the machine under the mouse is taken from the hit item first; if there is none, from the `parentItems` of the window that holds the hit node (when the mouse is on an empty cell or the title bar of a machine window). The upgrade stage is read from `state.dict`, not with `IsTag` (the tag can be disabled while its value is still valid). d was changed to compare with the save (the website is cut off); all 7 modules match.
- Step 11: 8 background jobs really run at once; the worker count can follow `Environment.ProcessorCount` without being blocked by the scanner.
- Step 17: coloured cells use tinted Images without a sprite, not panels (the panel sprite is dark, and tinting multiplies it into a dull, dirty colour); drawing a module spanning cells as one block, and the Chinese font, are left to Step 17.
- The Mod project also references `UnityEngine.TextRenderingModule` (where `TextAnchor` lives); added.

## Step 1 — .NET project skeleton (no features)

File(s): `MachineGridPlanner.sln`, `Directory.Build.props`, `MachineGridPlanner.Core/MachineGridPlanner.Core.csproj`, `MachineGridPlanner.Core.Tests/MachineGridPlanner.Core.Tests.csproj`, `MachineGridPlanner.Mod/MachineGridPlanner.Mod.csproj`, `.gitignore`
Module/interface: none.

- Prerequisite: the development machine needs the .NET 8 SDK (this machine doesn't have it yet).
- Core project: `netstandard2.1`, `LangVersion 9`, `Nullable enable`. References Newtonsoft.Json at the version from Step 0b, with `ExcludeAssets=runtime` so the DLL isn't copied to the output.
- Core.Tests project: `net8.0`, xUnit, references Core and Newtonsoft.Json (the tests really load it).
- Mod project: references `Assembly-CSharp.dll` and `UnityEngine*.dll` under `$(GameManagedDir)`, all `Private=false`. Without `PS_MANAGED_DIR`, `Directory.Build.props` leaves the Mod project out of the build, so Core and the tests still build on Linux.
- This step only builds the structure, no features. Check: `dotnet build` succeeds; `dotnet test` runs 0 tests, green.

## Step 2 — Export the reference data from the website once (done; the website is unchanged)

File(s): `golden/` and `MachineGridPlanner.Core/Data/machine-rules.json` in this repo (outputs); the export tool was deleted after use and isn't in the repo
Module/interface: no code kept.

This step is a test tool, not a product feature. The C# port must match the code the website actually runs, so the export ran the website's own code: the website's installed Vite loaded its `.ts` files, and since module decoding lives in a React component, `SaveFileImporter.tsx` was wrapped unchanged into a function and run. The website repo was never changed.

**How it went (2026-12-08):**
- The original plan was to extract module decoding into `saveModuleDecode.ts` in the website repo. That was done and verified: 50,000 random items plus a real save (182 modules, 24 machines) gave the same results before and after the refactor. The user then decided the website repo should keep no changes, so all of it was reverted.
- After that, the export tool lived in this repo's `tools/golden/` for a while, pointed at the website with `--site`. The user then decided to cut the two repos apart completely, so the tool was deleted after one export and its output committed and frozen.

## Step 3 — Frozen reference data (done)

File(s): `golden/orientations.json`, `golden/decode.json`, `golden/decode-save.json`, `golden/board-stats.json`, `golden/bench.json`, `MachineGridPlanner.Core/Data/machine-rules.json`

What each file holds:

- `orientations.json`: every orientation of each shape in the website's `PRECOMPUTED_ORIENTATIONS`.
- `decode.json`: 2,011 entries, 11 hand-written and 2,000 generated from a fixed seed. Each item forms a save on its own, placed in the backpack or in a Furnace, and is decoded by the website's import component; the module it produces is recorded. `stuck` is the import component's verdict and also the C# decoder's input; it's true only for items in a machine that carry the stuck tag, 55 entries. The 11 hand-written entries cover: a 4-cell Performance, a 5-cell Overclock, Node (Medium), a Quality with Learning Algorithm, an Efficiency whose effect is in another tag, a Glitched module stuck in a machine (one stuck, one not), a machine-specific module, the Blender's chemistry module, a Ruined module, and an item with no shape.
- `decode-save.json`: the 182 modules in a real save (day 118), plus 36 items that look like modules but should decode to null (machines themselves, the Module Extractor, upgrade kits, chemistry modules and so on). Only the fields the decoder reads are kept, and players' custom names (`CUSTOM_NAME_TAG`) are removed. It contains item names in Traditional and Simplified Chinese, and every value carries `<identifier>k__BackingField`.
- `board-stats.json`: 300 valid boards generated from a fixed seed, 75 per upgrade stage (Evaporator included); 214 have nodes adjacent, 110 have negative adjacency, and there are stuck modules, Alarm, Junk, Blast and machine-specific modules. Each board comes with the totals from the website's `calculateBoardStats`, each piece's stats and every count. Board cells are `-1` empty, `-2` blocked, otherwise an index into `pieces`, the same representation as `typedCore.ts`.
- `bench.json`: the scenarios for Step 9's benchmark and the website's scores. The module pool is the save's 166 freely movable modules. Scenarios use only version 1's basic settings: Furnace Auto, AgeWell with a quality target of 250, and a Moisture Farm upgraded once on Auto. Each scenario ran 3 times on the website's engine, 10 seconds each, recording each run's totals.
- `machine-rules.json`: default settings for 12 machine types (which stats are ignored, the targets, which stats to maximize; the Mirage Projector stays Auto because the save has no shop-attraction data), and the name keywords that identify each type. Also the base stats of 49 module kinds, whether each is special, whether it's machine-specific, and which machines it fits (null means every machine); the blocked cells per upgrade stage; and names for 41 item identifiers.

Every file's JSON keys are sorted alphabetically. Two export runs gave byte-identical output. This data is never regenerated; if the C# rules change, the data here has to be changed by hand with them.

## Step 4 — ModuleShapes

File(s): `MachineGridPlanner.Core/Shapes/ModuleShapes.cs`, `MachineGridPlanner.Core.Tests/Shapes/ModuleShapesTests.cs`
Module/interface: `ModuleShapes.Orientations(ModuleShape) → IReadOnlyList<Orientation>`; `Orientation` has `Cells: (int dx, int dy)[]`.

- **Red:** `OrientationsMatchGolden`: read `golden/orientations.json` and compare each shape's orientation count and each orientation's cells.
- **Green:** port `SHAPE_DEFINITIONS` from `constants.ts` and the orientation logic from `utils.ts`: rotate first, then flip, and drop duplicate orientations the way the website does.
- **Refactor:** compute the orientations once in the static constructor; names follow the website's shape names, such as `L4_Base` and `P5`.

## Step 5 — ItemSnapshot and ModuleDecoder

File(s): `MachineGridPlanner.Core/Snapshots/ItemSnapshot.cs`, `MachineGridPlanner.Core/Modules/Module.cs`, `MachineGridPlanner.Core/Modules/ModuleDecoder.cs`, `MachineGridPlanner.Core.Tests/Modules/ModuleDecoderTests.cs`
Module/interface: `ModuleDecoder.Decode(ItemSnapshot, bool stuck) → Module?`, `ModuleDecoder.IsModule(ItemSnapshot) → bool`.

- **Red:**
  - `DecodeMatchesGolden`: for each entry in `golden/decode.json`, the decoded colour, shape, effect, effect value, base stats, stuck flag and uid must match the website; where the website returns null, C# must too.
  - `IsModuleRejectsChemModules`: an explicit counter-example.
- **Green:** port the module-decoding part of the website's `SaveFileImporter.tsx` (`getShapeFromData` and the module loop). Item names come from `ITEM_NAMES` in `saveImport.ts`, stored in the `machine-rules.json` produced in Step 6, not copied by hand.
- **Refactor:** colour, shape and effect parsing each become a private method; `Decode` only calls them in order.

**Results (2026-12-08):**
- `ModuleDecoder` became an instance class that takes `MachineRules` in its constructor, because decoding looks up item names, machine-specific modules and special modules. So Step 6's `MachineRules.Load()`, `NameOf`, `IsMachineModuleName` and `IsSpecialName` were built in this step.
- Base stats (the website's `getBaseStats`) live in `Modules/BaseStats.cs`; decoding uses them to compute effect values, and Step 7's scoring uses them too.
- Save-format items are read into `ItemSnapshot` by `Snapshots/SaveItemJson.cs`, used by the tests and by Step 16's cross-check.
- One difference from the website: when an integer tag is found but its value has no `valueInt`, the website computes NaN and C# uses 0. No test item has this.
- Result: all 2,011 entries in `decode.json` and 218 in `decode-save.json` match.

## Step 6 — MachineRules (with the data generation script)

File(s): `MachineGridPlanner.Core/Data/machine-rules.json` (produced in Step 3, embedded as a resource), `MachineGridPlanner.Core/Rules/MachineRules.cs`, `MachineGridPlanner.Core.Tests/Rules/MachineRulesTests.cs`
Module/interface: `MachineRules.Load()`, `Defaults(machineType) → ObjectiveSettings`, `Fits(Module, machineType) → bool`, `IsSpecial(Module) → bool`, `LockedCells(machineType, tier) → int[]`, `NameOf(identifier) → string`.

- **Red:**
  - The Furnace defaults equal the website's `defaultIgnoreStats`, `defaultTargetStats` and `defaultMaximizeStats` after conversion (the expected values come from the same JSON, to check that C# reads and converts it correctly).
  - Machine-specific modules only fit their machine; for example Nutrifruit only fits the Hydroponic, and the Alarm Transmitter fits the Desequencer.
  - Upgrade stage 0 blocks the four corners plus the central cross, 9 cells; stage 1 blocks the four corners; stage 2 blocks nothing; the Evaporator is 4×4.
- **Green:** C# reads `machine-rules.json`. The machine type is matched by `keyword` against the machine name (lowercased, contains); whether a module fits a machine uses `fits`; blocked cells use `lockedCells`.
- **Refactor:** the rules live only in `MachineRules`. `ModuleDecoder` takes `ITEM_NAMES` from here too.

**Results (2026-12-08):**
- `Defaults` returns `MachineDefaults { Ignore, Targets, Maximize }`, not `ObjectiveSettings`: `ObjectiveSettings` only arrives in Step 8, and it also holds the player's ranking, so Step 8 builds it from the defaults.
- Blocked cells take two steps: `Tier(machineName, upgradeStage)` works out the tier the way the website's import does (the Evaporator is 0; other machines are the upgrade count 0–2 plus 1, and 1 when missing or out of range), then `LockedCells(tier)` looks up the blocked cells.
- When no machine type matches, `Defaults` throws (with the machine name) instead of silently applying defaults.

## Step 7 — BoardStatsCalculator

File(s): `MachineGridPlanner.Core/Boards/BoardStatsCalculator.cs`, `MachineGridPlanner.Core/Boards/Board.cs`, `MachineGridPlanner.Core/Boards/BoardStats.cs`, `MachineGridPlanner.Core/Modules/ItemStats.cs`, `MachineGridPlanner.Core.Tests/Boards/BoardStatsCalculatorTests.cs`
Module/interface: `BoardStatsCalculator.Calculate(Board, IReadOnlyList<Candidate>) → BoardStats`, returning the totals and each module's stats. `Board` is a 35-cell `short[]`, -1 empty and -2 blocked, the same representation as `typedCore.ts`.

- **Red:** `MatchesGoldenBoards`: for the 300 boards in `golden/board-stats.json`, the totals and each module's stats must all be equal.
- **Green:** port `calculateBoardStats` from `useOptimizer.ts` and `computeItemStats` and `roundStat` from `utils.ts` line by line, including the `STAT_EPSILON` handling.
- **Refactor:** each position effect (Node, Receiver, Side Mount, Top Mount, Negative Feedback) becomes its own method. Profile once to confirm the calculation allocates no memory, since the search calls it a great many times.

**Results (2026-12-08):**
- The files are in `MachineGridPlanner.Core/Boards/` (`Board.cs`, `BoardStats.cs`, `BoardStatsCalculator.cs`), namespace `Boards`, not `Stats/`: the stats type itself is called `Stats`, and a namespace with the same name would shadow it. Tests are in `MachineGridPlanner.Core.Tests/Boards/`.
- The interface became `new BoardStatsCalculator(IReadOnlyList<Module>)` then `Calculate(Board, Stats[]? pieceStats)`: the constructor precomputes each module's own stats (the website's `precomputed`), and board cells hold a module's index in the list. The calculator owns working buffers, so each search thread uses its own. `Candidate` only arrives in Step 13; the calculator only needs the modules.
- A module's own stats (the website's `computeItemStats` and `roundStat`) live in `Modules/ItemStats.cs`.
- Result: totals, per-piece stats and every count match for all 300 boards in `board-stats.json`. Deliberately breaking the Top Mount check made 40 boards fail, so the test catches errors. Added `CalculateAllocatesNothing`: once the calculator is built, 1,000 calculations allocate 0 bytes.

## Step 8 — ObjectiveSettings and Objective

File(s): `MachineGridPlanner.Core/Scoring/ObjectiveSettings.cs`, `MachineGridPlanner.Core/Scoring/Objective.cs`, `MachineGridPlanner.Core/Scoring/TierScore.cs`, `MachineGridPlanner.Core.Tests/Scoring/ObjectiveTests.cs`
Module/interface: `ObjectiveSettings { Priority, Modes, Targets }` with `ToJson`/`FromJson`; `Objective.Score(BoardStats, placedCount, bonuses) → TierScore`; `TierScore : IComparable<TierScore>`.

- **Red:**
  - Targets come before maximizing: a layout that meets the target with a lower maximized stat beats one that misses the target with a higher maximized stat.
  - Several stats are compared in rank order.
  - A stat set to Off doesn't affect the score.
  - All else equal, the layout with fewer modules wins; the Overclock and Learning bonuses follow `OVERCLOCK_BONUS` and `LEARNING_BONUS` in `engine.ts`.
  - JSON written and read back is unchanged.
- **Green:** port the tiered scoring from `engine.ts`, for a single board only.
- **Refactor:** the bonus constants live together in `Objective`, with comments pointing at the website's equivalents.

**Results (2026-12-08):**
- The files are in `MachineGridPlanner.Core/Scoring/` (namespace `Scoring`), for the same reason as Step 7: the class `Objective` can't share its namespace's name.
- The interface became `new Objective(ObjectiveSettings, IReadOnlyList<Module>, MachineRules)` then `Score(Board, BoardStats) → TierScore`: tie-breaking looks at *which* modules are on the board (Overclock, a still-growing Learning Algorithm, the value of held modules when only targets are set), so it needs the board itself, not just a count and bonuses.
- `ObjectiveSettings` represents each stat with `StatMode { Auto, Target, Off }` and has `FromDefaults(MachineDefaults)`.
- Version 1 leaves out the website's `cheapEnergyAt` (once energy use is below 4 a day, more Efficiency adds almost nothing). The benchmark `bench.json` was also recorded without it, so the two agree. Adding it later is a settings extension.

## Step 9 — SearchSession (single-board search)

File(s): `MachineGridPlanner.Core/Search/SearchSession.cs`, `MachineGridPlanner.Core/Search/SearchTuning.cs`, `MachineGridPlanner.Core.Tests/Search/SearchSessionTests.cs`, `MachineGridPlanner.Core.Tests/Search/SearchBenchmarkTests.cs`
Module/interface: `new SearchSession(Board start, IReadOnlyList<Candidate> pool, Objective, MachineRules, string machineType, int seed, SearchTuning)`, `Step(int iterations)`, `Best`, `BestScore`. (Changed during implementation to `new SearchSession(SearchProblem, int seed, SearchTuning)`; see the results below.)

- **Red:**
  - The same seed run for the same number of steps gives exactly the same result.
  - The layout is valid at all times: no overlaps, nothing on blocked cells, no module placed twice, only modules for which `Fits` is true.
  - Known optima are found in small scenarios: for example a set of modules that exactly fills the board must be assembled into a full layout within N iterations, and a 20% target must find the solution with the fewest modules.
  - Stopping halfway and continuing gives the same result as running straight through.
- **Green:** port the single-board path of `engine.ts`: remove part of the layout and refill it (placing the best of a few candidates, `DRAW_TOURNAMENT`), swap same-shape modules, tear down a large part when stalled, and restart from the best record. `SearchTuning` mirrors the website's `EngineTuning`, with the same defaults.
- **Refactor:** removing, refilling and swapping are separate methods; randomness only comes from the `System.Random(seed)` given to the constructor.
- **Benchmark (not an ordinary unit test; marked `[Trait("Category","Bench")]`):** the scenarios and the website's scores are in `golden/bench.json` (3 scenarios, 3 website runs of 10 seconds each). C# runs 10 seconds with the same pool and settings: targets must be met as on the website, and each maximized stat must reach at least 98% of the median of the website's 3 runs.

- **Results (2026-12-08):**
  - **The interface differs from the plan:** the problem itself is wrapped in `SearchProblem(modules, start, settings, rules, machineName)`, which works out the fixed modules, the stuck modules and the usable modules; `SearchSession(problem, seed, tuning)` only searches. All search threads share one read-only `SearchProblem`, so Step 11's parallel search doesn't recompute it per thread.
  - **Three extra files:** `ModuleTable` (the per-module data the inner loop looks up, mirroring typedCore.ts's arrays), `SearchPool` (dominance pruning of the module pool, mirroring `buildSearchPool` in useOptimizer.ts) and `PlacementEvaluator` (scoring one placement, mirroring `evalPlacement`).
  - **Stuck modules never move:** the website lets fixed modules move within the board, but the game can't move stuck modules, so they're pinned in place here. Modules that are only locked (machine-specific) but not stuck can still move within the board, as on the website.
  - **No dependence on the clock:** the website checks every 12 ms whether to refine and refines for 60 ms each time. Here the check is every 256 iterations, with at most 1,000,000 placement evaluations per refinement, so a given seed gives the same result on fast and slow machines.
  - **Not ported:** `cheapEnergyAt` (version 1 has no cheap-energy setting, and it was off when the website's scores were recorded), and borrowing and swapping across boards (multi-machine comes later).
  - **The benchmark compares the median of 5 runs and only runs in Release:** single runs vary too much; even the website reached only 2865 in 1 of its 3 furnace-auto runs. Single C# runs with seeds 2 and 3 stopped at 2870, below the 2910.6 threshold; 3 of 5 runs reached 2970 (the website's best), and the median passes. Debug builds manage only about a quarter of Release's iterations per second, so the test is skipped in Debug.
  - **Benchmark results (Release, 10 seconds per run, about 1.5–1.75 million iterations):** furnace-auto median 2970 (website median 2970); agewell-quality-target-250 met the target in all five runs; moisture-farm-auto-tier2 reached 11500 in all five (website median 11500).

## Step 10 — BestRecord and StallClock

File(s): `MachineGridPlanner.Core/Search/BestRecord.cs`, `MachineGridPlanner.Core/Search/StallClock.cs`, `MachineGridPlanner.Core.Tests/Search/BestRecordTests.cs`, `MachineGridPlanner.Core.Tests/Search/StallClockTests.cs`
Module/interface: `BestRecord.Offer(Board, TierScore) → bool`, `Snapshot()`; `StallClock(StallWindow window)` with `Observe(TierScore, long nowMs)`, `Progress(long nowMs) → double`, `Due(long nowMs) → bool`.

- **Red:**
  - `BestRecord`: when several threads offer at once, the highest score is kept; worse ones are rejected.
  - `StallClock`, tested with a fake clock: the stall threshold is half the time elapsed since the start, at least 2 seconds and at most 5; only a significant improvement restarts the timer (following `significant`, `TARGET_PROGRESS_SHARE` and `MAX_PROGRESS_SHARE`), and an improvement in a minor criterion alone doesn't count; `Progress` is between 0 and 1.
- **Green:** port `createStallClock` and `significant` from `stall.ts`; `BestRecord` uses one `lock`.
- **Refactor:** the 2-to-5-second range becomes a `StallWindow` parameter with the website's defaults; Step 19 adjusts it after testing.

- **Results (2026-12-08):**
  - `BestRecord.Offer` also takes a `BoardStats`: the window shows the best layout's stats, so the main thread doesn't compute them again. `Snapshot()` returns a `BestRecord.Entry` (layout, stats, score), or null before anything is offered. Both sides store copies, so a worker changing its own board later doesn't affect the record.
  - `StallWindow` has its own file; `Default` is the website's 2 seconds, 5 seconds and one half.
  - `StallClock` only ports `observe` and `due`, not `reset` or `due(share)`: the website relaxes the targets and continues when it stalls, which is when it needs to restart the timer; here a stall ends the search, so they aren't needed.

## Step 11 — IBackgroundRunner and ParallelSearch

File(s): `MachineGridPlanner.Core/Search/IBackgroundRunner.cs`, `MachineGridPlanner.Core/Search/ParallelSearch.cs`, `MachineGridPlanner.Core.Tests/Search/ParallelSearchTests.cs`, `MachineGridPlanner.Core.Tests/Support/TaskBackgroundRunner.cs`
Module/interface:

- `IBackgroundRunner.Run(Action<CancellationToken> work, Action onFinished)`, `OnMainThread(Action)`.
- `ParallelSearch.Start(SearchRequest, int workers, IBackgroundRunner, Action<SearchProgress> onProgress)`, `Stop()`.
- `SearchProgress { Best, BestScore, Evaluated, StallProgress, Finished }`.

- **Red:**
  - With `TaskBackgroundRunner` (only in the test project, since it uses `Task.Run`) and 4 workers, the final result equals the highest of the workers' best results.
  - After `Stop()`, every worker stops within 200 ms.
  - When the stall timer runs out, the search ends by itself and `Finished` is true.
  - Progress callbacks all go through `OnMainThread`.
  - A synchronous runner with 1 worker gives a fixed result.
- **Green:** each worker loops: `Step(batch)` → `Offer` → check for cancellation. The main thread reads `BestRecord` periodically and passes it to `StallClock`. Each worker uses a different seed, and the tunings rotate through `PRESETS` from `parallel.ts`.
- **Refactor:** confirm Core has no calls to `System.Threading.Tasks`, `Thread` or `ThreadPool`, by searching the source and asserting it in a test.

- **Results (2026-12-08):**
  - **The main thread polls for progress:** the plan had `ParallelSearch` push progress callbacks through `OnMainThread`. The implementation is `Start(problem, workers, runner, seed, nowMs)` plus `Poll(nowMs) → SearchProgress`, which the mod calls on the main thread every frame (or at intervals). Stall checks and record reads then happen on one thread with no extra scheduling; a worker's end is still reported through the runner's `onFinished`. `SearchRequest` wasn't built; Step 9's `SearchProblem` is used directly.
  - **`Finished` means every worker has ended:** a stall or Stop only asks the workers to end. `Finished` only becomes true once each worker has finished its current batch (about 1–2 ms) and its notice has reached the main thread; after that the best layout no longer changes. `Stalled` tells a stall apart from a stop by the player or the game.
  - **The final layout goes through `SearchSession.ForReport`** (machines with only targets swap back to weaker modules, and empty cells get idle Learning Algorithm overclock modules), matching the layout the website finally shows.
  - **The website's migration isn't ported** (a lagging search restarts from the record after 5 seconds without progress): a single machine's search stalls out at most 5 seconds after its last improvement, before migration could help.
  - **"A synchronous runner gives a fixed result" became "1 worker gives the same result as a `SearchSession` with the same seed run for the same number of steps":** a synchronous runner would run the endless loop on the caller and can't be tested. The new test still shows the result is reproducible, and also that the worker wiring doesn't change the search itself.
  - **Fixed after Step 0's findings about the game (2026-12-08):** the game's `RunInBackground` doesn't call `onFinished` when a job throws or is cancelled. Counting finished workers through `onFinished` would leave the search "searching" forever in those cases. Changed to:
    - each worker records its own end in a `finally`; `Finished` is "finished workers = workers actually started", with no need for `onFinished`.
    - the first exception a worker throws is kept in `SearchProgress.Error`, and the other workers stop; the exception is still rethrown so the game logs it.
    - `IBackgroundRunner.Run` returns bool (the game returns false when the mod isn't running); if no worker starts, `Start` throws `InvalidOperationException`, caught by the mod's endpoint. The unused `OnMainThread` is removed.
    - the test runner `TaskBackgroundRunner` behaves like the game: exceptions go to `Logged` and `onFinished` isn't called; cancellation doesn't call it either. Added "worker fails" and "no worker starts" tests; removed the "progress goes through the main thread" test, since `Poll` already runs on the main thread.
    - Core's Newtonsoft.Json reference changed from 13.0.3 to the game's bundled 13.0.2.
  - **Synchronization Core uses:** `lock` (`Monitor`), `Interlocked`, `volatile` and `CancellationToken`. They don't create threads; whether `mod-scan` blocks them was checked in Step 0. The test `CoreStartsNoThreads` scans Core's source and fails on `Task.Run`, `new Thread`, `ThreadPool` and the like (confirmed with a deliberately inserted `Task.Run`).

## Step 12 — Bag and BagToggleRule

File(s): `MachineGridPlanner.Core/Bag/Bag.cs`, `MachineGridPlanner.Core/Bag/BagEntry.cs`, `MachineGridPlanner.Core/Bag/BagToggleRule.cs`, `MachineGridPlanner.Core.Tests/Bag/BagTests.cs`
Module/interface: `Bag.Toggle(ItemSnapshot) → BagAction`, where `BagAction` is one of `Added(number)`, `Removed(number)` and `Rejected(reason)`. Also `Bag.Remove(number)`, `Bag.ToJson()`, `Bag.FromJson(string)`.

- **Red:**
  - Numbers increase as modules are added; a removed number isn't reused, and adding the same item again gets a new number.
  - A second Toggle on the same uid removes it.
  - Non-modules are rejected with a reason, and the Bag is unchanged.
  - The location path is kept.
  - JSON written and read back is unchanged, including the next number to use.
- **Green:** implement per the schema; `ModuleDecoder.IsModule` decides whether an item is a module.
- **Refactor:** removal only goes by uid or number, never by name.

- **Results (2026-12-08):**
  - **The folder and namespace are `Bags`, not `Bag`:** like `Stats` and `Objective`, a namespace with its class's name doesn't compile. The files are in `MachineGridPlanner.Core/Bags/` (`Bag`, `BagEntry`, `BagAction`, `BagToggleRule`); tests in `MachineGridPlanner.Core.Tests/Bags/BagTests.cs`.
  - **`Toggle` also takes the location path:** `Toggle(ItemSnapshot item, string locationPath)` stores the location in the `BagEntry` when adding.
  - **One more rejection reason:** besides "not a module", items without a uid are rejected (`NoUniqueId`); otherwise they couldn't be found again, and two identical modules couldn't be told apart.
  - **Snapshots are stored in the save's JSON format:** added `SaveItemJson.Write`, the inverse of `Parse`; a test confirms that all 218 items of the save decode the same after being written and read back.
  - **Damaged Bag data throws `FormatException`** (not JSON, wrong version, missing fields, duplicate uid, a number beyond the next number); the mod's endpoint catches it and tells the player, and the Bag is never silently emptied.
  - `Module` got a `ToString()`, for the log and test messages.

## Step 13 — CandidatePool

File(s): `MachineGridPlanner.Core/Snapshots/MachineSnapshot.cs`, `MachineGridPlanner.Core/Search/CandidatePool.cs`, `MachineGridPlanner.Core.Tests/Search/CandidatePoolTests.cs`
Module/interface: `CandidatePool.Build(MachineSnapshot, Bag, MachineRules, Func<int, ItemSnapshot?> currentItemByUid) → IReadOnlyList<Candidate>`, `Candidate { Module, Label, LocationPath, StartCell? }`.

- **Red:**
  - A module in the machine that is also in the Bag appears once, labelled with its Bag #number.
  - Modules that don't fit this machine and special modules are left out; modules stuck in this machine stay, fixed in place.
  - Modules in the machine that aren't in the Bag are labelled `M1`, `M2`… (numbered by cell, top to bottom, left to right).
  - When `currentItemByUid` finds the item, its latest snapshot and location are used; otherwise the snapshot stored in the Bag is used and the location is marked unknown.
- **Green:** implement the rules above.
- **Refactor:** label generation is its own private method.

- **Results (2026-12-08):**
  - **Interface:** `CandidatePool.Build(MachineSnapshot, Bag, MachineRules, ModuleDecoder, Func<long, CurrentItem?>)` returns a `CandidatePool` with `Candidates`, the starting layout `Start` (cells hold candidate indices), and `ToProblem(ObjectiveSettings)`, which produces Step 9's `SearchProblem` directly. Uids are `long`, so the lookup takes `long`.
  - **`CurrentItem` has `StuckInMachine`:** a Bag module currently stuck in another machine can't be taken out, so it isn't a candidate. The mod reports whether it's stuck as part of the lookup.
  - **Stuck check:** a module in the machine counts as stuck when `MODULE_STUCK_TAG` is on (as on the website); added `ModuleDecoder.HasStuckTag`.
  - **Non-module items in the machine's grid:** their cells are marked blocked in the starting layout, so the search doesn't place modules there.
  - **Invalid grid data throws `ArgumentException`:** outside 7×5, two items overlapping, or an item on a blocked cell.
  - **Modules already in the machine aren't filtered with `Fits`:** they're already in this machine; only locked or stuck modules are fixed, per Step 9's rules.
  - `Candidate` also records the uid, the Bag number, and whether the location is known (`LocationKnown`).

## Step 14 — ResultPresenter

File(s): `MachineGridPlanner.Core/Presentation/ResultPresenter.cs`, `MachineGridPlanner.Core.Tests/Presentation/ResultPresenterTests.cs`
Module/interface: `ResultPresenter.Comparison(BoardStats current, BoardStats best, ObjectiveSettings) → ComparisonRow[]`, `Placements(Board best, IReadOnlyList<Candidate>) → PlacementRow[]`, `TargetsReached(...) → string[]`.

- **Red:**
  - The comparison table has three rows, formatted like the website (`formatStatValue`).
  - The placement list is sorted by each module's top-left cell, with coordinates written as (x,y), plus label, name and orientation.
  - Targets met are listed as text, for example "Purity ≥ 20%".
- **Green:** implement.
- **Refactor:** number formatting lives only here.

- **Results (2026-12-08):**
  - **Stat names aren't produced in Core:** the plan had `TargetsReached` return text like "Purity ≥ 20%". Stat display names follow the game's language, which is the window's job (Step 17), so it became `Targets(BoardStats, ObjectiveSettings) → TargetResult[]`, each with the stat index, target, current value and whether it's met; unmet targets are listed too, so the window can show them in red.
  - The comparison table and stat text use `FormatStat`, identical to the website's `formatStatValue` (truncated toward zero, + for positives). C# prints -0 as "-0", so a test checks that -0.5 prints "0%".
  - **Placement orientation** uses the website's orientation numbers (indices into `ModuleShapes.Orientations`). Finding the orientation was extracted into `ModuleShapes.OrientationIndexOf`, and Step 9's search uses it to find fixed modules' orientations instead of its own copy; after the change the benchmark was rerun and all 3 scenarios gave the same results.
  - `Placements` throws `ArgumentException` when a module's cells match none of its orientations.
  - Also fixed Step 7's `CalculateAllocatesNothing`: when .NET recompiles hot code at run time it occasionally allocates a little on the current thread, which made the test fail now and then (1 in 4). It now measures 5 rounds and requires at least one to be 0.

## Step 15 — Mod entry point and loading (verifiable only in the game)

File(s): `MachineGridPlanner.Mod/manifest.xml`, `MachineGridPlanner.Mod/MachineGridPlannerMod.cs`, `MachineGridPlanner.Mod/ModBackgroundRunner.cs`
Module/interface: `MachineGridPlannerMod : IMod`; `ModBackgroundRunner : IBackgroundRunner`, which calls `ModHelper.RunInBackground` and `RunOnMainThread`.

- Manifest: `<ID>machine_grid_planner</ID>` (final name confirmed before publishing), `<GameVersions>` with the version confirmed in Step 0, `<Assemblies>` listing the Core and Mod DLLs, and an empty `<Capabilities/>`.
- This step has no logic that can be tested outside the game. Manual check: `mod-scan machine_grid_planner` from F8 shows empty declared and detected lists and no `DEPRECATED` lines; after enabling the mod and restarting the game, ModLog shows it loaded.

## Step 16 — GameInventoryReader

File(s): `MachineGridPlanner.Mod/Game/GameInventoryReader.cs`, `MachineGridPlanner.Mod/Debug/SnapshotDump.cs`
Module/interface: `ReadItem(GameItem) → ItemSnapshot`, `ReadMachine(GameItem) → MachineSnapshot?`; modules in a machine come from `MachineHelper.GetModuleInv`.

- **Red (what the game reads vs. what the save holds):** add an F9 debug button, "Dump snapshots", that writes snapshots of every machine and backpack module to `snapshots.json` in the mod's data folder. Then a test, `MachineGridPlanner.Core.Tests/Modules/DumpCrossCheckTests.cs`: if `scratch/` holds a dump and a save written at the same moment, decode the items of both with `ModuleDecoder` (save items have the same fields as snapshots, and `decode-save.json` already shows `ModuleDecoder` can decode save items directly) and compare them by uid. If both agree, `GameInventoryReader` reads the same fields from the game objects as the save writes. Without the two files, the test is skipped.
- **Green:** implement the reading per `game-api.md`.
- **Refactor:** the game's API names appear only in this file.

## Step 17 — Adding to and removing from the Bag (HoverTracker, InputWatcher, Toast, BagRepository)

File(s): `MachineGridPlanner.Mod/Input/HoverTracker.cs`, `MachineGridPlanner.Mod/Input/InputWatcher.cs`, `MachineGridPlanner.Mod/UI/Toast.cs`, `MachineGridPlanner.Mod/Storage/BagRepository.cs`
Module/interface: `HoverTracker.Hovered`; `InputWatcher` is the mod's own MonoBehaviour; `BagRepository.Load()`, `Save(Bag)`; the Bag is stored as JSON in `SetModData("machine_grid_planner", "bag", ...)`.

All the decision logic was tested in Step 12. This step only wires it up, checked with a manual list for scenarios 1–3:

1. Hover a module in the backpack and click the wheel: "Added to Bag #1" appears.
2. Click again: "Removed from Bag" appears.
3. Click the wheel on a module in another machine: it's added, and the Bag card shows "In Furnace 1".
4. Click the wheel on a non-module: "Only modules can go in the Bag" appears; clicking the wheel while dragging an item still flips it, and the Bag is unchanged.
4a. Pressing M (the backup key) does the same as the wheel; after rebinding M in the game's key settings, the new key works.
5. Sleep to save, restart the game: the Bag and its #numbers are still there.
6. Switch to another save: a different Bag shows.
7. While the player is rebinding keys (`SuppressHotkeys`), neither the wheel nor the backup key does anything.

**Results (2026-12-08; Steps 15–17 done together, in-game checks pending at the time):**
- Files differ from the plan: `Input/` became `Controls/` (a namespace `MachineGridPlanner.Mod.Input` would hide Unity's `Input`); `HoverTracker` lives in `Game/` and doesn't remember anything outside the key press: it provides `ItemUnderMouse()` and `WindowOwnerUnderMouse()` (the approach from round four of Step 0).
- `MachineGridPlannerMod` is the only endpoint: key handling, `OnGameLoadedInit` and the F9 buttons catch here, write the full exception to ModLog and show the message in a toast.
- The backup key's value is stored by the mod in `PlayerPrefs` (official guide: "You own the value").
- If the save's Bag can't be read, `bag` stays null and adding is refused, so the Bag in the save isn't overwritten.
- Step 16's `DumpCrossCheckTests` reads the save with `Support/SaveFileItems` (following the website's `readSaveInventory`); a fake dump made from save 13 itself ran once with all 163 modules matching, confirming the cross-check code works.
- Until Step 18, pressing the key on a machine only shows "machine name: N items in the machine" and logs it.
- F9 also has "Machine Grid Planner: scan", which writes the scan report to the log.
- Deployment: `scratch/win/deploy-mod.sh` (not committed) builds and copies into the game's `Mods/MachineGridPlanner/` with scp.
- **Bag numbers reuse the smallest free number (decided by the user after testing):** numbers used to only go up, so a module removed and added again got a new number (#2, #3), which the user found unexpected. Now adding takes the smallest free number; modules still in the Bag keep theirs (the board and the placement list rely on them). The storage format became 2 (no more `nextNumber`); format 1 is still read.
- **The Bag is only saved when the game saves (sleep):** that's how `SetModData` behaves; the user found it "could be improved, but acceptable". Step 18 adds a line to the Bag panel: Bag changes are saved at the next save (sleep). Saving immediately later would need per-save files, and modules missing from that save would have to be marked "not found in this save".

## Step 18 — Window and settings (OptimizerWindow, SettingsRepository)

File(s): `MachineGridPlanner.Mod/UI/OptimizerWindow.cs`, `MachineGridPlanner.Mod/UI/LayoutGridView.cs`, `MachineGridPlanner.Mod/Storage/SettingsRepository.cs`
Module/interface: `OptimizerWindow.Open(MachineSnapshot)`, `Render(SearchProgress)`; `SettingsRepository.Load(machineType)`, `Save(machineType, ObjectiveSettings)`; settings are stored with `WriteModDataFileText("settings.json")`.

- Verifiable only in the game: everything shown comes from Step 14's `ResultPresenter`, already tested; this step only draws it, so there are no new unit tests, just the manual list below.
- Follows the layout of `layout-design.png`:
  - Left column: layout tabs (Optimized / Current), the 7×5 board, the placement list, the comparison table and the ranking.
  - Right column: Bag tabs (My Bag / In this machine), filters, cards with ✕, scrollbar.
  - Bottom: status line, stall countdown bar, and the Start, Stop and Clear Bag buttons.
- Whether the board uses the official kit or `UnityEngine.UI` follows Step 0h.
- **Blocked-cell cross-check (found in Step 17's tests):** one furnace has no `MODULE_UPGRADE_STAGE_INT`, so the rules treat it as the base grid. When the window opens, the blocked cells from the rules are compared with the machine's real `inventoryShape`; if they differ, a warning goes to the log and `inventoryShape` wins.
- Manual checks for scenarios 4 and 5:
  - When the window opens, the machine type, upgrade stage and current layout are correct.
  - Change a setting, quit and restart the game: the setting is still there.
  - Switch to another save: the same machine type has the same settings.
  - Machine types never changed show the website's defaults.

- **Results (2026-12-08):**
  - The window is rebuilt completely on each player action (reopened with the same id, keeping its dragged position); during a search only the board, comparison values, placement list and status line update, at most 10 times a second. Reason: the official kit offers no way to clear contents and re-register elements, and re-registering leaves many warnings in the log.
  - Board cells are tinted Images without a texture; labels are TextMeshPro text added to the cells, using the font of the window's official labels.
  - Blocked cells follow the cells the game reports (`MachineSnapshot.BlockedCells`, tested in Core); a mismatch with the rules writes a warning to the log.
  - Stat names use the game's Chinese interface terms 效能 / 品質 / 效率 (the module names in the save).
  - Differences from the design: ranking uses a dropdown (1–3) instead of dragging; cards have no shape icon; "always on top" and "Options…" weren't built (the backup key is already in the game's key settings). Clear Bag needs two presses within 3 seconds.
  - Step 19's start, stop and live updates were done together with this step, and both were checked in the game together.
  - **Adjustments after the user saw the first version:** removed the placement order list (the user found it unnecessary; `ResultPresenter.Placements` is unused for now); Bag and machine modules changed from cards to a one-row-per-module list, each row starting with a small icon of the module's shape (square, L…); each module on the board gets an outline, so same-coloured neighbours can be told apart; the Bag hint is one line.
  - **Lock (added at the user's request):** modules in the machine can be locked so the search always keeps them in this machine (they can still move; the same as the website's locked). Core: `Module.Locked()`, `CandidatePool.ToProblem(settings, lockedUids)`, effective only for modules already in this machine; tests `PlayerLocksKeepModulesInTheMachine` and `LockedModulesNeverLeave`. Locks are recorded per save (`LockRepository`, `SetModData("locks")`, saved at sleep like the Bag); locked modules get a mint outline on the board.
  - Why Optimize did nothing at first: reopening a window with the same id closes the old one first and runs its `onClose`, and `onClose` stopped the search. Rebuilding now ignores that `onClose`.
  - **Features the user asked for later (2026-12-08):**
    - **Click the board to lock:** clicking a module on the board locks or unlocks it, the same as the list's Lock button. The game's plain images ignore the mouse by default, so cells set `raycastTarget`.
    - **Batch add from a box selection:** after selecting several items with the game's box selection, the wheel (or the backup key) adds every module to the Bag at once; it only adds, and non-modules are skipped. The game keeps the selection in a private field of `ItemMultiSelectHandler`, read by reflection with a literal name (a game type, so no capability is needed under the official rules); if the field disappears it throws rather than silently failing. While a selected group is dragged, the wheel still flips it.
    - **Shrink / expand:** the same window switches to a small board-only view with adjustable opacity (20–100%); clicks pass through to the machine window below, for placing modules by hand. The title bar, ✕, the shrink/expand button and the opacity row stay clickable. The button is a copy of the game's close button with the mod's own pixel icons (`Textures/Items/title_*.png`, drawn by `tools/icons/draw_title_icons.py`), placed left of ✕.
    - **Languages:** all text comes from `Localization/en.csv` and `zh.csv` through `ModHelper.GetLocalized`, following the game's language; languages without a file use English. Module and machine names use the game's own display names (`GetDisplayName`, `CurrentItem.DisplayName`). Switching the language while the window is open rebuilds it. The game has a single Chinese (code `zh`) and the user's game shows Traditional, so `zh.csv` is Traditional.
    - **Other:** thinner list scrollbar with 6 px on both sides; list values show each module's stats after its own effects (Overload, Degrading), matching the game's tooltip; two same-named machines in the same place are told apart by their actual cells; an open window updates as soon as the Bag changes and explains why a Bag module isn't used; smaller toast title.
    - **Effect on Step 20:** packaging must include the `Textures/Items/` and `Localization/` folders.

## Step 19 — Wiring up the search (start, stop, live updates)

File(s): `MachineGridPlanner.Mod/UI/OptimizerWindow.cs`, `MachineGridPlanner.Mod/MachineGridPlannerMod.cs`
Module/interface: reuses the earlier interfaces: `CandidatePool.Build` → `ParallelSearch.Start` → update the screen with `ResultPresenter`.

- Verifiable only in the game: solving, stall detection and cancellation were tested in Steps 9–11 with `TaskBackgroundRunner`; this step only swaps in the game's runner and connects the window, so it's checked with the manual list below.
- Error handling: exceptions are caught only in button callbacks, `onFinished` and hotkey handling. The full message goes to ModLog and shows in the status line.
- Manual checks for scenarios 6, 7 and 9:
  - The game's FPS doesn't drop while solving, measured with F8's FPS display or an external tool.
  - The stall countdown bar moves, and resets when a better solution is found.
  - The search stops on stall, on Stop, and when the window is closed.
  - Disabling the mod from F8 stops the background search.
  - In-game solving matches Step 9's benchmark: the 3 scenarios in `golden/bench.json` (same pool and settings) run 10 seconds in the game through `ModBackgroundRunner` and must meet Step 9's bar (targets met, maximized stats at least 98% of the website's median).
  - If the game is clearly slower than the test environment, adjust `StallWindow` and the worker count in this step.

## Step 20 — Packaging and publishing to the Steam Workshop

File(s): `build/package.sh`, `build/workshop.vdf.template`, `MachineGridPlanner.Mod/preview.png`, `tools/icons/draw_preview.py`, `README.md`. (Originally planned as a Windows `package.ps1`; building has always happened on Linux, so it became bash, and the Windows side only runs steamcmd.) This plan doesn't change the website repo; whether the website's README links to the Workshop page is the user's decision.
Module/interface: `package.sh` builds Release and puts the manifest, both DLLs, `Textures/Items/`, `Localization/` and `preview.png` into `dist/MachineGridPlanner/`; it refuses to package when the Mod DLL is too small (an empty shell built without the game's DLLs) or the preview is over 1 MB.

- This step packages and publishes without changing any feature, so there are no new tests.
- The license check in Context must be done before publishing.
- Upload per the official guide's "Publishing with steamcmd": leave `publishedfileid` empty the first time and fill it in for updates.
- Manual check: subscribe from another Steam account or another PC, enable the mod, restart the game, and run the manual lists of Steps 17–19 once.

---

## Verification

```bash
# Core (Step 4–14; runs on Linux; golden/ and machine-rules.json are frozen data, never regenerated)
cd ~/ps-assembler
dotnet test MachineGridPlanner.Core.Tests --filter "Category!=Bench"
dotnet test MachineGridPlanner.Core.Tests --filter "Category=Bench"   # benchmark, run manually

# Mod (Step 15–20; Windows with the game installed)
set PS_MANAGED_DIR=...\Probably Stolen_Data\Managed
dotnet build ~/ps-assembler -c Release
# In game: F8 → mod-scan machine_grid_planner, then the manual checklists of Step 17–19
```

The diagrams render with `java -DPLANTUML_LIMIT_SIZE=8192 -jar ~/plantuml.jar -tpng diagrams/*.puml`. The layout design and the wireframe come from `tools/diagrams/gen_design.py` and `gen_wireframe.py` (draw.io): `python3 tools/diagrams/gen_design.py <out>.drawio`, then `xvfb-run -a drawio --export`.

## Critical Files

**Added or changed:** only this repo. Nothing in it reads or changes the website repo.

**Porting references** (website source, read only by whoever translates it to C#; no tool or test depends on it):

- `grid-optimizer/src/components/SaveFileImporter.tsx` (module decoding: `getShapeFromData` and the module loop)
- `grid-optimizer/src/solver/engine.ts` (search and tiered scoring; same-shape swaps at line 1032 and borrowing across boards at line 1485, kept for the later multi-machine mode)
- `grid-optimizer/src/solver/stall.ts`, `grid-optimizer/src/solver/parallel.ts` (stall detection, `PRESETS`)
- `grid-optimizer/src/hooks/useOptimizer.ts` (`calculateBoardStats` at line 229, `initializeBoard` at line 180, `isSpecialModule` at line 723)
- `grid-optimizer/src/utils.ts`, `grid-optimizer/src/constants.ts`, `grid-optimizer/src/machineDefaults.ts`, `grid-optimizer/src/saveImport.ts`
- Official modding guide: `ModdingGuide.md` in github.com/dragonpan2/probably-stolen-modding (sections Background work, Custom UI, Machine Windows, Saving Mod Data, Capabilities and the Scanner, Steam Workshop)
