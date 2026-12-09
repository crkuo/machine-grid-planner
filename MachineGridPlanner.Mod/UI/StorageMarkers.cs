using System;
using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Mod.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachineGridPlanner.Mod.UI
{
    /* The board number (#3, M2) drawn on each module the optimized layout takes from outside this machine, inside the game's own
     * inventory windows, so the player can find it while placing by hand. The badge sits on the module's first cell, moves with it, and
     * goes once the module is in a module bay other than the one it started in. Only open windows draw their items, so only those show it
     */
    public sealed class StorageMarkers
    {
        private const float RefreshEvery = 0.4f;
        private static readonly Color Ink = Palette.CellText;

        private readonly Func<Dictionary<long, GameItem>> ownedById;
        private readonly Dictionary<long, GameObject> badges = new Dictionary<long, GameObject>();
        // The shape and cell size each badge was drawn for: turning the module or resizing the UI redraws it
        private readonly Dictionary<long, string> drawnFor = new Dictionary<long, string>();
        // Where each marked module was when the marks were set: being put into a different module bay is what makes it placed
        private readonly Dictionary<long, GameInventory?> startedIn = new Dictionary<long, GameInventory?>();
        private IReadOnlyDictionary<long, string> labels = new Dictionary<long, string>();
        private TMP_FontAsset? font;
        private float nextRefresh;

        public StorageMarkers(Func<Dictionary<long, GameItem>> ownedById) => this.ownedById = ownedById;

        public int Count => badges.Count;

        // Marks these modules (uid → label), replacing the marks shown before
        public void Show(IReadOnlyDictionary<long, string> labelsByUid, TMP_FontAsset? labelFont)
        {
            Clear();
            labels = labelsByUid;
            font = labelFont;
            nextRefresh = 0;
        }

        public void Clear()
        {
            foreach (var badge in badges.Values) if (badge != null) UnityEngine.Object.Destroy(badge);
            badges.Clear();
            drawnFor.Clear();
            startedIn.Clear();
            labels = new Dictionary<long, string>();
        }

        // Called every frame; follows the modules a few times a second
        public void Tick()
        {
            if (labels.Count == 0 || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + RefreshEvery;
            var owned = ownedById();
            foreach (var (uid, label) in labels)
            {
                if (!owned.TryGetValue(uid, out var item) || !(item is GameItemElement element) || element.middle == null)
                {
                    Remove(uid);
                    continue;
                }
                if (!startedIn.ContainsKey(uid)) startedIn[uid] = item.parentInventory;
                if (item.parentInventory != null && item.parentInventory != startedIn[uid] && GameInventoryReader.IsInMachine(item))
                {
                    Remove(uid);
                    continue;
                }
                var parent = element.middle.rectTransform;
                var shape = element.modifiedShape;
                var key = $"{shape.globalWidth}x{shape.globalHeight}/{shape.orientation}/{shape.flipped}/{UISettings.current.gridSize}";
                if (!badges.TryGetValue(uid, out var badge) || badge == null || badge.transform.parent != parent || drawnFor[uid] != key)
                {
                    Remove(uid);
                    badges[uid] = badge = MakeBadge(parent, label, shape, UISettings.current.gridSize);
                    drawnFor[uid] = key;
                }
                badge.transform.SetAsLastSibling();
            }
        }

        private void Remove(long uid)
        {
            if (!badges.TryGetValue(uid, out var badge)) return;
            if (badge != null) UnityEngine.Object.Destroy(badge);
            badges.Remove(uid);
            drawnFor.Remove(uid);
        }

        /* The cells the module covers as it lies in the window, turned and flipped, counted from the top-left of its footprint.
         * width, height and GetLocal describe the shape before turning; Get reads the turned shape in grid coordinates
         */
        private static List<(int X, int Y)> CoveredCells(GridShape shape)
        {
            var cells = new List<(int X, int Y)>();
            for (var y = 0; y < shape.globalHeight; y++)
                for (var x = 0; x < shape.globalWidth; x++)
                    if (shape.Get(shape.minX + x, shape.minY + y) != 0) cells.Add((x, y));
            return cells;
        }

        /* A light see-through tint on every cell the module covers, so its whole shape stands out and the module stays visible, and a
         * small number tag in the corner of its first cell. Laid out from the item's top-left corner, where the game puts `middle`
         */
        private GameObject MakeBadge(RectTransform parent, string label, GridShape shape, int grid)
        {
            var badge = NewChild(parent, "machine_grid_planner_badge", 0, 0, shape.globalWidth * grid, shape.globalHeight * grid);
            var tint = new Color(Palette.Mint.r, Palette.Mint.g, Palette.Mint.b, 0.35f);
            var cells = CoveredCells(shape);
            foreach (var (x, y) in cells)
                AddImage(NewChild(badge.transform, "cell", x * grid, y * grid, grid, grid), tint);

            // The tag hugs its text: Unity's layout sizes it around the label (measuring by hand reads 0 before the text is laid out)
            var (fx, fy) = cells.Count > 0 ? cells[0] : (0, 0);
            var fontSize = Mathf.Max(6f, grid * 0.42f);
            var tag = NewChild(badge.transform, "tag", fx * grid, fy * grid, 0, 0);
            AddImage(tag, new Color(Palette.Mint.r, Palette.Mint.g, Palette.Mint.b, 0.95f));
            var outline = tag.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(1, -1);
            var row = tag.AddComponent<HorizontalLayoutGroup>();
            var side = Mathf.RoundToInt(fontSize * 0.2f);
            row.padding = new RectOffset(side, side, 0, 0);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            var fitter = tag.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var textObject = NewChild(tag.transform, "label", 0, 0, 0, 0);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = label;
            text.color = Ink;
            text.fontStyle = FontStyles.Bold;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.margin = Vector4.zero;
            text.raycastTarget = false;
            // The line's own height is the font's ascent plus descent; a little less keeps the tag tight above and below
            var element = textObject.AddComponent<LayoutElement>();
            element.preferredHeight = fontSize * 1.05f;
            return badge;
        }

        // A rect anchored at its parent's top-left corner, `x` right and `y` down from it
        private static GameObject NewChild(Transform parent, string name, float x, float y, float width, float height)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            var rect = (RectTransform)child.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return child;
        }

        private static void AddImage(GameObject target, Color color)
        {
            var image = target.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }
    }
}
