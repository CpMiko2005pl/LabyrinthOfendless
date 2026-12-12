using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// One tuft of grass or one fern of a vegetation plan. Its cards (blades or fronds) are
    /// derived from <see cref="Seed"/> when the mesh is built.
    /// </summary>
    public readonly struct GroundPlant
    {
        public GroundPlant(Vector3 position, float height, int cards, float spread, uint seed, float openness,
            Vector2 awayFromWall, float wallDistance, int chamberIndex)
        {
            Position = position;
            Height = height;
            Cards = cards;
            Spread = spread;
            Seed = seed;
            Openness = openness;
            AwayFromWall = awayFromWall;
            WallDistance = wallDistance;
            ChamberIndex = chamberIndex;
        }

        /// <summary>Where the plant stands on the ground, in region space.</summary>
        public Vector3 Position { get; }

        /// <summary>Height of the tallest blade, or length of the longest frond, in metres.</summary>
        public float Height { get; }

        /// <summary>Number of cards: each grass card carries a few blades, each fern card one frond.</summary>
        public int Cards { get; }

        /// <summary>Radius of the patch of ground the blades or fronds rise from, in metres.</summary>
        public float Spread { get; }

        public uint Seed { get; }

        /// <summary>Sky openness at the plant, 0..1, as the ground stores it.</summary>
        public float Openness { get; }

        /// <summary>Unit vector (x, z) pointing away from the nearest wall; zero in the open.</summary>
        public Vector2 AwayFromWall { get; }

        /// <summary>Distance to the nearest wall, in metres; large in the open.</summary>
        public float WallDistance { get; }

        /// <summary>Chamber the plant stands in, or -1 in a corridor or doorway.</summary>
        public int ChamberIndex { get; }
    }
}
