using System;
using LabyrinthOfEndless.Core;
using UnityEngine.SceneManagement;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LabyrinthOfEndless.UI
{
    public sealed class MainMenu : MonoBehaviour
    {
        /// <summary>A readable save exists.</summary>
        public static Func<bool> HasSave { get; set; }
        /// <summary>A save file exists but cannot be read (for example cut short by a crash).</summary>
        public static Func<bool> SaveDamaged { get; set; }
        /// <summary>Prepares the saved run; false when the save could not be read, and nothing starts.</summary>
        public static Func<bool> ContinueGame { get; set; }

        /// <summary>After <see cref="ContinueGame"/>: the day's seed when the saved run was a daily labyrinth.</summary>
        public static Func<int?> ContinuedDailySeed { get; set; }

        private MazeWorld _world;
        private RunMenu _view;
        private bool _subpage;
        private Text _dailyBest;
        private int _day;

#if UNITY_EDITOR
        private const string Preview = "Labyrinth.StartWithMenu";

        [UnityEditor.MenuItem("Tools/Labyrinth/Play With Main Menu")]
        private static void PreviewMenu()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            UnityEditor.SessionState.SetBool(Preview, true);
            UnityEditor.EditorApplication.isPlaying = true;
        }
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            // A build march (-labyrinth-march) runs without the menu; the world starts at once.
            if (MarchRequest.Current != null) return;
#if UNITY_EDITOR
            if (!UnityEditor.SessionState.GetBool(Preview, false)) return;
            UnityEditor.SessionState.EraseBool(Preview);
#endif
            ShowMenu();
        }

        internal static void ReturnToMenu()
        {
            PlayerPrefs.Save();
            SceneManager.sceneLoaded += OnReturn;
            SceneManager.LoadScene(GameScenes.Labyrinth);
        }

        private static void OnReturn(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnReturn;
            RunMode.Reset();
            MazeWorld.SeedOverride = null;
            ShowMenu();
        }

        private static void ShowMenu()
        {
            var world = MazeWorldBootstrap.CreateWorldIfNeeded();
            if (world == null) return;
            // Keep Start from generating the default world before the seed is known.
            world.enabled = false;
            var canvas = new GameObject("Main menu", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var menu = canvas.AddComponent<MainMenu>();
            menu._world = world;
            menu._view = canvas.AddComponent<RunMenu>();
            menu._view.Bind(null);
            menu.Home();
        }

        private void Update()
        {
            if (!_subpage && _dailyBest != null && _day != DailyMaze.Seed(DateTimeOffset.UtcNow))
                RefreshDaily();
            if (!Notes.JournalReader.HandlesMenuInput && _subpage && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Home();
        }

        private void Home()
        {
            _view.Close();
            _subpage = false;
            _view.Open("Labirynt", false);
            Option("Nowa gra", 144, NewGame);
            bool saved = HasSave?.Invoke() == true && ContinueGame != null;
            Text damaged = null;
            if (!saved && SaveDamaged?.Invoke() == true)
                damaged = Note("Zapis jest uszkodzony i nie da się go wczytać");
            Option("Kontynuuj", 64, () =>
            {
                if (ContinueGame != null && ContinueGame())
                {
                    Begin(() =>
                    {
                        // Begin resets the run mode; a continued daily run stays a daily run.
                        if (ContinuedDailySeed?.Invoke() is int daily) RunMode.StartDaily(daily);
                    });
                    return;
                }
                // The file went bad since the menu opened: say so instead of starting a default world.
                if (damaged == null) damaged = Note("Zapis jest uszkodzony i nie da się go wczytać");
            }).interactable = saved;
            Option("Labirynt dnia", -16, Daily);
            _dailyBest = RunMenu.Label(_view.Panel, "", -16, 26, TextAnchor.MiddleRight);
            _dailyBest.color = new Color(0.91f, 0.76f, 0.49f);
            RefreshDaily();
            Option("Tryb spaceru", -96, () =>
            {
                UiSounds.Play(UiSound.NewAttempt);
                Begin(() =>
                {
                    RunMode.StartWalk();
                    MazeWorld.SeedOverride = Guid.NewGuid().GetHashCode();
                });
            });
            Option("Ustawienia", -176, () =>
            {
                _view.Close();
                _subpage = true;
                _view.Settings("Ustawienia", "Wróć", Home);
            });
            Option("Dziennik", -256, Notes.JournalReader.OpenArchive);
            Option("Wyjście", -360, Quit);
        }

        private void Daily()
        {
            void StartDaily()
            {
                UiSounds.Play(UiSound.NewAttempt);
                Begin(() =>
                {
                    int seed = DailyMaze.Seed(DateTimeOffset.UtcNow);
                    RunMode.StartDaily(seed);
                    MazeWorld.SeedOverride = seed;
                    // A second try on the same day must not resume the first one's note pages.
                    Notes.NoteJournal.ForgetRun(seed);
                });
            }

            // Survival uses the same checkpoint slot as a regular new game.
            if (HasSave?.Invoke() != true && SaveDamaged?.Invoke() != true)
            {
                StartDaily();
                return;
            }

            _view.Close();
            _subpage = true;
            _view.Open("Labirynt dnia", false);
            RunMenu.Label(_view.Panel, "Masz już zapis gry.", 112, 36, TextAnchor.MiddleLeft);
            RunMenu.Label(_view.Panel, "Odpoczynek zastąpi obecny zapis.", 28, 30, TextAnchor.MiddleLeft);
            RunMenu.Label(_view.Panel, "Śmierć go usunie.", -26, 30, TextAnchor.MiddleLeft);
            Option("Wróć", -202, Home);
            _view.ActionButton("Rozpocznij", StartDaily);
        }

        private void RefreshDaily()
        {
            _day = DailyMaze.Seed(DateTimeOffset.UtcNow);
            _dailyBest.text = "Rekord  " + DepthRecord.Format(DailyMaze.Best(_day));
        }

        private Button Option(string caption, int y, UnityEngine.Events.UnityAction action)
        {
            var label = RunMenu.Label(_view.Panel, caption, y, 48, TextAnchor.MiddleLeft);
            label.font = _view.Display;
            label.raycastTarget = true;
            label.color = Color.white;
            var button = label.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            var colors = button.colors;
            colors.normalColor = new Color(0.94f, 0.91f, 0.84f);
            colors.highlightedColor = colors.selectedColor = new Color(1f, 0.77f, 0.4f);
            colors.disabledColor = new Color(0.7f, 0.68f, 0.62f, 0.55f);
            button.colors = colors;
            button.onClick.AddListener(action);
            RunMenu.BindButtonAudio(button);
            return button;
        }

        private Text Note(string text)
        {
            var note = RunMenu.Label(_view.Panel, text, -430, 24, TextAnchor.MiddleLeft);
            note.color = new Color(0.91f, 0.76f, 0.49f);
            return note;
        }

        public static bool TrySeed(string text, out int seed)
        {
            if (!string.IsNullOrWhiteSpace(text)) return int.TryParse(text, out seed);
            seed = Guid.NewGuid().GetHashCode();
            return true;
        }

        private void NewGame()
        {
            _view.Close();
            _subpage = true;
            _view.Open("Nowa gra", false);
            var panel = _view.Panel;
            RunMenu.Label(panel, "Ziarno świata", 112, 36, TextAnchor.MiddleLeft);
            var hint = RunMenu.Label(panel, "Puste pole losuje ziarno", -84, 30, TextAnchor.MiddleLeft);
            var box = new GameObject("Seed", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(panel, false);
            box.anchoredPosition = new Vector2(0, 18);
            box.sizeDelta = new Vector2(560, 80);
            var value = RunMenu.Label(box, "", 0, 46, TextAnchor.MiddleLeft);
            value.raycastTarget = true;
            var field = box.gameObject.AddComponent<InputField>();
            field.textComponent = value;
            var placeholder = RunMenu.Label(box, "Losowe", 0, 46, TextAnchor.MiddleLeft);
            placeholder.color = new Color(0.91f, 0.76f, 0.49f);
            field.placeholder = placeholder;
            field.targetGraphic = value;
            field.contentType = InputField.ContentType.IntegerNumber;
            field.characterLimit = 11;
            field.customCaretColor = true;
            field.caretColor = Color.white;
            field.caretWidth = 3;
            field.ActivateInputField();
            Option("Wróć", -202, Home);
            _view.ActionButton("Rozpocznij", () =>
            {
                if (!TrySeed(field.text, out int seed))
                {
                    hint.text = "Zakres od −2147483648 do 2147483647";
                    return;
                }
                UiSounds.Play(UiSound.NewAttempt);
                Begin(() =>
                {
                    MazeWorld.SeedOverride = seed;
                    Notes.NoteJournal.ForgetRun(seed);
                });
            });
        }

        private void Begin(Action prepare)
        {
            _view.Close();
            RunMode.Reset();
            prepare();
            if (_world != null) _world.enabled = true;
            Destroy(gameObject);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
