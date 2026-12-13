using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The dressing of Blade Mury (docs/krainy/blade_mury.md §5): bleached bone piles and
    /// chalk drifts at the wall feet, pale flowers among them, ossuary panels set flush
    /// into the wall faces, cloth strips hanging motionless, and in the chambers the
    /// sarcophagi and the shrine stele.
    /// <para>
    /// Nothing hard blocks the way: every corridor prop of this land is not solid (the
    /// panel stands in the wall, which gives the collision), they all keep to the wall
    /// feet, and the solid sarcophagi and stele stand only in chambers, clear of the
    /// usual zones. A straight corridor still keeps <see cref="PaleLane"/> free of
    /// anything solid, checked the Popielisko way. Dead ends end in bones. There is no
    /// cemetery chamber kind in the generator, so the sheet's cemetery boost has no
    /// chamber to key on; the plain chamber rates carry the landmarks (sheet §5 note).
    /// </para>
    /// </summary>
    public sealed partial class ChamberDresser
    {
        /// <summary>Width of the lane a straight corridor of Blade Mury keeps free of solid props, metres (sheet §5).</summary>
        public const float PaleLane = 1.6f;

        // How far the ossuary panel reaches behind the wall face, metres: the remade
        // models (muse27) carry real niches 0.37 m deep in a 0.42 m frame, so only
        // the 0.05 m back plate (plus a margin) sits in the wall and the frame
        // stands proud with the bones in shadow behind its front.
        private const float PanelInWall = 0.07f;

        // The cloth beam was modelled at 1.92 m; the built bounds stand on the ground
        // (1.33 m), so the strips are lifted until the beam is back where it was made.
        private const float ClothLift = 0.59f;

        private const int PaleSalt = 0x424C4144;

        private bool InBladeMury => _region.Land == Core.LandKind.BladeMury;

        // ---- Chambers ----

        // On top of what the chamber's kind brought: bones, dust and flowers at the
        // walls, panels in the wall faces, and now and then a sarcophagus or the stele.
        private void DressPaleChamber()
        {
            bool start = _layout.Chamber.Kind == ChamberKind.Start;
            bool cistern = _layout.Chamber.Kind == ChamberKind.Cistern;

            // The large heap: two rolls at a half (sheet §5, 0-2 per chamber).
            int large = (_rng.Chance(0.5f) ? 1 : 0) + (_rng.Chance(0.5f) ? 1 : 0);
            AtWalls(PropKind.BladeBonePileLarge, large, 0.85f, 1.1f);
            AtWalls(PropKind.BladeBonePileMedium, _rng.Range(1, 4), 0.85f, 1.15f);
            // The pale flowers are the land's motif (second look, muse27): nearly
            // twice the first-pass count, and more again around a sarcophagus.
            AtWalls(PropKind.BladePaleFlowers, _rng.Range(8, 15), 0.85f, 1.2f);
            AtWalls(PropKind.BladeDustDrift, _rng.Range(2, 5), 0.85f, 1.15f);
            if (_rng.Chance(0.5f))
            {
                InCorner(PropKind.BladeDustDrift, RandomRange(0.9f, 1.15f));
            }

            PalePanelsInChamber(_rng.Range(1, 4));
            PaleClothInChamber(_rng.Range(0, 3));

            if (start || cistern)
            {
                return;
            }

            // One sarcophagus at most, never open and closed together (sheet §5);
            // a sarcophagus draws its own ring of flowers along the same walls.
            if (_rng.Chance(0.35f))
            {
                AtWalls(PropKind.BladeSarcophagusClosed, 1, 0.95f, 1.05f);
                AtWalls(PropKind.BladePaleFlowers, _rng.Range(3, 6), 0.85f, 1.15f);
            }
            else if (_rng.Chance(0.25f))
            {
                AtWalls(PropKind.BladeSarcophagusOpen, 1, 0.95f, 1.05f);
                AtWalls(PropKind.BladePaleFlowers, _rng.Range(3, 6), 0.85f, 1.15f);
            }

            if (_rng.Chance(0.30f))
            {
                PaleSteleAtWall();
            }
        }

        // Ossuary panels flush in the chamber's wall faces, away from the doorways
        // (WallBehind refuses a point with no wall behind it).
        private void PalePanelsInChamber(int count)
        {
            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out _);
                    if (PalePanelOnFace(edge, inward, _layout.Chamber.Index))
                    {
                        break;
                    }
                }
            }
        }

        private void PaleClothInChamber(int count)
        {
            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out _);
                    if (PaleClothOnFace(edge, inward, _layout.Chamber.Index))
                    {
                        break;
                    }
                }
            }
        }

        // The stele against a chamber wall, its relief (+Z) facing into the room.
        private void PaleSteleAtWall()
        {
            Vector3 size = PropCatalog.Get(PropKind.BladeShrineStele).Size;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out _);
                var right = new Vector2(inward.y, -inward.x);
                float yaw = WallYaw(right) + RandomRange(-4f, 4f);
                Vector2 spot = edge + inward * (size.z * 0.5f + WallGap + 0.05f);
                if (TryAdd(PropKind.BladeShrineStele, new Vector3(spot.x, 0f, spot.y), yaw, 1f))
                {
                    return;
                }
            }
        }

        // ---- Corridors ----

        private void DressPaleCorridors()
        {
            for (int y = 0; y < _region.NodesY; y++)
            {
                for (int x = 0; x < _region.NodesX; x++)
                {
                    if (_region.GetChamberIndex(x, y) >= 0 || _region.IsHideout(x, y))
                    {
                        continue;
                    }

                    DressPaleNode(x, y);
                }
            }
        }

        private void DressPaleNode(int x, int y)
        {
            var node = new Vector2Int(x, y);
            if (IsKeptClear(node))
            {
                return;
            }

            _rng = new MazeRandom(MazeHash.Combine(_region.Seed, PaleSalt), x + y * _region.NodesX);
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

            // A dead end ends in bones: a medium or large heap, flowers in it (sheet §5).
            if (open == 1)
            {
                if (_rng.Chance(0.6f))
                {
                    PaleAgainstClosedWall(_rng.Chance(0.5f) ? PropKind.BladeBonePileMedium : PropKind.BladeBonePileLarge, x, y, openMask);
                }

                int flowers = _rng.Range(1, 4);
                for (int i = 0; i < flowers; i++)
                {
                    PaleAgainstClosedWall(PropKind.BladePaleFlowers, x, y, openMask);
                }

                return;
            }

            bool straight = open == 2 && (openMask == 0b0101 || openMask == 0b1010);
            if (straight)
            {
                Vector2 along = openMask == 0b0101 ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
                _bandAcross = new Vector2(along.y, -along.x);
                _bandSide = _rng.Chance(0.5f) ? 1f : -1f;
                _bandUsed = true;
            }

            // What lies at the wall feet and blocks nobody (sheet §5 rates per node).
            bool smallPile = _rng.Chance(0.35f);
            if (smallPile)
            {
                PaleAgainstClosedWall(PropKind.BladeBonePileSmall, x, y, openMask);
            }
            else if (_rng.Chance(0.12f))
            {
                PaleAgainstClosedWall(PropKind.BladeBonePileMedium, x, y, openMask);
            }

            // Flowers out of the bones: a pile in this node usually carries a
            // clump, and clumps also stand on their own a few to a corridor.
            if (smallPile && _rng.Chance(0.55f)) PaleAgainstClosedWall(PropKind.BladePaleFlowers, x, y, openMask);
            if (_rng.Chance(0.30f)) PaleAgainstClosedWall(PropKind.BladePaleFlowers, x, y, openMask);
            if (_rng.Chance(0.12f)) PaleAgainstClosedWall(PropKind.BladePaleFlowers, x, y, openMask);
            if (_rng.Chance(0.22f)) PaleAgainstClosedWall(PropKind.BladeDustDrift, x, y, openMask);
            if (_rng.Chance(0.10f)) PalePanelOnClosedWall(x, y, openMask);
            if (_rng.Chance(0.06f)) PaleClothOnClosedWall(x, y, openMask);
        }

        // A panel on one of the node's closed wall faces, never over a hideout's doorway.
        private void PalePanelOnClosedWall(int x, int y, int openMask)
        {
            int first = _rng.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                int d = (first + i) & 3;
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                Vector2 face = Out((MazeDirection)d);
                Vector2 along = new Vector2(-face.y, face.x);
                Vector3 size = PropCatalog.Get(PropKind.BladeOssuaryPanel).Size;
                float room = Mathf.Max(0f, HalfCell - size.x * 0.5f - 0.2f);
                Vector2 foot = _cellCentre + face * HalfCell + along * RandomRange(-room, room);
                if (PalePanelOnFace(foot, -face, -1))
                {
                    return;
                }
            }
        }

        private void PaleClothOnClosedWall(int x, int y, int openMask)
        {
            int first = _rng.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                int d = (first + i) & 3;
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                Vector2 face = Out((MazeDirection)d);
                Vector2 along = new Vector2(-face.y, face.x);
                Vector3 size = PropCatalog.Get(PropKind.BladeClothStrips).Size;
                float room = Mathf.Max(0f, HalfCell - size.x * 0.5f - 0.2f);
                Vector2 foot = _cellCentre + face * HalfCell + along * RandomRange(-room, room);
                if (PaleClothOnFace(foot, -face, -1))
                {
                    return;
                }
            }
        }

        // The panel set into the wall face at `foot`, front (+Z) along `inward`, the way
        // the forest sets a root piece but without a breach: of the model's depth
        // PanelInWall stays behind the face, the rest stands proud of it. Only the
        // visible part claims ground, so the wall itself gives the collision.
        private bool PalePanelOnFace(Vector2 foot, Vector2 inward, int chamber)
        {
            // Three ossuary variants share the frame size (muse27); the kind is
            // drawn here so chambers and corridors mix them in equal shares.
            PropKind kind = _rng.Range(0, 3) switch
            {
                0 => PropKind.BladeOssuaryPanel,
                1 => PropKind.BladeOssuaryPanelB,
                _ => PropKind.BladeOssuaryPanelC,
            };
            Vector3 size = PropCatalog.Get(kind).Size;
            if (chamber >= 0 && !WallBehind(foot, inward, size.x, size.y))
            {
                return false;
            }

            var right = new Vector2(inward.y, -inward.x);
            Quaternion rotation = Quaternion.Euler(0f, WallYaw(right), 0f);
            float visible = size.z - PanelInWall;
            Vector2 visibleCentre = foot + inward * (visible * 0.5f);
            var visibleSize = new Vector3(size.x, size.y, visible);
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(visibleCentre.x, size.y * 0.5f, visibleCentre.y), rotation, visibleSize);
            if (!PaleFaceFits(footprint, chamber))
            {
                return false;
            }

            Vector2 centre = foot + inward * (size.z * 0.5f - PanelInWall);
            Place(kind, chamber, new Vector3(centre.x, 0f, centre.y), rotation, Vector3.one, size, footprint, false);
            return true;
        }

        // The cloth strips on the wall face at `foot`: back to the wall, lifted so the
        // beam sits at the modelled 1.92 m and the hems hang clear of the floor. It
        // hangs on a closed face, never over an opening.
        private bool PaleClothOnFace(Vector2 foot, Vector2 inward, int chamber)
        {
            Vector3 size = PropCatalog.Get(PropKind.BladeClothStrips).Size;
            if (chamber >= 0 && !WallBehind(foot, inward, size.x, ClothLift + size.y))
            {
                return false;
            }

            var right = new Vector2(inward.y, -inward.x);
            Quaternion rotation = Quaternion.Euler(0f, WallYaw(right), 0f);
            Vector2 centre = foot + inward * (size.z * 0.5f - 0.02f);
            // The footprint claims only what stands proud of the face, like the panel's.
            float visible = size.z - 0.02f;
            Vector2 visibleCentre = foot + inward * (visible * 0.5f);
            var visibleSize = new Vector3(size.x, size.y, visible);
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(visibleCentre.x, ClothLift + size.y * 0.5f, visibleCentre.y), rotation, visibleSize);
            if (!PaleFaceFits(footprint, chamber))
            {
                return false;
            }

            Place(PropKind.BladeClothStrips, chamber, new Vector3(centre.x, ClothLift, centre.y), rotation, Vector3.one, size, footprint, false);
            return true;
        }

        // A wall-face footprint: in a corridor inside its node's cell, in a chamber
        // inside the room; always clear of what the place already has.
        private bool PaleFaceFits(in PropFootprint footprint, int chamber)
        {
            if (chamber < 0)
            {
                // No margin: a wall-face footprint ends exactly at the face, which is
                // the node's cell boundary.
                Vector2 min = _cellCentre - new Vector2(HalfCell, HalfCell);
                Vector2 max = _cellCentre + new Vector2(HalfCell, HalfCell);
                if (!footprint.IsInside(min, max))
                {
                    return false;
                }
            }
            else if (!footprint.IsInside(_layout.Min, _layout.Max))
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

            return true;
        }

        // A prop against one of the node's closed walls, never over a hideout's doorway.
        private void PaleAgainstClosedWall(PropKind kind, int x, int y, int openMask)
        {
            int first = _rng.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                int d = (first + i) & 3;
                if ((openMask & (1 << d)) != 0 || IsHideoutFace(x, y, (MazeDirection)d))
                {
                    continue;
                }

                PaleAgainstWall(kind, Out((MazeDirection)d));
                return;
            }
        }

        // A prop standing against the wall in direction `face`, its long side along it
        // (so a chalk drift lies stretched along the corridor).
        private void PaleAgainstWall(PropKind kind, Vector2 face)
        {
            PropCatalog.Entry entry = PropCatalog.Get(kind);
            Vector2 along = new Vector2(-face.y, face.x);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float scale = RandomRange(0.85f, 1.15f);
                Vector3 size = entry.Size * scale;
                bool longX = size.x >= size.z;
                float yaw = WallYaw(along) + (longX ? 0f : 90f) + RandomRange(-12f, 12f);
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                Vector2 extents = PropFootprint.FromBox(Vector3.zero, rotation, size).AxisAlignedExtents;
                float depth = Mathf.Abs(face.x) > 0.5f ? extents.x : extents.y;
                float reach = Mathf.Max(0f, HalfCell - (Mathf.Abs(face.x) > 0.5f ? extents.y : extents.x) - 0.3f);
                Vector2 spot = _cellCentre + face * (HalfCell - depth - WallGap - 0.05f) + along * RandomRange(-reach, reach);
                if (TryPlacePale(kind, spot, rotation, scale, size, entry))
                {
                    return;
                }
            }
        }

        private bool TryPlacePale(PropKind kind, Vector2 spot, Quaternion rotation, float scale, Vector3 size, PropCatalog.Entry entry)
        {
            PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, size.y * 0.5f, spot.y), rotation, size);
            if (!CorridorFits(footprint, entry.Solid))
            {
                return false;
            }

            if (entry.Solid && _bandUsed && !PaleLaneClear(footprint))
            {
                return false;
            }

            Place(kind, -1, new Vector3(spot.x, -entry.Sink * size.y, spot.y), rotation, Vector3.one * scale, size, footprint, entry.Solid);
            return true;
        }

        // Every corner of a solid prop on the band's side of the pale lane (sheet §5:
        // the 1.6 m lane down the middle stays clear).
        private bool PaleLaneClear(in PropFootprint footprint)
        {
            float limit = HalfCell - PaleLane;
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
