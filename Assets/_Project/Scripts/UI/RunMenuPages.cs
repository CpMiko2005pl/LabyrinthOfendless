using System;
using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    // The pages reached from the settings screen: display settings and the controls list, plus the
    // hint switch. They are built in the same style as the settings sliders and share their panel.
    public sealed partial class RunMenu
    {
        private Action _back;
        private DisplayChoices _display_;
        private System.Collections.Generic.List<Vector2Int> _sizes;

        // Adds the hint switch and the links to the display and controls pages under the sliders.
        private void AddSettingsExtras(Action reopenSettings)
        {
            bool on = PlayerPrefsStore.Instance.GetInt(HintScheduler.EnabledKey, 1) != 0;
            Label(_panel, "Podpowiedzi", HintRowY, 34, TextAnchor.MiddleLeft, _display);
            var state = Label(_panel, "", HintRowY, 34, TextAnchor.MiddleRight, _display);
            state.color = _accent;
            state.text = on ? "Włączone" : "Wyłączone";
            MakeButton(state, _ =>
            {
                on = !on;
                PlayerPrefsStore.Instance.SetInt(HintScheduler.EnabledKey, on ? 1 : 0);
                PlayerPrefsStore.Instance.Save();
                state.text = on ? "Włączone" : "Wyłączone";
            }, 300);
            // The switch covers the right half of the row, clear of the "Podpowiedzi" name.
            state.rectTransform.anchoredPosition = new Vector2(130, HintRowY);

            var again = Label(_panel, "Pokaż podpowiedzi ponownie", HintAgainY, 28, TextAnchor.MiddleLeft, _display);
            MakeButton(again, _ =>
            {
                HintScheduler.ClearSeen(PlayerPrefsStore.Instance, HintCatalog.All);
                FirstTimeHints.ActiveScheduler?.ResetSeen();
                again.text = "Podpowiedzi pokażą się od nowa";
                again.color = _accent;
            }, 560);

            PairLink("Obraz", PageLinkRowY, true, _ => ShowDisplayPage(reopenSettings));
            PairLink("Sterowanie", PageLinkRowY, false, _ => ShowControlsPage(reopenSettings));
        }

        // One of two links sharing a row: the left one is wider (it may carry a counter), and a
        // 20-unit gap keeps their click areas apart.
        private Text PairLink(string caption, int y, bool left, Action<Text> click)
        {
            var link = Link(caption, y, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, 36);
            MakeButton(link, click, left ? 300 : 240);
            link.rectTransform.anchoredPosition = new Vector2(left ? -130 : 160, y);
            return link;
        }

        private void MenuLink(string caption, int y, Action<Text> click)
        {
            MakeButton(Link(caption, y, TextAnchor.MiddleCenter, 36), click, 560);
        }

        private Text Link(string caption, int y, TextAnchor alignment, int size = 38)
        {
            var link = Label(_panel, caption, y, size, alignment);
            link.font = _display;
            return link;
        }

        // Makes a label clickable, in the colours of the pause screen's links.
        private void MakeButton(Text label, Action<Text> click, float width)
        {
            label.rectTransform.sizeDelta = new Vector2(width, ClickHeight);
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = true;
            label.color = label.color == Ivory || label.color == Color.white ? Color.white : label.color;
            var button = label.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = Ivory;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.77f, 0.4f);
            colors.pressedColor = Gold;
            button.colors = colors;
            button.onClick.AddListener(() => click(label));
            BindButtonAudio(button);
        }

        /// <summary>Opens the display page straight away (for screenshots and tooling); Esc closes it.</summary>
        public void OpenDisplayPageDirect() => ShowDisplayPage(Resume);

        /// <summary>Opens the controls page straight away (for screenshots and tooling); Esc closes it.</summary>
        public void OpenControlsPageDirect() => ShowControlsPage(Resume);

        private void ShowDisplayPage(Action reopenSettings)
        {
            Close();
            Open("Obraz", false);
            _back = reopenSettings;
            ISettingsStore store = PlayerPrefsStore.Instance;
            _sizes = DisplaySettings.AvailableSizes();
            _display_ = DisplaySettings.Load(store, DisplaySettings.Current());
            Vector2Int shown = DisplaySettings.ResolveResolution(_display_.Resolution, _sizes);
            if (_sizes.Count > 0) _display_.Resolution = shown;
            int sizeIndex = Mathf.Max(0, _sizes.IndexOf(_display_.Resolution));
            if (_sizes.Count == 0) _sizes.Add(_display_.Resolution);

            Choice("Rozdzielczość", 150, _sizes.Count, sizeIndex, i => $"{_sizes[i].x} × {_sizes[i].y}", i =>
            {
                _display_.Resolution = _sizes[i];
                ApplyDisplay();
            });
            string[] modes = { "Bezramkowy", "Pełny ekran", "Okno" };
            Choice("Tryb okna", 76, modes.Length, (int)_display_.WindowMode, i => modes[i], i =>
            {
                _display_.WindowMode = (WindowModeChoice)i;
                ApplyDisplay();
            });
            Choice("VSync", 2, 2, _display_.VSync ? 1 : 0, i => i == 1 ? "Włączony" : "Wyłączony", i =>
            {
                _display_.VSync = i == 1;
                ApplyDisplay();
            });
            int[] caps = DisplaySettings.FpsCaps;
            int capIndex = Array.IndexOf(caps, _display_.FpsCap);
            Choice("Limit klatek", -72, caps.Length, Mathf.Max(0, capIndex), i => caps[i] == 0 ? "Bez limitu" : caps[i].ToString(), i =>
            {
                _display_.FpsCap = caps[i];
                ApplyDisplay();
            });
            Setting("Skala obrazu", -148, DisplaySettings.MinRenderScale, DisplaySettings.MaxRenderScale,
                _display_.RenderScalePercent, "%", value =>
                {
                    _display_.RenderScalePercent = value;
                    ApplyDisplay();
                });
            ActionButton("Wróć", new UnityEngine.Events.UnityAction(reopenSettings));
        }

        private void ApplyDisplay()
        {
            DisplaySettings.Apply(_display_);
            DisplaySettings.Save(PlayerPrefsStore.Instance, _display_);
        }

        // A row with a name and a value that steps through the options with ‹ and ›.
        private void Choice(string name, int y, int count, int index, Func<int, string> text, Action<int> set)
        {
            Label(_panel, name, y, 32, TextAnchor.MiddleLeft, _display);
            var value = Label(_panel, text(index), y, 28, TextAnchor.MiddleCenter, _display);
            value.rectTransform.sizeDelta = new Vector2(220, 60);
            value.rectTransform.anchoredPosition = new Vector2(150, y);
            value.color = _accent;
            for (int side = -1; side <= 1; side += 2)
            {
                int direction = side;
                var arrow = Label(_panel, direction < 0 ? "‹" : "›", y + 3, 44, TextAnchor.MiddleCenter, _display);
                arrow.rectTransform.sizeDelta = new Vector2(52, 60);
                arrow.rectTransform.anchoredPosition = new Vector2(150 + direction * 142, y + 3);
                MakeButton(arrow, _ =>
                {
                    index = (index + direction + count) % count;
                    value.text = text(index);
                    set(index);
                }, 52);
            }
        }

        // The controls page: the same serif face and gold values as the rest of the menu, in two
        // columns that start at the heading's left edge, each row with a faint rule like the
        // death screen's results.
        private const int ControlsTopY = 164;
        private const int ControlsStep = 50;
        private const int ControlsColumnWidth = 700;
        private const int ControlsColumnGap = 60;
        private const int ControlsRuleDrop = 32;

        private void ShowControlsPage(Action reopenSettings)
        {
            Close();
            Open("Sterowanie", false);
            _back = reopenSettings;
            // The right column runs over the illustration; dim it so the keys stay readable.
            _curtain.GetComponent<RawImage>().color = new Color(0.34f, 0.34f, 0.34f);
            var all = ControlsTable.All;
            int perColumn = (all.Count + 1) / 2;
            var ruleColor = _accent;
            ruleColor.a = 0.22f;
            for (int i = 0; i < all.Count; i++)
            {
                int column = i / perColumn;
                float x = -280 + column * (ControlsColumnWidth + ControlsColumnGap) + ControlsColumnWidth * 0.5f;
                int y = ControlsTopY - i % perColumn * ControlsStep;
                var action = Link(all[i].Action, y, TextAnchor.MiddleLeft, 30);
                action.color = Ivory;
                var keys = Link(all[i].Keys, y, TextAnchor.MiddleRight, 28);
                keys.color = _accent;
                foreach (var text in new[] { action, keys })
                {
                    text.rectTransform.sizeDelta = new Vector2(ControlsColumnWidth, ControlsStep - 4);
                    text.rectTransform.anchoredPosition = new Vector2(x, y);
                }
                // A line of text sits low in its box (glyphs reach about 23 below the row's centre and
                // 9 above it), so the rule goes halfway between this row's glyphs and the next.
                BeaconMark.Stroke(_panel, x, y - ControlsRuleDrop, ControlsColumnWidth, 2, 0, ruleColor);
            }

            ActionButton("Wróć", new UnityEngine.Events.UnityAction(reopenSettings), PauseButtonY);
        }
    }
}
