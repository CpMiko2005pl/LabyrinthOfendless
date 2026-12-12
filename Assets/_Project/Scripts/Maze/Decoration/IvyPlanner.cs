using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Grows ivy on the wall faces of a fragment. Vines root in slots along the wall top (and
    /// hang down) or along the wall foot (and climb), wander over the wall plane, fork and
    /// carry leaves that are tilted off the wall. Under the wall top the leaves stand further
    /// off, with a bush on the edge itself, and a few strands leave the wall and hang free.
    /// </summary>
    internal sealed class IvyPlanner
    {
        private const float StemLift = 0.012f;
        private const float FootHeight = 0.05f;
        private const float BulgeDepth = 1.6f;
        private const int MaxForkDepth = 2;
        private const int StepsPerStem = 3;

        private readonly VegetationField _field;
        private readonly RegionData _region;
        private readonly VegetationSettings _settings;
        private FragmentVegetationPlan _plan;

        // The land's ivy: in a dead land most leaves are gone and the bare vines are older and thicker.
        private readonly float _leafShare;
        private readonly float _stemScale;
        private readonly int _leafSeed;

        // The wall face a vine grows on.
        private struct Face
        {
            public Vector3 Normal;
            public Vector3 Right;
            public float Height;
            public float GroundOpenness;
            public float Density;
        }

        public IvyPlanner(VegetationField field, VegetationSettings settings)
        {
            _field = field;
            _region = field.Region;
            _settings = settings;
            Lands.LandProfile land = Lands.LandProfiles.Of(_region.Land);
            _leafShare = Mathf.Clamp01(land.IvyLeafShare);
            _stemScale = land.IvyStemScale;
            _leafSeed = MazeHash.Combine(_region.Seed, 0x49564C46);
        }

        // Every leaf goes through here; in a land with fewer leaves a hash of its place decides
        // whether it grows, so the random stream (and every other land) stays as it was.
        private void AddLeaf(IvyLeaf leaf)
        {
            if (_leafShare < 1f)
            {
                Vector3 p = leaf.Position;
                float roll = MazeHash.Value01(_leafSeed, Mathf.RoundToInt(p.x * 50f + p.y * 7f), Mathf.RoundToInt(p.z * 50f - p.y * 31f));
                if (roll >= _leafShare)
                {
                    return;
                }
            }

            _plan.IvyLeaves.Add(leaf);
        }

        private void AddStem(IvyStem stem)
        {
            if (_stemScale != 1f)
            {
                stem = new IvyStem(stem.Start, stem.End, stem.WallNormal, stem.Width * _stemScale, stem.StartSway, stem.EndSway,
                    stem.Openness, stem.Along, stem.Free);
            }

            _plan.IvyStems.Add(stem);
        }

        public void Plan(RectInt tiles, FragmentVegetationPlan plan)
        {
            _plan = plan;
            for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    if (!_region.IsWallTile(tx, ty))
                    {
                        continue;
                    }

                    for (int side = 0; side < MazeDirections.Count; side++)
                    {
                        PlanFace(tx, ty, (MazeDirection)side);
                    }
                }
            }

            _plan = null;
        }

        private void PlanFace(int tx, int ty, MazeDirection side)
        {
            int frontX = tx + MazeDirections.Dx(side);
            int frontY = ty + MazeDirections.Dy(side);
            float height = _region.GetWallHeight(tx, ty);
            if (height <= 0f || !_region.IsFloorTile(frontX, frontY) || _region.IsUntouchedTile(frontX, frontY))
            {
                return;
            }

            // Nothing grows inside a gateway: both regions that share it would plant it, and
            // the gatehouse covers those faces anyway.
            if (_region.IsBoundaryTile(frontX, frontY))
            {
                return;
            }

            // Nor under the roof of a hideout or in its doorway, which is walled up.
            if (_region.IsHideoutRoomTile(frontX, frontY) || _region.IsHideoutDoorTile(frontX, frontY))
            {
                return;
            }

            float x0 = MazeMetrics.TileMin(tx);
            float z0 = MazeMetrics.TileMin(ty);
            float x1 = MazeMetrics.TileMax(tx);
            float z1 = MazeMetrics.TileMax(ty);

            // The same corner and direction as FragmentMeshBuilder.AddWallSide: the face starts
            // at the corner that is on the left for someone facing the wall.
            Vector3 corner;
            float width;
            switch (side)
            {
                case MazeDirection.North:
                    corner = new Vector3(x1, 0f, z1);
                    width = x1 - x0;
                    break;
                case MazeDirection.East:
                    corner = new Vector3(x1, 0f, z0);
                    width = z1 - z0;
                    break;
                case MazeDirection.South:
                    corner = new Vector3(x0, 0f, z0);
                    width = x1 - x0;
                    break;
                default:
                    corner = new Vector3(x0, 0f, z1);
                    width = z1 - z0;
                    break;
            }

            Face face;
            face.Normal = MazeDirections.ToVector3(side);
            face.Right = Vector3.Cross(face.Normal, Vector3.up);
            face.Height = height;

            int slots = Mathf.Max(1, Mathf.RoundToInt(width / _settings.IvySlot));
            float slotWidth = width / slots;

            for (int slot = 0; slot < slots; slot++)
            {
                var random = new MazeRandom(unchecked((int)MazeHash.Hash(_field.IvySeed, tx * 4 + (int)side, ty, slot)));
                float along = (slot + 0.15f + 0.7f * random.NextFloat()) * slotWidth;
                Vector3 foot = corner + face.Right * along;

                face.Density = _field.IvyDensity(foot.x, foot.z, frontX, frontY, height);
                if (face.Density <= 0f)
                {
                    continue;
                }

                face.GroundOpenness = _field.GroundOpenness(foot.x + face.Normal.x * 0.01f, foot.z + face.Normal.z * 0.01f);

                if (random.NextFloat() < face.Density * _settings.IvyHangRate)
                {
                    Vector3 top = foot + Vector3.up * height;
                    bool free = random.NextFloat() < _settings.IvyFreeRate && face.Density > 0.3f
                        && height - _settings.IvyFreeClearance > 1.2f;
                    if (free)
                    {
                        GrowFree(ref random, in face, top);
                    }
                    else
                    {
                        float length = Mathf.Min(_settings.IvyHangLength, height * 0.9f)
                            * (0.25f + 0.75f * face.Density) * (0.35f + 0.65f * random.NextFloat());
                        Vector3 start = top + Vector3.down * 0.02f;
                        GrowStrand(ref random, in face, start, (random.NextFloat() - 0.5f) * 0.8f, length, 0, false, 0f);
                    }

                    GrowCrown(ref random, in face, top);
                    _plan.IvyStrands++;
                }

                if (random.NextFloat() < face.Density * _settings.IvyClimbRate)
                {
                    float length = Mathf.Min(_settings.IvyClimbLength, height - 0.3f)
                        * (0.2f + 0.8f * face.Density) * (0.3f + 0.7f * random.NextFloat());
                    Vector3 start = foot + Vector3.up * FootHeight;
                    GrowStrand(ref random, in face, start, (random.NextFloat() - 0.5f) * 0.8f, length, 0, true, 0f);
                    _plan.IvyStrands++;
                }
            }
        }

        // A vine that clings to the wall. heading is the angle from straight down (hanging) or
        // straight up (climbing), positive toward the face's right.
        private void GrowStrand(ref MazeRandom random, in Face face, Vector3 point, float heading, float length, int depth, bool climbing, float rootDistance)
        {
            float step = _settings.IvyStep;
            float vertical = climbing ? 1f : -1f;
            float travelled = 0f;
            float leafCarry = random.NextFloat();
            float sprayCarry = random.NextFloat();
            int leafSide = (random.NextUInt() & 1u) == 0u ? 1 : -1;
            Vector3 lift = face.Normal * StemLift;
            Vector3 stemStart = point;
            float stemStartDistance = rootDistance;
            int stemSteps = 0;

            while (travelled < length)
            {
                heading = Mathf.Clamp((heading + (random.NextFloat() - 0.5f) * 0.55f) * 0.9f, -1.1f, 1.1f);
                Vector3 direction = face.Right * Mathf.Sin(heading) + Vector3.up * (vertical * Mathf.Cos(heading));
                Vector3 next = point + direction * step;
                if (!IsOnFace(next, in face))
                {
                    // Turn back from the end of the wall or from a higher neighbour once; then give up.
                    heading = -heading;
                    direction = face.Right * Mathf.Sin(heading) + Vector3.up * (vertical * Mathf.Cos(heading));
                    next = point + direction * step;
                    if (!IsOnFace(next, in face))
                    {
                        if (depth == 0 && stemSteps > 0)
                        {
                            AddStem(new IvyStem(stemStart + lift, point + lift, face.Normal, 0.012f, 0.02f, 0.02f,
                                _field.WallOpenness(face.GroundOpenness, point.y, face.Height), stemStartDistance, false));
                        }

                        break;
                    }
                }

                float age = travelled / length;
                float bulge = _settings.IvyBulge * Mathf.Clamp01(1f - (face.Height - next.y) / BulgeDepth);
                float openness = _field.WallOpenness(face.GroundOpenness, next.y, face.Height);

                // Only the main vine gets a stem, in pieces of a few steps: forks are hidden by their leaves.
                stemSteps++;
                if (depth == 0 && (stemSteps >= StepsPerStem || travelled + step >= length))
                {
                    float width = Mathf.Lerp(0.026f, 0.01f, age);
                    AddStem(new IvyStem(stemStart + lift, next + lift, face.Normal, width, 0.02f, 0.02f, openness, stemStartDistance, false));
                    stemStart = next;
                    stemStartDistance = rootDistance + travelled + step;
                    stemSteps = 0;
                }

                // Thick under the wall top, thinning into the tail.
                float nearTop = Mathf.Clamp01(1f - (face.Height - next.y) / _settings.IvyTopDepth);
                float thickness = Mathf.Lerp(1.15f, 0.8f, age) * Mathf.Lerp(1f, _settings.IvyTopLeafBoost, nearTop * nearTop);
                sprayCarry += _settings.IvySpraysPerStep * thickness * (depth == 0 ? 1f : 0.7f);
                while (sprayCarry >= 1f)
                {
                    sprayCarry -= 1f;
                    AddWallSpray(ref random, in face, next, direction, age, bulge, openness);
                }

                leafCarry += _settings.IvyLeavesPerStep * thickness;
                while (leafCarry >= 1f)
                {
                    leafCarry -= 1f;
                    leafSide = -leafSide;
                    Vector3 at = next - direction * (step * random.NextFloat());
                    AddWallLeaf(ref random, in face, at, direction, leafSide, age, bulge, openness);
                }

                if (depth < MaxForkDepth && travelled > 0.3f && random.NextFloat() < _settings.IvyBranchChance)
                {
                    float branchLength = (length - travelled) * (0.35f + 0.4f * random.NextFloat());
                    if (branchLength > 0.4f)
                    {
                        float turn = (random.NextFloat() < 0.5f ? -1f : 1f) * (0.5f + 0.5f * random.NextFloat());
                        GrowStrand(ref random, in face, next, heading + turn, branchLength, depth + 1, climbing, rootDistance + travelled);
                    }
                }

                point = next;
                travelled += step;
            }
        }

        private bool IsOnFace(Vector3 point, in Face face)
        {
            return point.y >= FootHeight && _field.IsOnWallFace(point, face.Normal, point.y);
        }

        // A leaf on a clinging vine: it points away from the vine to one side, sags, and its tip
        // stands off the wall.
        private void AddWallLeaf(ref MazeRandom random, in Face face, Vector3 at, Vector3 strandDirection, int side, float age, float bulge, float openness)
        {
            if (_plan.IvyLeaves.Count >= _settings.MaxIvyLeavesPerFragment)
            {
                return;
            }

            float size = Mathf.Lerp(_settings.IvyLeafMax, _settings.IvyLeafMin, age) * (0.8f + 0.4f * random.NextFloat());

            Vector3 lateral = Vector3.Cross(face.Normal, strandDirection);
            float turn = side * (0.6f + 0.9f * random.NextFloat());
            Vector3 inPlane = strandDirection * Mathf.Cos(turn) + lateral * Mathf.Sin(turn);
            inPlane = (inPlane + Vector3.down * (0.35f + 0.5f * random.NextFloat())).normalized;

            float tilt = 0.25f + 0.7f * random.NextFloat() + bulge * 1.5f;
            float cosTilt = Mathf.Cos(tilt);
            float sinTilt = Mathf.Sin(tilt);
            Vector3 axis = inPlane * cosTilt + face.Normal * sinTilt;
            Vector3 normal = face.Normal * cosTilt - inPlane * sinTilt;

            float roll = random.NextFloat() - 0.5f;
            normal = normal * Mathf.Cos(roll) + Vector3.Cross(normal, axis) * Mathf.Sin(roll);

            float standOff = 0.02f + Mathf.Abs(Mathf.Sin(roll)) * size * 0.35f + bulge * random.NextFloat();
            Vector3 position = at + face.Normal * standOff + lateral * (side * 0.01f);
            float sway = 0.04f + 0.25f * Mathf.Clamp01(standOff / 0.25f);

            // At the foot of the wall a sagging or rolled leaf would end up in the ground.
            if (Mathf.Min(position.y, position.y + axis.y * size) < size * 0.7f)
            {
                return;
            }

            AddLeaf(new IvyLeaf(position, axis, normal.normalized, face.Normal, size,
                random.Range(0, FoliageAtlas.IvyLeaves.Length), sway, openness, random.NextFloat(), 0.75f * random.NextFloat()));
        }

        // A spray of leaves lying on the wall beside a vine, its far end a little off the wall.
        private void AddWallSpray(ref MazeRandom random, in Face face, Vector3 at, Vector3 strandDirection, float age, float bulge, float openness)
        {
            if (_plan.IvyLeaves.Count >= _settings.MaxIvyLeavesPerFragment)
            {
                return;
            }

            float size = Mathf.Lerp(_settings.IvySprayMax, _settings.IvySprayMin, age) * (0.8f + 0.4f * random.NextFloat());
            Vector3 lateral = Vector3.Cross(face.Normal, strandDirection);

            // Along the vine, give or take, and sagging.
            float turn = (random.NextFloat() - 0.5f) * 1.6f;
            Vector3 inPlane = strandDirection * Mathf.Cos(turn) + lateral * Mathf.Sin(turn);
            inPlane = (inPlane + Vector3.down * (0.3f * random.NextFloat())).normalized;

            // Half of them lie on the wall and cover it; the others stand off it, so the ivy
            // has depth when seen along the wall.
            bool standing = random.NextFloat() < _settings.IvyStandingSprays;
            float tilt = (standing ? 0.3f + 0.5f * random.NextFloat() : 0.05f + 0.2f * random.NextFloat()) + bulge * 1.2f;
            float cosTilt = Mathf.Cos(tilt);
            float sinTilt = Mathf.Sin(tilt);
            Vector3 axis = inPlane * cosTilt + face.Normal * sinTilt;
            Vector3 normal = face.Normal * cosTilt - inPlane * sinTilt;

            // The spray starts behind the point of the vine it belongs to and to one side of it.
            float standOff = 0.018f + (standing ? 0.08f : 0.03f) * random.NextFloat() + bulge * 0.6f * random.NextFloat();
            Vector3 position = at - inPlane * (size * 0.35f * random.NextFloat())
                + lateral * ((random.NextFloat() - 0.5f) * 0.45f) + face.Normal * standOff;

            // No corner of it may stick out past the end of the wall, above its top or into the ground.
            Vector3 half = Vector3.Cross(face.Normal, inPlane) * (size * FoliageAtlas.IvySpray.Aspect * 0.5f);
            Vector3 end = position + inPlane * size;
            if (!IsOnFace(position - half, in face) || !IsOnFace(position + half, in face)
                || !IsOnFace(end - half, in face) || !IsOnFace(end + half, in face))
            {
                return;
            }

            AddLeaf(new IvyLeaf(position, axis, normal.normalized, face.Normal, size, IvyLeaf.SpraySprite,
                0.04f + 0.3f * Mathf.Clamp01(standOff / 0.25f + sinTilt * 0.6f), openness, random.NextFloat(), 0.7f + 0.3f * random.NextFloat()));
        }

        // The bush on the edge of the wall top where a hanging vine roots: leaves in all
        // directions, some standing above the edge, so the wall gets a soft outline against the sky.
        private void GrowCrown(ref MazeRandom random, in Face face, Vector3 top)
        {
            int sprays = Mathf.RoundToInt(_settings.IvyCrownSprays * (0.4f + 0.6f * face.Density) * (0.6f + 0.8f * random.NextFloat()));
            for (int i = 0; i < sprays; i++)
            {
                if (_plan.IvyLeaves.Count >= _settings.MaxIvyLeavesPerFragment)
                {
                    return;
                }

                float sprayAlong = (random.NextFloat() - 0.5f) * 0.7f;
                Vector3 sprayFoot = top + face.Right * sprayAlong + Vector3.down * 0.05f;
                if (!_field.IsOnWallFace(sprayFoot, face.Normal, sprayFoot.y))
                {
                    continue;
                }

                // Rooted on the edge, arching out and over it.
                // Mostly outward and down: sprays standing straight up would make a comb of the skyline.
                float lift = random.NextFloat();
                float pitch = -1f + 1.7f * lift * lift;
                Vector3 outward = (face.Normal + face.Right * ((random.NextFloat() - 0.5f) * 1.2f)).normalized;
                Vector3 sprayAxis = (outward * Mathf.Cos(pitch) * 0.7f + Vector3.up * Mathf.Sin(pitch)).normalized;
                Vector3 sprayToward = face.Normal * 0.6f + Vector3.up + face.Right * ((random.NextFloat() - 0.5f) * 0.6f);
                Vector3 sprayNormal = sprayToward - sprayAxis * Vector3.Dot(sprayToward, sprayAxis);
                if (sprayNormal.sqrMagnitude < 0.0001f)
                {
                    sprayNormal = Vector3.Cross(sprayAxis, face.Right);
                }

                float spraySize = Mathf.Lerp(_settings.IvySprayMin, _settings.IvySprayMax, random.NextFloat());
                Vector3 sprayPosition = top + face.Right * sprayAlong + Vector3.up * (-0.12f + 0.1f * random.NextFloat())
                    + face.Normal * (0.02f + 0.06f * random.NextFloat());
                AddLeaf(new IvyLeaf(sprayPosition, sprayAxis, sprayNormal.normalized, face.Normal, spraySize, IvyLeaf.SpraySprite,
                    0.12f + 0.15f * random.NextFloat(), 1f, random.NextFloat(), 0.8f + 0.2f * random.NextFloat()));
            }

            int count = Mathf.RoundToInt(_settings.IvyCrownLeaves * (0.4f + 0.6f * face.Density) * (0.6f + 0.8f * random.NextFloat()));
            for (int i = 0; i < count; i++)
            {
                if (_plan.IvyLeaves.Count >= _settings.MaxIvyLeavesPerFragment)
                {
                    return;
                }

                float along = (random.NextFloat() + random.NextFloat() - 1f) * 0.5f;
                float rise = -0.3f + 0.45f * random.NextFloat();
                float standOff = 0.03f + random.NextFloat() * _settings.IvyBulge;

                // The neighbouring wall may be lower or end here: no leaves in the air beside the wall.
                Vector3 onWall = top + face.Right * along + Vector3.down * 0.05f;
                if (!_field.IsOnWallFace(onWall, face.Normal, onWall.y))
                {
                    continue;
                }

                Vector3 position = top + face.Right * along + Vector3.up * rise + face.Normal * standOff;
                Vector3 axis = (face.Normal * (0.2f + random.NextFloat())
                    + Vector3.down * (random.NextFloat() * 1.2f - 0.3f)
                    + face.Right * ((random.NextFloat() - 0.5f) * 1.2f)).normalized;

                Vector3 toward = face.Normal + Vector3.up * 0.7f
                    + face.Right * ((random.NextFloat() - 0.5f) * 0.8f) + Vector3.up * ((random.NextFloat() - 0.5f) * 0.8f);
                Vector3 normal = toward - axis * Vector3.Dot(toward, axis);
                if (normal.sqrMagnitude < 0.0001f)
                {
                    normal = Vector3.Cross(axis, face.Right);
                }

                float size = Mathf.Lerp(_settings.IvyLeafMin, _settings.IvyLeafMax, random.NextFloat()) * 1.1f;
                AddLeaf(new IvyLeaf(position, axis, normal.normalized, face.Normal, size,
                    random.Range(0, FoliageAtlas.IvyLeaves.Length), 0.15f + 0.2f * random.NextFloat(), 1f, random.NextFloat(), 0.75f * random.NextFloat()));
            }
        }

        // A strand that swings out from the wall top and hangs in the air. The further below its
        // root, the more the wind may move it.
        private void GrowFree(ref MazeRandom random, in Face face, Vector3 top)
        {
            float length = Mathf.Min(_settings.IvyFreeLength * (0.4f + 0.6f * random.NextFloat()), face.Height - _settings.IvyFreeClearance);
            float reach = 0.2f + 0.25f * random.NextFloat();
            float step = _settings.IvyStep;
            float drift = 0f;
            float travelled = 0f;
            Vector3 point = top + face.Normal * 0.03f;
            float pointSway = 0f;

            while (travelled < length)
            {
                float below = travelled + step;
                drift += (random.NextFloat() - 0.5f) * 0.035f;
                float standOff = 0.03f + reach * VegetationField.Smooth01(below / 0.45f);
                Vector3 next = top + face.Right * drift + Vector3.down * below + face.Normal * standOff;
                float sway = Mathf.Pow(Mathf.Clamp01((below - 0.2f) / 2.8f), 1.3f);
                float age = travelled / length;
                float openness = _field.WallOpenness(face.GroundOpenness, next.y, face.Height);

                AddStem(new IvyStem(point, next, face.Normal, Mathf.Lerp(0.02f, 0.008f, age), pointSway, sway, openness, travelled, true));

                if (random.NextFloat() < 0.35f && _plan.IvyLeaves.Count < _settings.MaxIvyLeavesPerFragment)
                {
                    // A spray hanging from the strand, turned any way around it.
                    float sprayYaw = random.NextFloat() * Mathf.PI * 2f;
                    Vector3 sprayRadial = face.Right * Mathf.Cos(sprayYaw) + face.Normal * Mathf.Sin(sprayYaw);
                    Vector3 sprayAxis = (Vector3.down + sprayRadial * (0.15f + 0.3f * random.NextFloat())).normalized;
                    Vector3 sprayNormal = Vector3.Cross(sprayAxis, Vector3.Cross(sprayRadial, sprayAxis)).normalized;
                    float spraySize = Mathf.Lerp(_settings.IvySprayMax, _settings.IvySprayMin, age) * (0.6f + 0.3f * random.NextFloat());
                    AddLeaf(new IvyLeaf(point, sprayAxis, sprayNormal, face.Normal, spraySize, IvyLeaf.SpraySprite,
                        Mathf.Max(sway, 0.1f), openness, random.NextFloat(), 0.7f + 0.3f * random.NextFloat()));
                }

                int leaves = random.NextFloat() < 0.45f ? 2 : 1;
                for (int i = 0; i < leaves && _plan.IvyLeaves.Count < _settings.MaxIvyLeavesPerFragment; i++)
                {
                    float yaw = random.NextFloat() * Mathf.PI * 2f;
                    Vector3 radial = face.Right * Mathf.Cos(yaw) + face.Normal * Mathf.Sin(yaw);
                    Vector3 axis = (radial * 0.75f + Vector3.down * (0.4f + 0.6f * random.NextFloat())).normalized;
                    Vector3 toward = radial * 0.6f + Vector3.up * 0.8f;
                    Vector3 normal = (toward - axis * Vector3.Dot(toward, axis)).normalized;
                    float size = Mathf.Lerp(_settings.IvyLeafMax, _settings.IvyLeafMin, age) * (0.75f + 0.35f * random.NextFloat());
                    Vector3 position = Vector3.Lerp(point, next, random.NextFloat()) + radial * 0.012f;

                    AddLeaf(new IvyLeaf(position, axis, normal, face.Normal, size,
                        random.Range(0, FoliageAtlas.IvyLeaves.Length), Mathf.Max(sway, 0.1f), openness, random.NextFloat(), 0.75f * random.NextFloat()));
                }

                point = next;
                pointSway = sway;
                travelled += step;
            }
        }
    }
}
