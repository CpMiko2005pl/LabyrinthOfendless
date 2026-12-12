using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    public sealed class FlareFearTests
    {
        private static readonly Vector3 FlareAt = new Vector3(10f, 0f, 10f);

        private static List<BurningFlare> OneFlare()
        {
            return new List<BurningFlare> { new BurningFlare { Position = FlareAt, LightRadius = 24f, SecondsLeft = 30f } };
        }

        [Test]
        public void KeepOut_IsWhereTheLightIsStrongerThanTheLimit()
        {
            BurningFlare flare = OneFlare()[0];
            float keepOut = FlareFear.KeepOut(flare);
            Assert.AreEqual(24f * (1f - FlareFear.LostLightLimit), keepOut, 1e-4f);

            WorldFlares.Publish(OneFlare());
            try
            {
                float atEdge = WorldFlares.LightAt(FlareAt + Vector3.right * keepOut);
                Assert.AreEqual(FlareFear.LostLightLimit, atEdge, 1e-3f);
            }
            finally
            {
                WorldFlares.Reset();
            }
        }

        [Test]
        public void NoFlares_LeaveTheLostAlone()
        {
            LostFlareStep step = FlareFear.DecideLost(Vector3.zero, Vector3.one, Vector3.one, new List<BurningFlare>());
            Assert.IsFalse(step.Engaged);
        }

        [Test]
        public void ALostInTheLight_RunsOutOfIt()
        {
            List<BurningFlare> flares = OneFlare();
            Vector3 lost = FlareAt + new Vector3(3f, 0.2f, 0f);
            LostFlareStep step = FlareFear.DecideLost(lost, FlareAt, FlareAt, flares);

            Assert.IsTrue(step.Engaged);
            Assert.IsTrue(step.Flee);
            Assert.IsFalse(step.Hold);
            Assert.Greater(Vector3.Distance(Flat(step.Goal), Flat(FlareAt)), FlareFear.KeepOut(flares[0]));
            Assert.Greater(step.Goal.x, FlareAt.x, "it runs out on its own side");

            LostFlareStep onTop = FlareFear.DecideLost(FlareAt, FlareAt, FlareAt, flares);
            Assert.IsTrue(onTop.Flee);
            Assert.Greater(Vector3.Distance(onTop.Goal, FlareAt), FlareFear.KeepOut(flares[0]), "standing on the flare still gives a way out");
        }

        [Test]
        public void AChaseIntoTheLight_StopsAtItsEdge()
        {
            List<BurningFlare> flares = OneFlare();
            float keepOut = FlareFear.KeepOut(flares[0]);
            Vector3 lost = FlareAt + new Vector3(keepOut + 10f, 0f, 0f);
            Vector3 player = FlareAt + new Vector3(2f, 0f, 0f);

            LostFlareStep step = FlareFear.DecideLost(lost, player, lost, flares);
            Assert.IsTrue(step.Engaged);
            Assert.IsFalse(step.Flee);
            float distance = Vector3.Distance(Flat(step.Goal), Flat(FlareAt));
            Assert.AreEqual(keepOut + FlareFear.EdgeMargin, distance, 1e-3f, "it waits just outside the light, on its side");
            Assert.Greater(step.Goal.x, FlareAt.x);
        }

        [Test]
        public void APathThroughTheLight_IsHeld_APathPastItIsNot()
        {
            List<BurningFlare> flares = OneFlare();
            float keepOut = FlareFear.KeepOut(flares[0]);
            Vector3 lost = FlareAt + new Vector3(-keepOut - 5f, 0f, 0f);
            Vector3 beyond = FlareAt + new Vector3(keepOut + 5f, 0f, 0f);

            LostFlareStep through = FlareFear.DecideLost(lost, beyond, beyond, flares);
            Assert.IsTrue(through.Engaged);
            Assert.IsTrue(through.Hold, "the straight way leads through the light");

            Vector3 aside = FlareAt + new Vector3(keepOut + 5f, 0f, keepOut + 3f);
            Vector3 corner = FlareAt + new Vector3(-keepOut - 5f, 0f, keepOut + 3f);
            LostFlareStep around = FlareFear.DecideLost(lost, aside, corner, flares);
            Assert.IsFalse(around.Engaged, "a path that goes round the light is walked as it is");
        }

        [Test]
        public void TheLightIsFlat_HeightDoesNotCount()
        {
            List<BurningFlare> flares = OneFlare();
            Assert.IsTrue(FlareFear.InLight(FlareAt + new Vector3(2f, 5f, 0f), flares, 0f, out int index));
            Assert.AreEqual(0, index);
            Assert.IsFalse(FlareFear.InLight(FlareAt + new Vector3(20f, 0f, 0f), flares, 0f, out _));
        }

        [Test]
        public void Hunters_SeeTheNearestGlowWithinSight()
        {
            var flares = new List<BurningFlare>
            {
                new BurningFlare { Position = new Vector3(150f, 0f, 0f), LightRadius = 24f },
                new BurningFlare { Position = new Vector3(0f, 0f, 60f), LightRadius = 24f },
            };

            Assert.IsTrue(FlareFear.HunterDrawnTo(Vector3.zero, flares, out Vector3 flare));
            Assert.AreEqual(60f, flare.z, 1e-4f);
            Assert.IsFalse(FlareFear.HunterDrawnTo(new Vector3(0f, 0f, -200f), flares, out _), "too far to see it");
        }

        [Test]
        public void PublishedFlares_MoveWithTheOrigin()
        {
            WorldFlares.Publish(OneFlare());
            try
            {
                WorldEvents.RaiseOriginShifted(new Vector3(-384f, 0f, 0f));
                Assert.AreEqual(FlareAt.x - 384f, WorldFlares.Burning[0].Position.x, 1e-3f, "readers in the frame of a shift see the flare where it is");
            }
            finally
            {
                WorldFlares.Reset();
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
