using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>One straight piece of an ivy vine of a vegetation plan, in region space.</summary>
    public readonly struct IvyStem
    {
        public IvyStem(Vector3 start, Vector3 end, Vector3 wallNormal, float width, float startSway, float endSway,
            float openness, float along, bool free)
        {
            Start = start;
            End = end;
            WallNormal = wallNormal;
            Width = width;
            StartSway = startSway;
            EndSway = endSway;
            Openness = openness;
            Along = along;
            Free = free;
        }

        public Vector3 Start { get; }

        public Vector3 End { get; }

        /// <summary>Outward normal of the wall the vine grows on.</summary>
        public Vector3 WallNormal { get; }

        /// <summary>Thickness of the vine, in metres.</summary>
        public float Width { get; }

        public float StartSway { get; }

        public float EndSway { get; }

        public float Openness { get; }

        /// <summary>Distance of <see cref="Start"/> from the root of the vine, in metres.</summary>
        public float Along { get; }

        /// <summary>True for a strand that hangs in the air instead of clinging to the wall.</summary>
        public bool Free { get; }
    }
}
