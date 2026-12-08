using UnityEngine;

namespace ModuleOptimizer.Mod.UI
{
    // A short message near the top of the screen that closes by itself. Polled by InputWatcher, the mod's own component
    public sealed class Toast
    {
        private const float Seconds = 2.5f;
        private readonly string windowId;
        private float closeAt = -1f;

        public Toast(string modId) => windowId = modId + ".toast";

        public void Show(string text)
        {
            if (CustomUIManager.Instance == null) return;
            CustomUIManager.Window(windowId, null, CustomUIManager.LAYER_OVERLAY)
                .UseMachineryStyle()
                .SetSize(360, 60)
                .SetPosition(new Vector2(0, 360))
                .AddLabel(text)
                .Show();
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
