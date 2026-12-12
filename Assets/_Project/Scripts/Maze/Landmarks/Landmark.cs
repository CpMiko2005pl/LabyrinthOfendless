using UnityEngine;

namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>One landmark of a region. Pure data, made by <see cref="LandmarkPlanner"/>.</summary>
    public readonly struct Landmark
    {
        public Landmark(LandmarkKind kind, Vector3 position, float baseHeight, float height, float width, uint seed)
        {
            Kind = kind;
            Position = position;
            BaseHeight = baseHeight;
            Height = height;
            Width = width;
            Seed = seed;
        }

        public LandmarkKind Kind { get; }

        /// <summary>Where it stands, in region space, on the ground.</summary>
        public Vector3 Position { get; }

        /// <summary>Height of the wall a tower stands on, metres; zero for a tree.</summary>
        public float BaseHeight { get; }

        /// <summary>Height of its top above the ground, metres.</summary>
        public float Height { get; }

        /// <summary>Width of a tower's shaft or thickness of a tree's trunk at the ground, metres.</summary>
        public float Width { get; }

        /// <summary>Seed of its shape.</summary>
        public uint Seed { get; }

        public bool IsTower => Kind != LandmarkKind.GreatTree;
    }
}
