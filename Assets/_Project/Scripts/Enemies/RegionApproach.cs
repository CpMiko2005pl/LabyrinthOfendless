using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    // One reverse breadth-first search serves every resident. Only node indices survive a shift.
    public sealed class RegionApproach
    {
        private RegionData _region;
        private int[] _next;
        private int[] _queue;

        public bool Plan(RegionData region, Vector2Int target)
        {
            _region = null;
            if (!region.ContainsNode(target.x, target.y))
            {
                return false;
            }

            _region = region;
            int width = region.NodesX;
            int count = width * region.NodesY;
            if (_next == null || _next.Length != count)
            {
                _next = new int[count];
                _queue = new int[count];
            }

            System.Array.Fill(_next, -1);
            int root = target.y * width + target.x;
            _next[root] = root;
            _queue[0] = root;
            int tail = 1;
            for (int head = 0; head < tail; head++)
            {
                int index = _queue[head];
                var node = new Vector2Int(index % width, index / width);
                for (int d = 0; d < MazeDirections.Count; d++)
                {
                    var direction = (MazeDirection)d;
                    if (!region.IsOpen(node, direction))
                    {
                        continue;
                    }

                    Vector2Int neighbour = MazeDirections.Step(node, direction);
                    int id = neighbour.y * width + neighbour.x;
                    if (region.ContainsNode(neighbour.x, neighbour.y) && _next[id] < 0)
                    {
                        _next[id] = index;
                        _queue[tail++] = id;
                    }
                }
            }
            return true;
        }

        public bool TryAdvance(Vector2Int start, out Vector2Int waypoint)
        {
            waypoint = start;
            if (_region == null || !_region.ContainsNode(start.x, start.y))
            {
                return false;
            }

            int width = _region.NodesX;
            int index = start.y * width + start.x;
            if (_next[index] < 0 || _next[index] == index)
            {
                return false;
            }

            // At most 24 metres of corridors per local navigation request.
            for (int step = 0; step < 4; step++)
            {
                index = _next[index];
            }
            waypoint = new Vector2Int(index % width, index / width);
            return true;
        }
    }
}
