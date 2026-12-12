using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// One prop as the chamber dressing planned it, in region space. For a scanned model the
    /// position is the middle of its base; for a rubble block or drum it is the centre of its box.
    /// </summary>
    public readonly struct PropPlacement
    {
        public PropPlacement(PropKind kind, int chamber, Vector3 position, Quaternion rotation, Vector3 scale,
            Vector3 size, PropFootprint footprint, bool solid, bool lit, uint seed)
        {
            Kind = kind;
            Chamber = chamber;
            Position = position;
            Rotation = rotation;
            Scale = scale;
            Size = size;
            Footprint = footprint;
            Solid = solid;
            Lit = lit;
            Seed = seed;
        }

        public PropKind Kind { get; }

        /// <summary>Index of the chamber it belongs to.</summary>
        public int Chamber { get; }

        public Vector3 Position { get; }

        public Quaternion Rotation { get; }

        /// <summary>Scale applied to the model; for a rubble block (1, 1, 1).</summary>
        public Vector3 Scale { get; }

        /// <summary>Size in metres after scaling, in the prop's own frame (x, height, z).</summary>
        public Vector3 Size { get; }

        public PropFootprint Footprint { get; }

        /// <summary>Solid props get a collider on the Prop layer and carve the NavMesh.</summary>
        public bool Solid { get; }

        /// <summary>A fire pit with a burning fire.</summary>
        public bool Lit { get; }

        /// <summary>Drives the small choices made when the prop is built (shape, tint, sound).</summary>
        public uint Seed { get; }

        /// <summary>Highest point above the ground, metres.</summary>
        public float Top
        {
            get
            {
                if (PropCatalog.IsRubble(Kind))
                {
                    Vector3 half = Size * 0.5f;
                    float reach = 0f;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                        reach = Mathf.Max(reach, (Rotation * corner).y);
                    }

                    return Position.y + reach;
                }

                return Position.y + Size.y;
            }
        }
    }
}
