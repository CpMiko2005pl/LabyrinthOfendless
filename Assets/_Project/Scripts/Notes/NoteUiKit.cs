using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// The look of the pause and death screens (package C), repeated for the journal so the
    /// screens match: ivory text, gold accents, serif headings and the Beacon inlay.
    /// </summary>
    internal static class NoteUiKit
    {
        public static readonly Color Ivory = new(0.96f, 0.93f, 0.84f);
        public static readonly Color Gold = new(0.91f, 0.76f, 0.49f);
        public static readonly Color Muted = new(0.70f, 0.67f, 0.60f);
        public static readonly Color Ink = new(0.025f, 0.03f, 0.03f);

        public static Font CreateDisplayFont() =>
            Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "DejaVu Serif" }, 80);

        public static Font BodyFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Block(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var image = Rect(parent, name, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(Transform parent, string caption, Vector2 position, Vector2 size, int fontSize,
            TextAnchor alignment, Font font = null, Color? color = null)
        {
            var text = Rect(parent, caption, position, size).gameObject.AddComponent<Text>();
            text.font = font != null ? font : BodyFont;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color ?? Ivory;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = caption;
            return text;
        }

        public static void Stroke(Transform parent, float x, float y, float w, float h, float angle, Color tint)
        {
            var line = Block(parent, "Inlay", new Vector2(x, y), new Vector2(w, h), tint);
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        }

        /// <summary>The Beacon: a tall compass point inside a broken diamond, as on the pause screen.</summary>
        public static RectTransform Beacon(Transform parent, Vector2 position, Color tint)
        {
            var root = Rect(parent, "Beacon", position, new Vector2(48, 64));
            for (int i = -1; i <= 1; i += 2)
            {
                Stroke(root, i * 10, 10, 2, 24, 45 * i, tint);
                Stroke(root, i * 10, -10, 2, 24, -45 * i, tint);
                Stroke(root, 0, i * 18, 2, 26, 0, tint);
                Stroke(root, i * 19, 0, 13, 2, 0, tint);
            }
            Stroke(root, 0, 0, 10, 10, 45, tint);
            return root;
        }

        /// <summary>A thin gold rule with a diamond at its left end.</summary>
        public static void Rule(Transform parent, float x, float y, float width, Color tint)
        {
            var faint = tint;
            faint.a = 0.42f;
            Stroke(parent, x, y, width, 2, 0, faint);
            Stroke(parent, x - width * 0.5f + 6, y, 12, 12, 45, tint);
        }

        /// <summary>A framed button in the style of the pause screen's main action.</summary>
        public static Button FramedButton(Transform parent, string caption, Vector2 position, Vector2 size, Font font,
            UnityEngine.Events.UnityAction action)
        {
            var face = Block(parent, caption, position, size, Color.white);
            face.raycastTarget = true;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = new Color(Gold.r, Gold.g, Gold.b, 0.11f);
            colors.highlightedColor = colors.selectedColor = new Color(Gold.r, Gold.g, Gold.b, 0.33f);
            colors.pressedColor = new Color(Gold.r, Gold.g, Gold.b, 0.5f);
            button.colors = colors;
            float hw = size.x * 0.5f, hh = size.y * 0.5f;
            foreach (int side in new[] { -1, 1 })
            {
                Stroke(face.transform, 0, side * hh, size.x, 2, 0, Gold);
                Stroke(face.transform, side * (hw - 1), 0, 2, size.y, 0, Gold);
                Stroke(face.transform, side * (hw - 35), 0, 10, 10, 45, Gold);
            }
            Label(face.transform, caption, new Vector2(0, 2), size, Mathf.RoundToInt(size.y * 0.42f),
                TextAnchor.MiddleCenter, font);
            button.onClick.AddListener(action);
            return button;
        }

        /// <summary>A text button that turns gold under the pointer, like the main menu's entries.</summary>
        public static Button TextButton(Transform parent, string caption, Vector2 position, Vector2 size, int fontSize,
            TextAnchor alignment, Font font, UnityEngine.Events.UnityAction action)
        {
            var label = Label(parent, caption, position, size, fontSize, alignment, font, Color.white);
            label.raycastTarget = true;
            var button = label.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = Ivory;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.77f, 0.4f);
            colors.pressedColor = Gold;
            colors.disabledColor = new Color(Muted.r, Muted.g, Muted.b, 0.35f);
            button.colors = colors;
            button.onClick.AddListener(action);
            return button;
        }
    }
}
