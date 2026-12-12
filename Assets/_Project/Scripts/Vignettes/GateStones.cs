using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>Which gates of a region have a counting stone (<see cref="GateStone"/>), from the <see cref="GateLedger"/>.</summary>
    public static class GateStones
    {
        private const int Salt = 0x47415445; // "GATE"

        private static readonly Dictionary<Vector2Int, int> s_counts = new Dictionary<Vector2Int, int>();

        public static void Pick(RegionData region, GateLedger ledger, List<GateStone> into)
        {
            into.Clear();
            if (region == null || ledger == null)
            {
                return;
            }

            ledger.GatesFrom(region.WorldSeed, region.Coordinates, s_counts);
            foreach (KeyValuePair<Vector2Int, int> gate in s_counts)
            {
                Vector2Int step = gate.Key - region.Coordinates;
                if (!TrySide(step, out MazeDirection side))
                {
                    continue;
                }

                Vector2Int node = region.GetGateNode(side);
                uint hash = MazeHash.Hash(region.WorldSeed, region.Coordinates.x, region.Coordinates.y, Salt + (int)side);
                long id = ((long)hash << 32) | (uint)((int)side << 24) | (uint)(region.Version & 0xFFFFFF);
                into.Add(new GateStone(id, region.Coordinates, side, node, gate.Value, (hash & 1) != 0));
            }
        }

        private static bool TrySide(Vector2Int step, out MazeDirection side)
        {
            for (int d = 0; d < MazeDirections.Count; d++)
            {
                var direction = (MazeDirection)d;
                if (MazeDirections.Dx(direction) == step.x && MazeDirections.Dy(direction) == step.y)
                {
                    side = direction;
                    return true;
                }
            }

            side = default;
            return false;
        }
    }
}
