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
            var state = Label(_panel, "", -104, 34, TextAnchor.MiddleRight);
            Label(_panel, "Podpowiedzi", -104, 34, TextAnchor.MiddleLeft);
            state.color = _accent;
            state.text = on ? "Włączone" : "Wyłączone";
            MakeButton(state, _ =>
            {
                on = !on;
                PlayerPrefsStore.Instance.SetInt(HintScheduler.EnabledKey, on ? 1 : 0);
                PlayerPrefsStore.Instance.Save();
                state.text = on ? "Włączone" : "Wyłączone";
            }, 340);

            var again = Label(_panel, "Pokaż podpowiedzi ponownie", -150, 28, TextAnchor.MiddleLeft);
            MakeButton(again, _ =>
            {
                HintScheduler.ClearSeen(PlayerPrefsStore.Instance, HintCatalog.All);
                FirstTimeHints.ActiveScheduler?.ResetSeen();
                again.text = "Podpowiedzi pokażą się od nowa";
                again.color = _accent;
            }, 560);

            var display = Link("Obraz", -204, TextAnchor.MiddleLeft);
            display.rectTransform.sizeDelta = new Vector2(280, 48);
            display.rectTransform.anchoredPosition += Vector2.left * 140;
            MakeButton(display, _ => ShowDisplayPage(reopenSettings), 280);
            var controls = Link("Sterowanie", -204, TextAnchor.MiddleRight);
            controls.rectTransform.sizeDelta = new Vector2(280, 48);
            controls.rectTransform.anchoredPosition += Vector2.right * 140;
            MakeButton(controls, _ => ShowControlsPage(reopenSettings), 280);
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
            // A label's box is 80 high by default; rows on these pages are 46 to 74 apart, so a
            // full-height box would take clicks meant for the row above or below it.
            Vector2 box = label.rectTransform.sizeDelta;
            label.rectTransform.sizeDelta = new Vector2(box.x, Mathf.Min(box.y, ClickHeight));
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
            Label(_panel, name, y, 32, TextAnchor.MiddleLeft);
            var value = Label(_panel, text(index), y, 28, TextAnchor.MiddleCenter);
            value.rectTransform.sizeDelta = new Vector2(220, 60);
            value.rectTransform.anchoredPosition = new Vector2(150, y);
            value.color = _accent;
            for (int side = -1; side <= 1; side += 2)
            {
                int direction = side;
                var arrow = Label(_panel, direction < 0 ? "‹" : "›", y + 3, 44, TextAnchor.MiddleCenter);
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

        private void ShowControlsPage(Action reopenSettings)
        {
            Close();
            Open("Sterowanie", false);
            _back = reopenSettings;
            var all = ControlsTable.All;
            const int top = 172;
            const int step = 26;
            for (int i = 0; i < all.Count; i++)
            {
                int y = top - i * step;
                Label(_panel, all[i].Action, y, 22, TextAnchor.MiddleLeft);
                Label(_panel, all[i].Keys, y, 22, TextAnchor.MiddleRight).color = _accent;
            }

            var back = Link("Wróć", -386, TextAnchor.MiddleCenter, 40);
            back.rectTransform.sizeDelta = new Vector2(280, 60);
            MakeButton(back, _ => reopenSettings(), 280);
        }
    }
}
