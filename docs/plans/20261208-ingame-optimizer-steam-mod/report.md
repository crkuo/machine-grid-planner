# In-game module optimizer: plan summary

## What and why

Today, finding the best module layout for a machine takes several round trips: save in the game, upload the save to a website to compute, then copy the result back into the game and hand it to another mod to place. There are many steps, and the save is often out of date.

This plan builds a new in-game mod, published through the Steam Workshop. Players never leave the game: they pick modules in the game, press one key on a machine, and see the best layout.

The first version handles one machine at a time.

## Usage scenarios

1. **Pick the modules you have available.** In the backpack or in any machine, the player hovers a module and clicks the mouse wheel; it joins "My Bag", and the screen shows "Added to Bag #12". If it's currently in another machine, its card says "In Furnace 1", as a reminder that using it leaves that machine one short.
2. **Remove.** Clicking the same module again, or clicking ✕ on its card in the window, removes it from the Bag. Clicking something that isn't a module only shows "Only modules can go in the Bag".
3. **One Bag per save.** Switching saves shows a different Bag; after restarting the game, the same save's Bag and numbers are still there.
4. **Open the window on a machine.** Hovering a machine and clicking the wheel opens that machine's optimizer window (players whose mouse has no wheel button can use M on the keyboard, which can be rebound in the game's options). The machine's board and stats are on the left, the Bag on the right. The machine type, upgrade level and current modules are filled in automatically.
5. **Set the result you want.** Each stat (Performance, Purity, Efficiency) can be "as high as possible", "at least a certain %" or "don't care", and the stats can be ranked by importance. Each machine type is set up once and shared by all saves. Machines never set up use the website's suggested settings.
6. **Compute.** Pressing "Optimize" finds the best layout from the machine's current modules plus the Bag's. Computing runs in the background while the game stays playable. The screen keeps showing the best result found so far; when nothing better turns up for a while, it stops by itself, and a progress bar shows how long until it does.
7. **Place by hand.** The result is shown as numbers on the cells plus a placement list (which number goes in which cell), and the player puts the modules into the machine. The mod never moves any item itself.

## What it looks like when done

The screen design is in the plan's layout design. The palette and button style follow the user's reference screenshot and match the game's own style.

The results are checked item by item against the website, so the same layout gives exactly the same stats in the game and on the website.

## Tradeoffs and out of scope

- **One machine at a time.** Computing several machines together and moving modules between them isn't in this version. The website's method already supports several machines, so adding it later is mostly screen work.
- **Display only, no automatic placement.** Moving items is the part most likely to break with game updates and to go wrong, so this version lets players place modules themselves.
- **Basic settings only.** The website's per-job details (seeds, chips, ageing days, water level and so on) aren't in this version.
- **Testing comes first.** The game's mod rules got stricter with the December 10 update, so the plan's first step checks in the game: which item data can be read, whether background computing can use several cores at once, and whether a custom window can draw the board. If item data can't be read, work stops for a new discussion.
- **The license must be confirmed before publishing.** Part of the computation rules comes from the original author's code; before publishing, the license must allow it, or the author must agree.
- **A similar mod already exists.** The game already has a mod called Module Assembler with similar features. The differences are how "My Bag" is picked, and that the results match the website exactly.
