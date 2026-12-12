using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>A Lost whose path leads into flare light takes the shortest clear way round, or backs off and comes back later.</summary>
    public sealed class FlareDetourTests
    {
        private static readonly Vector3 FlareAt = new Vector3(0f, 0f, 0f);

        private static List<BurningFlare> OneFlare()
        {
            return new List<BurningFlare> { new BurningFlare { Position = FlareAt, LightRadius = 24f, SecondsLeft = 30f } };
        }

        [Test]
        public void TheShortestClearWayRound_IsTaken()
        {
            var options = new List<DetourOption>
            {
                new DetourOption { Point = Vector3.right, Length = 30f, Clear = true },
                new DetourOption { Point = Vector3.left, Length = 12f, Clear = false },
                new DetourOption { Point = Vector3.forward, Length = 22f, Clear = true },
            };

            Assert.AreEqual(2, FlareFear.PickDetour(options), "the shorter clear one; the shortest of all goes through the light");

            options.RemoveAt(2);
            options.RemoveAt(0);
            Assert.AreEqual(-1, FlareFear.PickDetour(options), "no clear way round");
        }

        [Test]
        public void RingPoints_LieOutsideTheLight_FirstOnTheLostsSide()
        {
            List<BurningFlare> flares = OneFlare();
            float radius = FlareFear.KeepOut(flares[0]) + FlareFear.DetourMargin;
            var points = new List<Vector3>();
            Vector3 lost = new Vector3(0f, 0.4f, 30f);
            FlareFear.RingPoints(FlareAt, lost, radius, FlareFear.DetourPoints, points);

            Assert.AreEqual(FlareFear.DetourPoints, points.Count);
            foreach (Vector3 point in points)
            {
                Assert.IsFalse(FlareFear.InLight(point, flares, 0f, out _));
                Assert.AreEqual(radius, new Vector2(point.x, point.z).magnitude, 1e-3f);
                Assert.AreEqual(0.4f, point.y, 1e-4f);
            }

            Assert.AreEqual(radius, points[0].z, 1e-3f, "the first point faces the Lost");
        }

        [Test]
        public void APath_IsClearOnlyWhenNoStretchEntersTheLight()
        {
            List<BurningFlare> flares = OneFlare();
            float k = FlareFear.KeepOut(flares[0]);
            Vector3[] round = { new Vector3(-k - 3f, 0f, -k - 3f), new Vector3(-k - 3f, 0f, k + 3f), new Vector3(k + 3f, 0f, k + 3f) };
            Vector3[] through = { new Vector3(-k - 3f, 0f, 0f), new Vector3(k + 3f, 0f, 0f) };

            Assert.IsTrue(FlareFear.PathClear(round, round.Length, flares));
            Assert.AreEqual(2f * (2f * k + 6f), FlareFear.PathLength(round, round.Length), 1e-3f);
            Assert.IsFalse(FlareFear.PathClear(through, through.Length, flares));
            Assert.IsFalse(FlareFear.PathClear(round, 0, flares), "no path at all is not a way round");
        }

        [Test]
        public void AGoalInTheLight_MakesItBackOff_AndComeBackWhenTheFlareIsOut()
        {
            List<BurningFlare> flares = OneFlare();
            float k = FlareFear.KeepOut(flares[0]);
            Vector3 lost = new Vector3(k + 4f, 0f, 0f);
            Vector3 player = new Vector3(2f, 0f, 0f);
            LostFlareStep step = FlareFear.DecideLost(lost, player, lost, flares);
            Assert.IsTrue(step.GoalLit);

            var detour = new LostFlareDetour();
            LostFlareMoveKind move = detour.Next(step, lost, player, flares, 0f, out Vector3 point);
            Assert.AreEqual(LostFlareMoveKind.Retreat, move);
            Assert.AreEqual(k + FlareFear.RetreatMargin, new Vector2(point.x, point.z).magnitude, 0.01f, "backs off on its own side");
            Assert.Greater(point.x, 0f);
            Assert.IsTrue(detour.Waiting);

            LostFlareStep calm = FlareFear.DecideLost(point, point, point, flares);
            Assert.AreEqual(LostFlareMoveKind.Retreat, detour.Next(calm, point, point, flares, 5f, out _), "it keeps waiting while the flare burns");

            Assert.IsTrue(detour.TakeReturn(out Vector3 back));
            Assert.AreEqual(player, back, "then it goes back where it wanted to go");
            Assert.IsFalse(detour.TakeReturn(out _), "only once");
        }

        [Test]
        public void APathIntoTheLight_IsHeldUntilAWayRoundIsLookedFor()
        {
            List<BurningFlare> flares = OneFlare();
            float k = FlareFear.KeepOut(flares[0]);
            Vector3 lost = new Vector3(-k - 5f, 0f, 0f);
            Vector3 beyond = new Vector3(k + 5f, 0f, 0f);
            LostFlareStep step = FlareFear.DecideLost(lost, beyond, beyond, flares);
            Assert.IsTrue(step.Hold);

            // No NavMesh in an edit-mode test: no way round is found, so it backs off and waits.
            var detour = new LostFlareDetour();
            Assert.AreEqual(LostFlareMoveKind.Retreat, detour.Next(step, lost, beyond, flares, 0f, out _));
            Assert.IsTrue(detour.TakeReturn(out Vector3 back));
            Assert.AreEqual(beyond, back);
        }

        [Test]
        public void AFleeWins_AndNoFlareInTheWayLeavesItToTheStateMachine()
        {
            List<BurningFlare> flares = OneFlare();
            var detour = new LostFlareDetour();
            LostFlareStep inside = FlareFear.DecideLost(new Vector3(3f, 0f, 0f), Vector3.zero, Vector3.zero, flares);
            Assert.AreEqual(LostFlareMoveKind.Flee, detour.Next(inside, new Vector3(3f, 0f, 0f), Vector3.zero, flares, 0f, out _));

            Vector3 far = new Vector3(60f, 0f, 0f);
            LostFlareStep free = FlareFear.DecideLost(far, far + Vector3.forward * 10f, far + Vector3.forward * 10f, flares);
            Assert.AreEqual(LostFlareMoveKind.None, detour.Next(free, far, far + Vector3.forward * 10f, flares, 0f, out _));
        }
    }
}
