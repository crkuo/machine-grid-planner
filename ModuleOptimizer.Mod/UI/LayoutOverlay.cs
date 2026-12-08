using System.Collections.Generic;
using ModuleOptimizer.Core.Boards;
using ModuleOptimizer.Core.Search;
using UnityEngine;

namespace ModuleOptimizer.Mod.UI
{
    /* A small window with only the board, to keep beside or over the game's machine window while placing modules by hand.
     * Its opacity is adjustable, and clicks go through it (to the machine window underneath), except on its title bar, close
     * button and opacity slider. It stays open when the optimizer window closes
     */
    public sealed class LayoutOverlay
    {
        private const float Width = 420f, Height = 430f;
        private const float MinOpacity = 0.2f;

        private readonly string windowId;
        private CustomUIWindow? window;
        private LayoutGridView? grid;
        // Kept for the session: reopening keeps the player's choice and place
        private float opacity = 0.6f;
        private Vector2 position = new Vector2(-420f, 0f);

        public LayoutOverlay(string modId) => windowId = modId + ".overlay";

        public bool IsOpen => window != null && window.IsAlive;

        public void Toggle(string title, Board board, IReadOnlyList<Candidate> candidates, ICollection<int> locked)
        {
            if (IsOpen) Close();
            else Open(title, board, candidates, locked);
        }

        public void Open(string title, Board board, IReadOnlyList<Candidate> candidates, ICollection<int> locked)
        {
            var b = CustomUIManager.Window(windowId, title, CustomUIManager.LAYER_OVERLAY)
                .UseMachineryStyle()
                .SetSize(Width, Height)
                .SetPosition(position)
                .SetDraggable(true)
                .OnClose(() => window = null);
            b.BeginPanel(-1f, -1f, TextAnchor.MiddleLeft, 0f, 8f, "controls");
            b.BeginRow(8);
            b.AddLabel("透明度");
            b.AddSlider(MinOpacity, 1f, opacity, SetOpacity, false, "opacity");
            b.End();
            b.End();
            LayoutGridView.Build(b, LayoutGridView.OverlayCellSize);
            window = b.Show();
            window.Get("controls").SetImageColor(Color.clear);
            grid = LayoutGridView.Bind(window, window.frame.titleText.font, _ => { }, LayoutGridView.OverlayCellSize);
            MakeSeeThrough(window);
            Show(board, candidates, locked);
        }

        // Follows the optimizer window: the best board so far while searching, or the board it shows
        public void Show(Board board, IReadOnlyList<Candidate> candidates, ICollection<int> locked)
        {
            if (!IsOpen || grid == null) return;
            grid.Show(board, candidates, locked);
        }

        public void Close()
        {
            if (IsOpen) position = window!.Rect.anchoredPosition;
            CustomUIManager.Instance?.CloseWindow(windowId);
            window = null;
            grid = null;
        }

        private void SetOpacity(float value)
        {
            opacity = Mathf.Clamp(value, MinOpacity, 1f);
            if (IsOpen) window!.root.GetComponent<CanvasGroup>().alpha = opacity;
        }

        /* The whole window fades and lets clicks through; the title bar (to move it), the close button and the slider stay solid and
         * clickable, so it can always be moved, closed or made opaque again
         */
        private void MakeSeeThrough(CustomUIWindow shown)
        {
            var group = shown.root.GetComponent<CanvasGroup>();
            if (group == null) group = shown.root.AddComponent<CanvasGroup>();
            group.alpha = opacity;
            group.blocksRaycasts = false;
            foreach (var part in new[] { shown.frame.dragHandle != null ? shown.frame.dragHandle.gameObject : null,
                                         shown.frame.closeButton != null ? shown.frame.closeButton.gameObject : null,
                                         shown.Get("controls").root })
            {
                if (part == null) continue;
                var own = part.GetComponent<CanvasGroup>();
                if (own == null) own = part.AddComponent<CanvasGroup>();
                own.ignoreParentGroups = true;
                own.blocksRaycasts = true;
                own.interactable = true;
                own.alpha = 1f;
            }
        }
    }
}
