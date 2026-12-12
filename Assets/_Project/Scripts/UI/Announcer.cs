using System.Collections.Generic;
using System.Globalization;
using System.Text;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// Shows <see cref="Announcements"/> over the game, one at a time, in the style of the pause
    /// screen: a small spaced line in gold, the title in the serif of the menus, a gold rule
    /// with a diamond that draws itself outwards, and an optional line under it. The game goes
    /// on meanwhile. Announces a change of land and the first dusk of a run by itself.
    /// </summary>
    public sealed class Announcer : MonoBehaviour
    {
        public const float FadeInSeconds = 1.4f;
        public const float HoldSeconds = 3.4f;
        public const float FadeOutSeconds = 1.8f;
        public const float GapSeconds = 0.6f;
        public const int MaxQueued = 4;

        // The first dusk is not announced right after waking, when the clock may still jump.
        private const float DuskGraceSeconds = 5f;
        private const float RuleLength = 250f;
        private const float RuleGap = 16f;
        private const float RuleY = -58f;
        private const float Rise = 12f;

        private static readonly Color Ivory = new Color(0.96f, 0.93f, 0.84f);
        private static readonly Color Gold = new Color(0.91f, 0.76f, 0.49f);
        private static readonly CultureInfo Polish = CultureInfo.GetCultureInfo("pl-PL");

        private readonly Queue<Announcement> _queue = new Queue<Announcement>(MaxQueued);
        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _block;
        private Text _kicker;
        private Text _title;
        private Text _subtitle;
        private RectTransform _ruleLeft;
        private RectTransform _ruleRight;
        private Font _display;

        private PlayerCharacter _player;
        private float _age = -1f;
        private float _gapLeft;
        private float _sinceSpawn;
        private float _lastTimeOfDay = -1f;
        private bool _duskShown;

        public static Announcer Instance { get; private set; }

        /// <summary>True while a message is on screen.</summary>
        public bool IsShowing => _age >= 0f;

        public int QueuedCount => _queue.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            PlayerCharacter.Spawned -= OnPlayerSpawned;
            PlayerCharacter.Spawned += OnPlayerSpawned;
            if (PlayerCharacter.Instance != null)
            {
                OnPlayerSpawned(PlayerCharacter.Instance);
            }
        }

        private static void OnPlayerSpawned(PlayerCharacter player)
        {
            if (Instance == null)
            {
                Instance = new GameObject("Announcements").AddComponent<Announcer>();
                Instance.Build();
            }

            Instance.Bind(player);
        }

        /// <summary>A new run: nothing queued, the first dusk still to come.</summary>
        public void Bind(PlayerCharacter player)
        {
            _player = player;
            _sinceSpawn = 0f;
            _lastTimeOfDay = -1f;
            _duskShown = false;
            _queue.Clear();
            Hide();
        }

        /// <summary>
        /// Puts a message in line. When the line is full the oldest waiting one is dropped, so
        /// what is shown is never long out of date.
        /// </summary>
        public void Enqueue(Announcement announcement)
        {
            if (_queue.Count >= MaxQueued)
            {
                _queue.Dequeue();
            }

            _queue.Enqueue(announcement);
        }

        /// <summary>"Kraina" → "K R A I N A"; words are three spaces apart, as on the pause screen.</summary>
        public static string Spaced(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            string upper = text.ToUpper(Polish);
            var builder = new StringBuilder(upper.Length * 2);
            for (int i = 0; i < upper.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(upper[i]);
            }

            return builder.ToString();
        }

        /// <summary>
        /// Whether the clock passed <paramref name="dusk"/> going from <paramref name="previous"/>
        /// to <paramref name="now"/> (times of day 0..1), also across midnight.
        /// </summary>
        public static bool CrossedDusk(float previous, float now, float dusk)
        {
            if (now >= previous)
            {
                return previous < dusk && now >= dusk;
            }

            return previous < dusk || now >= dusk;
        }

        /// <summary>Opacity of a message <paramref name="age"/> seconds after it started.</summary>
        public static float Opacity(float age)
        {
            if (age < 0f)
            {
                return 0f;
            }

            if (age < FadeInSeconds)
            {
                return Mathf.SmoothStep(0f, 1f, age / FadeInSeconds);
            }

            float fadeOut = age - FadeInSeconds - HoldSeconds;
            return fadeOut <= 0f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, fadeOut / FadeOutSeconds);
        }

        public static float TotalSeconds => FadeInSeconds + HoldSeconds + FadeOutSeconds;

        private void OnEnable()
        {
            WorldEvents.LandChanged += OnLandChanged;
            Announcements.Posted += Enqueue;
        }

        private void OnDisable()
        {
            WorldEvents.LandChanged -= OnLandChanged;
            Announcements.Posted -= Enqueue;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_display != null)
            {
                Destroy(_display);
            }
        }

        private void OnLandChanged(LandKind previous, LandKind now)
        {
            Enqueue(new Announcement(Spaced("Kraina"), LandMap.DisplayName(now), null));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_player == null || _player.Death.IsDead)
            {
                _queue.Clear();
                if (IsShowing)
                {
                    Hide();
                }

                return;
            }

            _sinceSpawn += dt;
            WatchForDusk();

            if (!IsShowing)
            {
                if (_gapLeft > 0f)
                {
                    _gapLeft -= dt;
                    return;
                }

                if (_queue.Count == 0)
                {
                    return;
                }

                Show(_queue.Dequeue());
            }

            _age += dt;
            if (_age >= TotalSeconds)
            {
                Hide();
                _gapLeft = GapSeconds;
                return;
            }

            Animate(_age);
        }

        private void WatchForDusk()
        {
            float now = Atmosphere.TimeOfDay;
            if (!_duskShown && _lastTimeOfDay >= 0f && _sinceSpawn > DuskGraceSeconds && !Atmosphere.ClockPaused
                && CrossedDusk(_lastTimeOfDay, now, Atmosphere.TimeOf(Atmosphere.TimePreset.Dusk)))
            {
                _duskShown = true;
                Enqueue(new Announcement(null, "Zmierzch", "Labirynt budzi się nocą."));
            }

            _lastTimeOfDay = now;
        }

        private void Show(Announcement announcement)
        {
            _kicker.text = announcement.Kicker ?? string.Empty;
            _title.text = announcement.Title;
            _subtitle.text = announcement.Subtitle ?? string.Empty;
            _age = 0f;
            _canvas.enabled = true;
            Animate(0f);
        }

        private void Hide()
        {
            _age = -1f;
            if (_group != null)
            {
                _group.alpha = 0f;
                _canvas.enabled = false;
            }
        }

        private void Animate(float age)
        {
            float opacity = Opacity(age);
            _group.alpha = opacity;

            // The title rises into place as it fades in; the rule draws itself outwards.
            float arrive = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / FadeInSeconds));
            _block.anchoredPosition = new Vector2(0f, -Rise * (1f - arrive));
            float draw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / (FadeInSeconds * 1.4f)));
            float length = RuleLength * draw;
            _ruleLeft.sizeDelta = new Vector2(length, 2f);
            _ruleRight.sizeDelta = new Vector2(length, 2f);
            _ruleLeft.anchoredPosition = new Vector2(-(RuleGap + length * 0.5f), RuleY);
            _ruleRight.anchoredPosition = new Vector2(RuleGap + length * 0.5f, RuleY);
        }

        private void Build()
        {
            _display = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "DejaVu Serif" }, 80);

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;

            var anchor = new GameObject("Anchor", typeof(RectTransform)).GetComponent<RectTransform>();
            anchor.SetParent(transform, false);
            anchor.anchorMin = anchor.anchorMax = new Vector2(0.5f, 0.7f);
            anchor.sizeDelta = new Vector2(1400f, 320f);

            _block = new GameObject("Message", typeof(RectTransform)).GetComponent<RectTransform>();
            _block.SetParent(anchor, false);
            _block.sizeDelta = new Vector2(1400f, 320f);

            Color gold = Gold;
            _kicker = MakeText("Kicker", 70f, 22, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), FontStyle.Normal, gold);
            _title = MakeText("Title", 0f, 72, _display, FontStyle.Normal, Ivory);
            var faded = new Color(Ivory.r, Ivory.g, Ivory.b, 0.86f);
            _subtitle = MakeText("Subtitle", -100f, 28, _display, FontStyle.Italic, faded);

            var rule = new Color(gold.r, gold.g, gold.b, 0.78f);
            _ruleLeft = MakeStroke("Rule left", rule);
            _ruleRight = MakeStroke("Rule right", rule);
            BeaconMark.Stroke(_block, 0f, RuleY, 10f, 10f, 45f, gold);
            BeaconMark.Stroke(_block, 0f, RuleY, 4f, 4f, 45f, new Color(0.13f, 0.1f, 0.07f));
            Hide();
        }

        private Text MakeText(string name, float y, int size, Font font, FontStyle style, Color color)
        {
            Text text = RunMenu.Label(_block, string.Empty, Mathf.RoundToInt(y), size, TextAnchor.MiddleCenter);
            text.name = name;
            text.font = font;
            text.fontStyle = style;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = new Vector2(1400f, size * 1.6f);

            // The game behind may be bright sky or a torch: a soft shadow keeps the words readable.
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private RectTransform MakeStroke(string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            image.rectTransform.SetParent(_block, false);
            image.rectTransform.sizeDelta = new Vector2(0f, 2f);
            image.rectTransform.anchoredPosition = new Vector2(0f, RuleY);
            return image.rectTransform;
        }
    }
}
