using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The regions a run has come to know and the version each of them is at: how many times
    /// the Shift has rebuilt it (<see cref="Generation.RegionData.Version"/>). A region that is
    /// not listed is at version 0. Safe to use from any thread: the streaming thread reads it
    /// when it generates a region.
    /// </summary>
    public sealed class RegionVersions
    {
        private readonly object _gate = new object();
        private readonly Dictionary<Vector2Int, int> _versions = new Dictionary<Vector2Int, int>(64);

        /// <summary>Regions known, at any version.</summary>
        public int Count
        {
            get
            {
                lock (_gate)
                {
                    return _versions.Count;
                }
            }
        }

        /// <summary>Changes every time a version is raised or the whole list is replaced.</summary>
        public int Revision { get; private set; }

        /// <summary>The version of a region; 0 for one never rebuilt.</summary>
        public int Get(Vector2Int region)
        {
            lock (_gate)
            {
                return _versions.TryGetValue(region, out int version) ? version : 0;
            }
        }

        /// <summary>True when the region is known to the run.</summary>
        public bool Knows(Vector2Int region)
        {
            lock (_gate)
            {
                return _versions.ContainsKey(region);
            }
        }

        /// <summary>Remembers that the run knows a region; its version stays as it is.</summary>
        public void Touch(Vector2Int region)
        {
            lock (_gate)
            {
                if (!_versions.ContainsKey(region))
                {
                    _versions.Add(region, 0);
                }
            }
        }

        /// <summary>Raises the version of a region by one and returns the new version.</summary>
        public int Bump(Vector2Int region)
        {
            lock (_gate)
            {
                _versions.TryGetValue(region, out int version);
                version++;
                _versions[region] = version;
                Revision++;
                return version;
            }
        }

        /// <summary>Sets the version of a region, for instance from a save.</summary>
        public void Set(Vector2Int region, int version)
        {
            lock (_gate)
            {
                _versions[region] = Mathf.Max(0, version);
                Revision++;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _versions.Clear();
                Revision++;
            }
        }

        /// <summary>Copies every known region with its version, sorted by row and then column, so the order never depends on history.</summary>
        public void CopyTo(List<KeyValuePair<Vector2Int, int>> into)
        {
            into.Clear();
            lock (_gate)
            {
                foreach (KeyValuePair<Vector2Int, int> pair in _versions)
                {
                    into.Add(pair);
                }
            }

            into.Sort((a, b) => Compare(a.Key, b.Key));
        }

        /// <summary>Copies the known regions, sorted like <see cref="CopyTo(List{KeyValuePair{Vector2Int, int}})"/>.</summary>
        public void CopyRegionsTo(List<Vector2Int> into)
        {
            into.Clear();
            lock (_gate)
            {
                foreach (Vector2Int region in _versions.Keys)
                {
                    into.Add(region);
                }
            }

            into.Sort(Compare);
        }

        /// <summary>Row first, then column.</summary>
        public static int Compare(Vector2Int a, Vector2Int b)
        {
            return a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
        }
    }
}
