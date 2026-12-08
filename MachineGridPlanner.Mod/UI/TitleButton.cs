using System;
using UnityEngine;
using UnityEngine.UI;

namespace MachineGridPlanner.Mod.UI
{
    /* A button in the window's title bar, just left of the close button: a copy of the close button (same size, plate and
     * place in the bar) with the mod's own icon and action
     */
    public static class TitleButton
    {
        private const float Gap = 4f;

        public static GameObject Add(CustomUIWindow window, string spriteKey, Action onClick)
        {
            var close = window.frame.closeButton
                ?? throw new InvalidOperationException("The window frame has no close button to sit beside");
            var sprite = CustomUIManager.Instance.GetSprite(spriteKey)
                ?? throw new InvalidOperationException($"No sprite '{spriteKey}': Textures/Items is missing from the mod folder");

            var copy = UnityEngine.Object.Instantiate(close.gameObject, close.transform.parent, false);
            copy.name = "title_" + spriteKey;
            var button = copy.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick());
            // The close button may swap in its own sprites on hover; tint instead, so the icon stays
            button.transition = Selectable.Transition.ColorTint;
            var face = (Image)button.targetGraphic;
            face.sprite = sprite;
            face.color = Color.white;
            // Any glyph drawn as a child of the close button (the cross) goes
            foreach (var image in copy.GetComponentsInChildren<Image>(true))
                if (image != face) image.enabled = false;

            var rect = (RectTransform)copy.transform;
            if (close.transform.parent.GetComponent<LayoutGroup>() != null)
                copy.transform.SetSiblingIndex(close.transform.GetSiblingIndex());
            else
                rect.anchoredPosition = ((RectTransform)close.transform).anchoredPosition - new Vector2(rect.rect.width + Gap, 0f);
            return copy;
        }
    }
}
