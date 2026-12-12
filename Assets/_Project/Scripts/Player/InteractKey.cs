using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Player
{
    /// <summary>The interact key (E), read where the Input System assembly is already referenced.</summary>
    public static class InteractKey
    {
        public static bool WasPressed => Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;

        public static bool IsPressed => Keyboard.current != null && Keyboard.current.eKey.isPressed;

        public static bool WasReleased => Keyboard.current != null && Keyboard.current.eKey.wasReleasedThisFrame;
    }
}
