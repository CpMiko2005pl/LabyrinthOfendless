using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Turns the body left and right and the camera pivot up and down. Keeps the mouse cursor
    /// captured: Escape releases it and a left click in the game captures it again.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirstPersonLook : MonoBehaviour
    {
        private Transform _pitchPivot;
        private float _pitchLimit;
        private float _pitch;
        private int _framesToSkip;

        /// <summary>True while the cursor is locked to the game and the mouse turns the view.</summary>
        public static bool IsCursorCaptured => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>Degrees above the horizon; negative looks down.</summary>
        public float Pitch => _pitch;

        public void Initialize(Transform pitchPivot, float pitchLimit)
        {
            _pitchPivot = pitchPivot;
            _pitchLimit = pitchLimit;
            SetPitch(0f);
            CaptureCursor();
        }

        public void SetPitch(float pitch)
        {
            _pitch = Mathf.Clamp(pitch, -_pitchLimit, _pitchLimit);
            _pitchPivot.localRotation = Quaternion.Euler(-_pitch, 0f, 0f);
        }

        /// <summary>Turns the view by an extra amount, as recoil does. Positive pitch looks up.</summary>
        public void AddRotation(float yawDegrees, float pitchDegrees)
        {
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + yawDegrees, 0f);
            SetPitch(_pitch + pitchDegrees);
        }

        public void Tick(in PlayerInputFrame input)
        {
            UpdateCursor();
            if (!IsCursorCaptured)
            {
                return;
            }

            // The first mouse delta after capturing the cursor is a jump, not a movement.
            if (_framesToSkip > 0)
            {
                _framesToSkip--;
                return;
            }

            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + input.LookDegrees.x, 0f);
            SetPitch(_pitch + input.LookDegrees.y);
        }

        private void UpdateCursor()
        {
            if (IsCursorCaptured)
            {
                Keyboard keyboard = Keyboard.current;
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                {
                    ReleaseCursor();
                }

                return;
            }

            Mouse mouse = Mouse.current;
            if (Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                CaptureCursor();
            }
        }

        private void CaptureCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _framesToSkip = 1;
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            ReleaseCursor();
        }
    }
}
