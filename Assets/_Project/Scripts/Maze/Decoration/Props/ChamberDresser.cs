using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Plans the dressing of every chamber of a region from the region data alone, so the
    /// same seed always gives the same props. Each kind of chamber gets its own character:
    /// boulders and stones against the walls, piles of fallen wall blocks at the wall foot
    /// (a field of them in a rubble chamber), dead trees in courtyards and gardens, a fire
    /// with seats, bedrolls, torches and crates in a camp, a pool in a cistern. Some rubble
    /// fields are boneyards (bones, skulls, chains with manacles, gibbet cages) and some small
    /// courtyards are execution yards; the great courtyard holds a well, a veiled statue with
    /// braziers before it. Torches burn on both sides of every gate. Solid props keep clear of the
    /// doors, of the nodes the game uses (start, gate, loot, enemy spawns), of a lane along the
    /// main route and from every door to the middle, and of thick grass and ferns they would
    /// be lower than.
    /// </summary>
    public sealed class ChamberDresser
    {
        /// <summary>Gap left between a prop and the wall it stands against, metres.</summary>
        public const float WallGap = 0.04f;

        /// <summary>Most lit fire pits a region gets.</summary>
        public const int MaxLitFires = 12;

        /// <summary>Most burning braziers, torches and lamps a region gets, gates included.</summary>
        public const int MaxLitLights = 72;

        /// <summary>Height of the base of a wall torch above the floor; its head burns half a metre higher.</summary>
        public const float TorchHeight = 1.72f;

        /// <summary>Share of rubble chambers that are boneyards.</summary>
        public const float BoneyardChance = 0.4f;

        /// <summary>Share of the smaller courtyards that are execution yards with hanging cages.</summary>
        public const float GallowsChance = 0.3f;

        // The piers of a gatehouse (FragmentMeshBuilder.AddGateway): a metre wide beside the
        // opening and standing 0.6 m proud of the boundary wall on both faces.
        private const float GatePierWidth = 1f;
        private const float GatePierDepth = 0.6f;

        private const int Salt = 0x44524553;
        private const float OverlapMargin = 0.04f;

        private readonly RegionData _region;
        private readonly GroundCoverEstimate _cover;
        private readonly List<PropPlacement> _props = new List<PropPlacement>(1024);
        private readonly List<WaterPool> _pools = new List<WaterPool>(4);
        private readonly List<PropFootprint> _taken = new List<PropFootprint>(128);

        private ChamberLayout _layout;
        private WaterPool _pool;
        private MazeRandom _rng;
        private int _litFires;
        private int _litLights;

        private ChamberDresser(RegionData region)
        {
            _region = region;
            _cover = new GroundCoverEstimate(region);
        }

        /// <summary>Plans the props of every chamber of the region.</summary>
        public static RegionDressing Plan(RegionData region)
        {
            var dresser = new ChamberDresser(region);

            // The gates first, so their torches always get a light from the budget.
            dresser.DressGates();
            for (int i = 0; i < region.Chambers.Count; i++)
            {
                dresser.Dress(region.Chambers[i]);
            }

            return new RegionDressing(region, dresser._props, dresser._pools);
        }

        private void Dress(Chamber chamber)
        {
            _layout = new ChamberLayout(_region, chamber);
            _rng = new MazeRandom(MazeHash.Combine(_region.Seed, Salt), chamber.Index);
            _taken.Clear();
            _pool = null;

            switch (chamber.Kind)
            {
                case ChamberKind.Start:
                    DressStart();
                    break;
                case ChamberKind.Courtyard:
                    DressCourtyard();
                    break;
                case ChamberKind.Garden:
                    DressGarden();
                    break;
                case ChamberKind.Rubble:
                    if (_rng.Chance(BoneyardChance))
                    {
                        DressBoneyard();
                    }
                    else
                    {
                        DressRubble();
                    }

                    break;
                case ChamberKind.Cistern:
                    DressCistern();
                    break;
                case ChamberKind.Camp:
                    DressCamp();
                    break;
            }
        }

        // ---- Chamber kinds ----

        // The small room the player wakes in: a few stones, firewood, perhaps a cold fire.
        private void DressStart()
        {
            AtWalls(PropKind.Branches, 1, 0.9f, 1.1f);
            if (_rng.Chance(0.5f))
            {
                InCorner(PropKind.Crate, 1f);
            }

            if (_rng.Chance(0.4f))
            {
                AddFirePit(_layout.Center, 3f, false);
            }

            // Somebody slept here before.
            if (_rng.Chance(0.55f))
            {
                AtWalls(_rng.Chance(0.6f) ? PropKind.Bedroll : PropKind.BedrollRolled, 1, 1f, 1f);
            }

            ScatterStones(4, 0.4f);
        }

        // A paved square around a dead tree, with boulders, some fallen blocks and sometimes a fire.
        private void DressCourtyard()
        {
            bool great = _layout.Area > 1600f;
            if (great)
            {
                DressGreatCourtyard();
            }
            else
            {
                AddTree(_layout.Center, 8.5f, 2f, 4f);
            }

            int boulders = Mathf.Clamp(Mathf.RoundToInt(_layout.Perimeter / 22f), 2, 6);
            for (int i = 0; i < boulders; i++)
            {
                if (_rng.Chance(0.4f))
                {
                    InCorner(RandomBoulder(), RandomRange(0.9f, 1.4f));
                }
                else
                {
                    AtWalls(RandomBoulder(), 1, 0.9f, 1.4f);
                }
            }

            if (great)
            {
                CoverBoulders(2);
            }

            int piles = Mathf.Clamp(Mathf.RoundToInt(_layout.Perimeter / 30f), 1, 4);
            for (int i = 0; i < piles; i++)
            {
                RubblePile(0.8f);
            }

            if (_rng.Chance(0.45f))
            {
                AtWalls(_rng.Chance(0.5f) ? PropKind.Stump : PropKind.StumpWide, 1, 0.9f, 1.1f, 0.6f);
            }

            if (_rng.Chance(0.35f))
            {
                AtWalls(PropKind.DeadTrunk, 1, 0.9f, 1.3f, 0.3f);
            }

            if (_rng.Chance(0.35f))
            {
                AddFirePit(RandomInterior(3f), 5f, _rng.Chance(0.4f));
            }

            if (!great && _rng.Chance(GallowsChance))
            {
                // An execution yard: cages hanging from the walls, bones below them.
                int cages = _rng.Range(1, 3);
                for (int i = 0; i < cages; i++)
                {
                    HangingCage(true);
                }

                ChainsOnWalls(_rng.Range(1, 3));
            }

            ScatterStones(Mathf.RoundToInt(_layout.Perimeter / (great ? 6f : 8f)), 0.5f);
        }

        // The great square: a veiled statue near the middle looking toward the way most walkers
        // come in, with a brazier on each side before it, a well, three dead trees, a fallen
        // column, a gibbet cage and more rubble.
        private void DressGreatCourtyard()
        {
            Vector2 statue = PlaceStatue(_layout.Center, 7f, out Vector2 facing);
            if (!float.IsNaN(statue.x))
            {
                float front = WallYaw(facing);
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? 1f : -1f;
                    Vector2 spot = statue + Direction(front + side * RandomRange(42f, 58f)) * RandomRange(2.2f, 2.6f);
                    AddBrazier(spot, 0.6f, _rng.Chance(0.8f));
                }

                ScatterBones(statue + facing * 1.9f, 1.2f, _rng.Range(1, 4));
            }

            // The well on the far side of the square from the statue.
            Vector2 away = float.IsNaN(statue.x) ? RandomInterior(6f) : _layout.Center + (_layout.Center - statue).normalized * RandomRange(7f, 11f);
            if (AddNear(PropKind.Well, away, 7f, RandomRange(0.95f, 1.05f), RandomYaw()))
            {
                Vector2 well = _taken[_taken.Count - 1].Center;
                AddNear(PropKind.Bucket, well + Direction(RandomYaw()) * 1.3f, 0.6f, 1f, RandomYaw());
            }

            for (int i = 0; i < 3; i++)
            {
                AddTree(RandomInterior(5f), i == 0 ? 11f : 7.5f, i == 0 ? 2.5f : 1.5f, 6f);
            }

            FallenColumn(RandomInterior(5f));
            if (_rng.Chance(0.6f))
            {
                FallenColumn(RandomInterior(5f));
            }

            HangingCage(_rng.Chance(0.6f));
            if (_rng.Chance(0.5f))
            {
                AtWalls(PropKind.CageFallen, 1, 1f, 1f);
            }

            for (int i = 0; i < 3; i++)
            {
                LooseBlock(RandomInterior(4f), false);
            }
        }

        // Tall grass with a dead tree, stumps, a fallen trunk and dry branches.
        private void DressGarden()
        {
            if (_rng.Chance(0.6f))
            {
                AddTree(RandomInterior(4f), 7.5f, 1.5f, 6f);
            }

            AtWalls(_rng.Chance(0.5f) ? PropKind.Stump : PropKind.StumpWide, 1, 0.9f, 1.15f, 1f);
            if (_rng.Chance(0.65f))
            {
                AddNear(PropKind.FallenTrunk, RandomInterior(4f), 6f, RandomRange(0.9f, 1.1f), RandomYaw());
            }

            AtWalls(PropKind.Branches, _rng.Range(1, 3), 0.9f, 1.2f);
            if (_rng.Chance(0.4f))
            {
                AtWalls(PropKind.DeadTrunk, 1, 1f, 1.4f, 0.4f);
            }

            AtWalls(RandomBoulder(), _rng.Range(1, 3), 0.8f, 1.3f);
            ScatterStones(Mathf.RoundToInt(_layout.Perimeter / 12f), 0.3f);
        }

        // A field of fallen wall blocks: piles along the walls, big blocks out in the open as
        // cover, boulders and loose stones.
        private void DressRubble()
        {
            int piles = Mathf.RoundToInt(_layout.Perimeter / 6f);
            for (int i = 0; i < piles; i++)
            {
                RubblePile(1f);
            }

            int blocks = Mathf.RoundToInt(_layout.Area / 45f) + 2;
            for (int i = 0; i < blocks; i++)
            {
                LooseBlock(RandomInterior(2f), true);
            }

            int boulders = Mathf.Clamp(Mathf.RoundToInt(_layout.Area / 120f) + 1, 2, 6);
            AtWalls(RandomBoulder(), boulders / 2, 0.9f, 1.4f);
            CoverBoulders(boulders - boulders / 2);

            if (_rng.Chance(0.15f))
            {
                AddFirePit(RandomInterior(3f), 5f, true);
            }

            ScatterStones(Mathf.RoundToInt(_layout.Perimeter / 5f), 0.6f);
        }

        // A pool over most of the floor, boulders and a few blocks at the walls, a bucket and
        // stones along the shore.
        private void DressCistern()
        {
            _pool = WaterPool.ForChamber(_region, _layout.Chamber);
            if (_pool != null)
            {
                _pools.Add(_pool);
            }

            AtWalls(RandomBoulder(), _rng.Range(2, 4), 0.9f, 1.4f);
            RubblePile(0.7f);
            if (_rng.Chance(0.6f))
            {
                AddNear(PropKind.Bucket, ShorePoint(), 3f, 1f, RandomYaw());
            }

            if (_rng.Chance(0.3f))
            {
                AtWalls(PropKind.Ladder, 1, 1f, 1f);
            }

            AtWalls(PropKind.Branches, 1, 0.9f, 1.1f);

            // Stones along the rim, on the steps and a few out in the water.
            int shore = Mathf.RoundToInt(_layout.Perimeter / 6f);
            for (int i = 0; i < shore; i++)
            {
                PropKind kind = _rng.Chance(0.12f) ? PropKind.StoneRow : PropKind.Rock;
                AddNear(kind, ShorePoint(), 1.2f, kind == PropKind.Rock ? RandomRange(1f, 1.8f) : RandomRange(0.8f, 1.2f), RandomYaw());
            }

            ScatterStones(Mathf.RoundToInt(_layout.Perimeter / 10f), 0.5f);
        }

        // A fire with seats around it, crates against a wall, a bucket, a ladder, firewood and
        // now and then a lamp left by the fire.
        private void DressCamp()
        {
            Vector2 fire = AddFirePit(_layout.Center, 6f, _rng.Chance(0.8f));
            if (!float.IsNaN(fire.x))
            {
                int seats = _rng.Range(2, 4);
                float start = _rng.NextFloat() * 360f;
                for (int i = 0; i < seats; i++)
                {
                    float angle = start + i * 360f / seats + RandomRange(-25f, 25f);
                    Vector2 direction = Direction(angle);
                    Vector2 spot = fire + direction * RandomRange(2.1f, 2.6f);
                    float tangent = angle + 90f;
                    PropKind seat = i == 0 && _rng.Chance(0.55f) ? PropKind.FallenTrunk
                        : _rng.Chance(0.5f) ? PropKind.CrateLarge : (_rng.Chance(0.5f) ? PropKind.Stump : PropKind.StumpWide);
                    float scale = seat == PropKind.FallenTrunk ? RandomRange(0.65f, 0.8f) : 1f;
                    AddNear(seat, spot, 0.6f, scale, tangent + RandomRange(-10f, 10f));
                }

                AddNear(PropKind.Branches, fire + Direction(start + 180f / seats) * 1.8f, 1f, RandomRange(0.8f, 1f), RandomYaw());

                // Bedrolls between the seats, the head end toward the fire.
                int beds = _rng.Range(1, seats + 1);
                for (int i = 0; i < beds; i++)
                {
                    float angle = start + (i + 0.5f) * 360f / seats + RandomRange(-12f, 12f);
                    Vector2 direction = Direction(angle);
                    AddNear(PropKind.Bedroll, fire + direction * RandomRange(3.1f, 3.7f), 0.8f, RandomRange(0.95f, 1.05f), angle + RandomRange(-15f, 15f));
                }
            }

            bool burning = _taken.Count > 0 && LastFireLit();
            AtWalls(PropKind.BedrollRolled, _rng.Range(1, 3), 1f, 1f, 0.7f);
            TorchesOnWalls(_rng.Range(2, 5), burning ? 0.9f : 0.3f);
            if (_rng.Chance(0.45f))
            {
                AddBrazier(RandomInterior(2.5f), 3f, burning);
            }

            CrateStack();
            if (_rng.Chance(0.5f))
            {
                CrateStack();
            }

            AtWalls(PropKind.Bucket, _rng.Range(1, 3), 1f, 1f);
            if (_rng.Chance(0.6f))
            {
                AtWalls(PropKind.Ladder, 1, 1f, 1f);
            }

            AtWalls(RandomBoulder(), _rng.Range(1, 3), 0.8f, 1.2f);
            if (_rng.Chance(0.3f))
            {
                AtWalls(_rng.Chance(0.5f) ? PropKind.Stump : PropKind.StumpWide, 1, 0.9f, 1.1f, 0.6f);
            }

            ScatterStones(Mathf.RoundToInt(_layout.Perimeter / 12f), 0.4f);
        }

        // A rubble field where the dead were left: fewer piles, bones and skulls along the
        // walls and in heaps, chains with manacles on the walls, a cage hanging and one fallen.
        private void DressBoneyard()
        {
            int piles = Mathf.RoundToInt(_layout.Perimeter / 10f);
            for (int i = 0; i < piles; i++)
            {
                RubblePile(0.8f);
            }

            int blocks = Mathf.RoundToInt(_layout.Area / 90f) + 1;
            for (int i = 0; i < blocks; i++)
            {
                LooseBlock(RandomInterior(2f), true);
            }

            HangingCage(true);
            if (_layout.Perimeter > 60f && _rng.Chance(0.6f))
            {
                HangingCage(true);
            }

            if (_rng.Chance(0.7f))
            {
                AtWalls(PropKind.CageFallen, 1, 1f, 1f);
            }

            ChainsOnWalls(_rng.Range(2, 5));

            // Heaps of bones at the walls and out on the floor.
            int heaps = Mathf.Clamp(Mathf.RoundToInt(_layout.Perimeter / 9f), 3, 9);
            for (int i = 0; i < heaps; i++)
            {
                Vector2 spot;
                if (_rng.Chance(0.65f))
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 _);
                    spot = edge + inward * RandomRange(0.35f, 1.1f);
                }
                else
                {
                    spot = RandomInterior(1.5f);
                }

                ScatterBones(spot, 0.9f, _rng.Range(2, 6));
            }

            AtWalls(RandomBoulder(), _rng.Range(1, 3), 0.9f, 1.3f);
            if (_rng.Chance(0.35f))
            {
                AddBrazier(RandomInterior(3f), 4f, false);
            }

            ScatterStones(Mathf.RoundToInt(_layout.Perimeter / 7f), 0.5f);
        }

        // Torches at the four gates of the region, on the region's side, one on each side of
        // the arch. Where the corridor runs into the gate, they hang on its walls just short of
        // the piers of the gatehouse; where the floor runs on along the boundary, on the front
        // of the piers themselves, under the imposts.
        private void DressGates()
        {
            const float PierMiddle = MazeMetrics.CellSize * 0.5f + GatePierWidth * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                var direction = (MazeDirection)side;
                Vector2Int node = _region.GetGateNode(direction);
                if (!_region.ContainsNode(node.x, node.y))
                {
                    continue;
                }

                _rng = new MazeRandom(MazeHash.Combine(_region.Seed, Salt + 1), side);
                Vector3 centre3 = _region.GetNodeCenter(node);
                var centre = new Vector2(centre3.x, centre3.z);
                Vector3 outward3 = MazeDirections.ToVector3(direction);
                var outward = new Vector2(outward3.x, outward3.z);
                for (int turn = 1; turn <= 3; turn += 2)
                {
                    var wallSide = (MazeDirection)((side + turn) & 3);
                    Vector3 across3 = MazeDirections.ToVector3(wallSide);
                    var across = new Vector2(across3.x, across3.z);
                    float height = TorchHeight + RandomRange(-0.05f, 0.08f);
                    bool lit = _litLights < MaxLitLights;
                    if (!_region.IsOpen(node, wallSide))
                    {
                        Vector2 foot = centre + across * (MazeMetrics.CellSize * 0.5f) + outward * RandomRange(1.05f, 1.35f);
                        MountOnWall(PropKind.WallTorch, foot, -across, height, 1f, lit, -1, true);
                    }
                    else
                    {
                        Vector2 foot = centre + outward * (MazeMetrics.CellSize * 0.5f - GatePierDepth) + across * (PierMiddle + RandomRange(-0.05f, 0.05f));
                        MountOnWall(PropKind.WallTorch, foot, -outward, height, 1f, lit, -1, true);
                    }
                }
            }
        }

        // ---- Building blocks ----

        // True when the fire pit placed last burns.
        private bool LastFireLit()
        {
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                if (_props[i].Chamber != _layout.Chamber.Index)
                {
                    break;
                }

                if (_props[i].Kind == PropKind.FirePit)
                {
                    return _props[i].Lit;
                }
            }

            return false;
        }

        // A brazier near a point; burning ones count against the region's lights.
        private void AddBrazier(Vector2 near, float searchRadius, bool lit)
        {
            lit &= _litLights < MaxLitLights;
            if (AddNear(PropKind.Brazier, near, searchRadius, RandomRange(0.95f, 1.05f), RandomYaw(), lit) && lit)
            {
                _litLights++;
            }
        }

        // Torches in their sconces on the chamber walls, high enough to walk under.
        private void TorchesOnWalls(int count, float litChance)
        {
            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 _);
                    bool lit = _rng.Chance(litChance) && _litLights < MaxLitLights;
                    if (MountOnWall(PropKind.WallTorch, edge, inward, TorchHeight + RandomRange(-0.06f, 0.1f), 1f, lit, _layout.Chamber.Index, false))
                    {
                        break;
                    }
                }
            }
        }

        // Chains hanging from the walls, a metre or two of plain chain ending in a manacle; bones
        // lie below some of them.
        private void ChainsOnWalls(int count)
        {
            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);
                    float top = RandomRange(2.1f, 2.7f);
                    int lengths = _rng.Chance(0.4f) ? 1 : 0;
                    if (!HangChain(edge, inward, top, lengths, PropKind.ChainManacle))
                    {
                        continue;
                    }

                    // A second chain beside the first now and then: a pair of manacles.
                    if (_rng.Chance(0.5f))
                    {
                        HangChain(edge + along * RandomRange(0.45f, 0.7f), inward, top + RandomRange(-0.1f, 0.1f), lengths, PropKind.ChainManacle);
                    }

                    if (_rng.Chance(0.6f))
                    {
                        ScatterBones(edge + inward * 0.45f, 0.4f, _rng.Range(1, 4));
                    }

                    break;
                }
            }
        }

        // A gibbet cage hanging close to a wall on two or three metres of chain fixed in the
        // masonry above it: the cage's back almost touches the wall and the chain runs from the
        // ring on its top up to the wall face, a little out of plumb. Bones under it, if asked.
        private void HangingCage(bool bones)
        {
            Vector3 cage = PropCatalog.Get(PropKind.Cage).Size;
            Vector3 link = PropCatalog.Get(PropKind.Chain).Size;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);

                // Turned at most 8 degrees, the cage's footprint reaches 0.36 m from its middle.
                float yaw = WallYaw(along) + RandomRange(-8f, 8f);
                float out_ = cage.z * 0.5f * 1.13f + WallGap + 0.005f + _rng.NextFloat() * 0.03f;
                Vector2 spot = edge + inward * out_;
                float floor = RandomRange(0.35f, 1.0f);
                int lengths = _rng.Range(2, 4);
                float ring = floor + cage.y;

                // The chain from the ring up to the wall face, overlapping the ring a little.
                float reach = out_ - WallGap - link.z;
                float span = lengths + link.y - 1f;
                float rise = Mathf.Sqrt(Mathf.Max(span * span - reach * reach, 0.01f));
                if (!WallBehind(edge, inward, 0.8f, ring + rise + 0.6f))
                {
                    continue;
                }

                if (!TryAdd(PropKind.Cage, new Vector3(spot.x, floor, spot.y), yaw, 1f, stacked: true))
                {
                    continue;
                }

                var axis = new Vector3(-inward.x * reach, rise, -inward.y * reach);
                axis /= span;
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis) * Quaternion.Euler(0f, RandomYaw(), 0f);
                var bottom = new Vector3(spot.x, ring - 0.03f, spot.y);
                for (int i = 0; i < lengths; i++)
                {
                    Vector3 position = bottom + axis * i;
                    PropFootprint footprint = PropFootprint.FromBox(position + rotation * new Vector3(0f, link.y * 0.5f, 0f), rotation, link);
                    Commit(PropKind.Chain, position, rotation, Vector3.one, link, footprint, false, false, true);
                }

                if (bones)
                {
                    ScatterBones(spot + inward * 0.6f, 0.7f, _rng.Range(2, 5));
                }

                return;
            }
        }

        // Plain lengths of chain from a point on the wall, the last one ending in `end`.
        private bool HangChain(Vector2 edge, Vector2 inward, float top, int lengths, PropKind end)
        {
            if (!WallBehind(edge, inward, 0.3f, top))
            {
                return false;
            }

            Vector2 spot = edge + inward * (WallGap + 0.04f);
            float yaw = WallYaw(new Vector2(inward.y, -inward.x));
            for (int i = 0; i < lengths; i++)
            {
                float pieceTop = top - i;
                if (!TryAdd(PropKind.Chain, new Vector3(spot.x, pieceTop - PropCatalog.Get(PropKind.Chain).Size.y, spot.y), yaw, 1f,
                    allowOverlap: i > 0, stacked: true))
                {
                    return false;
                }
            }

            float endTop = top - lengths;
            return TryAdd(end, new Vector3(spot.x, endTop - PropCatalog.Get(end).Size.y, spot.y), yaw + RandomRange(-20f, 20f), 1f,
                allowOverlap: lengths > 0, stacked: true);
        }

        // A few bones and a skull or two strewn around a point.
        private void ScatterBones(Vector2 near, float radius, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float roll = _rng.NextFloat();
                PropKind kind = roll < 0.25f ? PropKind.BonesPile : roll < 0.5f ? PropKind.Femur : roll < 0.75f ? PropKind.Rib : PropKind.Skull;
                Vector2 spot = near + Direction(RandomYaw()) * (radius * Mathf.Sqrt(_rng.NextFloat()));
                TryAdd(kind, new Vector3(spot.x, 0f, spot.y), RandomYaw(), RandomRange(0.9f, 1.1f));
            }
        }

        // A thing hung on a wall: its back against the wall foot `edge`, its +Z into the room.
        // In a chamber it keeps clear of the other props; at a gate only the floor tiles decide,
        // and it belongs to the chamber it hangs in, if any.
        private bool MountOnWall(PropKind kind, Vector2 edge, Vector2 inward, float height, float scale, bool lit, int chamber, bool atGate)
        {
            Vector3 size = PropCatalog.Get(kind).Size * scale;

            // A gatehouse pier stands on floor tiles; the gate's frame vouches for it.
            if (!atGate && !WallBehind(edge, inward, Mathf.Max(size.x, 0.3f), height + size.y))
            {
                return false;
            }

            Vector2 spot = edge + inward * (size.z * 0.5f + WallGap);
            float yaw = WallYaw(new Vector2(inward.y, -inward.x));
            if (!atGate)
            {
                if (!TryAdd(kind, new Vector3(spot.x, height, spot.y), yaw, scale, lit, stacked: true))
                {
                    return false;
                }
            }
            else
            {
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, height + size.y * 0.5f, spot.y), rotation, size);
                Vector2Int under = _region.WorldToTile(new Vector3(spot.x, 0f, spot.y));
                chamber = _region.GetChamberIndexAtTile(under.x, under.y);
                if (!OnFloor(footprint, chamber))
                {
                    return false;
                }

                _props.Add(new PropPlacement(kind, chamber, new Vector3(spot.x, height, spot.y), rotation, Vector3.one * scale, size, footprint, false, lit, _rng.NextUInt()));
            }

            if (lit)
            {
                _litLights++;
            }

            return true;
        }

        // A wall at least `height` tall behind a point on the edge of the floor, across `width`
        // along it: not a doorway, not the end of a wall.
        private bool WallBehind(Vector2 edge, Vector2 inward, float width, float height)
        {
            var along = new Vector2(inward.y, -inward.x);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 point = edge - inward * 0.5f + along * (i * (width * 0.5f + 0.25f));
                Vector2Int tile = _region.WorldToTile(new Vector3(point.x, 0f, point.y));
                if (!_region.IsWallTile(tile.x, tile.y) || _region.GetWallHeight(tile.x, tile.y) < height)
                {
                    return false;
                }
            }

            return true;
        }

        // Every corner and the middle of a footprint on a floor tile of the given chamber (or of
        // no chamber).
        private bool OnFloor(in PropFootprint footprint, int chamber)
        {
            Vector2 c = footprint.Center;
            Vector2 a = footprint.Axis * footprint.HalfLength;
            Vector2 b = footprint.Side * footprint.HalfWidth;
            for (int i = 0; i < 5; i++)
            {
                Vector2 point = i == 0 ? c : c + a * ((i & 1) == 0 ? 1f : -1f) + b * (i < 3 ? 1f : -1f);
                Vector2Int tile = _region.WorldToTile(new Vector3(point.x, 0f, point.y));
                if (!_region.IsFloorTile(tile.x, tile.y) || _region.GetChamberIndexAtTile(tile.x, tile.y) != chamber)
                {
                    return false;
                }
            }

            return true;
        }

        // The statue (package H) on its own round plinth, with room to walk round it. It looks
        // toward the door of the square that lies furthest from the Beacon, the way most
        // walkers come in. Returns its centre, or NaN; `facing` is where it looks.
        private Vector2 PlaceStatue(Vector2 near, float searchRadius, out Vector2 facing)
        {
            facing = Vector2.up;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector2 spot = near + Direction(_rng.NextFloat() * 360f) * (searchRadius * attempt / 19f);
                facing = FacingDoor(spot);
                float yaw = Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg + RandomRange(-8f, 8f);
                Vector3 size = PropCatalog.Get(PropKind.Statue).Size;

                // A walkway round the plinth must fit before anything is placed.
                PropFootprint reserve = PropFootprint.FromBox(new Vector3(spot.x, size.y * 0.5f, spot.y), Quaternion.Euler(0f, yaw, 0f), size + new Vector3(1.2f, 0f, 1.2f));
                if (!Fits(reserve, true, size.y, false))
                {
                    continue;
                }

                if (TryAdd(PropKind.Statue, new Vector3(spot.x, 0f, spot.y), yaw, 1f))
                {
                    return spot;
                }
            }

            return new Vector2(float.NaN, float.NaN);
        }

        // The direction from a point to the door of the chamber with the smallest z.
        private Vector2 FacingDoor(Vector2 from)
        {
            IReadOnlyList<ChamberLayout.Opening> doors = _layout.Doors;
            if (doors.Count == 0)
            {
                return Vector2.down;
            }

            Vector2 door = doors[0].Edge;
            for (int i = 1; i < doors.Count; i++)
            {
                if (doors[i].Edge.y < door.y)
                {
                    door = doors[i].Edge;
                }
            }

            Vector2 to = door - from;
            return to.sqrMagnitude > 0.01f ? to.normalized : Vector2.down;
        }

        // A column lying broken on the paving: two or three long drums in a row, end to end.
        private void FallenColumn(Vector2 near)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 spot = near + Direction(_rng.NextFloat() * 360f) * (attempt * 0.7f);
                float yaw = RandomYaw();
                Vector2 axis = Direction(yaw);
                float thickness = RandomRange(0.65f, 0.85f);
                int drums = _rng.Range(2, 4);
                int placed = 0;
                float cursor = 0f;
                for (int i = 0; i < drums; i++)
                {
                    float length = RandomRange(1.1f, 1.7f);
                    Vector2 at = spot + axis * (cursor + length * 0.5f);
                    cursor += length + RandomRange(0.05f, 0.35f);
                    var size = new Vector3(length, thickness, thickness);
                    Quaternion rotation = Quaternion.Euler(0f, yaw + RandomRange(-8f, 8f), 0f) * Quaternion.Euler(RandomRange(-10f, 10f), 0f, RandomRange(-3f, 3f));
                    if (TryAddBlock(new Vector3(at.x, HalfHeight(rotation, size) - RandomRange(0.05f, 0.12f), at.y), rotation, size, false, PropKind.RubbleDrum))
                    {
                        placed++;
                    }
                }

                if (placed > 0)
                {
                    return;
                }
            }
        }

        /// <summary>A fire pit near a point; returns where it went, or NaN.</summary>
        private Vector2 AddFirePit(Vector2 near, float searchRadius, bool lit)
        {
            if (lit && _litFires >= MaxLitFires)
            {
                lit = false;
            }

            if (!AddNear(PropKind.FirePit, near, searchRadius, RandomRange(0.95f, 1.1f), RandomYaw(), lit))
            {
                return new Vector2(float.NaN, float.NaN);
            }

            if (lit)
            {
                _litFires++;
            }

            Vector2 pit = _taken[_taken.Count - 1].Center;

            // A lamp or a lantern left by the fire, now and then.
            if (_rng.Chance(lit ? 0.35f : 0.15f))
            {
                PropKind light = _rng.Chance(0.5f) ? PropKind.OilLamp : PropKind.Lantern;
                float scale = light == PropKind.OilLamp ? 0.55f : 1f;
                bool burning = lit && _litLights < MaxLitLights;
                if (AddNear(light, pit + Direction(_rng.NextFloat() * 360f) * RandomRange(1.1f, 1.5f), 0.5f, scale, RandomYaw(), burning) && burning)
                {
                    _litLights++;
                }
            }

            return pit;
        }

        // A dead tree: its crown must not reach into the walls.
        private void AddTree(Vector2 near, float height, float heightSpread, float searchRadius)
        {
            float h = height + RandomRange(-heightSpread, heightSpread);
            float crown = h * 0.3f;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float radius = searchRadius * attempt / 24f;
                Vector2 spot = near + Direction(_rng.NextFloat() * 360f) * radius;
                if (_layout.EdgeDistance(spot) < Mathf.Min(crown, Mathf.Min(_layout.Size.x, _layout.Size.y) * 0.5f - 0.5f))
                {
                    continue;
                }

                var size = new Vector3(0.9f, h, 0.9f);
                Quaternion rotation = Quaternion.Euler(0f, RandomYaw(), 0f);
                PropFootprint footprint = PropFootprint.FromBox(new Vector3(spot.x, h * 0.5f, spot.y), rotation, size);
                if (Fits(footprint, true, h, false))
                {
                    Commit(PropKind.DeadTree, new Vector3(spot.x, 0f, spot.y), rotation, new Vector3(h, h, h), size, footprint, true, false);
                    return;
                }
            }
        }

        // Some props of one kind standing against the walls.
        private void AtWalls(PropKind kind, int count, float minScale, float maxScale, float chance = 1f)
        {
            for (int i = 0; i < count; i++)
            {
                if (!_rng.Chance(chance))
                {
                    continue;
                }

                for (int attempt = 0; attempt < 12; attempt++)
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);
                    float scale = RandomRange(minScale, maxScale);
                    Vector3 size = PropCatalog.Get(kind).Size * scale;

                    // The long side along the wall, as things are put down.
                    bool longX = size.x >= size.z;
                    float yaw = WallYaw(along) + (longX ? 0f : 90f) + RandomRange(-12f, 12f);
                    float depth = (longX ? size.z : size.x) * 0.5f;
                    Vector2 spot = edge + inward * (depth + WallGap + 0.06f + _rng.NextFloat() * 0.25f);
                    if (TryAdd(kind, new Vector3(spot.x, 0f, spot.y), yaw, scale))
                    {
                        break;
                    }
                }
            }
        }

        // A prop in one of the four corners.
        private void InCorner(PropKind kind, float scale)
        {
            int start = _rng.Range(0, 4);
            for (int i = 0; i < 4; i++)
            {
                int corner = (start + i) & 3;
                var signs = new Vector2((corner & 1) == 0 ? 1f : -1f, (corner & 2) == 0 ? 1f : -1f);
                var point = new Vector2((corner & 1) == 0 ? _layout.Min.x : _layout.Max.x, (corner & 2) == 0 ? _layout.Min.y : _layout.Max.y);
                Vector3 size = PropCatalog.Get(kind).Size * scale;
                float yaw = 45f + 90f * corner + RandomRange(-15f, 15f);
                Vector2 extents = PropFootprint.FromBox(Vector3.zero, Quaternion.Euler(0f, yaw, 0f), size).AxisAlignedExtents;
                Vector2 spot = point + Vector2.Scale(signs, extents + new Vector2(WallGap + 0.08f, WallGap + 0.08f));
                if (TryAdd(kind, new Vector3(spot.x, 0f, spot.y), yaw, scale))
                {
                    return;
                }
            }
        }

        // Large boulders out in the open: cover in a fight, too high to climb.
        private void CoverBoulders(int count)
        {
            for (int i = 0; i < count; i++)
            {
                PropKind kind = _rng.Chance(0.6f) ? PropKind.Boulder : PropKind.BoulderLong;
                float scale = kind == PropKind.Boulder ? RandomRange(1.6f, 2.1f) : RandomRange(1.6f, 1.9f);
                AddNear(kind, RandomInterior(3f), 4f, scale, RandomYaw());
            }
        }

        // Two to four crates side by side against a wall, sometimes one stacked on another.
        private void CrateStack()
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);
                float yaw = WallYaw(along);
                int count = _rng.Range(2, 5);
                float cursor = 0f;
                int placed = 0;
                PropPlacement lastBase = default;

                for (int i = 0; i < count; i++)
                {
                    PropKind kind = _rng.Chance(0.5f) ? PropKind.Crate : PropKind.CrateLarge;
                    Vector3 size = PropCatalog.Get(kind).Size;
                    Vector2 spot = edge + along * (cursor + size.x * 0.5f) + inward * (size.z * 0.5f + WallGap + 0.08f + _rng.NextFloat() * 0.12f);
                    cursor += size.x + 0.08f + _rng.NextFloat() * 0.2f;
                    if (TryAdd(kind, new Vector3(spot.x, 0f, spot.y), yaw + RandomRange(-6f, 6f), 1f))
                    {
                        placed++;
                        lastBase = _props[_props.Count - 1];
                    }
                }

                if (placed == 0)
                {
                    continue;
                }

                if (_rng.Chance(0.4f) && lastBase.Kind == PropKind.CrateLarge)
                {
                    Vector3 top = lastBase.Position;
                    top.y = lastBase.Top;
                    float yawTop = lastBase.Rotation.eulerAngles.y + RandomRange(-12f, 12f);
                    TryAdd(PropKind.Crate, top, yawTop, 1f, allowOverlap: true);
                }

                return;
            }
        }

        // A heap of blocks fallen from the wall: a row at its foot, sometimes a second layer, a
        // slab leaning on the wall and chips in front.
        private void RubblePile(float amount)
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 along);
                float wallYaw = WallYaw(along);
                int count = Mathf.Max(1, Mathf.RoundToInt(_rng.Range(2, 5) * amount));
                float cursor = 0f;
                int placed = 0;

                for (int i = 0; i < count; i++)
                {
                    var size = new Vector3(RandomRange(0.7f, 1.5f), RandomRange(0.35f, 0.85f), RandomRange(0.5f, 1.0f));
                    Quaternion rotation = Quaternion.Euler(0f, wallYaw + RandomRange(-15f, 15f), 0f)
                        * Quaternion.Euler(RandomRange(-11f, 11f), 0f, RandomRange(-9f, 9f));
                    float out_ = size.z * 0.5f + WallGap + 0.08f + _rng.NextFloat() * 0.5f;
                    Vector2 spot = edge + along * (cursor + size.x * 0.5f) + inward * out_;
                    cursor += size.x + 0.06f + _rng.NextFloat() * 0.3f;
                    // Fallen blocks sit a little into the ground they hit.
                    var centre = new Vector3(spot.x, HalfHeight(rotation, size) - size.y * RandomRange(0.08f, 0.2f), spot.y);
                    if (!TryAddBlock(centre, rotation, size, false))
                    {
                        continue;
                    }

                    placed++;
                    PropPlacement support = _props[_props.Count - 1];

                    // A second, smaller block resting on this one.
                    if (_rng.Chance(0.4f * amount))
                    {
                        var upper = new Vector3(size.x * RandomRange(0.55f, 0.8f), RandomRange(0.3f, 0.6f), size.z * RandomRange(0.6f, 0.85f));
                        Quaternion tilt = Quaternion.Euler(0f, wallYaw + RandomRange(-25f, 25f), 0f)
                            * Quaternion.Euler(RandomRange(-12f, 12f), 0f, RandomRange(-12f, 12f));
                        Vector2 shift = along * RandomRange(-0.15f, 0.15f) + inward * RandomRange(-0.1f, 0.15f);
                        var upperCentre = new Vector3(spot.x + shift.x, support.Top + HalfHeight(tilt, upper) - 0.1f, spot.y + shift.y);
                        TryAddBlock(upperCentre, tilt, upper, true);
                    }
                }

                if (placed == 0)
                {
                    continue;
                }

                // A slab leaning with its top against the wall.
                if (_rng.Chance(0.3f * amount))
                {
                    var slab = new Vector3(RandomRange(0.6f, 1.1f), RandomRange(1.3f, 1.9f), RandomRange(0.35f, 0.6f));
                    float lean = RandomRange(14f, 26f);
                    Quaternion rotation = Quaternion.Euler(0f, wallYaw + RandomRange(-8f, 8f), 0f) * Quaternion.Euler(-lean, 0f, 0f);
                    float sin = Mathf.Sin(lean * Mathf.Deg2Rad);
                    float cos = Mathf.Cos(lean * Mathf.Deg2Rad);
                    float out_ = WallGap + 0.05f + slab.y * 0.5f * sin + slab.z * 0.5f * cos;
                    Vector2 spot = edge + along * (cursor + slab.x * 0.5f + 0.1f) + inward * out_;
                    TryAddBlock(new Vector3(spot.x, slab.y * 0.5f * cos + slab.z * 0.5f * sin - 0.05f, spot.y), rotation, slab, false);
                }

                // Spalls at the foot of the heap and some that rolled further out.
                Debris(edge + along * (cursor * 0.5f) + inward * 0.9f, along * (cursor * 0.5f + 0.4f), inward * 1.1f, _rng.Range(4, 9));
                return;
            }
        }

        // One large block out in the open, sometimes tipped with an edge in the ground.
        private void LooseBlock(Vector2 near, bool large)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 spot = near + Direction(_rng.NextFloat() * 360f) * (attempt * 0.6f);
                var size = large
                    ? new Vector3(RandomRange(1.1f, 2.2f), RandomRange(0.7f, 1.8f), RandomRange(0.8f, 1.4f))
                    : new Vector3(RandomRange(0.6f, 1.2f), RandomRange(0.4f, 0.8f), RandomRange(0.5f, 0.9f));
                float tip = _rng.Chance(0.35f) ? RandomRange(8f, 22f) : RandomRange(-4f, 4f);
                Quaternion rotation = Quaternion.Euler(0f, RandomYaw(), 0f) * Quaternion.Euler(tip, 0f, RandomRange(-4f, 4f));
                float sink = size.y * RandomRange(0.06f, 0.16f) + Mathf.Abs(Mathf.Sin(tip * Mathf.Deg2Rad)) * size.z * 0.35f;
                float lift = HalfHeight(rotation, size) - sink;
                if (TryAddBlock(new Vector3(spot.x, lift, spot.y), rotation, size, false))
                {
                    // What broke off when it landed.
                    Vector2 across = Direction(RandomYaw());
                    Debris(spot, across * (size.x * 0.5f + 0.5f), new Vector2(-across.y, across.x) * (size.z * 0.5f + 0.5f), _rng.Range(2, 5));
                    return;
                }
            }
        }

        // Loose rocks, stones and rows of stones, most near the walls.
        private void ScatterStones(int count, float interiorShare)
        {
            for (int i = 0; i < count; i++)
            {
                float roll = _rng.NextFloat();
                PropKind kind = roll < 0.55f ? PropKind.Rock : roll < 0.65f ? PropKind.StoneRow : PropKind.Stone;
                float scale = kind == PropKind.Rock ? RandomRange(0.9f, 1.8f) : kind == PropKind.Stone ? RandomRange(1.2f, 2.2f) : RandomRange(0.8f, 1.3f);
                Vector2 spot;
                if (_rng.NextFloat() < interiorShare)
                {
                    spot = RandomInterior(1f);
                }
                else
                {
                    Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 _);
                    spot = edge + inward * RandomRange(0.25f, 1.4f);
                }

                TryAdd(kind, new Vector3(spot.x, 0f, spot.y), RandomYaw(), scale);
            }
        }

        // ---- Placement ----

        // Tries a few spots around a point, further and further out.
        private bool AddNear(PropKind kind, Vector2 near, float searchRadius, float scale, float yaw, bool lit = false)
        {
            const int Attempts = 16;
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                float radius = searchRadius * attempt / (Attempts - 1);
                Vector2 spot = near + Direction(_rng.NextFloat() * 360f) * radius;
                if (TryAdd(kind, new Vector3(spot.x, 0f, spot.y), yaw + attempt * 37f, scale, lit))
                {
                    return true;
                }
            }

            return false;
        }

        // `stacked`: the prop stands (or hangs) at the height given, not on the ground below it.
        private bool TryAdd(PropKind kind, Vector3 basePosition, float yaw, float scale, bool lit = false, bool allowOverlap = false, bool stacked = false)
        {
            PropCatalog.Entry entry = PropCatalog.Get(kind);
            Vector3 size = entry.Size * scale;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            var centre = new Vector3(basePosition.x, basePosition.y + size.y * 0.5f, basePosition.z);
            PropFootprint footprint = PropFootprint.FromBox(centre, rotation, size);
            if (!Fits(footprint, entry.Solid, basePosition.y + size.y * (1f - entry.Sink), allowOverlap))
            {
                return false;
            }

            var position = new Vector3(basePosition.x, basePosition.y - entry.Sink * size.y, basePosition.z);
            Commit(kind, position, rotation, Vector3.one * scale, size, footprint, entry.Solid, lit, allowOverlap || stacked);
            return true;
        }

        private bool TryAddBlock(Vector3 centre, Quaternion rotation, Vector3 size, bool allowOverlap, PropKind kind = PropKind.RubbleBlock)
        {
            PropFootprint footprint = PropFootprint.FromBox(centre, rotation, size);
            bool solid = Mathf.Max(size.x, size.z) >= 0.5f && size.y >= 0.3f;
            float top = centre.y + HalfHeight(rotation, size);
            if (!Fits(footprint, solid, top, allowOverlap))
            {
                return false;
            }

            Commit(kind, centre, rotation, Vector3.one, size, footprint, solid, false, allowOverlap);
            return true;
        }

        // Small spalls of stone strewn in the area centre +- a +- b, half sunk in the ground.
        private void Debris(Vector2 centre, Vector2 a, Vector2 b, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float scale = RandomRange(0.12f, 0.36f);
                var size = new Vector3(scale * RandomRange(0.9f, 1.4f), scale * RandomRange(0.5f, 0.8f), scale * RandomRange(0.8f, 1.2f));
                Vector2 spot = centre + a * RandomRange(-1f, 1f) + b * RandomRange(-1f, 1f);
                Quaternion rotation = Quaternion.Euler(RandomRange(-20f, 20f), RandomYaw(), RandomRange(-20f, 20f));
                TryAddBlock(new Vector3(spot.x, HalfHeight(rotation, size) - size.y * 0.3f, spot.y), rotation, size, false);
            }
        }

        // Inside the floor, out of the clear zones (when solid), clear of other props (unless
        // stacked on one) and not lower than thick vegetation around it.
        private bool Fits(in PropFootprint footprint, bool solid, float top, bool allowOverlap)
        {
            if (!footprint.IsInside(_layout.Min + new Vector2(WallGap, WallGap), _layout.Max - new Vector2(WallGap, WallGap)))
            {
                return false;
            }

            if (solid && !_layout.IsClear(footprint))
            {
                return false;
            }

            if (!allowOverlap)
            {
                for (int i = 0; i < _taken.Count; i++)
                {
                    if (footprint.Overlaps(_taken[i], OverlapMargin))
                    {
                        return false;
                    }
                }
            }

            return !solid || !InThickCover(footprint, top);
        }

        private bool InThickCover(in PropFootprint footprint, float top)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 point = footprint.Center;
                if (i == 1 || i == 2)
                {
                    point += footprint.Axis * (footprint.HalfLength * (i == 1 ? 0.6f : -0.6f));
                }
                else if (i >= 3)
                {
                    point += footprint.Side * (footprint.HalfWidth * (i == 3 ? 0.6f : -0.6f));
                }

                float chance = _cover.Sample(point.x, point.y, out float height);
                if (chance > 0.4f && height > top * 0.85f)
                {
                    return true;
                }
            }

            return false;
        }

        // `stacked`: the prop rests on another one, which has already found its ground.
        private void Commit(PropKind kind, Vector3 position, Quaternion rotation, Vector3 scale, Vector3 size, PropFootprint footprint, bool solid, bool lit,
            bool stacked = false)
        {
            if (!stacked)
            {
                position.y += GroundDrop(footprint);
            }

            _props.Add(new PropPlacement(kind, _layout.Chamber.Index, position, rotation, scale, size, footprint, solid, lit, _rng.NextUInt()));
            _taken.Add(footprint);
        }

        // In a cistern the ground steps down into the basin. A prop there stands on the lowest
        // ground under it, so nothing hangs over a step; elsewhere the ground is at zero.
        private float GroundDrop(in PropFootprint footprint)
        {
            if (_pool == null)
            {
                return 0f;
            }

            float lowest = _pool.FloorHeight(footprint.Center);
            Vector2 along = footprint.Axis * (footprint.HalfLength * 0.8f);
            Vector2 across = footprint.Side * (footprint.HalfWidth * 0.8f);
            lowest = Mathf.Min(lowest, _pool.FloorHeight(footprint.Center + along + across));
            lowest = Mathf.Min(lowest, _pool.FloorHeight(footprint.Center + along - across));
            lowest = Mathf.Min(lowest, _pool.FloorHeight(footprint.Center - along + across));
            lowest = Mathf.Min(lowest, _pool.FloorHeight(footprint.Center - along - across));
            return lowest;
        }

        // ---- Small helpers ----

        private Vector2 RandomInterior(float margin)
        {
            Vector2 min = _layout.Min + new Vector2(margin, margin);
            Vector2 max = _layout.Max - new Vector2(margin, margin);
            if (max.x < min.x || max.y < min.y)
            {
                return _layout.Center;
            }

            return new Vector2(Mathf.Lerp(min.x, max.x, _rng.NextFloat()), Mathf.Lerp(min.y, max.y, _rng.NextFloat()));
        }

        // A point near the rim of the basin, on either side of it, or near a wall when there is no pool.
        private Vector2 ShorePoint()
        {
            if (_pool == null)
            {
                Vector2 edge = _layout.PointOnEdge(_rng.NextFloat(), out Vector2 inward, out Vector2 _);
                return edge + inward * 1.5f;
            }

            float t = _rng.NextFloat();
            Vector2 centre = _pool.Center;
            Vector2 half = (_pool.Max - _pool.Min) * 0.5f;
            float angle = t * Mathf.PI * 2f;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // Walk out from the middle to the rim.
            float reach = Mathf.Max(half.x, half.y) * 1.5f + 1f;
            Vector2 shore = centre;
            for (float r = 0f; r <= reach; r += 0.25f)
            {
                shore = centre + direction * r;
                if (_pool.RimDistance(shore) <= 0f)
                {
                    break;
                }
            }

            return shore + direction * RandomRange(-1.3f, 0.9f);
        }

        private PropKind RandomBoulder()
        {
            float roll = _rng.NextFloat();
            return roll < 0.35f ? PropKind.Boulder : roll < 0.55f ? PropKind.BoulderLong : roll < 0.8f ? PropKind.BoulderFlat : PropKind.BoulderSmall;
        }

        private float RandomRange(float min, float max)
        {
            return Mathf.Lerp(min, max, _rng.NextFloat());
        }

        private float RandomYaw()
        {
            return _rng.NextFloat() * 360f;
        }

        // Yaw that turns +X onto a direction in the ground plane.
        private static float WallYaw(Vector2 along)
        {
            return -Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
        }

        // Unit vector in the ground plane for a yaw angle, measured like WallYaw.
        private static Vector2 Direction(float degrees)
        {
            float radians = -degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        private static float HalfHeight(Quaternion rotation, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            float reach = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                reach = Mathf.Max(reach, (rotation * corner).y);
            }

            return reach;
        }
    }
}
