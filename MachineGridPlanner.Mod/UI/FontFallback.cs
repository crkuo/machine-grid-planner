using TMPro;
using UnityEngine;

namespace MachineGridPlanner.Mod.UI
{
    /* Item names are written into an item when it is made, in the language of that moment, and the save keeps them: a save
     * played in Chinese has Chinese names after switching the game to English, and the English font draws nothing for them.
     * Texts with characters their font lacks switch to the game's Chinese font, which also covers the Latin letters
     */
    public static class FontFallback
    {
        public static void Apply(GameObject root)
        {
            var cjk = FontLoader.Instance != null ? FontLoader.Instance.simplifiedChineseFont : null;
            if (cjk == null) return;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.font == cjk || string.IsNullOrEmpty(text.text) || !Lacks(text.font, text.text)) continue;
                text.font = cjk;
            }
        }

        private static bool Lacks(TMP_FontAsset font, string text)
        {
            if (font == null) return true;
            foreach (var c in text)
                if (c >= 0x2E80 && !font.HasCharacter(c, true)) return true;
            return false;
        }
    }
}
