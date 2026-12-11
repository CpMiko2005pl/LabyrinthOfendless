using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// Reads Attack, Aim and Reload from the "Player" map of the project-wide Input System actions.
    /// Nothing reaches the pistol while the cursor is free, and the click that captures the cursor does not shoot.
    /// </summary>
    public sealed class InputSystemPistolInput : IPistolInputSource
    {
        private readonly InputAction _attack;
        private readonly InputAction _aim;
        private readonly InputAction _reload;
        private bool _wasCaptured;

        public InputSystemPistolInput()
        {
            InputActionAsset actions = InputSystem.actions;
            if (actions == null)
            {
                Debug.LogError("[Pistol] No project-wide Input System actions are assigned: the pistol cannot be used.");
                return;
            }

            InputActionMap map = actions.FindActionMap("Player", throwIfNotFound: true);
            _attack = map.FindAction("Attack", throwIfNotFound: true);
            _aim = map.FindAction("Aim", throwIfNotFound: true);
            _reload = map.FindAction("Reload", throwIfNotFound: true);
            map.Enable();
        }

        public PistolInputFrame Read()
        {
            bool captured = FirstPersonLook.IsCursorCaptured;
            bool wasCaptured = _wasCaptured;
            _wasCaptured = captured;
            if (_attack == null || !captured)
            {
                return default;
            }

            return new PistolInputFrame
            {
                FirePressed = wasCaptured && _attack.WasPressedThisFrame(),
                AimHeld = _aim.IsPressed(),
                ReloadPressed = _reload.WasPressedThisFrame(),
                ReloadHeld = _reload.IsPressed(),
            };
        }
    }
}
