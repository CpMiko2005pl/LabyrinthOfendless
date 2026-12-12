using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// One pooled piece of chamber dressing: a prop, a tree, a fire, a pool of water, a
    /// rubble mesh or the collider of a fallen block. It remembers its parts, so it can be
    /// refitted for another place when its fragment is released and a new one loads.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropInstance : MonoBehaviour
    {
        /// <summary>Which pool the instance belongs to.</summary>
        internal int PoolKey;

        /// <summary>Renderers that take the per-prop shading value.</summary>
        internal MeshRenderer[] Renderers;

        /// <summary>A mesh made for this instance alone and rewritten on reuse.</summary>
        internal Mesh OwnedMesh;

        /// <summary>The coarse level of <see cref="OwnedMesh"/>, where the piece has one (rubble).</summary>
        internal Mesh OwnedLowMesh;

        internal BoxCollider Box;
        internal CapsuleCollider Capsule;
        internal NavMeshObstacle Obstacle;
        internal LODGroup Lods;
        internal PropFire Fire;
        internal ParticleSystem Embers;

        // What the instance adds to the builder's counts while it is in use.
        internal int ColliderCount;
        internal int RendererCount;
        internal long Triangles;

        private void OnDestroy()
        {
            DestroyMesh(OwnedMesh);
            DestroyMesh(OwnedLowMesh);
            OwnedMesh = null;
            OwnedLowMesh = null;
        }

        private static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(mesh);
            }
            else
            {
                DestroyImmediate(mesh);
            }
        }
    }
}
