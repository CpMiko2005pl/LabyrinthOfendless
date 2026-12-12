using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The chamber dressing of one built fragment: the Props object under the fragment's root
    /// and the list of pooled pieces that stand on it. When the fragment is released, the
    /// pieces and the object itself go back to the pools of the <see cref="PropFragmentBuilder"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropFragment : MonoBehaviour
    {
        internal readonly List<PropInstance> Instances = new List<PropInstance>(16);

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Coordinates { get; internal set; }

        /// <summary>Pooled pieces in use here.</summary>
        public int InstanceCount => Instances.Count;

        public int PropCount { get; internal set; }

        public int PoolCount { get; internal set; }

        public int ColliderCount { get; internal set; }

        public int RendererCount { get; internal set; }

        public long Triangles { get; internal set; }

        internal void ResetCounts()
        {
            PropCount = 0;
            PoolCount = 0;
            ColliderCount = 0;
            RendererCount = 0;
            Triangles = 0;
        }
    }
}
