using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Footprints;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Footprints
{
    /// <summary>Reading the player's prints: crossing, following the toes, losing the trail, and the ash ground's defaults.</summary>
    public sealed class FootprintTrackerTests
    {
        private const int PlayerOwner = 11;
        private const int HunterOwner = 22;

        [Test]
        public void CrossingAFreshTrail_PicksItUp_AndHeadsAlongTheToes()
        {
            FootprintTrail trail = PlayerTrail(0f, 8);
            var tracker = new FootprintTracker();

            Assert.That(tracker.Poll(trail, new Vector3(4f, 0f, 0.5f), 0f, false, out Vector3 point), Is.True);
            Assert.That(tracker.IsFollowing, Is.True);
            Assert.That(point.x, Is.GreaterThan(4f), "forward, the way the player went (+x)");

            Assert.That(tracker.Poll(trail, point, 2f, false, out _), Is.False, "walk the stretch first");
            Assert.That(tracker.Poll(trail, point, 3f, true, out Vector3 next), Is.True);
            Assert.That(next.x, Is.GreaterThan(point.x));
        }

        [Test]
        public void FarFromEveryPrint_NothingIsNoticed()
        {
            FootprintTrail trail = PlayerTrail(0f, 5);
            var tracker = new FootprintTracker();

            Assert.That(tracker.Poll(trail, new Vector3(4f, 0f, 20f), 0f, false, out _), Is.False);
            Assert.That(tracker.IsFollowing, Is.False);
        }

        [Test]
        public void EnemyPrintsAreNeverFollowed()
        {
            var trail = new FootprintTrail();
            for (int i = 0; i < 6; i++)
            {
                Lay(trail, HunterOwner, FootprintWalker.Hunter, i * 2f);
            }

            var tracker = new FootprintTracker();
            Assert.That(tracker.Poll(trail, new Vector3(4f, 0f, 0f), 0f, false, out _), Is.False);
        }

        [Test]
        public void TheTrailIsLost_WhereThePrintsEnd()
        {
            FootprintTrail trail = PlayerTrail(0f, 4);
            var tracker = new FootprintTracker();
            Assert.That(tracker.Poll(trail, new Vector3(0f, 0f, 0f), 0f, false, out Vector3 point), Is.True);

            Assert.That(tracker.Poll(trail, point, 5f, true, out _), Is.False, "nothing beyond the last print");
            Assert.That(tracker.IsFollowing, Is.False);
            Assert.That(tracker.Poll(trail, new Vector3(0f, 0f, 0f), 6f, false, out _), Is.False,
                "and the same dead-end trail is not picked up again");
        }

        [Test]
        public void TheTrailIsLost_WherePrintsHaveFaded()
        {
            FootprintTrail trail = PlayerTrail(0f, 8);
            trail.Tick(FootprintRules.Lifetime * 0.75f);

            var tracker = new FootprintTracker();
            Assert.That(tracker.Poll(trail, new Vector3(4f, 0f, 0f), 0f, false, out _), Is.False,
                "prints older than the trackable wear are not trusted");

            var midTrail = new FootprintTracker();
            FootprintTrail mixed = PlayerTrail(0f, 3);
            mixed.Tick(FootprintRules.Lifetime * 0.4f);
            Lay(mixed, PlayerOwner, FootprintWalker.Player, 6f);
            Assert.That(midTrail.Poll(mixed, new Vector3(6f, 0f, 0f), 0f, false, out Vector3 ahead), Is.True,
                "the fresh print still speaks");
            Assert.That(ahead.x, Is.GreaterThan(6f), "a lone fresh print: on along its heading");
            Assert.That(midTrail.Poll(mixed, ahead, 2f, true, out _), Is.False, "then the trail is lost");
        }

        [Test]
        public void Following_GivesUpAfterAWhile_EvenIfPrintsGoOn()
        {
            FootprintTrail trail = PlayerTrail(0f, 40);
            var tracker = new FootprintTracker();
            Assert.That(tracker.Poll(trail, new Vector3(0f, 0f, 0f), 100f, false, out Vector3 point), Is.True);

            float justBefore = 100f + FootprintTracker.MaxFollowSeconds - 1f;
            Assert.That(tracker.Poll(trail, point, justBefore, true, out point), Is.True);

            float after = 100f + FootprintTracker.MaxFollowSeconds + 1f;
            Assert.That(tracker.Poll(trail, point, after, true, out _), Is.False);
            Assert.That(tracker.IsFollowing, Is.False);
        }

        [Test]
        public void AnOriginShift_KeepsTheTrail_WhenTheTrackerShiftsWithIt()
        {
            FootprintTrail trail = PlayerTrail(0f, 10);
            var tracker = new FootprintTracker();
            Assert.That(tracker.Poll(trail, new Vector3(2f, 0f, 0f), 0f, false, out Vector3 point), Is.True);

            var offset = new Vector3(-384f, 0f, 384f);
            trail.Shift(offset);
            tracker.Shift(offset);
            Assert.That(tracker.Poll(trail, point + offset, 2f, true, out Vector3 next), Is.True,
                "prints and tracker moved together, so the trail goes on");
            Assert.That(next.x, Is.GreaterThan(point.x - 384f));
        }

        [Test]
        public void AWipe_LosesTheTrailCleanly()
        {
            FootprintTrail trail = PlayerTrail(0f, 8);
            var tracker = new FootprintTracker();
            Assert.That(tracker.Poll(trail, new Vector3(2f, 0f, 0f), 0f, false, out Vector3 point), Is.True);

            trail.Wipe();
            Assert.That(tracker.Poll(trail, point, 1f, true, out _), Is.False);
            Assert.That(tracker.IsFollowing, Is.False);
        }

        [Test]
        public void GiveUp_DoesNotRetakeTheSamePrints_ButLaterOnesSpeak()
        {
            FootprintTrail trail = PlayerTrail(0f, 5);
            var tracker = new FootprintTracker();
            tracker.GiveUp(trail);

            Assert.That(tracker.Poll(trail, new Vector3(4f, 0f, 0f), 0f, false, out _), Is.False);

            Lay(trail, PlayerOwner, FootprintWalker.Player, 10f);
            Lay(trail, PlayerOwner, FootprintWalker.Player, 12f);
            Assert.That(tracker.Poll(trail, new Vector3(11f, 0f, 0f), 1f, false, out _), Is.True,
                "prints laid after the give-up can be noticed");
        }

        private static FootprintTrail PlayerTrail(float from, int prints)
        {
            var trail = new FootprintTrail();
            for (int i = 0; i < prints; i++)
            {
                Lay(trail, PlayerOwner, FootprintWalker.Player, from + i * 2f);
            }

            return trail;
        }

        private static void Lay(FootprintTrail trail, int owner, FootprintWalker walker, float x)
        {
            trail.Add(new Vector3(x, 0f, 0f), Vector3.up, new Vector2(1f, 0f), 0.65f, owner, 1,
                walker, FootprintKind.Boot, FootSide.Left, Vector2Int.zero);
        }
    }

    /// <summary>Where ash lies: the default knows only Popielisko, which does not exist yet; the debug override bends it.</summary>
    public sealed class AshGroundTests
    {
        [SetUp]
        public void SetUp()
        {
            AshGround.Provider = null;
            AshGround.DebugOverride = AshDebugOverride.AsWorld;
        }

        [TearDown]
        public void TearDown()
        {
            AshGround.Provider = null;
            AshGround.DebugOverride = AshDebugOverride.AsWorld;
        }

        [Test]
        public void Default_OnlyPopielisko_IsAsh()
        {
            var ground = DefaultAshGround.Instance;
            for (int i = 0; i < LandMap.Count; i++)
            {
                var land = (LandKind)i;
                Assert.That(ground.IsAshLand(land), Is.EqualTo(land == LandKind.Popielisko),
                    "ash everywhere in Popielisko, nowhere else");
            }

            Assert.That(ground.IsAshAt(Vector3.zero), Is.False, "and without a world there is no ash");
        }

        [Test]
        public void DebugOverride_ShowsAshInAnyLand_OrHidesIt()
        {
            AshGround.DebugOverride = AshDebugOverride.Everywhere;
            Assert.That(AshGround.IsAshAt(new Vector3(10f, 0f, 10f)), Is.True);
            Assert.That(AshGround.IsAshLand(LandKind.OvergrownWalls), Is.True);

            AshGround.Provider = new EverywhereGround();
            AshGround.DebugOverride = AshDebugOverride.Nowhere;
            Assert.That(AshGround.IsAshAt(Vector3.zero), Is.False, "nowhere wins over the provider");

            AshGround.DebugOverride = AshDebugOverride.AsWorld;
            Assert.That(AshGround.IsAshAt(Vector3.zero), Is.True, "as world asks the provider");
        }

        [Test]
        public void SettingANullProvider_RestoresTheDefault()
        {
            AshGround.Provider = new EverywhereGround();
            AshGround.Provider = null;
            Assert.That(AshGround.Provider, Is.SameAs(DefaultAshGround.Instance));
        }

        private sealed class EverywhereGround : IAshGround
        {
            public bool IsAshAt(Vector3 worldPosition) => true;

            public bool IsAshLand(LandKind land) => true;
        }
    }
}
