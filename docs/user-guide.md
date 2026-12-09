# Machine Grid Planner: User Guide

Machine Grid Planner finds the best module layout for a machine in *Probably Stolen*. You collect the modules you'd like to use, open a machine, and the planner shows how to fill its grid for the stats you care about. You then place the modules yourself: the mod never moves, adds or removes items.

- [How it works](#how-it-works)
- [Installing](#installing)
- [Controls](#controls)
- [Your shortlist](#your-shortlist)
- [The planner window](#the-planner-window)
- [Locking modules](#locking-modules)
- [Placing the layout: the small board view](#placing-the-layout-the-small-board-view)
- [Messages you may see](#messages-you-may-see)
- [Good to know](#good-to-know)

## How it works

![The four steps: collect, open, optimize, place](images/workflow.png)

1. **Collect.** Hover each module you'd like the planner to consider and click the mouse wheel. It goes on your shortlist.
2. **Open.** Hover the machine you want to fill and click the wheel. The planner opens for that machine.
3. **Optimize.** Choose which stats matter and press **Optimize**. The best layout found appears on the board.
4. **Place.** Shrink the planner to its board, lay it over the machine's window, and move the modules in by hand.

## Installing

1. In Steam, right-click *Probably Stolen* and choose **Manage > Browse local files**. Open the `Mods` folder, creating it if it isn't there.
2. Put the `MachineGridPlanner` folder inside `Mods`.
3. Start the game, open **Mods** from the main menu, select **Machine Grid Planner** and enable it.
4. Restart the game when it asks you to.

The first time you open the Mods menu, the game warns that mods can contain code. This mod needs no special permissions: the game's own check finds nothing to declare.

## Controls

![Wheel-click a module, a box selection or a machine](images/controls.png)

All controls work with nothing held in your hand.

| Do this | What happens |
|---|---|
| Hover a module and click the **mouse wheel** | Adds it to your shortlist, or takes it off if it's already on |
| Box-select several items and click the **wheel** | Adds every module in the selection; other items are skipped |
| Hover a machine and click the **wheel** | Opens the planner for that machine |

- **Inside a machine's window:** hovering an empty cell or the title bar and clicking the wheel also opens the planner.
- **No wheel button?** The **M** key does the same as the wheel. Rebind it in the game's key settings, under *Machine Grid Planner: shortlist / open*.
- **Dragging an item:** while you hold an item, the wheel still flips it as usual.

A short message near the bottom of the screen confirms each action, for example "Added to the shortlist as #3" or "Added 4 modules, skipped 1 non-modules".

## Your shortlist

The shortlist is your list of modules the planner may use, on top of the ones already in the machine. Add modules from your backpack, storage, or other machines.

- **Numbers.** Each module gets a number (#1, #2…) that stays the same while it's on the shortlist, so you can find it on the board. A new module takes the smallest free number.
- **Modules in other machines.** A switch below the stats table shows how many shortlisted modules sit in other machines: **Modules in other machines (n): used**. Click it to change it to **not used**, and the planner leaves every other machine alone, using only modules from storage, your backpack and this machine. Click again to use them. The choice applies to every save.
- **Required modules.** Press **Require** on a shortlisted module to make the planner put it on the board, whatever it adds. If the board is full, the planner decides which other module to take out to make room. The row then says "Required"; press **Unrequire** to undo. If a required module still doesn't fit, a message names it after the search. Requirements are kept in the save, like locks.
- **One shortlist per save.** Each save slot has its own shortlist.
- **Saving.** The shortlist is saved when the game saves at night. If you quit without sleeping, changes since your last save are lost, the same as the rest of that day's progress.

## The planner window

![The planner window, with numbered parts](images/planner-window.png)

1. **Title and location.** The machine's name, where it is, its upgrade level, and how many modules the planner can choose from.
2. **Shrink and close.** The button next to ✕ shrinks the window to just the board; see [the small board view](#placing-the-layout-the-small-board-view).
3. **Board tabs.** **Optimized** shows the best layout found; **Current** shows the machine as it is now.
4. **Board.** The machine's grid. Modules already in the machine are labelled M1, M2…; modules from your shortlist, #1, #2…, matching the list. Black cells can't be used. A mint outline marks a locked module.
5. **Stats table.** For each stat, **Now** is the machine as it is and **Best** is the layout found. Choose how each stat counts:
   - **Auto:** make it as high as possible.
   - **Target:** reach at least the percentage you type in the **Target** box.
   - **Off:** ignore this stat. Its **Target** and **Rank** boxes turn dark.

   **Rank** decides which stats matter most when they compete: 1 comes first. Settings are kept for each type of machine and shared by all your saves. Machine types you haven't changed start with sensible defaults.

   Under the table, the **Modules in other machines** switch decides whether the planner may take shortlisted modules out of other machines (see [Your shortlist](#your-shortlist)).

   **In the machine's own units.** Below that, the stats are also shown in units the game uses, now and with the layout shown, for example *Growth 8 → 10 /day · Harvest 100 → 125% · Energy 8 → 6 /day*:

   | Machine | Shown |
   |---|---|
   | Every machine | Energy a day. It drops by its share of Efficiency and never goes below 1. On the AgeWell and the Deal Maker, Performance lowers it too |
   | Water Purifier | Contaminants cleaned a night from a full 6 L jug of near-clean water (dirty water goes up to 20 times faster) |
   | Moisture Farm | Water a day for one farm (farms running the same night share the air) |
   | Mirage Projector | Appeal: 100% + Quality / 2 + Performance / 4 |
   | Cryptographic Desequencer, DNA Manipulator, 3D Printer | Progress a day |
   | Hydroponic System | Growth a day and the harvest in percent |
   | DNA Manipulator | Success chance added (Quality / 2) |
   | 3D Printer | Print quality added (Quality / 4) |
   | Deal Maker | Bargain chance: 10% + Quality / 10 |
   | Evaporator | Liquid evaporated a day, and the share that goes to the distillate (0–100%) |
   | Alarm System | Chance to stop a theft |

   On a Hydroponic System with a seed, a second line shows how many days one cycle of it takes and how many it harvests, for example *Nutrifruit Seed: 5 → 4 days a cycle · harvest 3 → 4*. The seed is read when you open the window.
6. **List tabs.** **Shortlist** lists your shortlist; **In this machine** lists what the machine holds now.
7. **Filters.** Narrow the list to modules that raise a stat, to special modules, or to the modules the best layout uses (**Placed**). Special modules are the ones only certain machines take, such as the Furnace's Junk Processing and Blast modules, the Alarm Transmitter, and the Hydroponic, DNA Manipulator, 3D Printer and Evaporator modules. One already in a machine stays in it; a shortlisted one is used when you open a machine that takes it.
8. **Module rows.** Each row shows the module's shape, number, name, where it is now, and what it adds to Performance / Quality / Efficiency. **Remove** takes it off the shortlist; **Require** makes the planner use it (see [Your shortlist](#your-shortlist)). In the **In this machine** tab, the button is **Lock** or **Unlock**.
9. **Modules the planner can't use.** The row says why in orange, for example "Stuck in another machine". See [Messages you may see](#messages-you-may-see).
10. **Progress.** The status line counts the layouts checked. The bar fills while no better layout turns up; the search stops by itself when it's full.
11. **Optimize, Restart and Stop.** **Optimize** starts the search, and becomes **Restart** once one has run. The board updates as better layouts are found. **Stop** ends it early. Changing the shortlist, a lock, a requirement or the other-machines switch stops the search; press the button again afterwards.
12. **Clear shortlist…** empties the shortlist. Press it twice to confirm.

## Locking modules

Lock a module to keep it in this machine. The planner may move a locked module to another cell, but it won't take it out.

- **Lock:** click the module on the board, or press **Lock** next to it in the **In this machine** tab.
- **Unlock:** click it again, or press **Unlock**.

Locked modules get a mint outline. Only modules already in the machine can be locked.

## Placing the layout: the small board view

![The small board laid over the machine's window](images/compact-view.png)

The planner only shows the layout; you move the modules in yourself. The small board view makes this easier:

1. Press the button next to ✕. The window shrinks to just the board.
2. Drag it over the machine's grid. The board is see-through, so the machine shows below.
3. Move the modules in as usual. Clicks pass through the board to the game underneath.
4. Use **Opacity** to make the board more or less see-through. The same button brings the full window back.

**Finding the modules.** Once a search has finished, every module the layout takes from storage, your backpack or another machine is tinted mint, with its board number (such as #3) in a small tag on its first cell, in the game's own storage and backpack windows. The badge disappears when you put that module into a machine. Badges are cleared when you close the planner or change its inputs.

## Messages you may see

| Message | Meaning |
|---|---|
| Only modules can go on the shortlist | The item you wheel-clicked isn't a module |
| This module has no ID yet and can't be added | The game hasn't given this item an ID yet, so the shortlist can't keep track of it |
| The shortlist is not loaded yet (load a save first) | You're in the main menu; load a save first |
| … is not a machine the optimizer supports | The item has a grid but nothing to optimize, such as storage or a tape player |
| Stuck in another machine | The game won't let this module out of the machine it's in, so the planner can't use it elsewhere |
| Can't go in this machine | This type of machine doesn't accept the module |
| No longer a module | The item changed since you added it; remove it from the shortlist |
| In … · other machines not used | The switch above the list is set to **not used**; click it to use modules from other machines |
| No room for required modules: … | The board couldn't fit every module you marked **Require**; unrequire one, or lock fewer modules in place |
| Reopen the window | The list is out of date; close the planner and open it again |
| The shortlist changed, start the optimizer again | The search stopped because the shortlist changed; press the button again |
| No workable layout found | The search found no layout for these settings; check your Target values |

## Good to know

- The mod only shows layouts. It never moves, adds or removes items.
- The interface follows the game's language: English or Chinese. Module names appear in the language they were created in, because the game stores them that way in your save.
- Tested on game version 0.46D.
