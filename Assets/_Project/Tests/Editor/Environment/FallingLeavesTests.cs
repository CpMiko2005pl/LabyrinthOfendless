using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Environment;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Environment
{
    /// <summary>
    /// The dry leaves that fall in the Dead Forest: only there, faded in with the land, more in
    /// the wind and fewer in the rain, and drawing them allocates nothing frame after frame.
    /// </summary>
    public sealed class FallingLeavesTests
    {
        [Test]
        public void LeavesFall_OnlyInTheForest_MoreInTheWind_FewerInTheRain()
        {
            Assert.That(LandAtmospheres.Of(LandKind.OvergrownWalls).FallingLeaves, Is.EqualTo(0f));
            Assert.That(LandAtmospheres.Of(LandKind.MistyMarshes).FallingLeaves, Is.EqualTo(0f));
            Assert.That(LandAtmospheres.Of(LandKind.DeadForest).FallingLeaves, Is.EqualTo(1f));

            Assert.That(LeafFallRenderer.AmountFor(0f, 0f, 1f), Is.EqualTo(0f));
            Assert.That(LeafFallRenderer.AmountFor(1f, 0f, 1f), Is.EqualTo(1f));
            Assert.That(LeafFallRenderer.AmountFor(1f, 0f, 0.2f), Is.LessThan(LeafFallRenderer.AmountFor(1f, 0f, 0.8f)));
            Assert.That(LeafFallRenderer.AmountFor(1f, 1f, 1f), Is.LessThan(0.5f));
            Assert.That(LeafFallRenderer.WindVelocity(Vector3.right, 1f).x, Is.EqualTo(LeafFallRenderer.WindDrift).Within(1e-4f));

            // Halfway through the fade from the walls into the forest, half the leaves.
            LandAtmosphere half = LandAtmosphere.Lerp(LandAtmospheres.Of(LandKind.OvergrownWalls), LandAtmospheres.Of(LandKind.DeadForest), 0.5f);
            Assert.That(half.FallingLeaves, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void AshFalls_OnlyInPopielisko_AndFadesWithTheLand()
        {
            Assert.That(LandAtmospheres.Of(LandKind.Popielisko).FallingAsh, Is.EqualTo(1f));
            Assert.That(LandAtmospheres.Of(LandKind.Popielisko).FallingLeaves, Is.EqualTo(0f), "ash instead of leaves");
            Assert.That(LandAtmospheres.Of(LandKind.OvergrownWalls).FallingAsh, Is.EqualTo(0f));
            Assert.That(LandAtmospheres.Of(LandKind.MistyMarshes).FallingAsh, Is.EqualTo(0f));
            Assert.That(LandAtmospheres.Of(LandKind.DeadForest).FallingAsh, Is.EqualTo(0f));
            Assert.That(LandAtmospheres.Of(LandKind.HunterQuarter).FallingAsh, Is.EqualTo(0f));

            LandAtmosphere half = LandAtmosphere.Lerp(LandAtmospheres.Of(LandKind.HunterQuarter), LandAtmospheres.Of(LandKind.Popielisko), 0.5f);
            Assert.That(half.FallingAsh, Is.EqualTo(0.5f).Within(1e-4f));

            Assert.That(LandAtmospheres.Of(LandKind.Popielisko).FogScale, Is.EqualTo(3.4f).Within(1e-6f), "sheet §3: 35-60 m by day");
        }

        [Test]
        public void NothingFalls_InBladeMury_AndTheFogIsWhite()
        {
            LandAtmosphere air = LandAtmospheres.Of(LandKind.BladeMury);
            Assert.That(air.FallingLeaves, Is.EqualTo(0f), "nothing falls (sheet §3)");
            Assert.That(air.FallingAsh, Is.EqualTo(0f), "nothing falls (sheet §3)");
            Assert.That(air.FogScale, Is.EqualTo(3.4f).Within(1e-6f), "sheet §3: 35-60 m by day, then whiteness");
            Assert.That(air.FogTint, Is.EqualTo(new Color(0.97f, 0.97f, 0.96f, 1f)));
            Assert.That(air.WindScale, Is.EqualTo(0.12f).Within(1e-6f), "windless");
            Assert.That(air.NightLift, Is.EqualTo(0.22f).Within(1e-6f), "a pale night");

            LandAtmosphere half = LandAtmosphere.Lerp(LandAtmospheres.Of(LandKind.Popielisko), air, 0.5f);
            Assert.That(half.FallingAsh, Is.EqualTo(0.5f).Within(1e-4f), "the ash fades out on the way into the silence");
        }

        [Test]
        public void TheMesh_HoldsEveryLeafOnceInTheBox()
        {
            Mesh mesh = LeafFallRenderer.BuildMesh(100, 3u);
            try
            {
                Assert.That(mesh.vertexCount, Is.EqualTo(400));
                Assert.That(mesh.GetIndexCount(0), Is.EqualTo(600));
                foreach (Vector3 v in mesh.vertices)
                {
                    Assert.That(v.x, Is.InRange(0f, 1f));
                    Assert.That(v.y, Is.InRange(0f, 1f));
                    Assert.That(v.z, Is.InRange(0f, 1f));
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void SteadyFrames_AllocateNothing()
        {
            var host = new GameObject("LeafAllocTest");
            var eye = new GameObject("LeafAllocCamera");
            Camera camera = eye.AddComponent<Camera>();
            eye.transform.position = new Vector3(-6000f, 1.7f, 6000f);
            WeatherResources resources = WeatherResources.Load();
            var occlusion = new RainOcclusion();
            var leaves = new LeafFallRenderer(host.transform, resources, occlusion);
            try
            {
                void Frame(int i)
                {
                    float wind = 0.5f + 0.4f * Mathf.Sin(i * 0.05f);
                    occlusion.Update(eye.transform.position);
                    leaves.Draw(camera, LeafFallRenderer.AmountFor(1f, 0f, wind), LeafFallRenderer.WindVelocity(Vector3.right, wind), 0.016f);
                }

                for (int i = 0; i < 100; i++)
                {
                    Frame(i);
                }

                Assert.That(() =>
                {
                    for (int i = 0; i < 300; i++)
                    {
                        Frame(i);
                    }
                }, UnityEngine.TestTools.Constraints.Is.Not.AllocatingGCMemory(), "300 steady frames");
                Assert.That(leaves.VisibleLeaves, Is.GreaterThan(0), "leaves fall");
            }
            finally
            {
                leaves.Dispose();
                occlusion.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(host);
            }
        }
    }
}
