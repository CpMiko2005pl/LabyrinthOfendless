using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Items
{
    internal sealed class SupplyHint
    {
        private readonly Image _panel;
        private readonly Image _progress;
        private readonly Text _label;

        public SupplyHint(Transform parent)
        {
            var canvas = new GameObject("Supply hints", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            _panel = ImageUnder(canvas.transform, "Backdrop", new Color(.02f, .025f, .03f, .8f));
            _panel.rectTransform.anchoredPosition = new Vector2(0, -152);
            _label = new GameObject("Hint", typeof(Text)).GetComponent<Text>();
            _label.transform.SetParent(_panel.transform, false);
            _label.rectTransform.sizeDelta = new Vector2(600, 54);
            _label.alignment = TextAnchor.MiddleCenter;
            _label.raycastTarget = false;
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.fontSize = 26;
            _label.color = new Color(.98f, .96f, .89f);

            _progress = ImageUnder(_panel.transform, "Hold", new Color(.86f, .72f, .44f));
            _progress.rectTransform.pivot = Vector2.zero;
            _progress.rectTransform.anchorMin = Vector2.zero;
            _progress.rectTransform.anchorMax = Vector2.zero;
            _panel.gameObject.SetActive(false);
        }

        private static Image ImageUnder(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public void Show(string message, float progress = 0)
        {
            if (_label.text != message)
            {
                _label.text = message;
                _panel.gameObject.SetActive(message.Length > 0);
                if (message.Length > 0)
                    _panel.rectTransform.sizeDelta = new Vector2(_label.preferredWidth + 44, 54);
            }
            if (message.Length > 0)
                _progress.rectTransform.sizeDelta = new Vector2(_panel.rectTransform.sizeDelta.x * progress, 4);
        }
    }
}
