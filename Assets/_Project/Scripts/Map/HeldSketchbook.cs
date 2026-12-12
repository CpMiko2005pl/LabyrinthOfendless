using System;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Map
{
    [DefaultExecutionOrder(-100)]
    public sealed class HeldSketchbook : MonoBehaviour
    {
        public static event Action Opened;
        public static event Action Closed;
        public static event Action PageChanged;

        private PlayerCharacter _player;
        private Sketchbook _book;
        private SketchDrawing _drawing;
        private PistolController _weapon;
        private IPistolInputSource _input;
        private bool _showPistol;
        private float _sway;
        private int _revision;
        private int _index;
        private SketchPage _shown;
        public bool IsOpen => _drawing != null && _drawing.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAudioEvents()
        {
            Opened = null;
            Closed = null;
            PageChanged = null;
        }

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
            int previousIndex = _index;
            if (keys != null && keys.leftArrowKey.wasPressedThisFrame) _index--;
            if (keys != null && keys.rightArrowKey.wasPressedThisFrame) _index++;
            _index = Mathf.Clamp(_index, 0, _book.Pages.Count - 1);
            if (_index != previousIndex) PageChanged?.Invoke();
            if (_book.Pages[_index] != _shown || _revision != _book.Revision) Refresh();
        }

        public void Open()
        {
            if (IsOpen || _book.Pages.Count == 0 || _player.Health.IsDead) return;
            if (_drawing == null)
            {
                var sheet = new GameObject("Held field sketchbook");
                sheet.transform.SetParent(_player.Camera.transform, false);
                _drawing = sheet.AddComponent<SketchDrawing>();
            }
            _drawing.gameObject.SetActive(true);
            Opened?.Invoke();
            _index = _book.Pages.Count - 1;
            Refresh();
            _weapon = PistolController.Instance;
            if (_weapon == null) return;
            _input = _weapon.InputSource;
            _weapon.InputSource = null;
            _showPistol = _weapon.ViewModel != null && _weapon.ViewModel.gameObject.activeSelf;
            if (_showPistol) _weapon.ViewModel.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            var motor = _player.Motor;
            float walk = motor.IsGrounded ? Mathf.Clamp01(motor.PlanarSpeed / 3f) : 0f;
            _sway = Mathf.MoveTowards(_sway, walk, Time.deltaTime * 5f);
            float phase = (motor.StepCount % 2 + motor.StepProgress) * Mathf.PI;
            float roll = _sway * Mathf.Sin(phase);
            Transform sheet = _drawing.transform;
            float distance = .325f / Mathf.Tan(_player.Camera.fieldOfView * .5f * Mathf.Deg2Rad);
            sheet.localPosition = new Vector3(-.012f + .004f * roll,
                -.094f + .002f * _sway * Mathf.Cos(phase * 2f), distance);
            sheet.localRotation = Quaternion.Euler(10f, -3f, -3f + .8f * roll);
            sheet.localScale = Vector3.one * .88f;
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
            Closed?.Invoke();
        }

        private void OnDisable() => Close();
    }
}
