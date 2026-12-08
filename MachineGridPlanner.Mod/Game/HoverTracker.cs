using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MachineGridPlanner.Mod.Game
{
    /* What is under the mouse, asked at the moment a key goes down. An item comes from the game's own lookup (RenderHandler.RaycastElement,
     * as its quick-move does). Over an empty cell or the title bar of a machine's window there is no item, so the machine comes from the
     * window the hit belongs to (docs/game-api.md, Step 0 round 4)
     */
    public static class HoverTracker
    {
        public static GameItem? ItemUnderMouse() => RenderHandler.RaycastElement<GameItem>(Input.mousePosition);

        public static GameItem? WindowOwnerUnderMouse(System.Func<GameItem, bool> isMachine)
        {
            var events = EventSystem.current;
            if (events == null) return null;
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = Input.mousePosition }, hits);
            foreach (var hit in hits)
            {
                var node = hit.gameObject.GetComponent<TreeNodeRender>();
                var owners = node?.FindParentWindow()?.parentItems;
                var machine = owners?.FirstOrDefault(isMachine);
                if (machine != null) return machine;
                // The topmost game element decides; what lies under it is hidden from the player
                if (node != null) return null;
            }
            return null;
        }
    }
}
