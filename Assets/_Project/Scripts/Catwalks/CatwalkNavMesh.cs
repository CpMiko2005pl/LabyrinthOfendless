using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// The hunters' own NavMesh surface over the wall crowns: a NavMeshData of the common agent type,
    /// apart from the world's (which keeps every crown out), built in the background from the decks of
    /// the catwalks that stand. Its polygons and the ladder links carry the <see cref="Area"/> area,
    /// which only hunters may walk (<see cref="CatwalkField"/> takes it out of everyone else's mask).
    /// Joined to the ground only by the ladders.
    /// </summary>
    public sealed class CatwalkNavMesh : IDisposable
    {
        /// <summary>The NavMesh area of the decks and ladders (index 3, the first free one; no name in the project).</summary>
        public const int Area = 3;

        public const int AreaMask = 1 << Area;

        private const float MinSecondsBetweenBuilds = 0.2f;
        private const float BoundsMargin = 3f;

        private readonly List<NavMeshBuildSource> _sources = new List<NavMeshBuildSource>(128);
        private NavMeshBuildSettings _settings;
        private NavMeshData _data;
        private NavMeshDataInstance _instance;
        private AsyncOperation _build;
        private Vector3 _position;
        private Vector3 _pendingShift;
        private bool _dirty;
        private double _nextStart;

        public CatwalkNavMesh()
        {
            _settings = BuildSettings();
        }

        private void Allocate()
        {
            _data = new NavMeshData(_settings.agentTypeID) { name = "Catwalk NavMesh" };
            _instance = NavMesh.AddNavMeshData(_data, _position, Quaternion.identity);
        }

        /// <summary>The common agent's settings; a deck is a strip under a metre wide once its edges are eroded.</summary>
        public static NavMeshBuildSettings BuildSettings()
        {
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.minRegionArea = 0.5f;
            return settings;
        }

        /// <summary>The agent radius the surface is built for: decks are made this much wider on each side.</summary>
        public float AgentRadius => _settings.agentRadius;

        public bool IsBuilding => _build != null;

        public int BuildCount { get; private set; }

        /// <summary>Builds started so far (<see cref="BuildCount"/> counts the finished ones).</summary>
        public int Starts { get; private set; }

        /// <summary>Raised on the frame a build has finished and the surface is in place.</summary>
        public event Action Built;

        public void MarkDirty()
        {
            _dirty = true;
        }

        /// <summary>
        /// Call every frame with the walkable boxes of every standing run (scene space). Starts a
        /// build when one is wanted and none runs.
        /// </summary>
        public void Update(IReadOnlyList<NavMeshBuildSource> boxes)
        {
            if (_dirty && boxes.Count == 0)
            {
                Dispose();
                return;
            }

            if (_build != null)
            {
                if (!_build.isDone)
                {
                    return;
                }

                _build = null;
                BuildCount++;
                ApplyShift();
                Built?.Invoke();
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (!_dirty || now < _nextStart)
            {
                return;
            }

            if (_data == null)
            {
                Allocate();
            }

            _dirty = false;
            _nextStart = now + MinSecondsBetweenBuilds;
            _sources.Clear();
            for (int i = 0; i < boxes.Count; i++)
            {
                _sources.Add(boxes[i]);
            }

            _build = NavMeshBuilder.UpdateNavMeshDataAsync(_data, _settings, _sources, LocalBounds());
            Starts++;
        }

        /// <summary>The world moved by <paramref name="offset"/>: the surface moves along (after a running build).</summary>
        public void Shift(Vector3 offset)
        {
            if (_data == null) return;
            _last.center += offset;
            _pendingShift += offset;
            if (_build == null)
            {
                ApplyShift();
            }
        }

        public void Dispose()
        {
            if (_build != null)
            {
                NavMeshBuilder.Cancel(_data);
                _build = null;
            }

            _sources.Clear();
            _dirty = false;
            _hasLast = false;
            _position = _pendingShift = Vector3.zero;
            _nextStart = 0;
            if (_data != null)
            {
                NavMesh.RemoveNavMeshData(_instance);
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

        /// <summary>A walkable box: <paramref name="centre"/> is the middle of the walking surface.</summary>
        public static NavMeshBuildSource Box(Vector3 centre, Quaternion rotation, float length, float width)
        {
            Vector3 middle = centre - rotation * Vector3.up * (CatwalkShape.DeckThickness * 0.5f);
            return new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.TRS(middle, rotation, Vector3.one),
                size = new Vector3(length, CatwalkShape.DeckThickness, width),
                area = Area,
            };
        }

        private void ApplyShift()
        {
            if (_data == null || _pendingShift == Vector3.zero)
            {
                return;
            }

            NavMesh.RemoveNavMeshData(_instance);
            _position += _pendingShift;
            _pendingShift = Vector3.zero;
            _data.position = _position;
            _instance = NavMesh.AddNavMeshData(_data, _position, Quaternion.identity);
        }

        // Round every source and round what the last build covered (a build only redoes the tiles in
        // its bounds: a run taken away must have its tiles emptied), relative to the data's position.
        private Bounds LocalBounds()
        {
            bool any = _hasLast;
            Bounds bounds = _last;
            for (int i = 0; i < _sources.Count; i++)
            {
                Vector3 centre = _sources[i].transform.GetColumn(3);
                float reach = _sources[i].size.magnitude * 0.5f + BoundsMargin;
                var box = new Bounds(centre, Vector3.one * reach * 2f);
                if (any)
                {
                    bounds.Encapsulate(box);
                }
                else
                {
                    bounds = box;
                    any = true;
                }
            }

            if (!any)
            {
                bounds = new Bounds(_position, Vector3.one);
            }

            // The next build must clear what this one makes.
            _hasLast = _sources.Count > 0;
            if (_hasLast)
            {
                _last = new Bounds(_sources[0].transform.GetColumn(3), Vector3.zero);
                for (int i = 0; i < _sources.Count; i++)
                {
                    Vector3 centre = _sources[i].transform.GetColumn(3);
                    float reach = _sources[i].size.magnitude * 0.5f + BoundsMargin;
                    _last.Encapsulate(new Bounds(centre, Vector3.one * reach * 2f));
                }
            }

            bounds.center -= _position;
            return bounds;
        }

        private Bounds _last;
        private bool _hasLast;
    }
}
