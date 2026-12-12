using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Map
{
    [DefaultExecutionOrder(-100)]
    public sealed class HeldSketchbook : MonoBehaviour
    {
        private PlayerCharacter _player;
        private Sketchbook _book;
        private SketchDrawing _drawing;
        private PistolController _weapon;
        private IPistolInputSource _input;
        private bool _showPistol;
        private int _revision;
        private int _index;
        private SketchPage _shown;
        public bool IsOpen => _drawing != null && _drawing.gameObject.activeSelf;

        private void Awake()
        {
            _player = GetComponent<PlayerCharacter>();
            _book = GetComponent<Sketchbook>();
        }

        private void Update()
        {
            if (_player.Health.IsDead || !_player.ControlEnabled)
            {
                Close();
                return;
            }
            if (Time.timeScale <= 0f) return;
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.mKey.wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else Open();
            }
            if (!IsOpen || _book.Pages.Count == 0) return;
            if (keys != null && keys.leftArrowKey.wasPressedThisFrame) _index--;
            if (keys != null && keys.rightArrowKey.wasPressedThisFrame) _index++;
            _index = Mathf.Clamp(_index, 0, _book.Pages.Count - 1);
            if (_book.Pages[_index] != _shown || _revision != _book.Revision) Refresh();
        }

        public void Open()
        {
            if (IsOpen || _book.Pages.Count == 0 || _player.Health.IsDead) return;
            if (_drawing == null)
            {
                var sheet = new GameObject("Held field sketchbook");
                sheet.transform.SetParent(_player.Camera.transform, false);
                sheet.transform.localPosition = new Vector3(-.022f, -.055f, .325f);
                sheet.transform.localRotation = Quaternion.Euler(12f, -5f, -4f);
                sheet.transform.localScale = Vector3.one * .60f;
                _drawing = sheet.AddComponent<SketchDrawing>();
            }
            _drawing.gameObject.SetActive(true);
            _index = _book.Pages.Count - 1;
            Refresh();
            _weapon = PistolController.Instance;
            if (_weapon == null) return;
            _input = _weapon.InputSource;
            _weapon.InputSource = null;
            _showPistol = _weapon.ViewModel != null && _weapon.ViewModel.gameObject.activeSelf;
            if (_showPistol) _weapon.ViewModel.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            _shown = _book.Pages[_index];
            _drawing.Draw(_shown);
            _revision = _book.Revision;
        }

        public void Close()
        {
            if (!IsOpen) return;
            _drawing.gameObject.SetActive(false);
            if (_weapon != null)
            {
                if (_weapon.InputSource == null) _weapon.InputSource = _input;
                if (_showPistol && _weapon.ViewModel != null) _weapon.ViewModel.gameObject.SetActive(true);
            }
            _weapon = null;
        }

        private void OnDisable() => Close();
    }
}
