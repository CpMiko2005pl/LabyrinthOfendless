using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// Places where Ono may appear: nodes of the player's region at a given walk along the
    /// corridors (breadth-first over open passages), never in a hideout room. The buffers are
    /// kept between calls, so a search allocates nothing once they have grown to the region.
    /// </summary>
    public sealed class OnoPlacement
    {
        private static readonly MazeDirection[] Directions =
        {
            MazeDirection.North, MazeDirection.East, MazeDirection.South, MazeDirection.West
        };

        private readonly List<Vector2Int> _found = new List<Vector2Int>(256);
        private int[] _steps = new int[0];
        private int[] _queue = new int[0];

        /// <summary>Nodes found by the last <see cref="Collect"/>.</summary>
        public IReadOnlyList<Vector2Int> Found => _found;

        /// <summary>
        /// Collects the nodes whose walk from <paramref name="start"/> lies between
        /// <paramref name="minMetres"/> and <paramref name="maxMetres"/>; returns how many.
        /// </summary>
        public int Collect(RegionData region, Vector2Int start, float minMetres, float maxMetres)
        {
            _found.Clear();
            if (region == null || !region.ContainsNode(start.x, start.y))
            {
                return 0;
            }

            int width = region.NodesX;
            int count = width * region.NodesY;
            if (_steps.Length < count)
            {
                _steps = new int[count];
                _queue = new int[count];
            }

            for (int i = 0; i < count; i++)
            {
                _steps[i] = -1;
            }

            int minSteps = Mathf.CeilToInt(minMetres / MazeMetrics.NodePitch);
            int maxSteps = Mathf.FloorToInt(maxMetres / MazeMetrics.NodePitch);
            int head = 0;
            int tail = 0;
            int first = start.y * width + start.x;
            _steps[first] = 0;
            _queue[tail++] = first;
            while (head < tail)
            {
                int index = _queue[head++];
                int x = index % width;
                int y = index / width;
                int steps = _steps[index];
                if (steps >= minSteps && !region.IsHideout(x, y))
                {
                    _found.Add(new Vector2Int(x, y));
                }

                if (steps >= maxSteps)
                {
                    continue;
                }

                for (int d = 0; d < Directions.Length; d++)
                {
                    MazeDirection direction = Directions[d];
                    if (!region.IsOpen(x, y, direction))
                    {
                        continue;
                    }

                    Vector2Int next = MazeDirections.Step(new Vector2Int(x, y), direction);
                    if (!region.ContainsNode(next.x, next.y))
                    {
                        continue;
                    }

                    int nextIndex = next.y * width + next.x;
                    if (_steps[nextIndex] >= 0)
                    {
                        continue;
                    }

                    _steps[nextIndex] = steps + 1;
                    _queue[tail++] = nextIndex;
                }
            }

            return _found.Count;
        }
    }
}
