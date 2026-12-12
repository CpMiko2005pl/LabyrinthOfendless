using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Turns a vegetation plan into the vertices of four meshes: ivy (leaf cards and vine
    /// ribbons), grass (tufts of bent blade strips), ferns (rosettes of arching fronds) and
    /// reeds (clumps of tall, nearly upright blades).
    /// Touches no Unity object, so it may run on a worker thread.
    /// <para>
    /// Vertex data is what Labyrinth/Foliage expects (Shaders/Include/LabyrinthFoliageInput.hlsl):
    /// colour r = sky openness, g = random per card, b = 0 at the attached end and 1 at the
    /// tip, a = how far the wind may carry the vertex; uv1 = normal of what the plant grows
    /// on, and the card's place in the thinning order.
    /// </para>
    /// </summary>
    public sealed class VegetationMeshBuilder
    {
        private const float TangentSign = -1f;
        private const float StemTextureLength = 2f;
        private const float GroundSink = 0.03f;
        private const int FernSegments = 3;
        private const int ReedSegments = 3;

        private readonly VegetationSettings _settings;

        public VegetationMeshBuilder(VegetationSettings settings = null)
        {
            _settings = settings ?? VegetationSettings.Default;
        }

        /// <summary>
        /// Fills the meshes from a plan. Positions are written relative to
        /// <paramref name="origin"/>, the fragment's minimum corner in region space. Without
        /// <paramref name="reeds"/> the reeds of the plan are left out.
        /// </summary>
        public void Build(FragmentVegetationPlan plan, Vector3 origin, FoliageMeshData ivy, FoliageMeshData grass, FoliageMeshData ferns,
            FoliageMeshData reeds = null)
        {
            ivy.Clear();
            grass.Clear();
            ferns.Clear();
            if (reeds != null)
            {
                reeds.Clear();
                for (int i = 0; i < plan.Reeds.Count; i++)
                {
                    AddReed(reeds, plan.Reeds[i], origin);
                }
            }

            for (int i = 0; i < plan.IvyStems.Count; i++)
            {
                AddStem(ivy, plan.IvyStems[i], origin);
            }

            for (int i = 0; i < plan.IvyLeaves.Count; i++)
            {
                AddLeaf(ivy, plan.IvyLeaves[i], origin);
            }

            for (int i = 0; i < plan.GrassTufts.Count; i++)
            {
                AddTuft(grass, plan.GrassTufts[i], origin);
            }

            for (int i = 0; i < plan.Ferns.Count; i++)
            {
                AddFern(ferns, plan.Ferns[i], origin);
            }
        }

        private static void AddLeaf(FoliageMeshData mesh, in IvyLeaf leaf, Vector3 origin)
        {
            FoliageSprite sprite = leaf.IsSpray ? FoliageAtlas.IvySpray : FoliageAtlas.IvyLeaves[leaf.Sprite];
            float width = leaf.Size * sprite.Aspect;
            Vector3 right = Vector3.Cross(leaf.Normal, leaf.Axis);
            Vector3 foot = leaf.Position - origin;
            Vector3 bottomLeft = foot - right * (width * sprite.Pivot);
            Vector3 bottomRight = foot + right * (width * (1f - sprite.Pivot));
            Vector3 rise = leaf.Axis * leaf.Size;

            byte openness = FoliageVertex.PackUnit8(leaf.Openness);
            byte random = FoliageVertex.PackUnit8(leaf.Random);
            // A spray is shaded less at its foot, where its leaves are attached all along it,
            // and moves less there: it is rooted on the wall, a leaf rides on its vine.
            var attached = new Color32(openness, random, leaf.IsSpray ? (byte)110 : (byte)0, FoliageVertex.PackUnit8(leaf.Sway * (leaf.IsSpray ? 0.25f : 0.8f)));
            var tip = new Color32(openness, random, 255, FoliageVertex.PackUnit8(leaf.Sway));

            int a = mesh.AddVertex(bottomLeft, leaf.Normal, right, TangentSign, attached, sprite.UMin, sprite.VMin, leaf.WallNormal, leaf.FadeOrder);
            int b = mesh.AddVertex(bottomRight, leaf.Normal, right, TangentSign, attached, sprite.UMax, sprite.VMin, leaf.WallNormal, leaf.FadeOrder);
            int c = mesh.AddVertex(bottomLeft + rise, leaf.Normal, right, TangentSign, tip, sprite.UMin, sprite.VMax, leaf.WallNormal, leaf.FadeOrder);
            int d = mesh.AddVertex(bottomRight + rise, leaf.Normal, right, TangentSign, tip, sprite.UMax, sprite.VMax, leaf.WallNormal, leaf.FadeOrder);
            mesh.AddQuad(a, b, c, d);
        }

        // A vine is a ribbon lying on the wall; a free strand gets a second ribbon across the
        // first, so it does not vanish when seen along the wall.
        private static void AddStem(FoliageMeshData mesh, in IvyStem stem, Vector3 origin)
        {
            Vector3 start = stem.Start - origin;
            Vector3 end = stem.End - origin;
            Vector3 along = end - start;
            float length = along.magnitude;
            if (length < 0.0001f)
            {
                return;
            }

            along /= length;
            Vector3 side = Vector3.Cross(stem.WallNormal, along);
            if (side.sqrMagnitude < 0.0001f)
            {
                return;
            }

            side.Normalize();
            AddStemRibbon(mesh, stem, start, end, along, side, length);
            if (stem.Free)
            {
                AddStemRibbon(mesh, stem, start, end, along, Vector3.Cross(side, along), length);
            }
        }

        private static void AddStemRibbon(FoliageMeshData mesh, in IvyStem stem, Vector3 start, Vector3 end, Vector3 along, Vector3 side, float length)
        {
            FoliageSprite sprite = FoliageAtlas.IvyStem;
            Vector3 half = side * (stem.Width * 0.5f);
            Vector3 normal = Vector3.Cross(along, side);

            float range = sprite.VMax - sprite.VMin;
            float phase = stem.Along / StemTextureLength;
            phase -= Mathf.Floor(phase);
            float v0 = sprite.VMin + phase * range;
            float v1 = Mathf.Min(v0 + length / StemTextureLength * range, sprite.VMax);

            byte openness = FoliageVertex.PackUnit8(stem.Openness);
            var startColor = new Color32(openness, 128, 0, FoliageVertex.PackUnit8(stem.StartSway));
            var endColor = new Color32(openness, 128, 0, FoliageVertex.PackUnit8(stem.EndSway));

            int a = mesh.AddVertex(start - half, normal, side, TangentSign, startColor, sprite.UMin, v0, stem.WallNormal, 0f);
            int b = mesh.AddVertex(start + half, normal, side, TangentSign, startColor, sprite.UMax, v0, stem.WallNormal, 0f);
            int c = mesh.AddVertex(end - half, normal, side, TangentSign, endColor, sprite.UMin, v1, stem.WallNormal, 0f);
            int d = mesh.AddVertex(end + half, normal, side, TangentSign, endColor, sprite.UMax, v1, stem.WallNormal, 0f);
            mesh.AddQuad(a, b, c, d);
        }

        // A tuft is a few cards that cross near its middle and lean outward, more toward the
        // tip. Each card shows several neighbouring blades of the atlas, so a tuft of four
        // cards has a dozen blades.
        private void AddTuft(FoliageMeshData mesh, in GroundPlant tuft, Vector3 origin)
        {
            var random = new MazeRandom(unchecked((int)tuft.Seed), 1);
            byte openness = FoliageVertex.PackUnit8(tuft.Openness);
            Vector3 centre = tuft.Position - origin;
            FoliageSprite[] blades = FoliageAtlas.GrassBlades;

            // Blades of one tuft share most of their random number: they are dry or green
            // together and sway together.
            float tuftRandom = random.NextFloat();
            float firstYaw = random.NextFloat() * Mathf.PI;

            for (int card = 0; card < tuft.Cards; card++)
            {
                // Cards are spread over the half turn, alternating the side they lean to.
                float yaw = firstYaw + Mathf.PI * (card + random.NextFloat() * 0.6f) / tuft.Cards + (card % 2 == 0 ? 0f : Mathf.PI);
                var lean = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 root = centre + lean * (tuft.Spread * random.NextFloat());

                if (tuft.WallDistance < 0.6f)
                {
                    // Close to a wall the blades lean into the open.
                    float push = 1.4f * (1f - tuft.WallDistance / 0.6f);
                    lean = (lean + new Vector3(tuft.AwayFromWall.x, 0f, tuft.AwayFromWall.y) * push).normalized;
                }

                float height = tuft.Height * (0.6f + 0.4f * random.NextFloat());
                int span = Mathf.Min(blades.Length, height > 0.4f ? random.Range(2, 5) : random.Range(1, 4));
                int first = random.Range(0, blades.Length - span + 1);
                float uMin = blades[first].UMin;
                float uMax = blades[first + span - 1].UMax;
                float vMin = 1f;
                float vMax = 0f;
                for (int i = first; i < first + span; i++)
                {
                    vMin = Mathf.Min(vMin, blades[i].VMin);
                    vMax = Mathf.Max(vMax, blades[i].VMax);
                }

                float width = height * (uMax - uMin) / (vMax - vMin) * _settings.GrassBladeWiden;
                float bendFoot = 0.06f + 0.25f * random.NextFloat();
                float droop = random.NextFloat();
                float bendTip = bendFoot + 0.2f + 0.8f * droop * droop;
                int segments = height > 0.45f ? 2 : 1;
                float reach = Mathf.Clamp(height / 0.9f, 0.25f, 1f);

                byte cardRandom = FoliageVertex.PackUnit8(Mathf.Repeat(tuftRandom + (random.NextFloat() - 0.5f) * 0.04f, 1f));
                float fadeOrder = random.NextFloat();
                Vector3 widthAxis = Vector3.Cross(Vector3.up, lean);
                Vector3 half = widthAxis * (width * 0.5f);
                Vector3 volumeNormal = (Vector3.up + lean * 0.3f).normalized;

                Vector3 spine = root + Vector3.down * GroundSink;
                Vector3 direction = Vector3.up * Mathf.Cos(bendFoot) + lean * Mathf.Sin(bendFoot);
                int previous = -1;

                for (int row = 0; row <= segments; row++)
                {
                    float t = row / (float)segments;
                    if (row > 0)
                    {
                        float bend = Mathf.Lerp(bendFoot, bendTip, (row - 0.5f) / segments);
                        direction = Vector3.up * Mathf.Cos(bend) + lean * Mathf.Sin(bend);
                        spine += direction * (height / segments);
                    }

                    Vector3 normal = Vector3.Cross(direction, widthAxis);
                    var color = new Color32(openness, cardRandom, FoliageVertex.PackUnit8(t), FoliageVertex.PackUnit8(Mathf.Pow(t, 1.5f) * reach));
                    float v = Mathf.Lerp(vMin, vMax, t);
                    int index = mesh.AddVertex(spine - half, normal, widthAxis, TangentSign, color, uMin, v, volumeNormal, fadeOrder);
                    mesh.AddVertex(spine + half, normal, widthAxis, TangentSign, color, uMax, v, volumeNormal, fadeOrder);

                    if (previous >= 0)
                    {
                        mesh.AddQuad(previous, previous + 1, index, index + 1);
                    }

                    previous = index;
                }
            }
        }

        // A clump of reeds: blades standing nearly upright from a small patch of ground (or of
        // the bottom under the water), each leaning a little outward and some bowing over at
        // the tip. Every blade is its own strip, so the clump has no crossed-card look.
        private void AddReed(FoliageMeshData mesh, in GroundPlant clump, Vector3 origin)
        {
            var random = new MazeRandom(unchecked((int)clump.Seed), 3);
            byte openness = FoliageVertex.PackUnit8(clump.Openness);
            Vector3 centre = clump.Position - origin;
            FoliageSprite[] blades = FoliageAtlas.ReedBlades;
            float clumpRandom = random.NextFloat();

            for (int blade = 0; blade < clump.Cards; blade++)
            {
                float angle = random.NextFloat() * Mathf.PI * 2f;
                float radius = clump.Spread * Mathf.Sqrt(random.NextFloat());
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 root = centre + outward * radius;

                // The middle of the clump stands tallest.
                float inner = 1f - 0.35f * (radius / Mathf.Max(0.01f, clump.Spread));
                float height = clump.Height * inner * (0.7f + 0.3f * random.NextFloat());
                FoliageSprite sprite = blades[random.Range(0, blades.Length)];
                float width = Mathf.Clamp(height * (sprite.UMax - sprite.UMin) / (sprite.VMax - sprite.VMin) * _settings.ReedBladeWiden, 0.025f, 0.09f);

                Vector3 lean = (outward + new Vector3(random.NextFloat() - 0.5f, 0f, random.NextFloat() - 0.5f) * 0.6f).normalized;
                if (clump.WallDistance < 0.8f)
                {
                    lean = (lean + new Vector3(clump.AwayFromWall.x, 0f, clump.AwayFromWall.y) * 1.2f).normalized;
                }

                float bendFoot = 0.03f + 0.12f * random.NextFloat();
                float droop = random.NextFloat();
                float bendTip = bendFoot + 0.08f + (droop > 0.7f ? 0.9f * (droop - 0.7f) / 0.3f : 0.2f * droop);

                // A blade twists a little about its own axis, so the flat side does not face one way.
                float twist = random.NextFloat() * Mathf.PI;
                Vector3 widthAxis = Vector3.Cross(Vector3.up, lean) * Mathf.Cos(twist) + lean * Mathf.Sin(twist);
                widthAxis.y = 0f;
                widthAxis.Normalize();
                Vector3 half = widthAxis * (width * 0.5f);
                Vector3 volumeNormal = (Vector3.up + outward * 0.35f).normalized;
                byte cardRandom = FoliageVertex.PackUnit8(Mathf.Repeat(clumpRandom + (random.NextFloat() - 0.5f) * 0.12f, 1f));
                float fadeOrder = random.NextFloat();

                Vector3 spine = root + Vector3.down * GroundSink;
                Vector3 direction = Vector3.up * Mathf.Cos(bendFoot) + lean * Mathf.Sin(bendFoot);
                int previous = -1;
                for (int row = 0; row <= ReedSegments; row++)
                {
                    float t = row / (float)ReedSegments;
                    if (row > 0)
                    {
                        float bend = Mathf.Lerp(bendFoot, bendTip, (row - 0.5f) / ReedSegments);
                        direction = Vector3.up * Mathf.Cos(bend) + lean * Mathf.Sin(bend);
                        spine += direction * (height / ReedSegments);
                    }

                    Vector3 normal = Vector3.Cross(direction, widthAxis);
                    var color = new Color32(openness, cardRandom, FoliageVertex.PackUnit8(t), FoliageVertex.PackUnit8(Mathf.Pow(t, 1.6f)));
                    float v = Mathf.Lerp(sprite.VMin, sprite.VMax, t);
                    int index = mesh.AddVertex(spine - half, normal, widthAxis, TangentSign, color, sprite.UMin, v, volumeNormal, fadeOrder);
                    mesh.AddVertex(spine + half, normal, widthAxis, TangentSign, color, sprite.UMax, v, volumeNormal, fadeOrder);
                    if (previous >= 0)
                    {
                        mesh.AddQuad(previous, previous + 1, index, index + 1);
                    }

                    previous = index;
                }
            }
        }

        // Fronds rise steeply from the crown and arch over until their tips hang. Fronds that
        // point at a wall are shortened so they do not pass through it.
        private void AddFern(FoliageMeshData mesh, in GroundPlant fern, Vector3 origin)
        {
            var random = new MazeRandom(unchecked((int)fern.Seed), 2);
            byte openness = FoliageVertex.PackUnit8(fern.Openness);
            Vector3 centre = fern.Position - origin;
            float firstYaw = random.NextFloat() * Mathf.PI * 2f;

            for (int frond = 0; frond < fern.Cards; frond++)
            {
                float yaw = firstYaw + Mathf.PI * 2f * (frond + (random.NextFloat() - 0.5f) * 0.7f) / fern.Cards;
                var outward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                float length = fern.Height * (0.7f + 0.3f * random.NextFloat());
                FoliageSprite sprite = FoliageAtlas.FernFronds[random.Range(0, FoliageAtlas.FernFronds.Length)];
                float rise = 1.0f + 0.35f * random.NextFloat();
                float hang = 0.1f - 0.45f * random.NextFloat();
                byte cardRandom = FoliageVertex.PackUnit8(random.NextFloat());
                float fadeOrder = random.NextFloat();

                float intoWall = -(outward.x * fern.AwayFromWall.x + outward.z * fern.AwayFromWall.y);
                if (intoWall > 0.05f)
                {
                    float room = (fern.WallDistance - 0.04f) / intoWall;
                    length = Mathf.Min(length, room / 0.85f);
                }

                if (length < 0.22f)
                {
                    continue;
                }

                float width = length * sprite.Aspect * 1.15f;
                float reach = Mathf.Clamp(length / 0.9f, 0.25f, 1f);
                Vector3 widthAxis = Vector3.Cross(Vector3.up, outward);
                Vector3 left = widthAxis * (-width * sprite.Pivot);
                Vector3 right = widthAxis * (width * (1f - sprite.Pivot));
                Vector3 volumeNormal = (Vector3.up + outward * 0.4f).normalized;

                Vector3 spine = centre + outward * fern.Spread + Vector3.up * 0.02f;
                Vector3 direction = outward * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise);
                int previous = -1;

                for (int row = 0; row <= FernSegments; row++)
                {
                    float t = row / (float)FernSegments;
                    if (row > 0)
                    {
                        float elevation = Mathf.Lerp(rise, hang, (row - 0.5f) / FernSegments);
                        direction = outward * Mathf.Cos(elevation) + Vector3.up * Mathf.Sin(elevation);
                        spine += direction * (length / FernSegments);
                        spine.y = Mathf.Max(spine.y, 0.03f);
                    }

                    Vector3 normal = Vector3.Cross(direction, widthAxis);
                    var color = new Color32(openness, cardRandom, FoliageVertex.PackUnit8(t), FoliageVertex.PackUnit8(t * t * reach));
                    float v = Mathf.Lerp(sprite.VMin, sprite.VMax, t);
                    int first = mesh.AddVertex(spine + left, normal, widthAxis, TangentSign, color, sprite.UMin, v, volumeNormal, fadeOrder);
                    mesh.AddVertex(spine + right, normal, widthAxis, TangentSign, color, sprite.UMax, v, volumeNormal, fadeOrder);

                    if (previous >= 0)
                    {
                        mesh.AddQuad(previous, previous + 1, first, first + 1);
                    }

                    previous = first;
                }
            }
        }
    }
}
