using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The NavMesh of the loaded part of the world. It is built from the wall and ground
    /// meshes of the loaded fragments (walls block, nobody walks on top of them) and brought
    /// up to date in the background whenever fragments come or go; only the tiles whose
    /// surroundings changed are built again. Props carve themselves out with obstacles.
    /// </summary>
    public sealed class WorldNavMesh : IDisposable
    {
        private const int WalkableArea = 0;
        private const int NotWalkableArea = 1;
        private const float MinSecondsBetweenBuilds = 0.25f;
        private const float BoundsBottom = -4f;
        private const float BoundsTop = 40f;

        private readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>(256);
        private readonly Stopwatch _buildWatch = new Stopwatch();
        private NavMeshBuildSettings _settings;
        private NavMeshData _data;
        private NavMeshDataInstance _instance;
        private AsyncOperation _build;
        private Vector3 _position;
        private bool _dirty;
        private double _nextStart;

        public WorldNavMesh()
        {
            _settings = NavMesh.GetSettingsByID(0);
            _settings.minRegionArea = 2f;
            _data = new NavMeshData(_settings.agentTypeID) { name = "MazeWorld NavMesh" };
            _instance = NavMesh.AddNavMeshData(_data, _position, Quaternion.identity);
        }

        /// <summary>The data the world's NavMesh lives in.</summary>
        public NavMeshData Data => _data;

        /// <summary>True while a build runs in the background.</summary>
        public bool IsBuilding => _build != null;

        /// <summary>True when the loaded fragments have changed since the last build started.</summary>
        public bool IsDirty => _dirty;

        /// <summary>Builds finished so far.</summary>
        public int BuildCount { get; private set; }

        /// <summary>Wall-clock time of the last finished build.</summary>
        public double LastBuildMilliseconds { get; private set; }

        /// <summary>The most the main thread ever spent starting a build.</summary>
        public double LongestStartMilliseconds { get; private set; }

        public int SourceCount => _sources.Count;

        /// <summary>The loaded fragments have changed; a build is wanted.</summary>
        public void MarkDirty()
        {
            _dirty = true;
        }

        /// <summary>
        /// Call every frame. Starts a background build when one is wanted and none is running;
        /// returns true on the frame a build has finished.
        /// </summary>
        /// <param name="fragments">The fragments that are loaded right now.</param>
        /// <param name="centre">Middle of the area to keep, in the scene.</param>
        /// <param name="halfExtent">Half the side of the area to keep, metres.</param>
        /// <param name="mayStart">False to finish the running build but start no new one.</param>
        public bool Update(IReadOnlyList<MazeFragment> fragments, Vector3 centre, float halfExtent, bool mayStart)
        {
            if (_build != null)
            {
                if (!_build.isDone)
                {
                    return false;
                }

                _build = null;
                BuildCount++;
                LastBuildMilliseconds = _buildWatch.Elapsed.TotalMilliseconds;
                return true;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (!_dirty || !mayStart || now < _nextStart)
            {
                return false;
            }

            long started = Stopwatch.GetTimestamp();
            _dirty = false;
            _nextStart = now + MinSecondsBetweenBuilds;
            CollectSources(fragments);
            _buildWatch.Restart();
            _build = NavMeshBuilder.UpdateNavMeshDataAsync(_data, _settings, _sources, Bounds(centre, halfExtent));
            LongestStartMilliseconds = Math.Max(LongestStartMilliseconds, (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency);
            return false;
        }

        /// <summary>Builds on the calling thread and returns when the NavMesh is up to date. For tests and tools.</summary>
        public void BuildNow(IReadOnlyList<MazeFragment> fragments, Vector3 centre, float halfExtent)
        {
            _dirty = false;
            CollectSources(fragments);
            NavMeshBuilder.UpdateNavMeshData(_data, _settings, _sources, Bounds(centre, halfExtent));
            BuildCount++;
        }

        /// <summary>
        /// The world has moved by <paramref name="offset"/>: the NavMesh moves with it, as it
        /// is. Must not be called while a build is running. Agents lose their footing for the
        /// moment and have to be warped to their new positions.
        /// </summary>
        public void Shift(Vector3 offset)
        {
            if (_build != null)
            {
                throw new InvalidOperationException("The NavMesh cannot move while it is being built.");
            }

            _instance.Remove();
            _position += offset;
            _data.position = _position;
            _instance = NavMesh.AddNavMeshData(_data, _position, Quaternion.identity);
        }

        public void Dispose()
        {
            _instance.Remove();
            if (_data != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(_data);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(_data);
                }

                _data = null;
            }
        }

        private Bounds Bounds(Vector3 centre, float halfExtent)
        {
            // Relative to the position of the data.
            var middle = new Vector3(centre.x - _position.x, (BoundsBottom + BoundsTop) * 0.5f, centre.z - _position.z);
            return new Bounds(middle, new Vector3(halfExtent * 2f, BoundsTop - BoundsBottom, halfExtent * 2f));
        }

        private void CollectSources(IReadOnlyList<MazeFragment> fragments)
        {
            _sources.Clear();
            for (int i = 0; i < fragments.Count; i++)
            {
                MazeFragment fragment = fragments[i];
                Matrix4x4 matrix = Matrix4x4.Translate(fragment.transform.position);
                if (fragment.HasGround)
                {
                    _sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Mesh,
                        sourceObject = fragment.GroundMesh,
                        transform = matrix,
                        area = WalkableArea,
                    });
                }

                // Block agents only. The first-person controller uses the unchanged floor collider.
                foreach (var room in fragment.Region.Chambers)
                {
                    if (room.Anomaly != Generation.AnomalyKind.Untouched || !fragment.NodeRange.Contains(room.CenterNode)) continue;
                    Vector3 centre = room.WorldCenter - fragment.Region.GetFragmentOrigin(fragment.Coordinates.x, fragment.Coordinates.y);
                    _sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.ModifierBox,
                        transform = matrix * Matrix4x4.Translate(centre),
                        size = new Vector3(room.WorldSize.x, 3f, room.WorldSize.y),
                        area = NotWalkableArea,
                    });
                }

                if (fragment.HasWalls)
                {
                    _sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.Mesh,
                        sourceObject = fragment.WallsMesh,
                        transform = matrix,
                        area = NotWalkableArea,
                    });
                }
            }
        }
    }
}
