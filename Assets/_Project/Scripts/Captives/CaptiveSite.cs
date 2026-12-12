using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>What the prisoner does once the player breaks the lock.</summary>
    public enum CaptiveFate
    {
        /// <summary>Walks with the player for a while and once draws the hunters off.</summary>
        Helps,

        /// <summary>Runs off, deeper into the labyrinth.</summary>
        Flees,

        /// <summary>Takes one thing out of the player's pockets and runs.</summary>
        Robs,
    }

    /// <summary>How the prisoner waits in the cage (existing clips of the animation library).</summary>
    public enum CaptivePose
    {
        /// <summary>Huddled on the planks (Crouch_Idle_Loop).</summary>
        Crouched,

        /// <summary>Standing at the bars, hands on them (Idle_Rail_Loop).</summary>
        AtBars,
    }

    /// <summary>
    /// A hunters' cage beside a lit camp fire, in region space. Its front (the door) faces the
    /// fire. Everything about it follows from the world seed, the region and the fire's node.
    /// </summary>
    public readonly struct CaptiveSite
    {
        public CaptiveSite(long id, Vector2Int region, Vector2Int fireNode, Vector3 fire, Vector3 position, float yaw,
            CaptiveFate fate, CaptivePose pose, int seed)
        {
            Id = id;
            Region = region;
            FireNode = fireNode;
            Fire = fire;
            Position = position;
            Yaw = yaw;
            Fate = fate;
            Pose = pose;
            Seed = seed;
        }

        /// <summary>Stable identity, in the <see cref="Core.WorldSpot.Id"/> layout with kind <see cref="CaptiveSites.SpotKind"/>.</summary>
        public long Id { get; }

        public Vector2Int Region { get; }

        /// <summary>The node the camp fire burns in.</summary>
        public Vector2Int FireNode { get; }

        /// <summary>The fire, on the floor, in region space.</summary>
        public Vector3 Fire { get; }

        /// <summary>Middle of the cage on the floor, in region space.</summary>
        public Vector3 Position { get; }

        /// <summary>Turn about the vertical, degrees: the cage's local +Z (its door) faces the fire.</summary>
        public float Yaw { get; }

        public CaptiveFate Fate { get; }

        public CaptivePose Pose { get; }

        /// <summary>Picks the prisoner's looks (<c>EnemyAppearance</c>) and its small choices.</summary>
        public int Seed { get; }

        public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

        /// <summary>The fragment the cage stands in.</summary>
        public Vector2Int Fragment => new Vector2Int(
            Mathf.FloorToInt(Position.x / MazeMetrics.FragmentSize), Mathf.FloorToInt(Position.z / MazeMetrics.FragmentSize));
    }
}
