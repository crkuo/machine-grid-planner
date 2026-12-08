using MachineGridPlanner.Core.Shapes;
using UnityEngine;
using UnityEngine.UI;

namespace MachineGridPlanner.Mod.UI
{
    // A module's shape as small squares in its colour (square, L, line...), drawn inside an empty image of the module list
    internal static class ShapeIcon
    {
        public const float Size = 36f;
        private const float Square = 7f;
        private const float Step = 8f;

        public static void Draw(Image host, ModuleShape shape, Color color)
        {
            host.color = Color.clear;
            var o = ModuleShapes.Orientations(shape)[0];
            var width = (o.MaxX - o.MinX + 1) * Step - 1;
            var height = (o.MaxY - o.MinY + 1) * Step - 1;
            foreach (var (dx, dy) in o.Cells)
            {
                var go = new GameObject("square", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(host.transform, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(Square, Square);
                rect.anchoredPosition = new Vector2(-width / 2 + (dx - o.MinX) * Step, height / 2 - (dy - o.MinY) * Step);
                var image = go.GetComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
        }
    }
}
