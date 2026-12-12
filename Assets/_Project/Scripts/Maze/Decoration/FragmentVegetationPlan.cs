using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// What grows in one fragment: pure data in region space, made by
    /// <see cref="VegetationPlanner"/> and turned into meshes by <see cref="VegetationMeshBuilder"/>.
    /// </summary>
    public sealed class FragmentVegetationPlan
    {
        public Vector2Int Coordinates { get; internal set; }

        public List<IvyLeaf> IvyLeaves { get; } = new List<IvyLeaf>(8192);

        public List<IvyStem> IvyStems { get; } = new List<IvyStem>(4096);

        public List<GroundPlant> GrassTufts { get; } = new List<GroundPlant>(4096);

        public List<GroundPlant> Ferns { get; } = new List<GroundPlant>(256);

        /// <summary>Clumps of reeds in and beside standing water; <see cref="GroundPlant.Cards"/> is the number of blades.</summary>
        public List<GroundPlant> Reeds { get; } = new List<GroundPlant>(256);

        /// <summary>Number of vines started (hanging, climbing and free).</summary>
        public int IvyStrands { get; internal set; }

        /// <summary>Sum of <see cref="GroundPlant.Cards"/> over the grass tufts.</summary>
        public int GrassCards { get; internal set; }

        /// <summary>Sum of <see cref="GroundPlant.Cards"/> over the ferns.</summary>
        public int FernFronds { get; internal set; }

        /// <summary>Sum of <see cref="GroundPlant.Cards"/> over the reed clumps.</summary>
        public int ReedBlades { get; internal set; }

        public void Clear()
        {
            IvyLeaves.Clear();
            IvyStems.Clear();
            GrassTufts.Clear();
            Ferns.Clear();
            Reeds.Clear();
            IvyStrands = 0;
            GrassCards = 0;
            FernFronds = 0;
            ReedBlades = 0;
        }

        /// <summary>Hash of everything planted; equal plans have equal hashes.</summary>
        public ulong ComputeChecksum()
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < IvyLeaves.Count; i++)
            {
                IvyLeaf leaf = IvyLeaves[i];
                hash = Mix(hash, leaf.Position);
                hash = Mix(hash, leaf.Axis);
                hash = Mix(hash, leaf.Normal);
                hash = Mix(hash, leaf.Size);
                hash = Mix(hash, leaf.Sprite + leaf.Sway + leaf.Random + leaf.FadeOrder);
            }

            for (int i = 0; i < IvyStems.Count; i++)
            {
                hash = Mix(hash, IvyStems[i].Start);
                hash = Mix(hash, IvyStems[i].End);
            }

            hash = Mix(hash, GrassTufts);
            hash = Mix(hash, Ferns);
            hash = Mix(hash, Reeds);
            return hash;
        }

        private static ulong Mix(ulong hash, List<GroundPlant> plants)
        {
            for (int i = 0; i < plants.Count; i++)
            {
                GroundPlant plant = plants[i];
                hash = Mix(hash, plant.Position);
                hash = Mix(hash, plant.Height);
                hash = Mix(hash, plant.Cards + plant.Spread);
                hash = Mix(hash, (float)plant.Seed);
            }

            return hash;
        }

        private static ulong Mix(ulong hash, Vector3 value)
        {
            return Mix(Mix(Mix(hash, value.x), value.y), value.z);
        }

        private static ulong Mix(ulong hash, float value)
        {
            unchecked
            {
                hash ^= (ulong)(long)System.BitConverter.DoubleToInt64Bits(value);
                hash *= 1099511628211UL;
                return hash;
            }
        }
    }
}
