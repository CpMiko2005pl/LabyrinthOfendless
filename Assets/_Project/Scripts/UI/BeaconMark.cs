using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    // A tall compass point inside a broken diamond, drawn at canvas resolution.
    internal static class BeaconMark
    {
        public static RectTransform Create(Transform parent, Color tint)
        {
            var root = new GameObject("Beacon", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.sizeDelta = new Vector2(48, 64);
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

        public static void Stroke(Transform parent, float x, float y, float w, float h, float angle, Color tint)
        {
            var line = new GameObject("Inlay", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            line.raycastTarget = false;
            line.color = tint;
            var rect = line.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            rect.localRotation = Quaternion.Euler(0, 0, angle);
        }
    }
}
