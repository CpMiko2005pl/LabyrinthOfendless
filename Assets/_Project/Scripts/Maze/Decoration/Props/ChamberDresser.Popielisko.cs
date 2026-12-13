using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The dressing of Popielisko (docs/krainy/popielisko.md §4): ash drifts against the
    /// walls, glowing ember beds at their feet, charred beams leaning and fallen, scorched
    /// stumps and trunks, a burnt cart and furniture in the chambers, the cultists' brazier
    /// in the inhabited ones and a burnt gate frame once or twice a region.
    /// <para>
    /// The corridors stay passable the forest way, but the free lane is wider: solid props
    /// in a straight corridor keep to one wall and leave <see cref="AshLane"/> clear along
    /// the other; turns and junctions only take a stump against a closed wall; dead ends,
    /// crossings, gates, the start and the nodes of loot, hideouts and enemies get nothing
    /// solid. The drifts, ember beds, fallen beams and the scorched trunk are not solid, so
    /// they may lie in the lane like the thin logs of the forest. A lit cult brazier counts
    /// against the region's light budget (<see cref="MaxLitLights"/>) like any brazier; the
    /// ember beds only glow and are never lights.
    /// </para>
    /// </summary>
    public sealed partial class ChamberDresser
    {
        /// <summary>Width of the lane a straight corridor of Popielisko keeps free of solid props, metres (sheet §4).</summary>
        public const float AshLane = 1.6f;

        private const int AshSalt = 0x41534845;

        // Burnt gate frames are a region's landmarks: at most two (sheet §4).
        private int _ashGateFrames;

        private bool InPopielisko => _region.Land == Core.LandKind.Popielisko;

        // The three ember variants (second look pass): the long fissure twice as
        // often as the smouldering pile and the cracked hearth patch.
        private PropKind AshEmberKind()
        {
            switch (_rng.Range(0, 4))
            {
                case 2: return PropKind.AshEmberPile;
                case 3: return PropKind.AshEmberFissure;
                default: return PropKind.AshEmberStrip;
            }
        }

        // ---- Chambers ----

        // On top of what the chamber's kind brought: ash and embers everywhere, the burnt
        // household things in the lived-in rooms.
        private void DressAshenChamber()
        {
            bool start = _layout.Chamber.Kind == ChamberKind.Start;
            bool cistern = _layout.Chamber.Kind == ChamberKind.Cistern;

            AtWalls(PropKind.AshDriftSmall, _rng.Range(1, 4), 0.85f, 1.2f);
            AtWalls(PropKind.AshDriftMedium, _rng.Range(0, 3), 0.85f, 1.15f);
            if (_rng.Chance(0.5f))
            {
                InCorner(PropKind.AshDriftLarge, RandomRange(0.85f, 1.1f));
            }

            int embers = _rng.Range(2, 4);
            for (int i = 0; i < embers; i++)
            {
                AtWalls(AshEmberKind(), 1, 0.8f, 1.15f);
            }

            if (start || cistern)
            {
                return;
            }

            AtWalls(PropKind.AshBeamFallen, _rng.Range(1, 3), 0.85f, 1.1f);
            AtWalls(PropKind.AshBurntCart, 1, 0.9f, 1.05f, 0.35f);
            AtWalls(PropKind.AshBurntFurniture, 1, 0.9f, 1.05f, 0.5f);
            AtWalls(PropKind.AshScorchedStump, 1, 0.85f, 1.1f, 0.4f);
            AtWalls(PropKind.AshFallenTrunk, 1, 0.85f, 1.1f, 0.35f);

            // The inhabited chambers are where the cult holds its rites: one brazier,
            // burning only while the region's light budget lasts.
            if (_layout.Chamber.Kind == ChamberKind.Camp)
            {
                bool lit = _litLights < MaxLitLights;
                Vector2 near = _layout.Center + Direction(RandomYaw()) * 3f;
                if (AddNear(PropKind.AshCultBrazier, near, 5f, 1f, RandomYaw(), lit) && lit)
                {
                    _litLights++;
                }
            }

            if (_ashGateFrames < 2 && _layout.Area >= 80f && _rng.Chance(0.25f))
            {
                int before = _props.Count;
                AtWalls(PropKind.AshGateFrame, 1, 1f, 1f);
                if (_props.Count > before)
                {
                    _ashGateFrames++;
                }
            }
        }

        // ---- Corridors ----

        private void DressAshenCorridors()
        {
            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < _region.NodesX; x++)
                {
                    if (_region.GetChamberIndex(x, y) >= 0 || _region.IsHideout(x, y))
                    {
                        continue;
                    }

                    DressAshenNode(x, y);
                }
            }
        }

        private void DressAshenNode(int x, int y)
        {
            var node = new Vector2Int(x, y);
            if (IsKeptClear(node))
            {
                return;
            }

            _rng = new MazeRandom(MazeHash.Combine(_region.Seed, AshSalt), x + y * _region.NodesX);
            _taken.Clear();
            _bandUsed = false;
            Vector3 centre3 = _region.GetNodeCenter(node);
            _cellCentre = new Vector2(centre3.x, centre3.z);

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

            if (open == 4)
            {
                return;
            }

            // What lies on the floor and blocks nobody (sheet §4 rates per node).
            if (_rng.Chance(0.35f)) AshAgainstClosedWall(PropKind.AshDriftSmall, x, y, openMask);
            if (_rng.Chance(0.18f)) AshAgainstClosedWall(PropKind.AshDriftMedium, x, y, openMask);
            if (_rng.Chance(0.04f)) AshAgainstClosedWall(PropKind.AshDriftLarge, x, y, openMask);
            if (_rng.Chance(0.10f)) AshAgainstClosedWall(AshEmberKind(), x, y, openMask);
            if (_rng.Chance(0.05f)) AshAgainstClosedWall(PropKind.AshFallenTrunk, x, y, openMask);

            bool straight = open == 2 && (openMask == 0b0101 || openMask == 0b1010);
            if (_rng.Chance(0.07f))
            {
                if (straight)
                {
                    AshBeamAcross(openMask == 0b0101 ? new Vector2(0f, 1f) : new Vector2(1f, 0f));
                }
                else
                {
                    AshAgainstClosedWall(PropKind.AshBeamFallen, x, y, openMask);
                }
            }

            bool solid = !Contains(_region.EnemySpawnNodes, node) && !NextToHideoutDoor(x, y);
            if (!solid || open == 1)
            {
                return;
            }

            if (straight)
            {
                Vector2 along = openMask == 0b0101 ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
                _bandAcross = new Vector2(along.y, -along.x);
                _bandSide = _rng.Chance(0.5f) ? 1f : -1f;
                _bandUsed = true;

                if (_rng.Chance(0.16f)) AshBeamLeanAtBand();
                if (_rng.Chance(0.06f)) AshAgainstWall(PropKind.AshScorchedStump, _bandAcross * _bandSide);
                return;
            }

            // A turn or a junction: only a stump against a closed wall.
            if (_rng.Chance(0.06f)) AshAgainstClosedWall(PropKind.AshScorchedStump, x, y, openMask);
        }

        // A prop against one of the node's closed walls, never over a hideout's doorway.
        private void AshAgainstClosedWall(PropKind kind, int x, int y, int openMask)
        {
            int first = _rng.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                int d = (first + i) & 3;
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                AshAgainstWall(kind, Out((MazeDirection)d));
                return;
            }
        }

        // A prop standing against the wall in direction `face`, its long side along it
        // (the forest's WoodAgainst, through the wider ash lane).
        private void AshAgainstWall(PropKind kind, Vector2 face)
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
                if (TryPlaceAshen(kind, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        // The leaning rafters on the band's wall of a straight corridor. The model leans
        // toward its -Z (measured on the mesh: the tops sit 0.95 m toward -Z of the centre,
        // the feet 0.37 m toward +Z), so its +Z faces out into the corridor and the feet
        // stand about 1.2 m from the wall face the tops rest on.
        private void AshBeamLeanAtBand()
        {
            PropCatalog.Entry entry = PropCatalog.Get(PropKind.AshBeamLean);
            Vector2 face = _bandAcross * _bandSide;
            Vector2 along = new Vector2(-face.y, face.x);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float scale = RandomRange(0.9f, 1.05f);
                Vector3 size = entry.Size * scale;
                Quaternion rotation = Quaternion.Euler(0f, RandomRange(-6f, 6f), 0f)
                    * Quaternion.LookRotation(new Vector3(-face.x, 0f, -face.y));
                float reach = Mathf.Max(0f, HalfCell - size.x * 0.5f - 0.3f);
                Vector2 spot = _cellCentre + face * (HalfCell - size.z * 0.5f - WallGap - 0.05f)
                    + along * RandomRange(-reach, reach);
                if (TryPlaceAshen(PropKind.AshBeamLean, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        // Fallen beams lying flat across a straight corridor, low enough to step over.
        private void AshBeamAcross(Vector2 along)
        {
            PropCatalog.Entry entry = PropCatalog.Get(PropKind.AshBeamFallen);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float scale = RandomRange(0.85f, 1.05f) - attempt * 0.04f;
                Vector3 size = entry.Size * scale;
                float angle = RandomRange(55f, 85f) * (_rng.Chance(0.5f) ? 1f : -1f);
                Quaternion rotation = Quaternion.Euler(0f, WallYaw(along) + angle, 0f);
                Vector2 spot = _cellCentre + along * RandomRange(-1f, 1f);
                if (TryPlaceAshen(PropKind.AshBeamFallen, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        private bool TryPlaceAshen(PropKind kind, Vector2 spot, Quaternion rotation, float scale, Vector3 size, PropCatalog.Entry entry)
        {
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, size.y * 0.5f, spot.y), rotation, size);
            if (!CorridorFits(footprint, entry.Solid))
            {
                return false;
            }

            if (entry.Solid && _bandUsed && !AshLaneClear(footprint))
            {
                return false;
            }

            Place(kind, -1, new Vector3(spot.x, -entry.Sink * size.y, spot.y), rotation, Vector3.one * scale, size, footprint, entry.Solid);
            return true;
        }

        // Every corner of a solid prop on the band's side of the ash lane, wider than the
        // forest's (CorridorFits already kept CorridorLane; this is the stricter sheet line).
        private bool AshLaneClear(in PropFootprint footprint)
        {
            float limit = HalfCell - AshLane;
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

            return true;
        }
    }
}
