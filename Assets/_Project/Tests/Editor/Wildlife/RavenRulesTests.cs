using System.Collections.Generic;
using LabyrinthOfEndless.Wildlife;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Wildlife
{
    /// <summary>When the ravens rise, where they settle, night and rain, and how a flock follows the origin.</summary>
    public sealed class RavenRulesTests
    {
        private static readonly Vector3 Seats = new Vector3(0f, 9f, 0f);

        [Test]
        public void WalkingBelowPutsTheFlockUpWithinEightMetres()
        {
            float walk = RavenRules.BodyTrigger(2.5f, false, false, false);
            Assert.That(walk, Is.EqualTo(8f));
            Assert.That(RavenRules.Scares(new Vector3(7.5f, 0f, 0f), Seats, walk), Is.True);
            Assert.That(RavenRules.Scares(new Vector3(8.5f, 0f, 0f), Seats, walk), Is.False);
            Assert.That(RavenRules.Scares(new Vector3(3f, 9.5f, 0f), Seats, walk), Is.False, "someone up on the wall is not below");
        }

        [Test]
        public void RunningCarriesFurtherAndCreepingLess()
        {
            Assert.That(RavenRules.BodyTrigger(6f, false, true, false), Is.GreaterThan(RavenRules.WalkTrigger));
            Assert.That(RavenRules.BodyTrigger(1.2f, true, false, false), Is.LessThan(RavenRules.WalkTrigger));
            Assert.That(RavenRules.BodyTrigger(0.1f, false, false, false), Is.EqualTo(0f), "standing still scares nobody by day");
            Assert.That(RavenRules.Scares(new Vector3(1f, 0f, 0f), Seats, 0f), Is.False);
        }

        [Test]
        public void AShotPutsUpFlocksWithinSixtyMetres()
        {
            Assert.That(RavenRules.Hears(new Vector3(55f, 1.6f, 0f), 80f, Seats, false), Is.True);
            Assert.That(RavenRules.Hears(new Vector3(65f, 1.6f, 0f), 80f, Seats, false), Is.False);
        }

        [Test]
        public void AStoneLandingNearPutsUpTheFlock()
        {
            // The stone's noise carries 24 m; flocks within half of that rise.
            Assert.That(RavenRules.Hears(new Vector3(6f, 0f, 0f), 24f, Seats, false), Is.True);
            Assert.That(RavenRules.Hears(new Vector3(16f, 0f, 0f), 24f, Seats, false), Is.False);
        }

        [Test]
        public void AtNightOnlySomethingWithinThreeMetresMovesThem()
        {
            Assert.That(RavenRules.IsNight(0.8f), Is.True);
            Assert.That(RavenRules.IsNight(0.3f), Is.False);
            float night = RavenRules.BodyTrigger(5f, false, true, true);
            Assert.That(night, Is.EqualTo(3f));
            Assert.That(RavenRules.Scares(new Vector3(2.5f, 0f, 0f), Seats, night), Is.True);
            Assert.That(RavenRules.Scares(new Vector3(5f, 0f, 0f), Seats, night), Is.False, "a runner 5 m away by night");
            Assert.That(RavenRules.Hears(new Vector3(20f, 0f, 0f), 80f, Seats, true), Is.False, "a shot 20 m away by night");
            Assert.That(RavenRules.Hears(new Vector3(2f, 7.5f, 0f), 80f, Seats, true), Is.True, "a shot right under them by night");
        }

        [Test]
        public void RisingCloseToThePlayerGivesThemAway()
        {
            Assert.That(RavenRules.RisesAbovePlayer(Seats, new Vector3(6f, 0f, 3f)), Is.True);
            Assert.That(RavenRules.RisesAbovePlayer(Seats, new Vector3(30f, 0f, 0f)), Is.False);
        }

        [Test]
        public void HeavyRainKeepsSomeFlocksAway()
        {
            int awayLight = 0;
            int awayHeavy = 0;
            for (uint seed = 1; seed <= 2000; seed++)
            {
                bool light = RavenRules.AwayInRain(seed, 0.5f);
                bool heavy = RavenRules.AwayInRain(seed, 1f);
                awayLight += light ? 1 : 0;
                awayHeavy += heavy ? 1 : 0;
                Assert.That(!light || heavy, Is.True, "a flock away in light rain is away in heavy rain too");
            }

            Assert.That(awayLight, Is.EqualTo(0), "drizzle keeps nobody away");
            Assert.That(awayHeavy / 2000f, Is.InRange(0.6f, 0.8f));
        }

        [Test]
        public void AStartledFlockSettlesOnAPerchAwayFromWhatScaredIt()
        {
            var from = new Vector3(0f, 9f, 0f);
            var cause = new Vector3(2f, 0f, 0f);
            var candidates = new List<Vector3>
            {
                new Vector3(10f, 9f, 0f),   // too close to where it rose
                new Vector3(60f, 9f, 0f),   // good
                new Vector3(-70f, 9f, 5f),  // good
                new Vector3(300f, 9f, 0f),  // too far
                new Vector3(5f, 9f, 40f),   // good distance but taken
            };
            var free = new List<bool> { true, true, true, true, false };
            for (uint roll = 0; roll < 50; roll++)
            {
                int chosen = RavenRules.ChooseLanding(from, cause, candidates, free, roll);
                Assert.That(chosen == 1 || chosen == 2, Is.True, $"roll {roll} chose {chosen}");
            }

            free[1] = false;
            free[2] = false;
            Assert.That(RavenRules.ChooseLanding(from, cause, candidates, free, 3u), Is.EqualTo(-1), "nowhere to go");
        }

        [Test]
        public void HighBirdsSitSideOnToTheFloor()
        {
            int sideOn = 0;
            const int n = 1000;
            Vector3 toViewer = new Vector3(0f, 0f, 1f);
            for (uint i = 0; i < n; i++)
            {
                float yaw = RavenRules.SeatYaw(0f, RavenRules.Unit(i), RavenRules.Unit(i + 7919u), RavenRules.Unit(i + 104729u), true);
                sideOn += RavenRules.ProfileAngle(yaw, toViewer) >= 70f ? 1 : 0;
            }

            Assert.That(sideOn / (float)n, Is.GreaterThanOrEqualTo(0.85f), $"{sideOn} of {n} are within 20 degrees of a profile");
        }

        [Test]
        public void ProfileAngleIsNinetyWhenSideOnAndZeroHeadOn()
        {
            Assert.That(RavenRules.ProfileAngle(90f, Vector3.forward), Is.EqualTo(90f).Within(0.01f));
            Assert.That(RavenRules.ProfileAngle(-90f, Vector3.forward), Is.EqualTo(90f).Within(0.01f));
            Assert.That(RavenRules.ProfileAngle(0f, Vector3.forward), Is.EqualTo(0f).Within(0.01f));
            Assert.That(RavenRules.ProfileAngle(180f, Vector3.forward), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void OnlyOneHighFlockIsInSightAtOnce()
        {
            var flocks = new List<Vector3> { new Vector3(0f, 8f, 0f) };
            Assert.That(RavenRules.HighCrowded(new Vector3(RavenPerches.HighSpacing - 1f, 8f, 0f), flocks), Is.True);
            Assert.That(RavenRules.HighCrowded(new Vector3(RavenPerches.HighSpacing + 1f, 8f, 0f), flocks), Is.False);
            Assert.That(RavenRules.HighCrowded(Vector3.zero, new List<Vector3>()), Is.False);
        }

        [Test]
        public void LowPerchesAreDrawnMoreOftenThanHighOnes()
        {
            Assert.That(RavenPerches.HeightWeight(3f), Is.GreaterThan(RavenPerches.HeightWeight(5f)));
            Assert.That(RavenPerches.HeightWeight(5f), Is.GreaterThan(RavenPerches.HeightWeight(8f)));
        }

        [Test]
        public void FarPerchedBirdsAreDrawnLarger()
        {
            Assert.That(RavenRules.DistanceBoost(5f), Is.EqualTo(1f));
            Assert.That(RavenRules.DistanceBoost(16f), Is.GreaterThan(1f));
            Assert.That(RavenRules.DistanceBoost(100f), Is.EqualTo(1.3f).Within(0.001f));
        }

        [Test]
        public void CirclingLastsTwentyToFortySeconds()
        {
            for (uint seed = 0; seed < 500; seed++)
            {
                Assert.That(RavenRules.CircleSeconds(seed), Is.InRange(20f, 40f));
            }
        }

        [Test]
        public void StartledBirdsLeaveTheirSeatsAndLandOnTheNewOnes()
        {
            var flock = new RavenFlock();
            flock.Reset(1, null, 99u, 5);
            Vector3[] seats = Line(new Vector3(0f, 9f, 0f), 5);
            float[] yaws = new float[5];
            flock.SitAt(null, null, seats, yaws, 5, 0f);
            Assert.That(flock.State, Is.EqualTo(RavenFlockState.Perched));

            flock.Startle(new Vector3(2f, 0f, 0f), flock.SeatCentre, 0f, false);
            float t = 0f;
            for (int i = 0; i < 100; i++, t += 0.05f)
            {
                flock.Simulate(0.05f, t, false);
            }

            for (int i = 0; i < flock.Count; i++)
            {
                Assert.That(flock.Birds[i].Seated, Is.False);
                Assert.That(flock.Birds[i].Position.y, Is.GreaterThan(11f), "they climbed above the wall");
            }

            Vector3[] next = Line(new Vector3(60f, 10f, 20f), 5);
            flock.LandAt(null, null, next, yaws, 5);
            bool landed = false;
            for (int i = 0; i < 1200 && !landed; i++, t += 0.05f)
            {
                landed = flock.Simulate(0.05f, t, false);
            }

            Assert.That(landed, Is.True, "the flock landed within a minute");
            for (int i = 0; i < flock.Count; i++)
            {
                Assert.That(flock.Birds[i].Position, Is.EqualTo(next[i]));
            }

            Assert.That(Vector3.Distance(flock.SeatCentre, new Vector3(60f, 10f, 20f)), Is.LessThan(1f));
        }

        [Test]
        public void AFlockMovesWithTheOrigin()
        {
            var flock = new RavenFlock();
            flock.Reset(2, null, 7u, 4);
            Vector3[] seats = Line(new Vector3(10f, 8f, 10f), 4);
            flock.SitAt(null, null, seats, new float[4], 4, 0f);
            flock.Startle(Vector3.zero, flock.SeatCentre, 0f, false);
            for (int i = 0; i < 20; i++)
            {
                flock.Simulate(0.05f, i * 0.05f, false);
            }

            var offset = new Vector3(-384f, 0f, 384f);
            Vector3 bird = flock.Birds[0].Position;
            Vector3 anchor = flock.Anchor;
            Vector3 centre = flock.SeatCentre;
            flock.Shift(offset);
            Assert.That(flock.Birds[0].Position, Is.EqualTo(bird + offset));
            Assert.That(flock.Anchor, Is.EqualTo(anchor + offset));
            Assert.That(flock.SeatCentre, Is.EqualTo(centre + offset));
            Assert.That(flock.Birds[0].Seat, Is.EqualTo(seats[0] + offset));
        }

        private static Vector3[] Line(Vector3 centre, int count)
        {
            var seats = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                seats[i] = centre + Vector3.right * ((i - count * 0.5f) * 0.4f);
            }

            return seats;
        }
    }
}
