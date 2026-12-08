# Machine Grid Planner

**English** · [繁體中文](README.zh-TW.md)

An in-game module layout planner for *Probably Stolen*, built on the game's official mod loader and meant for the Steam Workshop. Collect modules in the game, press one key on a machine, and it shows the best way to fill that machine's grid. No more saving, importing the save into a website and exporting it back.

![Preview](MachineGridPlanner.Mod/preview.png)

The rules and scoring are ported from an existing *Probably Stolen* module optimizer website. Reference results from the website's code were exported once on 2026-12-08 into `golden/` and `MachineGridPlanner.Core/Data/machine-rules.json` and then frozen; the C# port must match them exactly. This repo doesn't depend on any website code: it is the authority for its own rules, and later changes to the website don't carry over.

## Status

Feature complete and tested in game version 0.46D. Not published to the Steam Workshop yet: publishing waits for permission from the original author of the scoring rules, whose code has no license (see [Publishing](#publishing)). The plan is in [`docs/plans/20261208-ingame-optimizer-steam-mod/`](docs/plans/20261208-ingame-optimizer-steam-mod/plan.md), and progress is tracked in that folder's `tasks.md`. The plan documents are in Chinese.

## How to use

- **Add to the Bag:** hover a module and press the mouse wheel (or the spare key M, which you can rebind in the game's key settings). Press again to take it out. Box-select several items and press the wheel to add them all at once.
- **Open the planner:** hover a machine, an empty cell of its window, or its window's title bar, and press the wheel.
- **Settings:** choose Auto, Target or Off for each stat, with a target % and a priority. Settings are kept per machine type and shared by all saves.
- **Lock:** click a module on the board, or its Lock button in the list, to keep it in this machine.
- **Shrink:** the button next to ✕ in the title bar shrinks the window to a see-through board you can lay over the machine's window and copy by hand.
- **Display only:** the mod never moves items. The Bag and locks are stored in your save and kept when the game saves at night.
- The interface follows the game's language: English or Chinese.

## Layout

| Path | Contents |
|---|---|
| `MachineGridPlanner.Core/` | Pure logic, `netstandard2.1`. Doesn't reference the game or start threads |
| `MachineGridPlanner.Core.Tests/` | xUnit tests, `net8.0`; they run on Linux too |
| `MachineGridPlanner.Mod/` | The in-game part; references the game's DLLs |
| `golden/` | Reference data exported once from the website and frozen (decoding, board stats, shape orientations, benchmark) |
| `tools/diagrams/` | Scripts that draw the layout design and wireframe (draw.io) |
| `tools/icons/` | Scripts that draw the title-bar icons and the Workshop preview image |
| `build/` | Package script and Workshop description template |
| `docs/` | Plan and notes on the game's mod API |
| `scratch/` | Scratch files, not committed |

## Building

Needs the .NET 8 SDK. If it isn't installed system-wide, the official [dotnet-install.sh](https://dot.net/v1/dotnet-install.sh) can install it inside the repo (`.dotnet/` isn't committed):

```bash
bash dotnet-install.sh --channel 8.0 --install-dir .dotnet --no-path
export DOTNET_ROOT=$PWD/.dotnet PATH=$PWD/.dotnet:$PATH

dotnet build
dotnet test MachineGridPlanner.Core.Tests --filter "Category!=Bench"
```

`MachineGridPlanner.Mod` references the game's own DLLs, so set `PS_MANAGED_DIR` to the game's `...\Probably Stolen_Data\Managed` folder (or a copy of it). Without it, that project builds an empty DLL; Core and the tests build as usual.

## Platform limits

From the official modding guide ([dragonpan2/probably-stolen-modding](https://github.com/dragonpan2/probably-stolen-modding)), as of the 2026-12-10 game update:

- Mods can't start their own threads. Background work goes through `ModHelper.RunInBackground`.
- No reflection on types outside the game, no native code and no dynamically loaded code.
- Libraries the game already ships (such as `Newtonsoft.Json` and `0Harmony`) must not be bundled again.

The game's own scanner (`mod-scan machine_grid_planner`) reports that this mod needs no capabilities.

## Publishing

```bash
PS_MANAGED_DIR=/path/to/Probably\ Stolen_Data/Managed build/package.sh
```

This produces `dist/MachineGridPlanner/` with `manifest.xml`, both DLLs, `Textures/Items/`, `Localization/` and `preview.png`. An empty DLL (built without the game's DLLs) is refused. The preview image is drawn by `python3 tools/icons/draw_preview.py`.

Upload follows the official guide's "Publishing with steamcmd", on a Windows PC that has the game:

1. Copy `dist/MachineGridPlanner` to Windows. Copy `build/workshop.vdf.template` to `machine_grid_planner.vdf`, replace `{{CONTENT_FOLDER}}` with that folder's full path (with doubled backslashes) and `{{CHANGE_NOTE}}` with this version's notes.
2. `steamcmd +login <account> +workshop_build_item "C:\path\to\machine_grid_planner.vdf" +quit`
3. steamcmd writes the new item's id back into `publishedfileid`. Keep the file: running the same command again updates the item. The template starts with `visibility` `2` (hidden); change it to `0` (public) after testing.


## Credits

- **[Razboy20](https://github.com/Razboy20/probably-stolen-module-optimization)**'s rewritten solver, an iterated local search over placements, inspired the search approach.
- *Probably Stolen* is © Questing Goose Studio. This is an unofficial fan mod.
