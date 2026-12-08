using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MachineGridPlanner.Mod.Game
{
    /* The items the player has boxed with the game's multi-select (drag over an inventory). The game keeps them in a private field of
     * ItemMultiSelectHandler; reflection on a game type with a literal name is free under the modding rules (no capability)
     */
    public static class GameSelection
    {
        private static readonly FieldInfo? SelectedItems =
            typeof(ItemMultiSelectHandler).GetField("selectedItems", BindingFlags.NonPublic | BindingFlags.Instance);

        // None when nothing is selected; throws when the game no longer has the field, so a game update cannot fail silently
        public static IReadOnlyList<GameItem> Items()
        {
            var handler = ItemMultiSelectHandler.current;
            // While the group is being dragged the wheel flips it, as for one held item
            if (handler == null || !handler.HasSelection || handler.IsGroupDragging) return new GameItem[0];
            if (SelectedItems == null) throw new MissingFieldException("ItemMultiSelectHandler.selectedItems is gone: the game changed its multi-select");
            var items = (IEnumerable<GameItemElement>?)SelectedItems.GetValue(handler);
            return items == null ? new GameItem[0] : items.Cast<GameItem>().ToList();
        }
    }
}
