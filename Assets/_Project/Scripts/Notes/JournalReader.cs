using System.Collections.Generic;
using System;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// The journal screen and the reading view. Reading shows one page picture large over the
    /// dimmed game; the journal lists the pages found, in the order found, and opens each in
    /// the same reading view. While open the game is paused as the pause menu pauses it
    /// (time stopped, sound paused, cursor free). E or Esc puts a page down; Esc leaves the journal.
    /// </summary>
    public sealed class JournalReader : MonoBehaviour
    {
        private const int PerSpread = 9;
        private const float ThumbWidth = 300f;
        private static JournalReader s_open;
        private static int s_closedFrame = -1;

        public static event Action Opened;
        public static event Action Closed;
        public static event Action PageTurned;

        private readonly List<FieldNote> _pages = new();
        private readonly List<GameObject> _spreadItems = new();
        private bool _archive;
        private int _reading = -1;
        private int _spread;
        private bool _fromWorld;
        private int _openedFrame;
        private int _closeFrame = -1;
        private float _shownAt;
        private bool _restored;

        private float _speed;
        private bool _audioPaused;
        private CursorLockMode _lock;
        private bool _cursorVisible;

        private Font _display;
        private RectTransform _root;
        private CanvasGroup _fade;
        private RectTransform _archiveLayer;
        private RectTransform _grid;
        private Text _count;
        private Text _spreadLabel;
        private Button _spreadBack;
        private Button _spreadOn;
        private Text _empty;
        private RectTransform _readingLayer;
        private RectTransform _sheet;
        private RawImage _picture;
        private Text _caption;
        private Text _header;
        private RectTransform _headerMark;
        private Text _hint;
        private Button _pageBack;
        private Button _pageOn;

        /// <summary>True while the journal or a page is open, and in the frame it closed, so menus leave Esc alone.</summary>
        public static bool HandlesMenuInput => s_open != null || s_closedFrame == Time.frameCount;

        public static bool IsOpen => s_open != null;

        /// <summary>Opens the journal: every page found so far.</summary>
        public static void OpenArchive() => Show(null, false);

        /// <summary>Opens one page in the reading view, as when it was just picked up.</summary>
        public static void Open(FieldNote note) => Show(note, true);

        private static void Show(FieldNote single, bool fromWorld)
        {
            if (s_open != null) return;
            var host = new GameObject("Journal", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(CanvasGroup));
            s_open = host.AddComponent<JournalReader>();
            s_open.Build(single, fromWorld);
            Opened?.Invoke();
        }

        private void Build(FieldNote single, bool fromWorld)
        {
            _fromWorld = fromWorld;
            _archive = single == null;
            _openedFrame = Time.frameCount;
            _shownAt = Time.unscaledTime;

            _speed = Time.timeScale;
            _audioPaused = AudioListener.pause;
            _lock = Cursor.lockState;
            _cursorVisible = Cursor.visible;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            FirstPersonLook.ReleaseCursor();
            if (EventSystem.current == null)
                new GameObject("Journal input", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            _fade = GetComponent<CanvasGroup>();
            _fade.alpha = 0f;
            _root = (RectTransform)transform;
            _display = NoteUiKit.CreateDisplayFont();

            if (_archive)
            {
                _pages.AddRange(NoteJournal.Collected);
                BuildArchive();
                ShowSpread(0);
            }
            else
            {
                _pages.Add(single);
            }
            BuildReading();
            if (_archive) _readingLayer.gameObject.SetActive(false);
            else Read(0);
        }

        // ---- Journal ----

        private void BuildArchive()
        {
            _archiveLayer = NoteUiKit.Stretch(_root, "Journal");
            var art = _archiveLayer.gameObject.AddComponent<RawImage>();
            art.texture = Resources.Load<Texture2D>("UI/Beacon");
            art.raycastTarget = true;
            if (art.texture != null)
            {
                // Fill the screen with the art, cropping the long side.
                float screen = Mathf.Max(1f, (float)Screen.width / Mathf.Max(1, Screen.height));
                float picture = (float)art.texture.width / art.texture.height;
                art.uvRect = screen < picture
                    ? new Rect((1f - screen / picture) * 0.42f, 0f, screen / picture, 1f)
                    : new Rect(0f, (1f - picture / screen) * 0.5f, 1f, picture / screen);
            }
            var shade = NoteUiKit.Stretch(_archiveLayer, "Shade").gameObject.AddComponent<Image>();
            shade.color = new Color(0.012f, 0.016f, 0.018f, 0.74f);
            shade.raycastTarget = false;

            // The left column mirrors the pause screen's panel.
            var panel = NoteUiKit.Rect(_archiveLayer, "Panel", Vector2.zero, new Vector2(560, 880));
            panel.anchorMin = panel.anchorMax = new Vector2(0.217f, 0.5f);
            var gold = NoteUiKit.Gold;
            NoteUiKit.Beacon(panel, new Vector2(-254, 398), gold);
            NoteUiKit.Label(panel, "L A B Y R I N T H   O F   E N D L E S S", new Vector2(72, 398), new Vector2(560, 80),
                24, TextAnchor.MiddleLeft, null, gold);
            NoteUiKit.Label(panel, "Dziennik", new Vector2(16, 286), new Vector2(600, 150), 102, TextAnchor.MiddleLeft, _display);
            NoteUiKit.Rule(panel, 0, 206, 560, gold);

            NoteUiKit.Label(panel, "Znalezione kartki", new Vector2(0, 140), new Vector2(560, 80), 34, TextAnchor.MiddleLeft);
            _count = NoteUiKit.Label(panel, "", new Vector2(0, 140), new Vector2(560, 80), 36, TextAnchor.MiddleRight, null, gold);
            NoteUiKit.Rule(panel, 0, 92, 560, gold);
            NoteUiKit.Label(panel,
                "Strony zebrane w labiryncie, w kolejności znalezienia. Zostają w dzienniku także po śmierci.",
                new Vector2(0, 10), new Vector2(560, 110), 27, TextAnchor.UpperLeft, null, NoteUiKit.Muted);

            _spreadBack = NoteUiKit.TextButton(panel, "‹", new Vector2(-230, -196), new Vector2(100, 80), 64,
                TextAnchor.MiddleCenter, _display, () => ShowSpread(_spread - 1));
            _spreadLabel = NoteUiKit.Label(panel, "", new Vector2(0, -196), new Vector2(300, 80), 32, TextAnchor.MiddleCenter, _display);
            _spreadOn = NoteUiKit.TextButton(panel, "›", new Vector2(230, -196), new Vector2(100, 80), 64,
                TextAnchor.MiddleCenter, _display, () => ShowSpread(_spread + 1));
            NoteUiKit.FramedButton(panel, "Wróć", new Vector2(0, -330), new Vector2(560, 98), _display, Close);

            _grid = NoteUiKit.Rect(_archiveLayer, "Pages", new Vector2(330, 0), new Vector2(1080, 960));
            _grid.anchorMin = _grid.anchorMax = new Vector2(0.5f, 0.5f);
            _empty = NoteUiKit.Label(_grid, "Dziennik jest pusty.\n\n<size=28><color=#b3ab99>Kartki leżą w ślepych zaułkach, przy obozowiskach i przy kościach. Podnieś je klawiszem E.</color></size>",
                new Vector2(0, 0), new Vector2(760, 300), 52, TextAnchor.MiddleCenter, _display);
            _count.text = $"{_pages.Count}  z  {NoteJournal.Total}";
        }

        private int SpreadCount => Mathf.Max(1, (_pages.Count + PerSpread - 1) / PerSpread);

        private void ShowSpread(int spread)
        {
            bool changed = _spread != Mathf.Clamp(spread, 0, SpreadCount - 1);
            _spread = Mathf.Clamp(spread, 0, SpreadCount - 1);
            if (changed) PageTurned?.Invoke();
            foreach (var item in _spreadItems) Destroy(item);
            _spreadItems.Clear();
            _empty.gameObject.SetActive(_pages.Count == 0);
            bool paged = SpreadCount > 1;
            _spreadLabel.text = paged ? $"{_spread + 1}  /  {SpreadCount}" : "";
            _spreadBack.gameObject.SetActive(paged);
            _spreadOn.gameObject.SetActive(paged);
            _spreadBack.interactable = _spread > 0;
            _spreadOn.interactable = _spread < SpreadCount - 1;

            int first = _spread * PerSpread;
            for (int slot = 0; slot < PerSpread && first + slot < _pages.Count; slot++)
            {
                int index = first + slot;
                var note = _pages[index];
                var position = new Vector2((slot % 3 - 1) * 360f, 300f - slot / 3 * 300f);
                var holder = NoteUiKit.Rect(_grid, note.title, position, new Vector2(ThumbWidth, 290));
                _spreadItems.Add(holder.gameObject);

                float height = ThumbWidth / NoteCatalog.Aspect(note);
                // A slight turn, as pages laid out on a table.
                float turn = ((index * 37 + 11) % 7 - 3) * 0.45f;
                var shadow = NoteUiKit.Block(holder, "Shadow", new Vector2(7, 30 - 9), new Vector2(ThumbWidth + 6, height + 6),
                    new Color(0f, 0f, 0f, 0.55f));
                shadow.rectTransform.localRotation = Quaternion.Euler(0, 0, turn);
                var thumb = NoteUiKit.Rect(holder, "Page", new Vector2(0, 30), new Vector2(ThumbWidth, height)).gameObject
                    .AddComponent<RawImage>();
                thumb.texture = NoteCatalog.Picture(note);
                thumb.rectTransform.localRotation = Quaternion.Euler(0, 0, turn);
                var button = thumb.gameObject.AddComponent<Button>();
                button.targetGraphic = thumb;
                var colors = button.colors;
                colors.normalColor = new Color(0.86f, 0.84f, 0.8f);
                colors.highlightedColor = colors.selectedColor = Color.white;
                colors.pressedColor = new Color(1f, 0.9f, 0.75f);
                button.colors = colors;
                button.onClick.AddListener(() => Read(index));

                NoteUiKit.Label(holder, $"<color=#e8c27d>{index + 1}.</color>  {note.title}", new Vector2(0, 30 - height * 0.5f - 34),
                    new Vector2(ThumbWidth + 40, 44), 30, TextAnchor.MiddleCenter, _display).supportRichText = true;
                NoteUiKit.Label(holder, note.author, new Vector2(0, 30 - height * 0.5f - 70), new Vector2(ThumbWidth + 40, 34),
                    22, TextAnchor.MiddleCenter, null, NoteUiKit.Muted);
            }
        }

        // ---- Reading ----

        private void BuildReading()
        {
            _readingLayer = NoteUiKit.Stretch(_root, "Reading");
            var dim = _readingLayer.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.012f, 0.014f, _archive ? 0.92f : 0.86f);
            dim.raycastTarget = true;

            var top = NoteUiKit.Rect(_readingLayer, "Header", new Vector2(0, 492), new Vector2(1400, 60));
            _header = NoteUiKit.Label(top, "", new Vector2(0, 0), new Vector2(1400, 60), 24, TextAnchor.MiddleCenter, null, NoteUiKit.Gold);
            _headerMark = NoteUiKit.Beacon(top, Vector2.zero, NoteUiKit.Gold);
            _headerMark.localScale = Vector3.one * 0.62f;

            _sheet = NoteUiKit.Rect(_readingLayer, "Sheet", new Vector2(0, 28), new Vector2(1200, 800));
            NoteUiKit.Block(_sheet, "Shadow", new Vector2(10, -14), new Vector2(1212, 812), new Color(0f, 0f, 0f, 0.6f));
            _picture = NoteUiKit.Stretch(_sheet, "Page").gameObject.AddComponent<RawImage>();
            _picture.raycastTarget = false;

            _caption = NoteUiKit.Label(_readingLayer, "", new Vector2(0, -432), new Vector2(1400, 56), 38,
                TextAnchor.MiddleCenter, _display);
            _caption.supportRichText = true;
            _hint = NoteUiKit.Label(_readingLayer, "", new Vector2(0, -496), new Vector2(1400, 40), 22,
                TextAnchor.MiddleCenter, null, NoteUiKit.Muted);
            _hint.supportRichText = true;

            if (_archive)
            {
                _pageBack = NoteUiKit.TextButton(_readingLayer, "‹", new Vector2(-860, 28), new Vector2(120, 200), 110,
                    TextAnchor.MiddleCenter, _display, () => Turn(-1));
                _pageOn = NoteUiKit.TextButton(_readingLayer, "›", new Vector2(860, 28), new Vector2(120, 200), 110,
                    TextAnchor.MiddleCenter, _display, () => Turn(1));
            }
        }

        private void Read(int index)
        {
            if (index < 0 || index >= _pages.Count) return;
            if (_reading >= 0 && _reading != index) PageTurned?.Invoke();
            _reading = index;
            var note = _pages[index];
            if (_archiveLayer != null) _archiveLayer.gameObject.SetActive(false);
            _readingLayer.gameObject.SetActive(true);

            // As large as the screen allows, with room for the caption below.
            float aspect = NoteCatalog.Aspect(note);
            float height = Mathf.Min(820f, 1560f / aspect);
            _sheet.sizeDelta = new Vector2(height * aspect, height);
            var shadow = (RectTransform)_sheet.GetChild(0);
            shadow.sizeDelta = _sheet.sizeDelta + new Vector2(12, 12);
            shadow.anchoredPosition = new Vector2(10, -14);
            _picture.texture = NoteCatalog.Picture(note);
            _caption.rectTransform.anchoredPosition = new Vector2(0, 28 - height * 0.5f - 44);

            _caption.text = $"{note.title}<size=26>   <color=#e8c27d>—   <i>{note.author}</i></color></size>";
            if (_archive)
            {
                _header.text = $"D Z I E N N I K      {index + 1}  /  {_pages.Count}";
                _hint.text = "[A]  [D]   poprzednia, następna        [E]  [Esc]   wróć do dziennika";
                _pageBack.gameObject.SetActive(_pages.Count > 1);
                _pageOn.gameObject.SetActive(_pages.Count > 1);
            }
            else
            {
                _header.text = $"K A R T K A   W   D Z I E N N I K U      {NoteJournal.Count}  z  {NoteJournal.Total}";
                _hint.text = "[E]  [Esc]   odłóż kartkę";
            }
            PlaceHeaderMark();
        }

        private void PlaceHeaderMark()
        {
            _headerMark.anchoredPosition = new Vector2(-_header.preferredWidth * 0.5f - 40f, 0f);
        }

        private void Turn(int step)
        {
            if (_pages.Count < 2) return;
            Read((_reading + step + _pages.Count) % _pages.Count);
        }

        private void PutDown()
        {
            if (!_archive)
            {
                Close();
                return;
            }
            _reading = -1;
            _readingLayer.gameObject.SetActive(false);
            _archiveLayer.gameObject.SetActive(true);
        }

        // ---- Input and lifetime ----

        private void Update()
        {
            if (_closeFrame >= 0)
            {
                // Paused through the frame of the key press, so the same E or Esc reaches nothing else.
                if (Time.frameCount > _closeFrame) Finish();
                return;
            }

            _fade.alpha = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - _shownAt) / 0.22f);
            var keys = Keyboard.current;
            if (keys == null || Time.frameCount == _openedFrame) return;
            bool back = keys.escapeKey.wasPressedThisFrame;
            bool interact = keys.eKey.wasPressedThisFrame;
            bool left = keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame;
            bool right = keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame;

            if (_reading >= 0)
            {
                if (back || interact) PutDown();
                else if (_archive && left) Turn(-1);
                else if (_archive && right) Turn(1);
            }
            else if (back)
            {
                Close();
            }
            else if (left)
            {
                ShowSpread(_spread - 1);
            }
            else if (right)
            {
                ShowSpread(_spread + 1);
            }
        }

        private void Close()
        {
            if (_closeFrame >= 0) return;
            _closeFrame = Time.frameCount;
            Closed?.Invoke();
            _fade.alpha = 0f;
            _fade.blocksRaycasts = false;
        }

        private void Finish()
        {
            Restore();
            Destroy(gameObject);
        }

        private void Restore()
        {
            if (_restored) return;
            _restored = true;
            if (s_open == this) s_open = null;
            s_closedFrame = Time.frameCount;
            Time.timeScale = _speed;
            AudioListener.pause = _audioPaused;
            if (_fromWorld && _lock == CursorLockMode.Locked && PlayerCharacter.Instance != null)
            {
                PlayerCharacter.Instance.Look.CaptureCursor();
            }
            else
            {
                Cursor.lockState = _lock;
                Cursor.visible = _cursorVisible;
            }
        }

        private void OnDestroy()
        {
            Restore();
            if (_display != null) Destroy(_display);
        }
    }
}
