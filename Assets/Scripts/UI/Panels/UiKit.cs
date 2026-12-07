using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>运行时拼 UI 的小工具：统一用项目现有的 panel_warm / btn_warm 素材，避免额外美术。</summary>
    internal static class UiKit
    {
        private static TMP_FontAsset cachedFont;

        public static Sprite Panel => Resources.Load<Sprite>("UI/panel_warm");
        public static Sprite Button => Resources.Load<Sprite>("UI/btn_warm");

        /// <summary>借场景里已有文字的字体，保证中文字形可用。</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (cachedFont != null) return cachedFont;
                foreach (var text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
                {
                    if (text.font != null) { cachedFont = text.font; return cachedFont; }
                }
                cachedFont = TMP_Settings.defaultFontAsset;
                return cachedFont;
            }
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static Image PanelImage(Transform parent, string name, Vector2 size, Color color, Sprite sprite = null)
        {
            var rt = Node(name, parent);
            rt.sizeDelta = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : Panel;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = color;
            return img;
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string content, float size, Color color,
                                           TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Node(name, parent);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = Font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        public static Button Plate(Transform parent, string name, string label, Vector2 size, Color textColor, float font = 26f)
        {
            var rt = Node(name, parent);
            rt.sizeDelta = size;

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Button;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = Color.white;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            var text = Text(rt, "文字", label, font, textColor);
            var trt = (RectTransform)text.transform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(12f, 4f);
            trt.offsetMax = new Vector2(-12f, -4f);

            return btn;
        }

        public static void SetupWindow(RectTransform rt, Vector2 size, Vector2 position)
        {
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
        }
    }
}
