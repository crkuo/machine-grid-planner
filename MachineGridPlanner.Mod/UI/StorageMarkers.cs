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
                if (!badges.TryGetValue(uid, out var badge) || badge == null || badge.transform.parent != parent)
                {
                    Remove(uid);
                    badges[uid] = badge = MakeBadge(parent, label);
                }
                Place(badge, element);
            }
        }

        private void Remove(long uid)
        {
            if (!badges.TryGetValue(uid, out var badge)) return;
            if (badge != null) UnityEngine.Object.Destroy(badge);
            badges.Remove(uid);
        }

        // One cell, on the first cell the module covers in reading order (the game has already turned the shape)
        private static void Place(GameObject badge, GameItemElement element)
        {
            var grid = UISettings.current.gridSize;
            var shape = element.modifiedShape;
            var (x, y) = FirstCell(shape);
            var rect = (RectTransform)badge.transform;
            rect.anchoredPosition = new Vector2(x * grid, -y * grid);
            rect.sizeDelta = new Vector2(grid, grid);
            badge.transform.SetAsLastSibling();
        }

        private static (int X, int Y) FirstCell(GridShape shape)
        {
            for (var y = 0; y < shape.height; y++)
                for (var x = 0; x < shape.width; x++)
                    if (shape.GetLocal(x, y) != 0) return (x, y);
            return (0, 0);
        }

        private GameObject MakeBadge(RectTransform parent, string label)
        {
            var badge = new GameObject("machine_grid_planner_badge", typeof(RectTransform));
            badge.transform.SetParent(parent, false);
            var rect = (RectTransform)badge.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            var background = badge.AddComponent<Image>();
            background.color = new Color(Palette.Mint.r, Palette.Mint.g, Palette.Mint.b, 0.92f);
            background.raycastTarget = false;
            var outline = badge.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(1, -1);

            var textObject = new GameObject("label", typeof(RectTransform));
            textObject.transform.SetParent(badge.transform, false);
            var textRect = (RectTransform)textObject.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(1, 1);
            textRect.offsetMax = new Vector2(-1, -1);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = label;
            text.color = Ink;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;
            text.fontSizeMin = 6;
            text.fontSizeMax = 18;
            text.raycastTarget = false;
            return badge;
        }
    }
}
