using System.Collections.Generic;
using System.Linq;
using ModuleOptimizer.Core.Boards;
using ModuleOptimizer.Core.Search;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ModuleOptimizer.Mod.UI
{
    /* The 7x5 board. Cells are plain images (the official panels tint muddy, step 0h); each carries a label of its own, made here
     * because the official kit has no text over an image. A module's label goes on the cell nearest its middle
     */
    public sealed class LayoutGridView
    {
        public const float CellSize = 44f;
        private const float Gap = 2f;
        private readonly Image[] cells = new Image[Board.CellCount];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[Board.CellCount];

        private LayoutGridView() { }

        public static void Build(CustomUIBuilder builder)
        {
            builder.BeginGrid(Board.Width, CellSize, CellSize, Gap);
            for (var c = 0; c < Board.CellCount; c++) builder.AddImage((Sprite)null!, CellSize, CellSize, CellId(c));
            builder.End();
        }

        // After the window is shown: find the cells and give each a label in the window's own font
        public static LayoutGridView Bind(CustomUIWindow window, TMP_FontAsset font)
        {
            var view = new LayoutGridView();
            for (var c = 0; c < Board.CellCount; c++)
            {
                view.cells[c] = window.Get(CellId(c)).image;
                var go = new GameObject("label", typeof(RectTransform));
                go.transform.SetParent(view.cells[c].transform, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var text = go.AddComponent<TextMeshProUGUI>();
                text.font = font;
                text.fontSize = 16;
                text.alignment = TextAlignmentOptions.Center;
                text.color = Palette.CellText;
                text.raycastTarget = false;
                view.labels[c] = text;
            }
            return view;
        }

        public void Show(Board board, IReadOnlyList<Candidate> candidates)
        {
            var cellsOf = new Dictionary<int, List<int>>();
            for (var c = 0; c < Board.CellCount; c++)
            {
                int m = board[c];
                cells[c].color = m == Board.Locked ? Palette.LockedCell : m == Board.Empty ? Palette.EmptyCell : Palette.Of(candidates[m].Module.Color);
                labels[c].text = "";
                if (m < 0) continue;
                if (!cellsOf.TryGetValue(m, out var list)) cellsOf[m] = list = new List<int>();
                list.Add(c);
            }
            foreach (var pair in cellsOf) labels[Middle(pair.Value)].text = candidates[pair.Key].Label;
        }

        private static int Middle(List<int> cells)
        {
            var x = cells.Average(c => c % Board.Width);
            var y = cells.Average(c => c / Board.Width);
            return cells.OrderBy(c => System.Math.Abs(c % Board.Width - x) + System.Math.Abs(c / Board.Width - y)).First();
        }

        private static string CellId(int cell) => "cell" + cell;
    }
}
