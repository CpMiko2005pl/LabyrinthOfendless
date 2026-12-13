using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// A place in the endless world that means the same on every computer: the region and the
    /// position from its corner. Each computer keeps its own scene origin, so scene positions
    /// never travel.
    /// </summary>
    public readonly struct NetPosition
    {
        // One step of a 16-bit number is 7 mm along the ground and 2 mm up.
        private const float Margin = 24f;
        private const float Span = 480f;
        private const float Low = -40f;
        private const float Height = 120f;

        public NetPosition(Vector2Int region, Vector3 local)
        {
            Region = region;
            Local = local;
        }

        public Vector2Int Region { get; }

        public Vector3 Local { get; }

        public static NetPosition FromScene(Vector3 scene) => FromScene(scene, MazeWorld.Instance);

        public static NetPosition FromScene(Vector3 scene, MazeWorld world)
        {
            return world == null || world.Streamer == null
                ? new NetPosition(Vector2Int.zero, scene)
                : FromScene(scene, world.Streamer.OriginRegion, world.Streamer.Grid.PitchX, world.Streamer.Grid.PitchZ);
        }

        public static NetPosition FromScene(Vector3 scene, Vector2Int origin, float pitchX, float pitchZ)
        {
            int x = Mathf.FloorToInt(scene.x / pitchX);
            int z = Mathf.FloorToInt(scene.z / pitchZ);
            return new NetPosition(new Vector2Int(origin.x + x, origin.y + z), new Vector3(scene.x - x * pitchX, scene.y, scene.z - z * pitchZ));
        }

        public Vector3 ToScene() => ToScene(MazeWorld.Instance);

        public Vector3 ToScene(MazeWorld world)
        {
            return world == null || world.Streamer == null
                ? Local
                : ToScene(world.Streamer.OriginRegion, world.Streamer.Grid.PitchX, world.Streamer.Grid.PitchZ);
        }

        public Vector3 ToScene(Vector2Int origin, float pitchX, float pitchZ)
        {
            return new Vector3((Region.x - origin.x) * pitchX + Local.x, Local.y, (Region.y - origin.y) * pitchZ + Local.z);
        }

        public void Write(NetWriter writer)
        {
            writer.Short((short)Region.x).Short((short)Region.y)
                .UShort(Pack(Local.x + Margin, Span)).UShort(Pack(Local.y - Low, Height)).UShort(Pack(Local.z + Margin, Span));
        }

        public static NetPosition Read(NetReader reader)
        {
            int x = reader.Short();
            int y = reader.Short();
            float localX = reader.UShort() / 65535f * Span - Margin;
            float localY = reader.UShort() / 65535f * Height + Low;
            return new NetPosition(new Vector2Int(x, y), new Vector3(localX, localY, reader.UShort() / 65535f * Span - Margin));
        }

        private static ushort Pack(float value, float span) => (ushort)Mathf.RoundToInt(Mathf.Clamp01(value / span) * 65535f);
    }
}
