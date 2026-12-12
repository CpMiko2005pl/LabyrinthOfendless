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

        [Test]
        public void ClickAreasOfThePausePage_DoNotOverlap()
        {
            typeof(RunMenu).GetMethod("PausePage", Hidden).Invoke(_menu, null);
            var areas = new List<(string name, Rect rect)>();
            RectTransform panel = (RectTransform)typeof(RunMenu).GetField("_panel", Hidden).GetValue(_menu);
            foreach (Transform child in panel)
            {
                if (child.GetComponent<Selectable>() == null)
                {
                    continue;
                }

                var rect = (RectTransform)child;
                Vector2 size = rect.sizeDelta;
                areas.Add((child.name, new Rect(rect.anchoredPosition - size * 0.5f, size)));
            }

            Assert.That(areas.Count, Is.GreaterThanOrEqualTo(8), "sliders, switches, links and the button");
            for (int i = 0; i < areas.Count; i++)
            {
                for (int j = i + 1; j < areas.Count; j++)
                {
                    Assert.IsFalse(areas[i].rect.Overlaps(areas[j].rect), $"'{areas[i].name}' {areas[i].rect} and '{areas[j].name}' {areas[j].rect}");
                }
            }
        }

        [Test]
        public void TheLinkRowAboveTheBigButton_ClearsItsTopEdge()
        {
            const float buttonTop = -330f + 49f;
            Assert.Less(RunMenu.LinkRowY + RunMenu.ClickHeight * 0.5f, 206f);
            Assert.Greater(RunMenu.LinkRowY - RunMenu.ClickHeight * 0.5f, buttonTop);
        }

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
