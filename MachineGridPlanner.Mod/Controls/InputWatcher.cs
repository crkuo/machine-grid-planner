using System;
using UnityEngine;

namespace MachineGridPlanner.Mod.Controls
{
    /* The mod's own component (destroyed with the mod). Each frame: the wheel click while nothing is held (the game uses it only to flip a
     * held item; read through its binding so a remap follows) and the spare key, both quiet while the player is choosing a key
     */
    public sealed class InputWatcher : MonoBehaviour
    {
        internal Func<KeyCode> SpareKey = () => KeyCode.M;
        internal Action? OnPressed;
        internal Action? OnFrame;

        private void Update()
        {
            OnFrame?.Invoke();
            if (KeyBindHelper.SuppressHotkeys) return;
            var wheel = KeyBindHelper.GetKeyDown(KeyBindHelper.FLIP_ITEM_ALT) && !HoldingItem();
            var spare = Input.GetKeyDown(SpareKey());
            if (wheel || spare) OnPressed?.Invoke();
        }

        private static bool HoldingItem() => ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem;
    }
}
