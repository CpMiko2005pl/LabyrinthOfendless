using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Where the scene's origin lies in the endless world. The world re-centres itself on the
    /// player's region now and then, so scene positions stay small; whatever must not jump
    /// when that happens (noise, wind, anything that is a function of the place) works with
    /// the absolute position instead: scene position + <see cref="Offset"/>.
    /// <para>
    /// Shaders read the same value from the global vector <c>_LabyrinthOrigin</c>.
    /// </para>
    /// </summary>
    public static class WorldOrigin
    {
        private static readonly int s_originId = Shader.PropertyToID("_LabyrinthOrigin");

        /// <summary>
        /// Add this to a scene position to get the absolute position: metres from the corner
        /// of the home region. A whole number of region sizes; zero until the first shift.
        /// </summary>
        public static Vector3 Offset { get; private set; }

        /// <summary>Converts a scene position to an absolute one.</summary>
        public static Vector3 ToAbsolute(Vector3 scenePosition)
        {
            return scenePosition + Offset;
        }

        /// <summary>Called by the world with the scene position of the home region's corner.</summary>
        internal static void Publish(Vector3 homeCorner)
        {
            Offset = -homeCorner;
            Shader.SetGlobalVector(s_originId, new Vector4(Offset.x, Offset.y, Offset.z, 0f));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Publish(Vector3.zero);
        }
    }
}
