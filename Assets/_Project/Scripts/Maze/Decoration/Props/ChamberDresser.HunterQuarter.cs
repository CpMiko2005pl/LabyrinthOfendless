using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    public sealed partial class ChamberDresser
    {
        private bool InHunterQuarter => _region.Land == Core.LandKind.HunterQuarter;

        // Reserve room for the watch before small debris consumes all the free space.
        private void DressHunterRoom()
        {
            Vector2 near = _layout.Center + Direction(RandomYaw()) * 4f;
            bool lit = _litLights < MaxLitLights;
            if (AddNear(PropKind.HunterWatch, near, 7f, 1f, RandomYaw(), lit) && lit)
                _litLights++;
            AtWalls(PropKind.HunterStores, 2, .85f, 1f);
            AtWalls(PropKind.HunterTrophies, 1, .9f, 1f);
            AtWalls(PropKind.HunterStandard, 2, .9f, 1.1f);
        }

        private void DressHunterCorridors()
        {
            var decks = new HashSet<Vector2Int>();
            for (int y = 0; y < _region.NodesY; y++)
            for (int x = 0; x < _region.NodesX; x++)
            {
                var node = new Vector2Int(x, y);
                if (_region.GetChamberIndex(x, y) >= 0 || _region.IsHideout(x, y) ||
                    IsKeptClear(node) || NextToHideoutDoor(x, y)) continue;

                _rng = new MazeRandom(MazeHash.Combine(_region.Seed, 0x48554E54), x + y * _region.NodesX);
                int open = 0;
                MazeDirection face = default;
                int first = _rng.Range(0, 4);
                for (int i = 0; i < 4; i++)
                {
                    var side = (MazeDirection)((first + i) & 3);
                    if (_region.IsOpen(node, side)) open++;
                    else face = side;
                }

                if (open < 2 || open == 4) continue;
                int dx = MazeDirections.Dx(face), dy = MazeDirections.Dy(face);
                var tile = new Vector2Int(MazeMetrics.NodeToTile(x) + dx, MazeMetrics.NodeToTile(y) + dy);
                float height = _region.GetWallHeight(tile.x, tile.y);
                if (height < 3f) continue;
                Vector3 outward = MazeDirections.ToVector3(face);
                Vector3 edge = _region.GetNodeCenter(node) + outward * HalfCell;
                Quaternion rotation = Quaternion.LookRotation(-outward);
                _taken.Clear();
                if (open == 3)
                {
                    if (_rng.Chance(.6f))
                        QuarterProp(PropKind.HunterStandard, edge - outward * .32f, rotation, Vector3.one);
                    else
                        QuarterProp(PropKind.HunterDrape, edge - outward * .08f + Vector3.up * 4.2f, rotation, Vector3.one);
                    continue;
                }

                bool straight = !_region.IsOpen(node, (MazeDirection)(((int)face + 2) & 3));
                bool interior = x + dx >= 0 && x + dx < _region.NodesX && y + dy >= 0 && y + dy < _region.NodesY;
                bool scaffold = false;
                if (straight && interior && !Contains(_region.EnemySpawnNodes, node))
                {
                    float roll = _rng.NextFloat();
                    if (roll < .135f)
                    {
                        scaffold = true;
                        var kind = _rng.Chance(.65f) ? PropKind.HunterScaffold : PropKind.HunterLowScaffold;
                        QuarterProp(kind, edge - outward * .94f, rotation, new Vector3(.95f, height / 8f, .9f));
                    }
                    else if (roll < .225f && !_region.IsOnMainRoute(x, y))
                        QuarterProp(PropKind.HunterStakes, edge - outward * .72f, rotation, new Vector3(1f, 1f, 1.24f));
                }

                if (!interior || (!scaffold && !_rng.Chance(.075f)) || !decks.Add(tile)) continue;
                // The front rail overhangs the corridor. Only one deck may claim a shared wall.
                var deck = scaffold ? PropKind.HunterWalk :
                    (_rng.Chance(.42f) ? PropKind.HunterBreak : straight ? PropKind.HunterWalk : PropKind.HunterBend);
                QuarterProp(deck, edge + outward * .27f + Vector3.up * height, rotation, new Vector3(.97f, 1f, 1f));
            }
        }

        private void QuarterProp(PropKind kind, Vector3 at, Quaternion rotation, Vector3 scale)
        {
            var entry = PropCatalog.Get(kind);
            Vector3 size = Vector3.Scale(entry.Size, scale);
            var footprint = PropFootprint.FromBox(at + Vector3.up * (.5f * size.y), rotation, size);
            Place(kind, -1, at, rotation, scale, size, footprint, entry.Solid);
        }
    }
}