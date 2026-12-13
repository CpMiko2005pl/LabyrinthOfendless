using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>A friend's name above their head, readable only from a few steps away and never through a wall.</summary>
    internal sealed class NameTag : MonoBehaviour
    {
        private const float Height = 2.05f;
        private const float FullAt = 4f;
        private const float GoneAt = 7f;
        private const float MetresPerUnit = 0.0022f;

        private Text _text;
        private Color _color;

        public static NameTag Create(Transform body, string name)
        {
            var node = new GameObject("Name", typeof(RectTransform), typeof(Canvas));
            node.transform.SetParent(body, false);
            node.transform.localPosition = new Vector3(0f, Height, 0f);
            node.transform.localScale = Vector3.one * MetresPerUnit;
            node.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)node.transform).sizeDelta = new Vector2(600f, 90f);
            var tag = node.AddComponent<NameTag>();
            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(node.transform, false);
            label.rectTransform.sizeDelta = new Vector2(600f, 90f);
            label.font = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "DejaVu Serif" }, 60);
            label.fontSize = 60;
            label.alignment = TextAnchor.MiddleCenter;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = name;
            tag._text = label;
            tag._color = new Color(0.94f, 0.91f, 0.84f);
            label.color = Color.clear;
            return tag;
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null) return;
            Vector3 eye = view.transform.position;
            float distance = Vector3.Distance(eye, transform.position);
            float strength = Mathf.InverseLerp(GoneAt, FullAt, distance);
            if (strength > 0f && Physics.Linecast(eye, transform.position, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) strength = 0f;
            _color.a = Mathf.MoveTowards(_color.a, strength * 0.85f, Time.unscaledDeltaTime * 4f);
            if (_text.color != _color) _text.color = _color;
            if (_color.a > 0f) transform.rotation = Quaternion.LookRotation(transform.position - eye, Vector3.up);
        }
    }
}
