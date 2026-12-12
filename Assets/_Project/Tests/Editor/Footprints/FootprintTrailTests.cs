using System.Collections.Generic;
using LabyrinthOfEndless.Footprints;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Footprints
{
    /// <summary>The pooled print store: cap, fading, gust, origin shift, the Shift's regions, and walking one owner's trail.</summary>
    public sealed class FootprintTrailTests
    {
        private const int PlayerOwner = 11;
        private const int HunterOwner = 22;

        [Test]
        public void HoldsAtMostTheCap_TheOldestGivesWay()
        {
            var trail = new FootprintTrail();
            for (int i = 0; i < FootprintTrail.Capacity + 7; i++)
            {
                Lay(trail, PlayerOwner, 1, i);
            }

            Assert.That(trail.Count, Is.EqualTo(FootprintTrail.Capacity));
            Assert.That(trail.FirstSequence, Is.EqualTo(7));
            Assert.That(trail.PositionOf(7).x, Is.EqualTo(7f));
        }

        [Test]
        public void PrintsFadeAway_AfterAboutFourMinutes_OldestFirst()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f);
            trail.Tick(FootprintRules.Lifetime * 0.5f);
            Lay(trail, PlayerOwner, 1, 1f);
            Assert.That(trail.WearOf(0), Is.EqualTo(0.5f).Within(1e-4f));

            trail.Tick(FootprintRules.Lifetime * 0.51f);
            Assert.That(trail.Count, Is.EqualTo(1), "the first print has worn away");
            Assert.That(trail.PositionOf(trail.FirstSequence).x, Is.EqualTo(1f));
            Assert.That(FootprintRules.Lifetime, Is.InRange(180f, 300f), "about four minutes");
        }

        [Test]
        public void AGust_WipesEveryPrint_AndNumbersKeepGrowing()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f);
            Lay(trail, HunterOwner, 1, 1f);
            trail.Wipe();

            Assert.That(trail.Count, Is.EqualTo(0));
            Lay(trail, PlayerOwner, 2, 5f);
            Assert.That(trail.FirstSequence, Is.EqualTo(2));
            Assert.That(trail.Contains(0), Is.False, "a stale cursor must not land on the new print");
        }

        [Test]
        public void OriginShift_MovesEveryPrint()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f);
            Lay(trail, PlayerOwner, 1, 2f);
            int version = trail.Version;

            trail.Shift(new Vector3(-384f, 0f, 384f));

            Assert.That(trail.PositionOf(0), Is.EqualTo(new Vector3(-384f, 0f, 384f)));
            Assert.That(trail.PositionOf(1).x, Is.EqualTo(-382f));
            Assert.That(trail.Version, Is.GreaterThan(version), "the view rebuilds");
        }

        [Test]
        public void RemoveRegions_TakesOnlyThoseRegionsPrints()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f, new Vector2Int(0, 0));
            Lay(trail, PlayerOwner, 1, 1f, new Vector2Int(3, 4));
            Lay(trail, HunterOwner, 1, 2f, new Vector2Int(3, 4));
            Lay(trail, PlayerOwner, 1, 3f, new Vector2Int(0, 1));

            int removed = trail.RemoveRegions(new List<Vector2Int> { new Vector2Int(3, 4) });

            Assert.That(removed, Is.EqualTo(2));
            Assert.That(trail.Count, Is.EqualTo(2));
            Assert.That(trail.PositionOf(trail.FirstSequence).x, Is.EqualTo(0f), "order kept");
            Assert.That(trail.PositionOf(trail.FirstSequence + 1).x, Is.EqualTo(3f));
            Assert.That(trail.RemoveRegions(new List<Vector2Int> { new Vector2Int(9, 9) }), Is.EqualTo(0));
        }

        [Test]
        public void Walking_FollowsOneOwner_SteppingOverOtherWalkersPrints()
        {
            var trail = new FootprintTrail();
            for (int i = 0; i < 5; i++)
            {
                Lay(trail, PlayerOwner, 1, i * 2f);
                Lay(trail, HunterOwner, 1, i * 2f + 0.5f);
            }

            int sequence = 0;
            Assert.That(trail.TryWalk(ref sequence, 5f, 1f, out Vector3 point), Is.True);
            Assert.That(trail.OwnerOf(sequence), Is.EqualTo(PlayerOwner));
            Assert.That(point.x, Is.EqualTo(6f).Within(1e-4f), "three player steps of 2 m");
        }

        [Test]
        public void Walking_StopsAtTheEndOfTheSegment()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f);
            Lay(trail, PlayerOwner, 1, 2f);
            Lay(trail, PlayerOwner, 2, 30f);
            Lay(trail, PlayerOwner, 2, 32f);

            int sequence = 0;
            Assert.That(trail.TryWalk(ref sequence, 100f, 1f, out Vector3 point), Is.True);
            Assert.That(point.x, Is.EqualTo(2f), "the gap between segments is not jumped");
            Assert.That(trail.TryWalk(ref sequence, 100f, 1f, out _), Is.False);
        }

        [Test]
        public void Walking_StopsWherePrintsHaveFaded()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f);
            Lay(trail, PlayerOwner, 1, 2f);
            trail.Tick(FootprintRules.Lifetime * 0.75f);
            Lay(trail, PlayerOwner, 1, 4f);

            int sequence = trail.FirstSequence + 2;
            Assert.That(trail.TryWalk(ref sequence, 5f, FootprintRules.TrackableWear, out _), Is.False,
                "nothing trusted ahead of the fresh print");

            int fromStart = trail.FirstSequence;
            Assert.That(trail.TryWalk(ref fromStart, 5f, FootprintRules.TrackableWear, out _), Is.False,
                "a worn-out starting print is not trusted either");
        }

        [Test]
        public void FreshestPlayerPrintNearby_IsFound_OthersAreNot()
        {
            var trail = new FootprintTrail();
            Lay(trail, PlayerOwner, 1, 0f);
            Lay(trail, HunterOwner, 1, 1f);
            Lay(trail, PlayerOwner, 1, 2f);

            Assert.That(trail.TryFindFreshestNear(new Vector3(1f, 0f, 0f), 2f, FootprintWalker.Player, 1f, out int found), Is.True);
            Assert.That(found, Is.EqualTo(2), "the hunter's print between them is not the player's");
            Assert.That(trail.TryFindFreshestNear(new Vector3(50f, 0f, 0f), 2f, FootprintWalker.Player, 1f, out _), Is.False);

            trail.Tick(FootprintRules.Lifetime * 0.75f);
            Assert.That(trail.TryFindFreshestNear(new Vector3(1f, 0f, 0f), 2f, FootprintWalker.Player,
                FootprintRules.TrackableWear, out _), Is.False, "too worn to trust");
        }

        [Test]
        public void Look_TilesTheAtlas_BootBelowBare_LeftBeforeRight()
        {
            Assert.That(FootprintTrail.LookOf(FootprintKind.Boot, FootSide.Left), Is.EqualTo(0));
            Assert.That(FootprintTrail.LookOf(FootprintKind.Boot, FootSide.Right), Is.EqualTo(1));
            Assert.That(FootprintTrail.LookOf(FootprintKind.Bare, FootSide.Left), Is.EqualTo(2));
            Assert.That(FootprintTrail.LookOf(FootprintKind.Bare, FootSide.Right), Is.EqualTo(3));
        }

        private static void Lay(FootprintTrail trail, int owner, int segment, float x)
        {
            Lay(trail, owner, segment, x, Vector2Int.zero);
        }

        private static void Lay(FootprintTrail trail, int owner, int segment, float x, Vector2Int region)
        {
            FootprintWalker walker = owner == PlayerOwner ? FootprintWalker.Player : FootprintWalker.Hunter;
            trail.Add(new Vector3(x, 0f, 0f), Vector3.up, new Vector2(1f, 0f), 0.65f, owner, segment,
                walker, FootprintKind.Boot, FootSide.Left, region);
        }
    }
}
