using System.Collections.Generic;
using System.Linq;
using MachineGridPlanner.Core.Boards;
using MachineGridPlanner.Core.Search;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MachineGridPlanner.Mod.UI
{
    /* The 7x5 board. Cells are plain images (the official panels tint muddy, step 0h); each carries a label of its own, made here
     * because the official kit has no text over an image, and four edges that outline a module where its neighbour is something else,
     * so two modules of one colour side by side still read as two. A module's label goes on the cell nearest its middle
     */
    public sealed class LayoutGridView
    {
        public const float CellSize = 68f;
        // The layout-only window's smaller board
        public const float OverlayCellSize = 52f;
        private const float Gap = 2f;
        private readonly Image[] cells = new Image[Board.CellCount];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[Board.CellCount];
        private const float EdgeWidth = 4f;
        // Up, right, down, left: the cell step and where the edge sits
        private static readonly (int Dx, int Dy, Vector2 Min, Vector2 Max)[] Sides =
        {
            (0, -1, new Vector2(0, 1), new Vector2(1, 1)), (1, 0, new Vector2(1, 0), new Vector2(1, 1)),
            (0, 1, new Vector2(0, 0), new Vector2(1, 0)), (-1, 0, new Vector2(0, 0), new Vector2(0, 1)),
        };
        private readonly GameObject[,] edges = new GameObject[Board.CellCount, 4];
        // What the board shows now, so a click can be told which module it hit
        private Board? shown;

        private LayoutGridView() { }

        public static void Build(CustomUIBuilder builder, float cellSize = CellSize)
        {
            builder.BeginGrid(Board.Width, cellSize, cellSize, Gap);
            for (var c = 0; c < Board.CellCount; c++) builder.AddImage((Sprite)null!, cellSize, cellSize, CellId(c));
            builder.End();
        }

        /* After the window is shown: find the cells and give each a label in the window's own font. `onModuleClicked` gets the index
         * (into the candidates) of the module whose cell was clicked
         */
        public static LayoutGridView Bind(CustomUIWindow window, TMP_FontAsset font, System.Action<int> onModuleClicked, float cellSize = CellSize)
        {
            var view = new LayoutGridView();
            for (var c = 0; c < Board.CellCount; c++)
            {
                view.cells[c] = window.Get(CellId(c)).image;
                var cell = c;
                // The game's plain images ignore the mouse (they are decoration); these cells are clicked
                view.cells[c].raycastTarget = true;
                var button = view.cells[c].gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() =>
                {
                    var module = view.shown != null ? view.shown[cell] : Board.Empty;
                    if (module >= 0) onModuleClicked(module);
                });
                var go = new GameObject("label", typeof(RectTransform));
                go.transform.SetParent(view.cells[c].transform, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                var text = go.AddComponent<TextMeshProUGUI>();
                text.font = font;
                text.fontSize = Mathf.Round(cellSize * 0.32f);
                text.alignment = TextAlignmentOptions.Center;
                text.color = Palette.CellText;
                text.raycastTarget = false;
                view.labels[c] = text;
                for (var side = 0; side < 4; side++) view.edges[c, side] = Edge(view.cells[c].transform, Sides[side].Min, Sides[side].Max);
            }
            return view;
        }

        // `locked`: candidate indexes the player locked, outlined in mint all round
        public void Show(Board board, IReadOnlyList<Candidate> candidates, ICollection<int> locked)
        {
            shown = board.Clone();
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
            for (var c = 0; c < Board.CellCount; c++)
                for (var side = 0; side < 4; side++)
                {
                    edges[c, side].SetActive(board[c] >= 0 && Neighbour(board, c, side) != board[c]);
                    edges[c, side].GetComponent<Image>().color = board[c] >= 0 && locked.Contains(board[c]) ? Palette.Mint : Palette.CellText;
                }
        }

        private static int Neighbour(Board board, int cell, int side)
        {
            var x = cell % Board.Width + Sides[side].Dx;
            var y = cell / Board.Width + Sides[side].Dy;
            return x < 0 || x >= Board.Width || y < 0 || y >= Board.Height ? Board.Empty : board[y * Board.Width + x];
        }

        private static GameObject Edge(Transform cell, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject("edge", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(cell, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            // Along the side it stretches; across it is EdgeWidth thick, inside the cell
            var horizontal = anchorMin.y == anchorMax.y;
            rect.sizeDelta = horizontal ? new Vector2(0, EdgeWidth) : new Vector2(EdgeWidth, 0);
            rect.anchoredPosition = horizontal ? new Vector2(0, anchorMin.y == 1 ? -EdgeWidth / 2 : EdgeWidth / 2)
                : new Vector2(anchorMin.x == 1 ? -EdgeWidth / 2 : EdgeWidth / 2, 0);
            var image = go.GetComponent<Image>();
            image.color = Palette.CellText;
            image.raycastTarget = false;
            go.SetActive(false);
            return go;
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
