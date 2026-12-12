using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Lands;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The dressing of a forest land (<see cref="ForestDressing"/>): dead trees through the
    /// paving and leaning on the walls, fallen trunks, thin logs, stumps and dry branches, and
    /// roots that burst the walls with the blocks they pushed out lying around them.
    /// <para>
    /// The corridors stay passable: in a straight corridor everything solid keeps to one side
    /// of a node's cell and leaves a lane at least <see cref="CorridorLane"/> wide along the
    /// other wall; turns and junctions only get solid props against a closed wall; dead ends,
    /// crossings, gates, the start and the nodes of loot, hideouts and enemies get nothing
    /// solid. Solid props stay inside their node's cell, so the wall strips between cells are
    /// always clear. The trunks lying across a corridor are thin logs, low enough to step over
    /// and not solid. In the chambers the usual clear zones apply.
    /// </para>
    /// </summary>
    public sealed partial class ChamberDresser
    {
        /// <summary>Width of the lane a straight corridor keeps free of solid props along one wall, metres.</summary>
        public const float CorridorLane = 1.5f;

        private const int CorridorSalt = 0x464F5245;
        private const float HalfCell = MazeMetrics.CellSize * 0.5f;

        private readonly ForestDressing _forest;

        // ---- Corridors ----

        // The node being dressed: its middle, the directions of its walls and which side keeps the solid props.
        private Vector2 _cellCentre;
        private Vector2 _bandAcross;
        private float _bandSide;
        private bool _bandUsed;

        private void DressForestCorridors()
        {
            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < _region.NodesX; x++)
                {
                    if (_region.GetChamberIndex(x, y) >= 0 || _region.IsHideout(x, y))
                    {
                        continue;
                    }

                    DressCorridorNode(x, y);
                }
            }
        }

        private void DressCorridorNode(int x, int y)
        {
            var node = new Vector2Int(x, y);
            if (IsKeptClear(node))
            {
                return;
            }

            _rng = new MazeRandom(MazeHash.Combine(_region.Seed, CorridorSalt), x + y * _region.NodesX);
            _taken.Clear();
            _bandUsed = false;
            Vector3 centre3 = _region.GetNodeCenter(node);
            _cellCentre = new Vector2(centre3.x, centre3.z);

            bool enemy = Contains(_region.EnemySpawnNodes, node);
            float boost = NearEnemy(node) ? _forest.NearEnemyBoost : 1f;
            bool solid = !enemy && !NextToHideoutDoor(x, y);

            int openMask = 0;
            int open = 0;
            for (int d = 0; d < 4; d++)
            {
                if (_region.IsOpen(x, y, (MazeDirection)d))
                {
                    openMask |= 1 << d;
                    open++;
                }
            }

            // Roots on the closed faces (not over a hideout's doorway).
            for (int d = 0; d < 4; d++)
            {
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                if (_rng.Chance(Mathf.Min(0.9f, _forest.WallRoots * boost)))
                {
                    CorridorRoots(Out((MazeDirection)d), solid && open != 1);
                }
            }

            if (!solid || open == 1 || open == 4)
            {
                return;
            }

            bool straight = open == 2 && (openMask == 0b0101 || openMask == 0b1010);
            if (straight)
            {
                // Solid props keep to one wall; a lane runs along the other.
                Vector2 along = openMask == 0b0101 ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
                _bandAcross = new Vector2(along.y, -along.x);
                _bandSide = _rng.Chance(0.5f) ? 1f : -1f;
                _bandUsed = true;

                if (_rng.Chance(Mathf.Min(0.9f, _forest.CorridorTree * boost)))
                {
                    CorridorTree(along);
                }
                else if (_rng.Chance(_forest.FallenTrunk * boost))
                {
                    CorridorTrunk(along);
                }

                if (_rng.Chance(_forest.GroundWood))
                {
                    CorridorWood(along);
                }

                return;
            }

            // A turn: a tree in the outer corner, where its two closed walls meet, leaning into it.
            if (open == 2)
            {
                int closedA = -1;
                for (int d = 0; d < 4; d++)
                {
                    if ((openMask & (1 << d)) == 0 && (openMask & (1 << ((d + 1) & 3))) == 0)
                    {
                        closedA = d;
                    }
                }

                if (closedA >= 0 && _rng.Chance(Mathf.Min(0.9f, _forest.CorridorTree * 0.7f * boost)))
                {
                    CornerTree(Out((MazeDirection)closedA), Out((MazeDirection)((closedA + 1) & 3)));
                }
            }

            // A turn or a junction: other things only against the closed walls.
            for (int d = 0; d < 4; d++)
            {
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                Vector2 face = Out((MazeDirection)d);
                if (_rng.Chance(_forest.GroundWood * 0.6f))
                {
                    WoodAgainst(face, _rng.Chance(0.5f) ? (_rng.Chance(0.5f) ? PropKind.Stump : PropKind.StumpWide) : PropKind.Branches);
                }
            }
        }

        // A standing dead tree near one wall of a straight corridor, leaning on it, its crown
        // pressed along the corridor.
        private void CorridorTree(Vector2 along)
        {
            float h = RandomRange(5.5f, 9f);
            float fromWall = RandomRange(0.8f, 1.1f);
            Vector2 toWall = _bandAcross * _bandSide;
            Vector2 spot = _cellCentre + toWall * (HalfCell - fromWall) + along * RandomRange(-1f, 1f);
            float lean = Mathf.Clamp((fromWall - 0.3f + RandomRange(0f, 0.35f)) / h, 0.02f, 0.14f);
            AddShapedTree(spot, toWall, h, RandomRange(0.35f, 0.55f), lean, -1);
        }

        // A tree in the outer corner of a turn, leaning into the corner.
        private void CornerTree(Vector2 face, Vector2 other)
        {
            float h = RandomRange(5.5f, 8.5f);
            float fromWall = RandomRange(0.85f, 1.1f);
            Vector2 corner = _cellCentre + (face + other) * HalfCell;
            Vector2 spot = corner - (face + other) * fromWall;
            Vector2 lean = (face + other).normalized;
            AddShapedTree(spot, lean, h, RandomRange(0.45f, 0.65f), Mathf.Clamp((fromWall * 1.41f - 0.4f) / h, 0.02f, 0.12f), -1);
        }

        private bool AddShapedTree(Vector2 spot, Vector2 leanDirection, float h, float squeeze, float lean, int chamber)
        {
            Quaternion rotation = Quaternion.Euler(0f, WallYaw(leanDirection), 0f);
            var size = new Vector3(0.9f, h, 0.9f);
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, h * 0.5f, spot.y), rotation, size);
            if (chamber < 0 ? !CorridorFits(footprint, true) : !Fits(footprint, true, h, false))
            {
                return false;
            }

            Place(PropKind.DeadTree, chamber, new Vector3(spot.x, 0f, spot.y), rotation, DeadTreeMeshBuilder.ShapeScale(h, squeeze, lean), size, footprint, true);
            return true;
        }

        // A fallen trunk along one wall of a straight corridor, a little askew.
        private void CorridorTrunk(Vector2 along)
        {
            PropCatalog.Entry entry = PropCatalog.Get(PropKind.FallenTrunk);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float scale = RandomRange(0.75f, 0.9f);
                Vector3 size = entry.Size * scale;
                float yaw = WallYaw(along) + RandomRange(-12f, 12f) + (_rng.Chance(0.5f) ? 180f : 0f);
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector2 extents = PropFootprint.FromBox(Vector3.zero, rotation, size).AxisAlignedExtents;
                float half = Mathf.Abs(_bandAcross.x) > 0.5f ? extents.x : extents.y;
                Vector2 spot = _cellCentre + _bandAcross * (_bandSide * (HalfCell - half - WallGap - 0.05f)) + along * RandomRange(-0.15f, 0.15f);
                if (TryPlaceCorridor(PropKind.FallenTrunk, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        // A thin log lying across the corridor, a stump or a heap of branches by the wall.
        private void CorridorWood(Vector2 along)
        {
            float roll = _rng.NextFloat();
            if (roll < 0.45f)
            {
                ThinLogAcross(along);
                return;
            }

            Vector2 face = _bandAcross * _bandSide;
            PropKind kind = roll < 0.6f ? PropKind.Stump : roll < 0.72f ? PropKind.StumpWide : PropKind.Branches;
            WoodAgainst(face, kind);
        }

        private void ThinLogAcross(Vector2 along)
        {
            PropCatalog.Entry entry = PropCatalog.Get(PropKind.ThinLog);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float scale = RandomRange(0.9f, 1.2f) - attempt * 0.05f;
                float angle = RandomRange(48f, 78f) * (_rng.Chance(0.5f) ? 1f : -1f);
                Quaternion rotation = Quaternion.Euler(0f, WallYaw(along) + angle, 0f) * Quaternion.Euler(0f, 0f, RandomRange(-3f, 3f));
                Vector3 size = entry.Size * scale;
                Vector2 spot = _cellCentre + along * RandomRange(-1.2f, 1.2f) + _bandAcross * RandomRange(-0.3f, 0.3f);
                if (TryPlaceCorridor(PropKind.ThinLog, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        // A prop of a kind standing against the wall in direction `face`, its long side along it.
        private void WoodAgainst(Vector2 face, PropKind kind)
        {
            PropCatalog.Entry entry = PropCatalog.Get(kind);
            Vector2 along = new Vector2(-face.y, face.x);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float scale = RandomRange(0.85f, 1.1f);
                Vector3 size = entry.Size * scale;
                bool longX = size.x >= size.z;
                float yaw = WallYaw(along) + (longX ? 0f : 90f) + RandomRange(-12f, 12f);
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector2 extents = PropFootprint.FromBox(Vector3.zero, rotation, size).AxisAlignedExtents;
                float depth = Mathf.Abs(face.x) > 0.5f ? extents.x : extents.y;
                float reach = Mathf.Max(0f, HalfCell - (Mathf.Abs(face.x) > 0.5f ? extents.y : extents.x) - 0.3f);
                Vector2 spot = _cellCentre + face * (HalfCell - depth - WallGap - 0.05f) + along * RandomRange(-reach, reach);
                if (TryPlaceCorridor(kind, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        private bool TryPlaceCorridor(PropKind kind, Vector2 spot, Quaternion rotation, float scale, Vector3 size, PropCatalog.Entry entry)
        {
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, size.y * 0.5f, spot.y), rotation, size);
            if (!CorridorFits(footprint, entry.Solid))
            {
                return false;
            }

            Place(kind, -1, new Vector3(spot.x, -entry.Sink * size.y, spot.y), rotation, Vector3.one * scale, size, footprint, entry.Solid);
            return true;
        }

        // Inside the node's cell, clear of what the node already has and, when solid, on the
        // band's side of the lane (or against a wall of a turn or junction, which the caller keeps to).
        private bool CorridorFits(in PropFootprint footprint, bool solid)
        {
            var margin = new Vector2(WallGap, WallGap);
            Vector2 min = _cellCentre - new Vector2(HalfCell, HalfCell) + margin;
            Vector2 max = _cellCentre + new Vector2(HalfCell, HalfCell) - margin;
            if (!footprint.IsInside(min, max))
            {
                return false;
            }

            for (int i = 0; i < _taken.Count; i++)
            {
                if (footprint.Overlaps(_taken[i], OverlapMargin))
                {
                    return false;
                }
            }

            if (solid && _bandUsed)
            {
                // Every corner on the band's side of the lane.
                float limit = HalfCell - CorridorLane;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 corner = footprint.Center
                        + footprint.Axis * ((i & 1) == 0 ? footprint.HalfLength : -footprint.HalfLength)
                        + footprint.Side * ((i & 2) == 0 ? footprint.HalfWidth : -footprint.HalfWidth);
                    float across = Vector2.Dot(corner - _cellCentre, _bandAcross) * _bandSide;
                    if (across < -limit)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Roots burst out of the wall in direction `face`, with blocks they pushed out of it and
        // some that fell. Fallen blocks are only solid where solid props are allowed.
        private void CorridorRoots(Vector2 face, bool solidBlocks)
        {
            Vector2 along = new Vector2(-face.y, face.x);
            float width = RandomRange(1.6f, 3.4f);
            float offset = RandomRange(-1f, 1f) * Mathf.Max(0f, HalfCell - width * 0.5f - 0.1f);
            Vector2 foot = _cellCentre + face * HalfCell + along * offset;
            float height = RandomRange(1.4f, 3.2f);
            float depth = RandomRange(0.9f, 1.4f);
            AddRoots(foot, -face, width, height, depth, -1);

            bool solidHere = solidBlocks && (!_bandUsed || Vector2.Dot(face, _bandAcross) * _bandSide > 0.5f);
            WallBlocks(foot, -face, width, height, -1, solidHere);
        }

        private void AddRoots(Vector2 foot, Vector2 inward, float width, float height, float depth, int chamber)
        {
            // +Z of the roots out of the wall.
            Quaternion rotation = Quaternion.Euler(0f, WallYaw(new Vector2(inward.y, -inward.x)), 0f);
            var size = new Vector3(width, height, depth);
            Vector2 middle = foot + inward * (depth * 0.5f);
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(middle.x, height * 0.5f, middle.y), rotation, size);
            // Other things may lie over the roots: they claim no ground.
            _props.Add(new PropPlacement(PropKind.WallRoots, chamber, new Vector3(foot.x, 0f, foot.y), rotation, size, size, footprint, false, false, _rng.NextUInt()));
        }

        // Blocks pushed out of the wall face by the roots, and some fallen to its foot.
        private void WallBlocks(Vector2 foot, Vector2 inward, float width, float height, int chamber, bool solid)
        {
            Vector2 along = new Vector2(inward.y, -inward.x);
            float wallYaw = WallYaw(along);
            int pushed = _rng.Range(1, 4);
            for (int i = 0; i < pushed; i++)
            {
                var size = new Vector3(RandomRange(0.5f, 1f), RandomRange(0.3f, 0.55f), RandomRange(0.5f, 0.8f));
                float stickOut = RandomRange(0.08f, 0.28f);
                Vector2 spot = foot + along * RandomRange(-0.5f, 0.5f) * width + inward * (stickOut - size.z * 0.5f);
                Quaternion rotation = Quaternion.Euler(0f, wallYaw + RandomRange(-10f, 10f), 0f) * Quaternion.Euler(RandomRange(-10f, 10f), 0f, RandomRange(-12f, 12f));
                var centre = new Vector3(spot.x, RandomRange(0.35f, Mathf.Max(0.5f, height * 0.85f)), spot.y);
                _props.Add(new PropPlacement(PropKind.RubbleBlock, chamber, centre, rotation, Vector3.one, size, PropFootprint.FromBox(centre, rotation, size), false, false,
                    _rng.NextUInt()));
            }

            int fallen = _rng.Range(1, 4);
            for (int i = 0; i < fallen; i++)
            {
                var size = new Vector3(RandomRange(0.35f, 0.85f), RandomRange(0.22f, 0.5f), RandomRange(0.3f, 0.7f));
                if (!solid)
                {
                    size.y = Mathf.Min(size.y, 0.28f);
                }

                Quaternion rotation = Quaternion.Euler(0f, wallYaw + RandomRange(-35f, 35f), 0f) * Quaternion.Euler(RandomRange(-14f, 14f), 0f, RandomRange(-14f, 14f));
                Vector2 spot = foot + along * RandomRange(-0.6f, 0.6f) * width + inward * (size.z * 0.5f + RandomRange(0.1f, 0.9f));
                var centre = new Vector3(spot.x, HalfHeight(rotation, size) - size.y * RandomRange(0.1f, 0.25f), spot.y);
                PropFootprint footprint = PropFootprint.FromBox(centre, rotation, size);
                bool isSolid = Mathf.Max(size.x, size.z) >= 0.5f && size.y >= 0.3f;
                bool fits = chamber < 0 ? CorridorFits(footprint, isSolid) : Fits(footprint, isSolid, centre.y + HalfHeight(rotation, size), false);
                if (fits)
                {
                    Place(PropKind.RubbleBlock, chamber, centre, rotation, Vector3.one, size, footprint, isSolid);
                }
            }
        }

        // Start, gates and the nodes next to them, loot: left as they are.
        private bool IsKeptClear(Vector2Int node)
        {
            if (Near(node, _region.StartNode, 1) || Contains(_region.LootNodes, node))
            {
                return true;
            }

            for (int side = 0; side < 4; side++)
            {
                if (Near(node, _region.GetGateNode((MazeDirection)side), 1))
                {
                    return true;
                }
            }

            return false;
        }

        private bool NearEnemy(Vector2Int node)
        {
            var spawns = _region.EnemySpawnNodes;
            for (int i = 0; i < spawns.Count; i++)
            {
                if (Near(node, spawns[i], 2))
                {
                    return true;
                }
            }

            return false;
        }

        private bool NextToHideoutDoor(int x, int y)
        {
            for (int d = 0; d < 4; d++)
            {
                if (IsHideoutFace(x, y, (MazeDirection)d))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsHideoutFace(int x, int y, MazeDirection direction)
        {
            int tx = MazeMetrics.NodeToTile(x) + MazeDirections.Dx(direction);
            int ty = MazeMetrics.NodeToTile(y) + MazeDirections.Dy(direction);
            return _region.IsHideoutDoorTile(tx, ty) || _region.IsGateTile(tx, ty);
        }

        private static Vector2 Out(MazeDirection direction)
        {
            return new Vector2(MazeDirections.Dx(direction), MazeDirections.Dy(direction));
        }

        private static bool Near(Vector2Int a, Vector2Int b, int reach)
        {
            return Mathf.Abs(a.x - b.x) <= reach && Mathf.Abs(a.y - b.y) <= reach;
        }

        private static bool Contains(System.Collections.Generic.IReadOnlyList<Vector2Int> nodes, Vector2Int node)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] == node)
                {
                    return true;
                }
            }

            return false;
        }

        // ---- Chambers ----

        // On top of what the chamber's kind brought: dead trees (some leaning on the walls),
        // great root masses at the walls with the blocks they broke out, fallen trunks, logs,
        // stumps and branches, and roots up the walls.
        private void DressForestChamber()
        {
            // A cistern's basin takes its floor: only roots on its walls.
            bool start = _layout.Chamber.Kind == ChamberKind.Start;
            if (_layout.Chamber.Kind == ChamberKind.Cistern)
            {
                ChamberWallRoots(RandomRange(1.8f, 3.6f), RandomRange(1.6f, 3.5f), RandomRange(0.8f, 1.2f));
                return;
            }

            int trees = start ? 0 : Mathf.Clamp(Mathf.RoundToInt(_layout.Area / 100f * _forest.ChamberTreesPer100 * RandomRange(0.7f, 1.3f)), 1, 8);
            for (int i = 0; i < trees; i++)
            {
                if (_rng.Chance(0.45f))
                {
                    // Near a wall, leaning onto it.
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 _);
                    float fromWall = RandomRange(1f, 1.5f);
                    float h = RandomRange(6f, 10f);
                    AddShapedTree(edge + inward * fromWall, -inward, h, RandomRange(0.6f, 0.9f), Mathf.Clamp((fromWall - 0.25f) / h * RandomRange(0.85f, 1.1f), 0.02f, 0.16f),
                        _layout.Chamber.Index);
                }
                else
                {
                    float h = RandomRange(6.5f, 11f);
                    AddShapedTree(RandomInterior(2.5f), Direction(RandomYaw()), h, 1f, RandomRange(0f, 0.06f), _layout.Chamber.Index);
                }
            }

            if (!start)
            {
                int masses = _rng.Range(1, _forest.ChamberRootMasses + 1);
                for (int i = 0; i < masses; i++)
                {
                    ChamberRootMass();
                }

                int trunks = _rng.Range(0, 3);
                for (int i = 0; i < trunks; i++)
                {
                    AddNear(PropKind.FallenTrunk, RandomInterior(3f), 5f, RandomRange(0.85f, 1.15f), RandomYaw());
                }
            }

            int logs = _rng.Range(1, 4);
            for (int i = 0; i < logs; i++)
            {
                AddNear(PropKind.ThinLog, RandomInterior(1.5f), 4f, RandomRange(0.9f, 1.25f), RandomYaw());
            }

            AtWalls(_rng.Chance(0.5f) ? PropKind.Stump : PropKind.StumpWide, _rng.Range(0, 3), 0.85f, 1.15f);
            AtWalls(PropKind.Branches, _rng.Range(1, 4), 0.85f, 1.2f);

            int roots = Mathf.Clamp(Mathf.RoundToInt(_layout.Perimeter / 22f), 1, 6);
            for (int i = 0; i < roots; i++)
            {
                if (_rng.Chance(0.65f))
                {
                    ChamberWallRoots(RandomRange(1.8f, 3.6f), RandomRange(1.6f, 3.5f), RandomRange(1f, 1.6f));
                }
            }
        }

        // A great mound of roots against a wall, roots climbing the wall above it, blocks it
        // pushed out of the wall and blocks that fell.
        private void ChamberRootMass()
        {
            PropCatalog.Entry entry = PropCatalog.Get(PropKind.RootMass);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);
                if (NearDoor(edge, 4f))
                {
                    continue;
                }

                float scale = RandomRange(0.85f, 1.3f);
                Vector3 size = entry.Size * scale;
                float yaw = WallYaw(along) + RandomRange(-10f, 10f) + (_rng.Chance(0.5f) ? 180f : 0f);
                Vector2 spot = edge + inward * (size.z * 0.5f + WallGap + 0.05f);
                if (!TryAdd(PropKind.RootMass, new Vector3(spot.x, 0f, spot.y), yaw, scale))
                {
                    continue;
                }

                AddRoots(edge, inward, size.x * RandomRange(0.8f, 1.05f), RandomRange(2.4f, 4f), size.z * 0.85f, _layout.Chamber.Index);
                WallBlocks(edge + along * (RandomRange(-0.4f, 0.4f) * size.x), inward, size.x, 3f, _layout.Chamber.Index, true);
                LooseBlock(edge + inward * (size.z + 0.9f) + along * RandomRange(-1.5f, 1.5f), _rng.Chance(0.4f));
                return;
            }
        }

        private void ChamberWallRoots(float width, float height, float depth)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);
                if (NearDoor(edge, width * 0.5f + 1.5f) || _layout.EdgeDistance(edge + along * (width * 0.5f)) > 0.01f
                    || _layout.EdgeDistance(edge - along * (width * 0.5f)) > 0.01f)
                {
                    // Not over a door, and the whole knot on one wall (not round a corner).
                    continue;
                }

                AddRoots(edge, inward, width, height, depth, _layout.Chamber.Index);
                WallBlocks(edge, inward, width, height, _layout.Chamber.Index, true);
                return;
            }
        }

        private bool NearDoor(Vector2 point, float distance)
        {
            for (int i = 0; i < _layout.Doors.Count; i++)
            {
                if (Vector2.Distance(point, _layout.Doors[i].Edge) < distance + MazeMetrics.CellSize * 0.5f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
