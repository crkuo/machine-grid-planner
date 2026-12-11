# Machine Grid Planner

**English** · [繁體中文](README.zh-TW.md)

A mod for *Probably Stolen* that finds the best module layout for a machine, right in the game. Collect the modules you want to use, open a machine, and the planner shows how to fill its grid for the stats you care about. You then place the modules yourself; the mod never moves your items.

![Preview](MachineGridPlanner.Mod/preview.png)

## Installing

1. Put the `MachineGridPlanner` folder in the game's `Mods` folder. In Steam, right-click *Probably Stolen*, choose **Manage > Browse local files**, and open `Mods` (create it if it isn't there).
2. Start the game, open **Mods** from the main menu, select **Machine Grid Planner** and enable it.
3. Restart the game when it asks you to.

The first time you open the Mods menu, the game warns that mods can contain code. This mod needs no special permissions: the game's own check finds nothing to declare.

## Quick start

![The four steps: collect, open, optimize, place](docs/images/workflow.png)

1. Hover each module you want to use and click the **mouse wheel** to put it on your shortlist. Box-select several items and click the wheel to add them all.
2. Hover a machine and click the wheel to open the planner.
3. Choose how each stat counts and press **Optimize**.
4. Shrink the planner to its board, lay it over the machine, and move the modules in by hand.

No wheel button? The **M** key does the same, and you can rebind it in the game's key settings.

The **[User Guide](docs/user-guide.md)** explains every part of the window, locking, the small board view and the messages you may see, with pictures.

## Good to know

- The mod only shows layouts. It never moves, adds or removes items.
- Your shortlist is saved when the game saves at night, and each save slot has its own.
- The interface follows the game's language: English or Simplified Chinese, and Traditional Chinese with a language pack that adds it as its own language.
- Tested on game version 0.46D.

## For developers

Building, the code layout and packaging are covered in [docs/development.md](docs/development.md).

## Credits

- **[Razboy20](https://github.com/Razboy20/probably-stolen-module-optimization)**'s rewritten solver, an iterated local search over placements, inspired the search approach.
- *Probably Stolen* is © Questing Goose Studio. This is an unofficial fan mod.
