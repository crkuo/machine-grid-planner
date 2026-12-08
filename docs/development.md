# Development

**English** · [繁體中文](development.zh-TW.md)

For building and packaging Machine Grid Planner. Players only need the [README](../README.md) and the [User Guide](user-guide.md).

The rules and scoring are ported from an existing *Probably Stolen* module optimizer website. Reference results from the website's code were exported once on 2026-12-08 into `golden/` and `MachineGridPlanner.Core/Data/machine-rules.json` and then frozen; the C# port must match them exactly. This repo doesn't depend on any website code: it is the authority for its own rules, and later changes to the website don't carry over.

## Layout

| Path | Contents |
|---|---|
| `MachineGridPlanner.Core/` | Pure logic, `netstandard2.1`. Doesn't reference the game or start threads |
| `MachineGridPlanner.Core.Tests/` | xUnit tests, `net8.0`; they run on Linux too |
| `MachineGridPlanner.Mod/` | The in-game part; references the game's DLLs |
| `golden/` | Reference data exported once from the website and frozen (decoding, board stats, shape orientations, benchmark) |
| `tools/guide/` | Draws the user guide's figures (draw.io); `export.sh` regenerates them into `docs/images/` |
| `tools/icons/` | Scripts that draw the title-bar icons and the Workshop preview image |
| `build/` | Package script and Workshop description template |
| `docs/` | User guide and its figures (`images/`), and notes on the game's mod API |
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

## Packaging and publishing

```bash
PS_MANAGED_DIR=/path/to/Probably\ Stolen_Data/Managed build/package.sh
```

This produces `dist/MachineGridPlanner/` with `manifest.xml`, both DLLs, `Textures/Items/`, `Localization/` and `preview.png`. An empty DLL (built without the game's DLLs) is refused. The preview image is drawn by `python3 tools/icons/draw_preview.py`.

Upload follows the official guide's "Publishing with steamcmd", on a Windows PC that has the game:

1. Copy `dist/MachineGridPlanner` to Windows. Copy `build/workshop.vdf.template` to `machine_grid_planner.vdf`, replace `{{CONTENT_FOLDER}}` with that folder's full path (with doubled backslashes), `{{PREVIEW_FILE}}` with the full path of `docs/images/workshop/banner.gif` copied next to it (the Workshop banner, at most 1 MB) and `{{CHANGE_NOTE}}` with this version's notes. The description has no links; add the step GIFs from `docs/images/workshop/` to the item's gallery by hand on its Steam page (Add/edit images & videos).
2. `steamcmd +login <account> +workshop_build_item "C:\path\to\machine_grid_planner.vdf" +quit`
3. The item is published as Workshop item `3852933363`, and the template already carries that id in `publishedfileid`, so running the command updates that item instead of creating a new one. `visibility` is `2` (hidden) in the template; use `0` for public.
