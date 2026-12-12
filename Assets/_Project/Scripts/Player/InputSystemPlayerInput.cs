using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Reads the "Player" map of the project-wide Input System actions
    /// (Assets/InputSystem_Actions.inputactions).
    /// </summary>
    public sealed class InputSystemPlayerInput : IPlayerInputSource
    {
        private const string MapName = "Player";

        private readonly InputAction _move;
        private readonly InputAction _look;
        private readonly InputAction _sprint;
        private readonly InputAction _crouch;
        private readonly InputAction _jump;
        public float MouseScale { get; set; } = 1f;

        private readonly float _mouseDegreesPerPixel;
        private readonly float _stickDegreesPerSecond;

        public InputSystemPlayerInput(float mouseDegreesPerPixel, float stickDegreesPerSecond)
        {
            _mouseDegreesPerPixel = mouseDegreesPerPixel;
            _stickDegreesPerSecond = stickDegreesPerSecond;

            InputActionAsset actions = InputSystem.actions;
            if (actions == null)
            {
                Debug.LogError("[Player] No project-wide Input System actions are assigned: the player cannot be controlled.");
                return;
            }

            InputActionMap map = actions.FindActionMap(MapName, throwIfNotFound: true);
            _move = map.FindAction("Move", throwIfNotFound: true);
            _look = map.FindAction("Look", throwIfNotFound: true);
            _sprint = map.FindAction("Sprint", throwIfNotFound: true);
            _crouch = map.FindAction("Crouch", throwIfNotFound: true);
            _jump = map.FindAction("Jump", throwIfNotFound: true);
            map.Enable();
        }

        public PlayerInputFrame Read(float deltaTime)
        {
            if (_move == null)
            {
                return default;
            }

            // The mouse reports pixels moved this frame; a stick reports a rate.
            Vector2 look = _look.ReadValue<Vector2>();
            Vector2 lookDegrees = _look.activeControl?.device is Gamepad
                ? look * (_stickDegreesPerSecond * deltaTime)
                : look * (_mouseDegreesPerPixel * MouseScale);

            return new PlayerInputFrame
            {
                Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f),
                LookDegrees = lookDegrees,
                SprintHeld = _sprint.IsPressed(),
                CrouchHeld = _crouch.IsPressed(),
                CrouchPressed = _crouch.WasPressedThisFrame(),
                JumpPressed = _jump.WasPressedThisFrame(),
            };
        }
    }
}
