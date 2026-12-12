using System.Collections.Generic;
using System.Reflection;
using LabyrinthOfEndless.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    /// <summary>
    /// The pause and settings pages of <see cref="RunMenu"/>: going "Obraz" → "Wróć" (or
    /// "Sterowanie" → "Wróć") and then closing gives the game its speed back, and no two click
    /// areas of a page overlap (review 2026-12-12c).
    /// </summary>
    public sealed class RunMenuPagesTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private GameObject _host;
        private RunMenu _menu;
        private float _timeScale;
        private bool _audioPaused;
        private float _volume;
        private readonly HashSet<EventSystem> _eventSystems = new HashSet<EventSystem>();

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _audioPaused = AudioListener.pause;
            _volume = AudioListener.volume;
            _eventSystems.Clear();
            _eventSystems.UnionWith(Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            _host = new GameObject("Run menu test", typeof(RectTransform));
            _menu = _host.AddComponent<RunMenu>();
            _menu.Bind(null);
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_host);
            foreach (EventSystem system in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!_eventSystems.Contains(system))
                {
                    Object.DestroyImmediate(system.gameObject);
                }
            }

            Time.timeScale = _timeScale;
            AudioListener.pause = _audioPaused;
            AudioListener.volume = _volume;
        }

        [TestCase("Obraz")]
        [TestCase("Sterowanie")]
        public void BackFromASubpage_ThenClose_GivesTheGameItsSpeedBack(string subpage)
        {
            OpenSettings();
            Click(subpage);
            Assert.AreEqual(0f, Time.timeScale, "a subpage keeps the game paused");

            Click("Wróć");
            Assert.AreEqual(1, OpenPages(), "the subpage is gone, only the settings page is left");
            Assert.AreEqual(0f, Time.timeScale);

            typeof(RunMenu).GetMethod("Close", Hidden).Invoke(_menu, null);
            Assert.AreEqual(0, OpenPages());
            Assert.AreEqual(1f, Time.timeScale, "closing after Wróć must not leave the game frozen");
            Assert.IsFalse(AudioListener.pause);
        }

        [Test]
        public void BackToThePausePage_KeepsItsLinks()
        {
            typeof(RunMenu).GetMethod("PausePage", Hidden).Invoke(_menu, null);
            Click("Obraz");
            Click("Wróć");
            Assert.IsNotNull(FindButton("Menu główne"), "the pause page after Wróć still leads to the main menu");
        }

        // Every page at the smallest and a large 16:9 screen. "PausePageArmed" is the pause page
        // after one click on "Menu główne": "Na pewno?" and the warning row are showing.
        [TestCase("PausePage", 960, 540)]
        [TestCase("PausePage", 2560, 1440)]
        [TestCase("PausePageArmed", 960, 540)]
        [TestCase("PausePageArmed", 2560, 1440)]
        [TestCase("ShowSummary", 960, 540)]
        [TestCase("ShowSummary", 2560, 1440)]
        [TestCase("Settings", 960, 540)]
        [TestCase("Settings", 2560, 1440)]
        [TestCase("ShowDisplayPage", 960, 540)]
        [TestCase("ShowDisplayPage", 2560, 1440)]
        [TestCase("ShowControlsPage", 960, 540)]
        [TestCase("ShowControlsPage", 2560, 1440)]
        public void NothingOnAPage_TouchesAnythingElse(string page, int width, int height)
        {
            // A world-space canvas like the HUD's, so the page's canvas is nested and the host
            // keeps the size the test gives it.
            _host.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var host = (RectTransform)_host.transform;
            host.sizeDelta = new Vector2(width, height);
            OpenPage(page);
            var panel = (RectTransform)typeof(RunMenu).GetField("_panel", Hidden).GetValue(_menu);
            // At least 4 units of the 1080-high reference canvas between any two things.
            float gap = MinGap * panel.lossyScale.y / host.lossyScale.y;

            List<LayoutElement> elements = LayoutElements(host, panel);
            Assert.That(elements.Count, Is.GreaterThanOrEqualTo(8), "texts, links, sliders, rules and the button");
            var failures = new List<string>();
            foreach (LayoutElement element in elements)
            {
                if (element.Lines > 1)
                {
                    failures.Add($"'{element.Name}' wraps onto {element.Lines} lines");
                }

                if (!host.rect.Contains(element.Rect.min) || !host.rect.Contains(element.Rect.max))
                {
                    failures.Add($"'{element.Name}' {element.Rect} is off the {width}×{height} screen");
                }
            }

            for (int i = 0; i < elements.Count; i++)
            {
                for (int j = i + 1; j < elements.Count; j++)
                {
                    LayoutElement a = elements[i], b = elements[j];
                    if (a.Decoration && b.Decoration)
                    {
                        continue; // the diamond on a rule, the strokes of the beacon mark
                    }

                    if (Grow(a.Rect, gap * 0.5f).Overlaps(Grow(b.Rect, gap * 0.5f)))
                    {
                        failures.Add($"'{a.Name}' {a.Rect} and '{b.Name}' {b.Rect} are closer than {MinGap} units");
                    }
                }
            }

            Assert.IsEmpty(failures, $"{page} at {width}×{height}:\n" + string.Join("\n", failures));
        }

        private const float MinGap = 4f;

        private sealed class LayoutElement
        {
            public string Name;
            public Rect Rect;
            public bool Decoration;
            public int Lines;
        }

        private void OpenPage(string page)
        {
            switch (page)
            {
                case "Settings":
                    OpenSettings();
                    break;
                case "PausePageArmed":
                    typeof(RunMenu).GetMethod("PausePage", Hidden).Invoke(_menu, null);
                    Click("Menu główne");
                    break;
                case "ShowDisplayPage":
                case "ShowControlsPage":
                    typeof(RunMenu).GetMethod(page, Hidden).Invoke(_menu, new object[] { new System.Action(() => { }) });
                    break;
                default:
                    typeof(RunMenu).GetMethod(page, Hidden).Invoke(_menu, null);
                    break;
            }
        }

        // One element per clickable control (its click area joined with everything drawn inside
        // it), per visible text (the bounds of its glyphs) and per visible image outside controls
        // (rules, strokes: decoration, checked only against texts and controls).
        private static List<LayoutElement> LayoutElements(RectTransform host, RectTransform panel)
        {
            var byOwner = new Dictionary<Component, LayoutElement>();
            var order = new List<LayoutElement>();
            foreach (Graphic graphic in panel.GetComponentsInChildren<Graphic>())
            {
                if (!graphic.enabled)
                {
                    continue;
                }

                Selectable control = graphic.GetComponentInParent<Selectable>();
                int lines = 0;
                Rect? bounds = graphic is Text text ? GlyphBounds(text, host, out lines)
                    : graphic.color.a > 0f ? HostRect(graphic.rectTransform, host) : (Rect?)null;
                Component owner = control != null ? control : graphic;
                if (control != null)
                {
                    bounds = Union(bounds, HostRect((RectTransform)control.transform, host));
                }

                if (bounds == null)
                {
                    continue;
                }

                if (!byOwner.TryGetValue(owner, out LayoutElement element))
                {
                    element = new LayoutElement
                    {
                        Name = owner.gameObject.name,
                        Rect = bounds.Value,
                        Decoration = control == null && !(graphic is Text),
                    };
                    byOwner.Add(owner, element);
                    order.Add(element);
                }

                element.Rect = Union(element.Rect, bounds).Value;
                element.Lines = Mathf.Max(element.Lines, lines);
            }

            return order;
        }

        // The quads of the glyphs as the Text component would lay them out, in host space. Lines
        // that would be cut off are laid out too, so a wrapped caption shows up as more lines.
        private static Rect? GlyphBounds(Text text, RectTransform host, out int lines)
        {
            lines = 0;
            if (string.IsNullOrEmpty(text.text))
            {
                return null;
            }

            TextGenerationSettings settings = text.GetGenerationSettings(text.rectTransform.rect.size);
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var generator = new TextGenerator();
            generator.Populate(text.text, settings);
            lines = generator.lineCount - text.text.Split('\n').Length + 1;
            float unitsPerPixel = 1f / text.pixelsPerUnit;
            IList<UIVertex> verts = generator.verts;
            Rect? local = null;
            for (int quad = 0; quad + 3 < verts.Count; quad += 4)
            {
                Vector2 min = verts[quad].position, max = min;
                for (int k = 1; k < 4; k++)
                {
                    min = Vector2.Min(min, verts[quad + k].position);
                    max = Vector2.Max(max, verts[quad + k].position);
                }

                if (max.x - min.x < 0.01f || max.y - min.y < 0.01f)
                {
                    continue; // spaces
                }

                local = Union(local, Rect.MinMaxRect(min.x * unitsPerPixel, min.y * unitsPerPixel, max.x * unitsPerPixel, max.y * unitsPerPixel));
            }

            if (local == null)
            {
                return null;
            }

            Rect r = local.Value;
            return ToHost(text.rectTransform, host, new Vector3(r.xMin, r.yMin), new Vector3(r.xMax, r.yMin),
                new Vector3(r.xMax, r.yMax), new Vector3(r.xMin, r.yMax));
        }

        private static Rect HostRect(RectTransform rect, RectTransform host)
        {
            var corners = new Vector3[4];
            rect.GetLocalCorners(corners);
            return ToHost(rect, host, corners);
        }

        // Axis-aligned bounds in host space of points local to a transform (rotated strokes too).
        private static Rect ToHost(Transform from, RectTransform host, params Vector3[] points)
        {
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector3 point in points)
            {
                Vector2 p = host.InverseTransformPoint(from.TransformPoint(point));
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect? Union(Rect? a, Rect? b)
        {
            if (a == null)
            {
                return b;
            }

            if (b == null)
            {
                return a;
            }

            return Rect.MinMaxRect(Mathf.Min(a.Value.xMin, b.Value.xMin), Mathf.Min(a.Value.yMin, b.Value.yMin),
                Mathf.Max(a.Value.xMax, b.Value.xMax), Mathf.Max(a.Value.yMax, b.Value.yMax));
        }

        private static Rect Grow(Rect rect, float by) =>
            Rect.MinMaxRect(rect.xMin - by, rect.yMin - by, rect.xMax + by, rect.yMax + by);

        private void OpenSettings()
        {
            typeof(RunMenu).GetMethod("Settings", Hidden).Invoke(_menu, new object[] { "Ustawienia", "Wróć", new UnityAction(() => { }), null });
        }

        private int OpenPages()
        {
            int pages = 0;
            foreach (Transform child in _host.transform)
            {
                if (child.name == "Run menu" && child.gameObject.activeSelf)
                {
                    pages++;
                }
            }

            return pages;
        }

        private Button FindButton(string caption)
        {
            foreach (Button button in _host.GetComponentsInChildren<Button>(false))
            {
                if (button.gameObject.name == caption)
                {
                    return button;
                }
            }

            return null;
        }

        private void Click(string caption)
        {
            Button button = FindButton(caption);
            Assert.IsNotNull(button, caption);
            button.onClick.Invoke();
        }
    }
}
