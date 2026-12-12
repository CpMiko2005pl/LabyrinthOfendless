using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using UnityEngine.SceneManagement;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    public sealed partial class RunMenu : MonoBehaviour
    {
        private const string MouseKey = "Settings.MousePercent";
        private const string VolumeKey = "Settings.VolumePercent";
        private const string FovKey = "Settings.VerticalFov";
        private static readonly Color Ivory = new Color(0.96f, 0.93f, 0.84f);
        private static readonly Color Gold = new Color(0.91f, 0.76f, 0.49f);
        private static readonly Color Copper = new Color(0.97f, 0.57f, 0.37f);
        private Color _accent;
        private Font _display;
        private CanvasGroup _curtain;
        private float _openedAt;
        private float _fadeTime;
        private PlayerCharacter _player;
        private RectTransform _panel;
        private float _speed;
        private bool _audioPaused;
        private int _kills;
        private double _started;
        private double _elapsed;
        private float _depth;
        private int _mouse;
        private int _volume;
        private int _fov;
        private bool _editingSettings;

        public void Bind(PlayerCharacter player)
        {
            if (_display == null)
                _display = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "DejaVu Serif" }, 80);
            _player = player;
            _started = Time.timeAsDouble;
            _kills = 0;
            _mouse = Mathf.Clamp(PlayerPrefs.GetInt(MouseKey, 100), 10, 300);
            _volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 100), 0, 100);
            _fov = Mathf.Clamp(PlayerPrefs.GetInt(FovKey, player == null ? 70 : Mathf.RoundToInt(player.MovementSettings.FieldOfView)), 55, 100);
            Apply();
        }

        private void Apply()
        {
            AudioListener.volume = _volume / 100f;
            if (_player == null) return;
            if (_player.InputSource is InputSystemPlayerInput input) input.MouseScale = _mouse / 100f;
            _player.Camera.fieldOfView = _fov;
            if (PistolController.Instance != null) PistolController.Instance.BaseFieldOfView = _fov;
        }

        // Resolve Escape after the player has processed cursor input for this frame.
        private void LateUpdate()
        {
            if (_panel != null && _curtain.alpha < 1f)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - _openedAt) / _fadeTime);
                _curtain.alpha = Mathf.SmoothStep(0f, 1f, t);
                _panel.anchoredPosition = new Vector2(0, -16f * (1f - _curtain.alpha));
            }
            if (_player == null) return;
            if (_player.Death.IsDead)
            {
                if (_panel == null && _player.Death.SecondsSinceDeath >= _player.HealthSettings.SummaryDelay)
                    ShowSummary();
                return;
            }
            if (Notes.JournalReader.HandlesMenuInput || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (_panel == null) Pause();
            else if (_back != null) _back();
            else Resume();
        }

        private void OnEnable() => Health.AnyDied += OnDeath;

        private void OnDeath(Health victim, DamageInfo hit)
        {
            if (_player == null) return;
            if (victim == _player.Health)
            {
                _elapsed = Time.timeAsDouble - _started;
                _depth = Mathf.Max(GetComponent<Hud>().BestDepth,
                    WorldEvents.Current?.GetDepth(_player.transform.position) ?? 0f);
                DailyMaze.Record(_depth);
                if (_panel != null) Close();
            }
            else if (!_player.Death.IsDead && hit.Source == _player.gameObject)
            {
                _kills++;
            }
        }

        public static string FormatDuration(double seconds)
        {
            int total = Mathf.Max(0, (int)seconds);
            return $"{total / 3600:00}:{total / 60 % 60:00}:{total % 60:00}";
        }

        private void ShowSummary()
        {
            UiSounds.Play(UiSound.Death);
            Open("Koniec próby", true);
            Result("Głębokość", DepthRecord.Format(_depth), 148);
            Result("Czas próby", FormatDuration(_elapsed), 64);
            Result("Zabici", _kills.ToString(), -20);
            Result("Znalezione kartki", Notes.NoteJournal.FoundThisRun.ToString(), -104);
            Result("Ziarno świata", WorldEvents.Current?.Seed.ToString() ?? "—", -188);
            if (RunMode.IsDaily || RunMode.IsWalk)
            {
                ActionButton("Menu główne", () =>
                {
                    Close();
                    MainMenu.ReturnToMenu();
                });
                return;
            }
            ActionButton("Nowa próba", () =>
            {
                UiSounds.Play(UiSound.NewAttempt);
                Close();
                SceneManager.LoadScene(GameScenes.Labyrinth);
            });
            var menu = Label(_panel, "Menu główne", LinkRowY, 36, TextAnchor.MiddleCenter);
            menu.rectTransform.sizeDelta = new Vector2(280, ClickHeight);
            menu.font = _display;
            menu.color = Color.white;
            menu.raycastTarget = true;
            menu.verticalOverflow = VerticalWrapMode.Overflow;
            var toMenu = menu.gameObject.AddComponent<Button>();
            toMenu.targetGraphic = menu;
            var menuColors = toMenu.colors;
            menuColors.normalColor = Ivory;
            menuColors.highlightedColor = menuColors.selectedColor = new Color(1f, 0.77f, 0.4f);
            toMenu.colors = menuColors;
            toMenu.onClick.AddListener(() =>
            {
                Close();
                MainMenu.ReturnToMenu();
            });
            BindButtonAudio(toMenu);
        }

        private void Result(string title, string value, int y)
        {
            Label(_panel, title, y, 34, TextAnchor.MiddleLeft);
            Label(_panel, value, y, 36, TextAnchor.MiddleRight).color = _accent;
            Rule(y - 48);
        }

        private void Pause()
        {
            UiSounds.Play(UiSound.PauseOpen);
            PausePage();
        }

        // The pause screen; "Wróć" on the display and controls pages comes back here, links included.
        private void PausePage()
        {
            Settings("Pauza", "Wznów grę", Resume, PausePage);
            // The journal of pages found (package I), styled like the main menu's entries.
            var link = Label(_panel, $"Dziennik   <size=26><color=#b3ab99>{Notes.NoteJournal.Count} z {Notes.NoteJournal.Total}</color></size>",
                LinkRowY, 40, TextAnchor.MiddleLeft);
            link.font = _display;
            link.supportRichText = true;
            link.rectTransform.sizeDelta = new Vector2(560, ClickHeight);
            link.raycastTarget = true;
            link.verticalOverflow = VerticalWrapMode.Overflow;
            link.color = Color.white;
            var button = link.gameObject.AddComponent<Button>();
            button.targetGraphic = link;
            var colors = button.colors;
            colors.normalColor = Ivory;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.77f, 0.4f);
            button.colors = colors;
            button.onClick.AddListener(Notes.JournalReader.OpenArchive);
            BindButtonAudio(button);
            link.rectTransform.sizeDelta = new Vector2(280, ClickHeight);
            link.rectTransform.anchoredPosition += Vector2.left * 140;
            var back = Label(_panel, "Menu główne", LinkRowY, 36, TextAnchor.MiddleRight);
            back.rectTransform.sizeDelta = new Vector2(270, ClickHeight);
            back.rectTransform.anchoredPosition += Vector2.right * 145;
            back.font = _display;
            back.color = Color.white;
            back.raycastTarget = true;
            back.verticalOverflow = VerticalWrapMode.Overflow;
            var exit = back.gameObject.AddComponent<Button>();
            exit.targetGraphic = back;
            exit.colors = colors;
            var confirm = new TwoClickConfirm();
            Text warning = null;
            exit.onClick.AddListener(() =>
            {
                if (!confirm.Click(Time.unscaledTime))
                {
                    // Leaving does not touch the save: "Kontynuuj" resumes from the last rest.
                    // A click after the window runs out arms it again; the warning stays one.
                    if (warning == null)
                    {
                        warning = Label(_panel, "Postęp od ostatniego odpoczynku przepadnie. Kliknij jeszcze raz", -408, 22, TextAnchor.MiddleCenter);
                        warning.rectTransform.sizeDelta = new Vector2(600, 56);
                        warning.color = Copper;
                    }

                    back.text = "Na pewno?";
                    return;
                }
                Close();
                MainMenu.ReturnToMenu();
            });
            BindButtonAudio(exit);
        }

        internal void Settings(string title, string button, UnityEngine.Events.UnityAction done, System.Action reopen = null)
        {
            _editingSettings = true;
            Open(title, false);
            Setting("Czułość myszy", 156, 10, 300, _mouse, "%", value => _mouse = value);
            Setting("Głośność", 76, 0, 100, _volume, "%", value => _volume = value);
            Setting("Pole widzenia", -4, 55, 100, _fov, "°", value => _fov = value);
            AddSettingsExtras(reopen ?? (() => Settings(title, button, done)));
            ActionButton(button, done);
        }

        internal RectTransform Panel => _panel;
        internal Font Display => _display;
        internal void Open(string title, bool summary)
        {
            _back = null;
            if (_panel != null)
            {
                // A page opened over another replaces it ("Wróć" from the display and controls
                // pages). The game stays paused as it was before the first page: saving the speed
                // again would save the 0 of the open page and freeze the game after "Wznów grę".
                _panel.parent.gameObject.SetActive(false);
                Discard(_panel.parent.gameObject);
                _panel = null;
            }
            else
            {
                _speed = Time.timeScale;
                _audioPaused = AudioListener.pause;
            }

            Time.timeScale = 0f;
            AudioListener.pause = true;
            FirstPersonLook.ReleaseCursor();
            if (EventSystem.current == null)
                new GameObject("Menu input", typeof(EventSystem), typeof(InputSystemUIInputModule));

            _accent = summary ? Copper : Gold;
            var backdrop = new GameObject("Run menu", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(RawImage));
            var art = backdrop.GetComponent<RawImage>();
            art.rectTransform.SetParent(transform, false);
            var canvas = backdrop.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;
            art.rectTransform.anchorMin = Vector2.zero;
            art.rectTransform.anchorMax = Vector2.one;
            art.rectTransform.sizeDelta = Vector2.zero;
            art.texture = Resources.Load<Texture2D>(summary ? "UI/Embers" : "UI/Beacon");
            _curtain = backdrop.GetComponent<CanvasGroup>();
            _curtain.alpha = 0;
            _openedAt = Time.unscaledTime;
            _fadeTime = summary ? 0.85f : 0.24f;

            _panel = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
            _panel.SetParent(art.transform, false);
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.217f, 0.5f);
            _panel.sizeDelta = new Vector2(560, 880);
            FitPanel();

            var mark = BeaconMark.Create(_panel, _accent);
            mark.anchoredPosition = new Vector2(-254, 398);
            var name = Label(_panel, "L A B Y R I N T H   O F   E N D L E S S", 398, 24, TextAnchor.MiddleLeft);
            name.rectTransform.anchoredPosition += Vector2.right * 72;
            name.color = _accent;
            var heading = Label(_panel, title, 286, title.Length > 8 ? 78 : summary ? 82 : 102, TextAnchor.MiddleLeft);
            heading.font = _display;
            heading.rectTransform.sizeDelta = new Vector2(600, 150);
            heading.rectTransform.anchoredPosition += Vector2.right * 16;
            Rule(206);
            BeaconMark.Stroke(_panel, -274, 206, 12, 12, 45, _accent);
        }

        private void FitPanel()
        {
            var size = ((RectTransform)transform).rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            _panel.localScale = Vector3.one * Mathf.Min(size.y / 1080f, size.x / 1660f);
            // Keep the beacon and lantern in frame as the viewport changes.
            float ratio = size.x / size.y / (16f / 9f);
            float width = Mathf.Clamp(ratio, 0.78f, 1f);
            float height = Mathf.Clamp(1f / ratio, 0.8f, 1f);
            _curtain.GetComponent<RawImage>().uvRect = new Rect((1f - width) * 0.42f, (1f - height) * 0.5f, width, height);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_panel != null) FitPanel();
        }

        private void Rule(float y)
        {
            var color = _accent;
            color.a = 0.42f;
            BeaconMark.Stroke(_panel, 0, y, 560, 2, 0, color);
        }

        private void Setting(string name, int y, int min, int max, int initial, string unit, System.Action<int> set)
        {
            Label(_panel, name, y, 34, TextAnchor.MiddleLeft);
            var number = Label(_panel, initial + unit, y, 34, TextAnchor.MiddleRight);
            number.color = _accent;
            var track = Block(_panel, name, 0, y - 51, 560, 54, Color.clear);
            Block(track.transform, "Rail", 0, 0, 560, 4, new Color(0.35f, 0.33f, 0.29f));
            var fill = Block(track.transform, "Progress", 0, 0, 0, -50, _accent);
            var handle = Block(track.transform, "Grip", 0, 0, 44, 0, Color.clear);
            var thumb = Block(handle.transform, "Diamond", 0, 0, 21, 21, Color.white);
            thumb.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            Block(thumb.transform, "Inset", 0, 0, 10, 10, new Color(0.13f, 0.1f, 0.07f));
            var slider = track.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = thumb;
            var colors = slider.colors;
            colors.normalColor = _accent;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Ivory;
            colors.pressedColor = Gold;
            slider.colors = colors;
            slider.value = initial;
            slider.onValueChanged.AddListener(value =>
            {
                set((int)value);
                number.text = (int)value + unit;
                Apply();
            });
        }

        /// <summary>Height of the click area of a link or switch; rows are further apart than this, so no two overlap.</summary>
        public const int ClickHeight = 44;

        /// <summary>The row of links above the big button ("Dziennik", "Menu główne"); clear of its top edge at -281.</summary>
        public const int LinkRowY = -256;

        internal void ActionButton(string caption, UnityEngine.Events.UnityAction action)
        {
            var face = Block(_panel, caption, 0, -330, 560, 98, Color.white);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = new Color(_accent.r, _accent.g, _accent.b, 0.11f);
            colors.highlightedColor = colors.selectedColor = new Color(_accent.r, _accent.g, _accent.b, 0.33f);
            colors.pressedColor = new Color(_accent.r, _accent.g, _accent.b, 0.5f);
            button.colors = colors;
            foreach (int side in new[] { -1, 1 })
            {
                BeaconMark.Stroke(face.transform, 0, side * 49, 560, 2, 0, _accent);
                BeaconMark.Stroke(face.transform, side * 279, 0, 2, 98, 0, _accent);
                BeaconMark.Stroke(face.transform, side * 244, 0, 10, 10, 45, _accent);
            }
            var label = Label(face.transform, caption, 2, 40, TextAnchor.MiddleCenter);
            label.font = _display;
            button.onClick.AddListener(action);
            BindButtonAudio(button);
        }

        internal static void BindButtonAudio(Button button)
        {
            EventTrigger trigger = button.GetComponent<EventTrigger>();
            if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();
            var hover = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            hover.callback.AddListener(_ => UiSounds.Play(UiSound.Hover));
            trigger.triggers.Add(hover);
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(_ => UiSounds.Play(UiSound.Click));
            trigger.triggers.Add(click);
        }

        private static Image Block(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, y);
            image.color = color;
            return image;
        }

        internal static Text Label(Transform parent, string caption, int y, int size, TextAnchor alignment)
        {
            var text = new GameObject(caption, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.sizeDelta = new Vector2(560, 80);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.color = Ivory;
            text.fontSize = size;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.text = caption;
            return text;
        }

        private void Resume()
        {
            UiSounds.Play(UiSound.PauseClose);
            Close();
            _player.Look.CaptureCursor();
        }

        internal void Close()
        {
            if (_panel == null) return;
            if (_editingSettings)
            {
                _editingSettings = false;
                PlayerPrefs.SetInt(MouseKey, _mouse);
                PlayerPrefs.SetInt(VolumeKey, _volume);
                PlayerPrefs.SetInt(FovKey, _fov);
                PlayerPrefs.Save();
            }
            Time.timeScale = _speed;
            AudioListener.pause = _audioPaused;
            _panel.parent.gameObject.SetActive(false);
            Discard(_panel.parent.gameObject);
            _panel = null;
        }

        // Edit Mode tests build the menu too, and there Destroy is not allowed.
        private static void Discard(Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void OnDestroy()
        {
            if (_display != null) Discard(_display);
        }

        private void OnDisable()
        {
            Health.AnyDied -= OnDeath;
            Close();
        }
    }
}
