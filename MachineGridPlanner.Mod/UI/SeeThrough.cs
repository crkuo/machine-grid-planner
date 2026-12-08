using UnityEngine;

namespace MachineGridPlanner.Mod.UI
{
    /* Fades a window and lets clicks through it to what is underneath (the game's machine window), except on the parts given: those
     * stay solid and clickable, so the window can always be moved, closed or made opaque again
     */
    public static class SeeThrough
    {
        public static void Apply(CustomUIWindow window, float opacity, params GameObject?[] solidParts)
        {
            var group = Group(window.root);
            group.alpha = opacity;
            group.blocksRaycasts = false;
            foreach (var part in solidParts)
            {
                if (part == null) continue;
                var own = Group(part);
                own.ignoreParentGroups = true;
                own.blocksRaycasts = true;
                own.interactable = true;
                own.alpha = 1f;
            }
        }

        public static void SetOpacity(CustomUIWindow window, float opacity) => Group(window.root).alpha = opacity;

        private static CanvasGroup Group(GameObject target)
        {
            var group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.AddComponent<CanvasGroup>();
            return group;
        }
    }
}
