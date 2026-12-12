using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// Draws the ravens instanced: four kinds (perched or flying, near or far model), each in
    /// batches of up to <see cref="BatchSize"/> birds, one <c>Graphics.RenderMeshInstanced</c> call
    /// a batch, with the pose of every bird in per-instance arrays. All arrays and property
    /// blocks are made once; nothing is allocated per frame.
    /// </summary>
    public sealed class RavenDrawer
    {
        public const int BatchSize = 128;
        public const int BatchesPerKind = 4;

        private static readonly int PoseId = Shader.PropertyToID("_RavenPose");
        private static readonly int Pose2Id = Shader.PropertyToID("_RavenPose2");

        private readonly Bucket[] _buckets = new Bucket[4];
        private readonly RavenLook _look;

        public RavenDrawer(RavenLook look)
        {
            _look = look;
            for (int i = 0; i < _buckets.Length; i++)
            {
                _buckets[i] = new Bucket();
            }
        }

        /// <summary>Draw calls issued last frame.</summary>
        public int Calls { get; private set; }

        /// <summary>Birds drawn last frame.</summary>
        public int Drawn { get; private set; }

        public void Begin()
        {
            for (int i = 0; i < _buckets.Length; i++)
            {
                _buckets[i].Count = 0;
            }
        }

        /// <summary>Adds a bird; false when the batches are full.</summary>
        public bool Add(bool flying, bool far, in Matrix4x4 matrix, Vector4 pose, Vector4 pose2)
        {
            Bucket bucket = _buckets[(flying ? 2 : 0) + (far ? 1 : 0)];
            int index = bucket.Count;
            if (index >= BatchSize * BatchesPerKind)
            {
                return false;
            }

            Batch batch = bucket.Batches[index / BatchSize];
            int slot = index % BatchSize;
            batch.Matrices[slot] = matrix;
            batch.Poses[slot] = pose;
            batch.Poses2[slot] = pose2;
            Vector3 p = new Vector3(matrix.m03, matrix.m13, matrix.m23);
            if (slot == 0)
            {
                batch.Min = p;
                batch.Max = p;
            }
            else
            {
                batch.Min = Vector3.Min(batch.Min, p);
                batch.Max = Vector3.Max(batch.Max, p);
            }

            bucket.Count++;
            return true;
        }

        public void Draw()
        {
            Calls = 0;
            Drawn = 0;
            for (int k = 0; k < _buckets.Length; k++)
            {
                Bucket bucket = _buckets[k];
                if (bucket.Count == 0)
                {
                    continue;
                }

                bool flying = k >= 2;
                bool far = (k & 1) == 1;
                Mesh mesh = flying ? (far ? _look.FlyingFar : _look.Flying) : (far ? _look.PerchedFar : _look.Perched);
                Material material = flying ? _look.FlyingMaterial : _look.PerchedMaterial;
                for (int b = 0; b * BatchSize < bucket.Count; b++)
                {
                    Batch batch = bucket.Batches[b];
                    int count = Mathf.Min(BatchSize, bucket.Count - b * BatchSize);
                    batch.Block.SetVectorArray(PoseId, batch.Poses);
                    batch.Block.SetVectorArray(Pose2Id, batch.Poses2);
                    var bounds = new Bounds((batch.Min + batch.Max) * 0.5f, batch.Max - batch.Min + Vector3.one * 1.5f);
                    var parameters = new RenderParams(material)
                    {
                        matProps = batch.Block,
                        worldBounds = bounds,
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = true,
                        layer = 0,
                    };
                    Graphics.RenderMeshInstanced(parameters, mesh, 0, batch.Matrices, count);
                    Calls++;
                    Drawn += count;
                }
            }
        }

        private sealed class Bucket
        {
            public readonly Batch[] Batches = new Batch[BatchesPerKind];
            public int Count;

            public Bucket()
            {
                for (int i = 0; i < Batches.Length; i++)
                {
                    Batches[i] = new Batch();
                }
            }
        }

        private sealed class Batch
        {
            public readonly Matrix4x4[] Matrices = new Matrix4x4[BatchSize];
            public readonly Vector4[] Poses = new Vector4[BatchSize];
            public readonly Vector4[] Poses2 = new Vector4[BatchSize];
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
            public Vector3 Min;
            public Vector3 Max;
        }
    }
}
