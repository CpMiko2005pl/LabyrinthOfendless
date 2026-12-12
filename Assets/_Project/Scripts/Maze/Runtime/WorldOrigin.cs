using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Where the scene's origin lies in the endless world. The world re-centres itself on the
    /// player's region now and then, so scene positions stay small. Whatever must not jump
    /// when that happens works with another position instead:
    /// <list type="bullet">
    /// <item>scene position + <see cref="Offset"/> is the absolute position, metres from the
    /// corner of the home region: for anything that measures how far the player has come;</item>
    /// <item>scene position + <see cref="PatternOffset"/> is the pattern position: for noise,
    /// wind and anything else that is a function of the place. It is the absolute position
    /// wrapped every <see cref="PatternRegions"/> regions, so it stays small as well; at the
    /// wrap, once in about 14 km of walking, patterns whose period does not divide the
    /// distance shift.</item>
    /// </list>
    /// Shaders read the pattern offset from the global vector <c>_LabyrinthOrigin</c>
    /// (Shaders/Include/LabyrinthOrigin.hlsl).
    /// </summary>
    public static class WorldOrigin
    {
        /// <summary>The pattern offset wraps after this many regions: 2^9 * 27 metres with regions of 384 m.</summary>
        public const int PatternRegions = 36;

        private static readonly int s_originId = Shader.PropertyToID("_LabyrinthOrigin");

        /// <summary>Add this to a scene position to get the absolute position. A whole number of regions; zero until the first shift.</summary>
        public static Vector3 Offset { get; private set; }

        /// <summary>Add this to a scene position to get the pattern position.</summary>
        public static Vector3 PatternOffset { get; private set; }

        /// <summary>Converts a scene position to an absolute one.</summary>
        public static Vector3 ToAbsolute(Vector3 scenePosition)
        {
            return scenePosition + Offset;
        }

        /// <summary>The pattern offset for an origin region: its coordinates wrapped to within half the period, in metres.</summary>
        public static Vector3 PatternOffsetFor(Vector2Int originRegion, float pitchX, float pitchZ)
        {
            return new Vector3(Wrap(originRegion.x) * pitchX, 0f, Wrap(originRegion.y) * pitchZ);
        }

        /// <summary>Called by the world when its origin has moved to another region.</summary>
        internal static void Publish(Vector2Int originRegion, float pitchX, float pitchZ)
        {
            Offset = new Vector3(originRegion.x * pitchX, 0f, originRegion.y * pitchZ);
            PatternOffset = PatternOffsetFor(originRegion, pitchX, pitchZ);
            Shader.SetGlobalVector(s_originId, new Vector4(PatternOffset.x, PatternOffset.y, PatternOffset.z, 0f));
        }

        private static int Wrap(int value)
        {
            int wrapped = ((value % PatternRegions) + PatternRegions) % PatternRegions;
            return wrapped > PatternRegions / 2 ? wrapped - PatternRegions : wrapped;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Publish(Vector2Int.zero, 0f, 0f);
        }
    }
}
