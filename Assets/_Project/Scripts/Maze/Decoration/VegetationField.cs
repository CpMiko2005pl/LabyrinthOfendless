using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// What the vegetation asks about a place in a region: how much sky it sees, how far the
    /// nearest wall is, how mossy and damp it is and how much ivy, grass or fern it should
    /// carry. Every answer is a pure function of the region and the position, so a plan does
    /// not depend on the order in which fragments are planted. Safe to use from any thread.
    /// </summary>
    public sealed class VegetationField
    {
        private const int IvySalt = 0x49565920;
        private const int GrassSalt = 0x47524153;
        private const int FernSalt = 0x4645524E;
        private const int DampSalt = 0x44414D50;

        private const float ClumpSpacing = 1.3f;
        private const float ClumpMinRadius = 0.45f;
        private const float ClumpMaxRadius = 1.15f;
        private const float FaceProbe = 0.5f;
        private const int StartIvySteps = 14;
        private const float StartIvyBonus = 0.14f;
        private const float Lattice = FragmentMeshBuilder.MaxQuadSize;

        private readonly RegionData _region;
        private readonly VegetationSettings _settings;
        private readonly int _mossSeed;
        private readonly Vector2 _noiseOffset;
        private readonly int _ivySeed;
        private readonly int _grassSeed;
        private readonly int _fernSeed;
        private readonly int _dampSeed;
        private readonly float _ivyShift;

        public VegetationField(RegionData region, VegetationSettings settings)
        {
            _region = region ?? throw new System.ArgumentNullException(nameof(region));
            _settings = settings ?? VegetationSettings.Default;
            _mossSeed = FragmentMeshBuilder.MossSeed(region.WorldSeed);
            _noiseOffset = region.AbsoluteOrigin;
            _ivySeed = MazeHash.Combine(region.Seed, IvySalt);
            _grassSeed = MazeHash.Combine(region.Seed, GrassSalt);
            _fernSeed = MazeHash.Combine(region.Seed, FernSalt);
            _dampSeed = MazeHash.Combine(region.Seed, DampSalt);
            _ivyShift = Lands.LandProfiles.Of(region.Land).IvyThresholdShift;

            _pools = new Props.WaterPool[region.Chambers.Count];
            for (int i = 0; i < _pools.Length; i++)
            {
                _pools[i] = Props.WaterPool.ForChamber(region, region.Chambers[i]);
            }
        }

        private readonly Props.WaterPool[] _pools;

        /// <summary>
        /// True inside the basin of a cistern and within <paramref name="margin"/> metres of
        /// its rim; plants do not grow there.
        /// </summary>
        public bool IsInBasin(float x, float z, int chamberIndex, float margin)
        {
            if (chamberIndex < 0 || chamberIndex >= _pools.Length || _pools[chamberIndex] == null)
            {
                return false;
            }

            return _pools[chamberIndex].RimDistance(new Vector2(x, z)) > -margin;
        }

        public RegionData Region => _region;

        /// <summary>Seed for the random choices of the ivy.</summary>
        public int IvySeed => _ivySeed;

        /// <summary>Seed for the random choices of the grass.</summary>
        public int GrassSeed => _grassSeed;

        /// <summary>Seed for the random choices of the ferns.</summary>
        public int FernSeed => _fernSeed;

        // ---- Light ----

        /// <summary>
        /// Sky openness on the ground at a point of a floor tile, 0..1: the value the ground
        /// mesh interpolates there (FragmentMeshBuilder stores it per vertex of the 2 m lattice).
        /// </summary>
        public float GroundOpenness(float x, float z)
        {
            int cellX = Mathf.FloorToInt(x / Lattice);
            int cellZ = Mathf.FloorToInt(z / Lattice);
            float fx = x / Lattice - cellX;
            float fz = z / Lattice - cellZ;
            int x0 = cellX * (int)Lattice;
            int z0 = cellZ * (int)Lattice;
            int x1 = x0 + (int)Lattice;
            int z1 = z0 + (int)Lattice;

            float bottom = Mathf.Lerp(LatticeOpenness(x0, z0), LatticeOpenness(x1, z0), fx);
            float top = Mathf.Lerp(LatticeOpenness(x0, z1), LatticeOpenness(x1, z1), fx);
            return Mathf.Lerp(bottom, top, fz);
        }

        /// <summary>
        /// Sky openness on a wall face above a ground point, as the wall mesh stores it: the
        /// ground value at the foot rising to 1 at the top.
        /// </summary>
        public float WallOpenness(float groundOpenness, float y, float wallHeight)
        {
            return Mathf.Lerp(groundOpenness, 1f, wallHeight > 0f ? Mathf.Clamp01(y / wallHeight) : 1f);
        }

        // Openness at a point of the 2 m lattice: the mean over the floor tiles that touch it.
        private float LatticeOpenness(int xMetres, int zMetres)
        {
            AxisTiles(xMetres, out int ax, out int bx);
            AxisTiles(zMetres, out int az, out int bz);

            float sum = 0f;
            int count = 0;
            Accumulate(ax, az, ref sum, ref count);
            Accumulate(bx, az, ref sum, ref count);
            Accumulate(ax, bz, ref sum, ref count);
            Accumulate(bx, bz, ref sum, ref count);
            return count > 0 ? sum / count : 1f;
        }

        private void Accumulate(int tx, int ty, ref float sum, ref int count)
        {
            if (tx == int.MinValue || ty == int.MinValue || !_region.IsFloorTile(tx, ty))
            {
                return;
            }

            sum += _region.GetSkyOpenness(tx, ty);
            count++;
        }

        // Tiles whose closed range contains a whole-metre coordinate; see FragmentMeshBuilder.AxisTiles.
        private static void AxisTiles(int metres, out int a, out int b)
        {
            int pitch = (int)MazeMetrics.NodePitch;
            int thickness = (int)MazeMetrics.WallThickness;
            int node = Mathf.FloorToInt((float)metres / pitch);
            int rest = metres - node * pitch;
            if (rest == 0)
            {
                a = node * 2 - 1;
                b = node * 2;
            }
            else if (rest == thickness)
            {
                a = node * 2;
                b = node * 2 + 1;
            }
            else
            {
                a = rest < thickness ? node * 2 : node * 2 + 1;
                b = int.MinValue;
            }
        }

        // ---- Walls ----

        /// <summary>True when a tile blocks the ground: a wall, or anything outside the region.</summary>
        public bool IsSolid(int tileX, int tileY)
        {
            return !_region.IsFloorTile(tileX, tileY);
        }

        /// <summary>
        /// Distance from a point of a floor tile to the nearest wall around that tile, in
        /// metres, and the unit direction (x, z) away from it. Without a wall next to the tile
        /// the distance is <see cref="float.MaxValue"/> and the direction zero.
        /// </summary>
        public float WallDistance(float x, float z, out Vector2 away)
        {
            int tx = MazeMetrics.WorldToTile(x);
            int ty = MazeMetrics.WorldToTile(z);
            float left = x - MazeMetrics.TileMin(tx);
            float right = MazeMetrics.TileMax(tx) - x;
            float down = z - MazeMetrics.TileMin(ty);
            float up = MazeMetrics.TileMax(ty) - z;

            float best = float.MaxValue;
            away = Vector2.zero;

            bool west = IsSolid(tx - 1, ty);
            bool east = IsSolid(tx + 1, ty);
            bool south = IsSolid(tx, ty - 1);
            bool north = IsSolid(tx, ty + 1);

            if (west && left < best)
            {
                best = left;
                away = new Vector2(1f, 0f);
            }

            if (east && right < best)
            {
                best = right;
                away = new Vector2(-1f, 0f);
            }

            if (south && down < best)
            {
                best = down;
                away = new Vector2(0f, 1f);
            }

            if (north && up < best)
            {
                best = up;
                away = new Vector2(0f, -1f);
            }

            // A wall that only touches the tile at a corner.
            Corner(!west && !south && IsSolid(tx - 1, ty - 1), left, down, ref best, ref away);
            Corner(!east && !south && IsSolid(tx + 1, ty - 1), -right, down, ref best, ref away);
            Corner(!west && !north && IsSolid(tx - 1, ty + 1), left, -up, ref best, ref away);
            Corner(!east && !north && IsSolid(tx + 1, ty + 1), -right, -up, ref best, ref away);
            return best;
        }

        private static void Corner(bool solid, float dx, float dz, ref float best, ref Vector2 away)
        {
            if (!solid)
            {
                return;
            }

            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            if (distance < best)
            {
                best = distance;
                away = distance > 0.0001f ? new Vector2(dx, dz) / distance : Vector2.zero;
            }
        }

        /// <summary>
        /// Number of walls within <paramref name="reach"/> metres of a point of a floor tile,
        /// counting the four sides of the tile: 2 in a corner.
        /// </summary>
        public int WallsWithin(float x, float z, float reach)
        {
            int tx = MazeMetrics.WorldToTile(x);
            int ty = MazeMetrics.WorldToTile(z);
            int count = 0;
            if (IsSolid(tx - 1, ty) && x - MazeMetrics.TileMin(tx) < reach)
            {
                count++;
            }

            if (IsSolid(tx + 1, ty) && MazeMetrics.TileMax(tx) - x < reach)
            {
                count++;
            }

            if (IsSolid(tx, ty - 1) && z - MazeMetrics.TileMin(ty) < reach)
            {
                count++;
            }

            if (IsSolid(tx, ty + 1) && MazeMetrics.TileMax(ty) - z < reach)
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// True when a point lies on a wall face that looks along <paramref name="normal"/>
        /// (an axis direction): wall behind it at least <paramref name="y"/> high, floor in front.
        /// </summary>
        public bool IsOnWallFace(Vector3 point, Vector3 normal, float y)
        {
            int wallX = MazeMetrics.WorldToTile(point.x - normal.x * FaceProbe);
            int wallY = MazeMetrics.WorldToTile(point.z - normal.z * FaceProbe);
            if (!_region.IsWallTile(wallX, wallY) || y > _region.GetWallHeight(wallX, wallY))
            {
                return false;
            }

            return _region.IsFloorTile(
                MazeMetrics.WorldToTile(point.x + normal.x * FaceProbe),
                MazeMetrics.WorldToTile(point.z + normal.z * FaceProbe));
        }

        // ---- What grows where ----

        /// <summary>The moss noise of the wall and ground meshes at a position, roughly 0..1.</summary>
        public float Moss(float x, float y, float z)
        {
            return Mathf.Clamp01(FragmentMeshBuilder.MossNoise(_mossSeed, x + _noiseOffset.x, y, z + _noiseOffset.y));
        }

        /// <summary>How damp a place is, 0..1: slow noise, more in the shade and around cisterns.</summary>
        public float Dampness(float x, float z, float openness, int chamberIndex)
        {
            float damp = MazeHash.Fractal2(_dampSeed, x * (1f / 31f), z * (1f / 31f), 2);
            damp += (0.5f - openness) * 0.35f;
            if (chamberIndex >= 0 && _region.Chambers[chamberIndex].Kind == ChamberKind.Cistern)
            {
                damp += 0.3f;
            }

            return Mathf.Clamp01(damp);
        }

        /// <summary>The kind of the chamber a tile lies in, or null in a corridor or doorway.</summary>
        public ChamberKind? ChamberKindAt(int tileX, int tileY)
        {
            int index = _region.GetChamberIndexAtTile(tileX, tileY);
            return index >= 0 ? _region.Chambers[index].Kind : (ChamberKind?)null;
        }

        /// <summary>
        /// How overgrown with ivy a wall is at a point of its foot, 0 (bare) .. 1. Large
        /// sections stay at zero. Ivy follows the moss noise of the wall, likes shade, garden
        /// chambers and dead ends and avoids camps.
        /// </summary>
        /// <param name="frontTileX">The floor tile in front of the wall face.</param>
        public float IvyDensity(float x, float z, int frontTileX, int frontTileY, float wallHeight)
        {
            float patch = MazeHash.Fractal2(_ivySeed, x * (1f / 24f), z * (1f / 24f), 3);
            float moss = Moss(x, wallHeight * 0.5f, z);
            float shade = 1f - _region.GetSkyOpenness(frontTileX, frontTileY);
            float bonus = (moss - 0.5f) * 0.25f + (shade - 0.7f) * 0.1f;

            switch (ChamberKindAt(frontTileX, frontTileY))
            {
                case ChamberKind.Garden:
                    bonus += 0.26f;
                    break;
                case ChamberKind.Cistern:
                    bonus += 0.08f;
                    break;
                case ChamberKind.Rubble:
                    bonus += 0.05f;
                    break;
                case ChamberKind.Camp:
                    bonus -= 0.06f;
                    break;
                case ChamberKind.Start:
                    bonus -= 0.03f;
                    break;
            }

            if ((frontTileX & 1) == 1 && (frontTileY & 1) == 1 && _region.IsDeadEnd(frontTileX >> 1, frontTileY >> 1))
            {
                bonus += 0.12f;
            }

            // The first corridors the player walks set the tone: they are never quite bare.
            int steps = _region.GetPathSteps(frontTileX >> 1, frontTileY >> 1);
            if (steps >= 0 && steps < StartIvySteps)
            {
                bonus += StartIvyBonus * (1f - steps / (float)StartIvySteps);
            }

            return Smooth01((patch + bonus - _settings.IvyThreshold - _ivyShift) / _settings.IvyRamp);
        }

        /// <summary>Slow noise that breaks the grass into patches, 0..1.</summary>
        public float GrassPatch(float x, float z, float metresPerCell)
        {
            float scale = 1f / metresPerCell;
            return MazeHash.Fractal2(_grassSeed, x * scale, z * scale, 3);
        }

        /// <summary>
        /// How deep inside a clump of grass a point lies: 0 on bare ground, 1 in the middle of
        /// a clump. Clumps are discs scattered one per cell of <see cref="ClumpSpacing"/> metres.
        /// </summary>
        /// <param name="size">A number per clump, 0..1, larger for larger clumps.</param>
        public float GrassClump(float x, float z, out float size)
        {
            int cellX = Mathf.FloorToInt(x / ClumpSpacing);
            int cellZ = Mathf.FloorToInt(z / ClumpSpacing);
            float best = 0f;
            size = 0f;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    uint hash = MazeHash.Hash(_grassSeed + 104729, cellX + dx, cellZ + dz);
                    float centreX = (cellX + dx + (hash & 0xFF) * (1f / 255f)) * ClumpSpacing;
                    float centreZ = (cellZ + dz + ((hash >> 8) & 0xFF) * (1f / 255f)) * ClumpSpacing;
                    float clumpSize = ((hash >> 16) & 0xFF) * (1f / 255f);
                    float radius = Mathf.Lerp(ClumpMinRadius, ClumpMaxRadius, clumpSize);
                    float offsetX = x - centreX;
                    float offsetZ = z - centreZ;
                    float depth = 1f - Mathf.Sqrt(offsetX * offsetX + offsetZ * offsetZ) / radius;
                    if (depth > best)
                    {
                        best = depth;
                        size = clumpSize;
                    }
                }
            }

            return best;
        }

        // ---- Soil ----

        /// <summary>Soil weight at a wall foot of a corridor where its grass is thickest.</summary>
        public const float CorridorSoil = 0.5f;

        /// <summary>
        /// How much of the paving has gone under soil at a point of the 2 m lattice, 0..1: the
        /// value the ground mesh stores per vertex (uv1.x) and the ground shader turns into
        /// earth. It follows the rules by which <see cref="GroundCoverPlanner"/> plants grass,
        /// taken a little wider, so the grass stands on soil: all of a garden, the patches of
        /// the other chambers and, thinly, the wall feet of the corridors where tufts grow.
        /// It fades to nothing toward a doorway and is zero in the middle of a corridor, in a
        /// gateway and in the basin of a cistern.
        /// </summary>
        public float SoilWeight(int xMetres, int zMetres)
        {
            AxisTiles(xMetres, out int ax, out int bx);
            AxisTiles(zMetres, out int az, out int bz);

            int floor = 0;
            int inChamber = 0;
            int chamber = -1;
            bool wall = false;
            bool gate = false;
            VisitForSoil(ax, az, ref floor, ref inChamber, ref chamber, ref wall, ref gate);
            VisitForSoil(bx, az, ref floor, ref inChamber, ref chamber, ref wall, ref gate);
            VisitForSoil(ax, bz, ref floor, ref inChamber, ref chamber, ref wall, ref gate);
            VisitForSoil(bx, bz, ref floor, ref inChamber, ref chamber, ref wall, ref gate);
            if (floor == 0 || gate)
            {
                return 0f;
            }

            float x = xMetres;
            float z = zMetres;
            if (chamber < 0)
            {
                // A corridor: only the wall foot, where the tufts stand.
                if (!wall)
                {
                    return 0f;
                }

                float noise = GrassPatch(x, z, 6f) + (LatticeOpenness(xMetres, zMetres) - 0.25f) * 0.35f;
                return CorridorSoil * Smooth01((noise - 0.46f) / 0.18f);
            }

            Props.WaterPool pool = _pools[chamber];
            if (pool != null && pool.RimDistance(new Vector2(x, z)) > -0.01f)
            {
                return 0f;
            }

            ChamberKind kind = _region.Chambers[chamber].Kind;
            float weight;
            if (kind == ChamberKind.Garden)
            {
                weight = Mathf.Lerp(0.8f, 1f, Smooth01((GrassPatch(x, z, 7f) - 0.3f) / 0.25f));
                if (wall)
                {
                    weight *= 0.8f;
                }
            }
            else
            {
                // The patches of grass are narrower than the lattice in places: the soil takes
                // the thickest grass within a metre of the point.
                float patch = 0f;
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        patch = Mathf.Max(patch, GrassPatch(x + dx, z + dz, 8f));
                    }
                }

                weight = Smooth01((patch - 0.49f) / 0.12f) * ChamberGrass(kind) * 0.85f;
                if (wall)
                {
                    weight = Mathf.Max(weight, Smooth01((GrassPatch(x, z, 5f) - 0.38f) / 0.2f) * 0.45f);
                }
            }

            // Toward a doorway the soil thins out; the doorway itself is paved.
            return weight * inChamber / floor;
        }

        private void VisitForSoil(int tx, int ty, ref int floor, ref int inChamber, ref int chamber, ref bool wall, ref bool gate)
        {
            if (tx == int.MinValue || ty == int.MinValue)
            {
                return;
            }

            if (!_region.IsFloorTile(tx, ty))
            {
                wall = true;
                return;
            }

            floor++;
            gate |= _region.IsBoundaryTile(tx, ty);
            int index = _region.GetChamberIndexAtTile(tx, ty);
            if (index >= 0)
            {
                inChamber++;
                chamber = index;
            }
        }

        /// <summary>How readily grass breaks through the paving of a chamber that is not a garden.</summary>
        public static float ChamberGrass(ChamberKind kind)
        {
            switch (kind)
            {
                case ChamberKind.Courtyard: return 0.75f;
                case ChamberKind.Rubble: return 0.85f;
                case ChamberKind.Cistern: return 0.8f;
                case ChamberKind.Camp: return 0.45f;
                default: return 0.35f;
            }
        }

        /// <summary>The pool of a chamber, or null when it has none.</summary>
        public Props.WaterPool PoolOf(int chamberIndex)
        {
            return chamberIndex >= 0 && chamberIndex < _pools.Length ? _pools[chamberIndex] : null;
        }

        /// <summary>Slow noise for the height of the grass, 0..1; independent of <see cref="GrassPatch"/>.</summary>
        public float GrassHeightNoise(float x, float z)
        {
            return MazeHash.Fractal2(_grassSeed + 7919, x * (1f / 5f), z * (1f / 5f), 2);
        }

        /// <summary>Slow noise that breaks the ferns into groups, 0..1.</summary>
        public float FernPatch(float x, float z)
        {
            return MazeHash.Fractal2(_fernSeed, x * (1f / 9f), z * (1f / 9f), 2);
        }

        /// <summary>Smoothstep of a value that is already scaled to 0..1.</summary>
        public static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
