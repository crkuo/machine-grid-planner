using UnityEngine;

namespace MachineGridPlanner.Mod.UI
{
    // A short message near the top of the screen that closes by itself. Polled by InputWatcher, the mod's own component
    public sealed class Toast
    {
        private const float Seconds = 2.5f;
        private readonly string windowId;
        private float closeAt = -1f;
        private const float TitleScale = 0.6f;

        public Toast(string modId) => windowId = modId + ".toast";

        public void Show(string text)
        {
            if (CustomUIManager.Instance == null) return;
            // Without a title the frame shows its placeholder "Title"
            var window = CustomUIManager.Window(windowId, "Machine Grid Planner", CustomUIManager.LAYER_OVERLAY)
                .UseMachineryStyle()
                .SetSize(360, 72)
                .SetPosition(new Vector2(0, 360))
                .AddLabel(text)
                .Show();
            // Every window gets the frame's close cross; a message that closes by itself has no use for it
            if (window != null) FontFallback.Apply(window.root);
            var cross = window?.frame?.closeButton;
            if (cross != null) cross.gameObject.SetActive(false);
            // The frame's title is a window heading, too big over a one-line message: a small, dim label instead
            var title = window?.frame?.titleText;
            if (title != null)
            {
                title.enableAutoSizing = false;
                title.fontSize = Mathf.Round(title.fontSize * TitleScale);
                title.color = Palette.Dim;
            }
            closeAt = Time.unscaledTime + Seconds;
        }

        public void Tick()
        {
            if (closeAt < 0 || Time.unscaledTime < closeAt) return;
            closeAt = -1f;
            CustomUIManager.Instance?.CloseWindow(windowId);
        }

        public void Close()
        {
            closeAt = -1f;
            CustomUIManager.Instance?.CloseWindow(windowId);
        }
    }
}
