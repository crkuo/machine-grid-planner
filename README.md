# Machine Grid Planner

**English** · [繁體中文](README.zh-TW.md)

A mod for *Probably Stolen* that finds the best module layout for a machine, right in the game. Collect the modules you want to use, open a machine, and the planner shows how to fill its grid for the stats you care about. You then place the modules yourself; the mod never moves your items.

![Preview](MachineGridPlanner.Mod/preview.png)

## Installing

1. Put the `MachineGridPlanner` folder in the game's `Mods` folder. In Steam, right-click *Probably Stolen*, choose **Manage > Browse local files**, and open `Mods` (create it if it isn't there).
2. Start the game, open **Mods** from the main menu, select **Machine Grid Planner** and enable it.
3. Restart the game when it asks you to.

The first time you open the Mods menu, the game warns that mods can contain code. This mod needs no special permissions: the game's own check finds nothing to declare.

## Controls

All controls work with nothing held in your hand.

| Do this | What happens |
|---|---|
| Hover a module and click the **mouse wheel** | Adds it to your Bag, or takes it out if it's already in |
| Box-select several items and click the **wheel** | Adds every module in the selection to the Bag |
| Hover a machine and click the **wheel** | Opens the planner for that machine |

Inside a machine's own window, hovering an empty cell or the title bar also opens the planner. The **M** key does the same as the wheel. You can rebind it in the game's key settings, under *Machine Grid Planner: add to Bag / open*. While you're dragging an item, the wheel still flips it as usual.

## Your Bag

The Bag is your list of modules the planner may use, on top of the ones already in the machine. Add modules from your backpack, storage or other machines. Each one gets a number (#1, #2…) that stays the same while it's in the Bag, so you can find it on the board.

Each save slot has its own Bag. It's saved when the game saves at night: if you quit without sleeping, Bag changes since your last save are lost, the same as the rest of that day's progress.

## The planner window

**Board (left).** Switch between **Current**, the machine as it is now, and **Optimized**, the best layout found. Modules already in the machine are labelled M1, M2…; modules from your Bag, #1, #2…

**Stats table (below the board).** For each stat (Performance, Quality, Efficiency), choose how it counts:
- **Auto:** make it as high as possible.
- **Target:** reach at least the percentage you type in the **Target** box.
- **Off:** ignore this stat.

**Rank** decides which stats matter most when they compete. Settings are kept for each type of machine and shared by all your saves. Machine types you haven't changed start with sensible defaults.

**Module list (right).** **My Bag** lists your Bag; **In this machine** lists what the machine holds now. The filters narrow the list by stat, to special modules, or to modules the best layout uses (**Placed**). **Remove** takes a module out of the Bag. If the planner can't use a Bag module, its row says why, for example "Stuck in another machine".

**Lock.** Click a module on the board, or press **Lock** in the list, to keep it in this machine. The planner may move it to another cell but won't take it out. Locked modules get a mint outline. Only modules already in the machine can be locked.

**Optimize.** Press **Optimize** to start. The board updates as better layouts are found, and the search stops by itself when the bar at the bottom fills. Press **Stop** to end it early. Changing the Bag or a lock stops the search; press Optimize again afterwards.

**Shrink.** The button next to ✕ shrinks the window to just the board, see-through, with an **Opacity** slider. Lay it over the machine's window and place the modules by hand: clicks pass through the board to the game underneath. The same button brings the full window back.

**Clear Bag…** empties the Bag. Press it twice to confirm.

## Good to know

- The mod only shows layouts. It never moves, adds or removes items.
- The interface follows the game's language: English or Chinese. Module names appear in the language they were created in, because the game stores them that way in your save.
- Tested on game version 0.46D.

## For developers

Building, the code layout and packaging are covered in [docs/development.md](docs/development.md).

## Credits

- **[Razboy20](https://github.com/Razboy20/probably-stolen-module-optimization)**'s rewritten solver, an iterated local search over placements, inspired the search approach.
- *Probably Stolen* is © Questing Goose Studio. This is an unofficial fan mod.
