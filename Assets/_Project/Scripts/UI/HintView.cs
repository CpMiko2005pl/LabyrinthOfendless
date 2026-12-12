using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// The line at the bottom of the screen: the look of the pick-up prompt (dark plate, ivory text)
    /// with the gold hairlines of the pause screen. Fades in and out; builds no garbage per frame.
    /// </summary>
    internal sealed class HintView
    {
        private const float FadeIn = 0.4f;
        private const float FadeOut = 0.7f;
        private static readonly Color Gold = new Color(0.91f, 0.76f, 0.49f);

        private readonly CanvasGroup _group;
        private readonly RectTransform _plate;
        private readonly RectTransform _top;
        private readonly RectTransform _bottom;
        private readonly Text _label;
        private float _age = -1f;
        private float _duration;

        public HintView(Transform parent)
        {
            var canvas = new GameObject("First-time hints", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)).GetComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 21;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            _group = canvas.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            plate.raycastTarget = false;
            plate.color = new Color(.02f, .025f, .03f, .8f);
            _plate = plate.rectTransform;
            _plate.SetParent(canvas.transform, false);
            _plate.anchorMin = _plate.anchorMax = new Vector2(0.5f, 0f);
            _plate.pivot = new Vector2(0.5f, 0f);
            _plate.anchoredPosition = new Vector2(0, 74);
            _plate.sizeDelta = new Vector2(600, 54);

            _top = Line(_plate, 1f);
            _bottom = Line(_plate, 0f);

            _label = new GameObject("Hint", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _label.rectTransform.SetParent(_plate, false);
            _label.rectTransform.anchorMin = Vector2.zero;
            _label.rectTransform.anchorMax = Vector2.one;
            _label.rectTransform.sizeDelta = Vector2.zero;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.raycastTarget = false;
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.fontSize = 26;
            _label.color = new Color(.98f, .96f, .89f);
            _plate.gameObject.SetActive(false);
        }

        public bool IsVisible => _age >= 0f;

        public string Text => _label.text;

        public void Show(string text, float seconds)
        {
            _label.text = text;
            float width = _label.preferredWidth + 64f;
            _plate.sizeDelta = new Vector2(width, 54);
            _top.sizeDelta = _bottom.sizeDelta = new Vector2(width, 2);
            _duration = seconds;
            _age = 0f;
            _plate.gameObject.SetActive(true);
            _group.alpha = 0f;
        }

        public void Hide()
        {
            _age = -1f;
            _group.alpha = 0f;
            _plate.gameObject.SetActive(false);
        }

        public void Tick(float deltaTime)
        {
            if (_age < 0f)
            {
                return;
            }

            _age += deltaTime;
            if (_age >= _duration)
            {
                Hide();
                return;
            }

            float alpha = Mathf.Min(_age / FadeIn, (_duration - _age) / FadeOut);
            _group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(alpha));
        }

        private static RectTransform Line(RectTransform parent, float edge)
        {
            var line = new GameObject("Hairline", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            line.raycastTarget = false;
            line.color = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            RectTransform rect = line.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }
    }
}
