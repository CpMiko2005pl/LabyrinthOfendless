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
    public sealed class RunMenu : MonoBehaviour
    {
        private const string MouseKey = "Settings.MousePercent";
        private const string VolumeKey = "Settings.VolumePercent";
        private const string FovKey = "Settings.VerticalFov";
        private static readonly Color Ink = new Color(0.06f, 0.075f, 0.08f);
        private static readonly Color Gold = new Color(0.88f, 0.74f, 0.49f);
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

        public void Bind(PlayerCharacter player)
        {
            _player = player;
            _started = Time.timeAsDouble;
            _kills = 0;
            _mouse = Mathf.Clamp(PlayerPrefs.GetInt(MouseKey, 100), 10, 300);
            _volume = Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, 100), 0, 100);
            _fov = Mathf.Clamp(PlayerPrefs.GetInt(FovKey, Mathf.RoundToInt(player.MovementSettings.FieldOfView)), 55, 100);
            Apply();
        }

        private void Apply()
        {
            if (_player.InputSource is InputSystemPlayerInput input) input.MouseScale = _mouse / 100f;
            AudioListener.volume = _volume / 100f;
            _player.Camera.fieldOfView = _fov;
            if (PistolController.Instance != null) PistolController.Instance.BaseFieldOfView = _fov;
        }

        // Resolve Escape after the player has processed cursor input for this frame.
        private void LateUpdate()
        {
            if (_player == null) return;
            if (_player.Death.IsDead)
            {
                if (_panel == null && _player.Death.SecondsSinceDeath >= _player.HealthSettings.SummaryDelay)
                    ShowSummary();
                return;
            }
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (_panel == null) Pause();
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
            Open("Koniec próby");
            Result("Głębokość", DepthRecord.Format(_depth), 115);
            Result("Czas", FormatDuration(_elapsed), 40);
            Result("Zabici", _kills.ToString(), -35);
            Result("Ziarno świata", WorldEvents.Current?.Seed.ToString() ?? "—", -110);
            ActionButton("Nowa próba", () =>
            {
                Close();
                SceneManager.LoadScene(GameScenes.Labyrinth);
            });
        }

        private void Result(string title, string value, int y)
        {
            Label(_panel, title, y, 34, TextAnchor.MiddleLeft);
            Label(_panel, value, y, 34, TextAnchor.MiddleRight).color = Gold;
        }

        private void Pause()
        {
            Open("Pauza");
            Setting("Czułość myszy", 118, 10, 300, _mouse, "%", value => _mouse = value);
            Setting("Głośność", 14, 0, 100, _volume, "%", value => _volume = value);
            Setting("Pole widzenia", -90, 55, 100, _fov, "°", value => _fov = value);
            ActionButton("Wznów grę", Resume);
        }

        private void Open(string title)
        {
            _speed = Time.timeScale;
            _audioPaused = AudioListener.pause;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            FirstPersonLook.ReleaseCursor();
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
                new GameObject("Menu input", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var dim = Block(transform, "Backdrop", 0, 0, 0, 0, new Color(0.01f, 0.02f, 0.025f, 0.74f));
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            _panel = Block(dim.transform, title, 0, 0, 720, 660, Ink).rectTransform;
            Block(_panel, "Rule", 0, 329, 720, 2, Gold);
            Label(_panel, title, 225, 58, TextAnchor.MiddleCenter).color = Gold;
        }

        private void Setting(string name, int y, int min, int max, int initial, string unit, System.Action<int> set)
        {
            Label(_panel, name, y, 32, TextAnchor.MiddleLeft);
            var number = Label(_panel, initial + unit, y, 32, TextAnchor.MiddleRight);
            number.color = Gold;
            var track = Block(_panel, name, 0, y - 42, 588, 40, Color.clear);
            Block(track.transform, "Rail", 0, 0, 588, 5, Color.gray);
            var thumb = Block(track.transform, "Handle", 0, 0, 18, -12, Gold);
            var slider = track.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.handleRect = thumb.rectTransform;
            slider.targetGraphic = thumb;
            slider.value = initial;
            slider.onValueChanged.AddListener(value =>
            {
                set((int)value);
                number.text = (int)value + unit;
                Apply();
            });
        }

        private void ActionButton(string caption, UnityEngine.Events.UnityAction action)
        {
            var face = Block(_panel, caption, 0, -235, 588, 84, Gold);
            Label(face.transform, caption, 0, 34, TextAnchor.MiddleCenter).color = Ink;
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.onClick.AddListener(action);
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

        private static Text Label(Transform parent, string caption, int y, int size, TextAnchor alignment)
        {
            var text = new GameObject(caption, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(parent, false);
            text.rectTransform.sizeDelta = new Vector2(588, 80);
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.text = caption;
            return text;
        }

        private void Resume()
        {
            Close();
            _player.Look.CaptureCursor();
        }

        private void Close()
        {
            if (_panel == null) return;
            PlayerPrefs.SetInt(MouseKey, _mouse);
            PlayerPrefs.SetInt(VolumeKey, _volume);
            PlayerPrefs.SetInt(FovKey, _fov);
            PlayerPrefs.Save();
            Time.timeScale = _speed;
            AudioListener.pause = _audioPaused;
            Destroy(_panel.parent.gameObject);
            _panel = null;
        }

        private void OnDisable()
        {
            Health.AnyDied -= OnDeath;
            Close();
        }
    }
}
