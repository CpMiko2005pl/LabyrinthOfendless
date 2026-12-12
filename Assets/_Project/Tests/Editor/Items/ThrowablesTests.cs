using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Items
{
    /// <summary>Stones, flares and chalk as numbers (package S).</summary>
    public sealed class ThrowablesTests
    {
        [TearDown]
        public void TearDown()
        {
            FireLightBudget.Reset();
            WorldFlares.Reset();
        }

        [Test]
        public void Pockets_HoldOnlySoMuch()
        {
            var bag = new Supplies();
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(bag.Take(SupplyKind.Stone, null));
            }

            Assert.AreEqual(Supplies.MaxStones, bag.Stones);
            Assert.IsFalse(bag.Take(SupplyKind.Stone, null), "full pockets take no more stones");

            for (int i = 0; i < Supplies.MaxFlares; i++)
            {
                Assert.IsTrue(bag.Take(SupplyKind.Flare, null));
            }

            Assert.IsFalse(bag.Take(SupplyKind.Flare, null));

            Assert.IsTrue(bag.Take(SupplyKind.Chalk, null));
            Assert.IsTrue(bag.Take(SupplyKind.Chalk, null));
            Assert.AreEqual(2 * Supplies.ChalkPerStick, bag.Chalk);
            Assert.IsTrue(bag.Take(SupplyKind.Chalk, null));
            Assert.AreEqual(Supplies.MaxChalk, bag.Chalk, "a third stick tops up to the limit");
            Assert.IsFalse(bag.Take(SupplyKind.Chalk, null));
        }

        [Test]
        public void Using_TakesOneAndStopsAtZero()
        {
            var bag = new Supplies();
            Assert.IsFalse(bag.UseStone());
            Assert.IsFalse(bag.UseFlare());
            Assert.IsFalse(bag.UseChalk());

            bag.RestoreThrowables(1, 1, 1);
            Assert.IsTrue(bag.UseStone());
            Assert.IsTrue(bag.UseFlare());
            Assert.IsTrue(bag.UseChalk());
            Assert.AreEqual(0, bag.Stones + bag.Flares + bag.Chalk);

            Assert.IsTrue(bag.AddLooseStone());
            Assert.AreEqual(1, bag.Stones);
            bag.RestoreThrowables(99, -4, 1000);
            Assert.AreEqual(Supplies.MaxStones, bag.Stones);
            Assert.AreEqual(0, bag.Flares);
            Assert.AreEqual(Supplies.MaxChalk, bag.Chalk);
            Assert.IsFalse(bag.AddLooseStone());
        }

        [Test]
        public void LootTable_StonesCommonest_FlaresRarest_AllKindsAppear()
        {
            int total = 0;
            int[] seen = new int[LootTable.KindCount];
            for (int kind = 0; kind < LootTable.KindCount; kind++)
            {
                total += LootTable.WeightOf((SupplyKind)kind);
            }

            Assert.AreEqual(100, total);

            uint hash = 12345u;
            for (int i = 0; i < 20000; i++)
            {
                hash = unchecked((hash ^ (hash >> 16)) * 0x9E3779B9u + 0x632BE5ABu);
                seen[(int)LootTable.Pick(hash)]++;
            }

            for (int kind = 0; kind < LootTable.KindCount; kind++)
            {
                float share = seen[kind] / 20000f;
                Assert.That(share, Is.EqualTo(LootTable.WeightOf((SupplyKind)kind) / 100f).Within(0.02f), ((SupplyKind)kind).ToString());
            }

            Assert.Greater(seen[(int)SupplyKind.Stone], seen[(int)SupplyKind.Ammo]);
            Assert.Less(seen[(int)SupplyKind.Flare], seen[(int)SupplyKind.Chalk]);
        }

        [Test]
        public void Throw_GoesWhereTheEyeLooks_AndCarries()
        {
            Vector3 level = ThrowModel.LaunchVelocity(Vector3.forward, ThrowModel.StoneSpeed, Vector3.zero);
            Assert.That(level.magnitude, Is.EqualTo(ThrowModel.StoneSpeed).Within(0.01f));
            Assert.Greater(level.y, 0f, "a level throw is lifted a little");
            Assert.Greater(level.z, level.y * 4f);

            // Thrown from 1.5 m over flat ground with no drag: a level aim lands within a chamber,
            // an aim 30 degrees up carries down a corridor.
            Assert.That(Landing(level, 1.5f), Is.InRange(10f, 18f));
            Vector3 up = ThrowModel.LaunchVelocity(new Vector3(0f, 0.5f, 0.866f), ThrowModel.StoneSpeed, Vector3.zero);
            Assert.That(Landing(up, 1.5f), Is.InRange(20f, 32f));

            Vector3 running = ThrowModel.LaunchVelocity(Vector3.forward, ThrowModel.StoneSpeed, new Vector3(0f, -3f, 5f));
            Assert.Greater(running.z, level.z, "a running throw carries further");
            Assert.AreEqual(level.y, running.y, 1e-4f, "falling does not change the throw");
        }

        // Horizontal distance a throw covers before it falls `height` metres below the hand.
        private static float Landing(Vector3 velocity, float height)
        {
            const float g = 9.81f;
            float vy = velocity.y;
            float time = (vy + Mathf.Sqrt(vy * vy + 2f * g * height)) / g;
            return new Vector2(velocity.x, velocity.z).magnitude * time;
        }

        [Test]
        public void Impact_HardIsHeardFar_SoftIsNot()
        {
            Assert.AreEqual(0f, ThrowModel.ImpactNoiseRadius(1f));
            Assert.AreEqual(0f, ThrowModel.ImpactNoiseRadius(ThrowModel.QuietestImpact + 0.5f), "a roll is not heard");
            Assert.AreEqual(ThrowModel.LoudestStone, ThrowModel.ImpactNoiseRadius(ThrowModel.StoneSpeed), 1e-4f);
            Assert.Less(ThrowModel.ImpactNoiseRadius(6f), ThrowModel.ImpactNoiseRadius(12f));
            Assert.AreEqual(1f, ThrowModel.ImpactVolume(30f));
            Assert.AreEqual(0f, ThrowModel.ImpactVolume(0.2f));
        }

        [Test]
        public void Flare_BurnsFortySeconds_FlaresUp_AndGutters()
        {
            Assert.AreEqual(0f, FlareModel.Strength(-0.1f, 0.5f));
            Assert.Less(FlareModel.Strength(0.1f, 1f), 0.3f, "it takes a moment to catch");
            Assert.Greater(FlareModel.Strength(10f, 0.5f), 0.85f);
            Assert.Greater(FlareModel.Strength(30f, 0f), 0.8f, "the sputter never darkens a healthy flare");
            Assert.Less(FlareModel.Strength(FlareModel.BurnSeconds - 0.5f, 1f), 0.2f);
            Assert.AreEqual(0f, FlareModel.Strength(FlareModel.BurnSeconds, 1f));

            for (float age = 0f; age < FlareModel.BurnSeconds + 1f; age += 0.05f)
            {
                Assert.That(FlareModel.Strength(age, Mathf.Repeat(age * 7f, 1f)), Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Flare_SendsTheLostAway()
        {
            Vector3 flare = new Vector3(10f, 0f, 10f);
            Vector3 lost = new Vector3(12f, 0.3f, 10f);
            Vector3 away = FlareModel.AwayFrom(flare, lost, 20f);
            Assert.AreEqual(30f, away.x, 1e-4f);
            Assert.AreEqual(10f, away.z, 1e-4f);
            Assert.Greater(Vector3.Distance(away, flare), FlareModel.LostKeepAway);

            Vector3 onTop = FlareModel.AwayFrom(flare, flare, 5f);
            Assert.AreEqual(5f, Vector3.Distance(onTop, flare), 1e-4f, "standing on the flare still gives a way out");
        }

        [Test]
        public void LightBudget_FlaresTakeSlotsFromTheFires()
        {
            Assert.AreEqual(10, FireLightBudget.Left(10, FireLightBudget.ReservedLights));
            FireLightBudget.Reserve(true);
            FireLightBudget.Reserve(false);
            Assert.AreEqual(8, FireLightBudget.Left(10, FireLightBudget.ReservedLights));
            Assert.AreEqual(1, FireLightBudget.Left(2, FireLightBudget.ReservedShadows));
            FireLightBudget.Release(true);
            FireLightBudget.Release(false);
            FireLightBudget.Release(true);
            Assert.AreEqual(0, FireLightBudget.ReservedLights, "giving back more than was taken stops at zero");
            Assert.AreEqual(0, FireLightBudget.ReservedShadows);
            Assert.AreEqual(0, FireLightBudget.Left(2, 5));
        }

        [Test]
        public void Chalk_AHundredMarksPerRegion_TheOldestWipedFirst()
        {
            var marks = new ChalkMarks();
            var here = new Vector2Int(3, -2);
            var there = new Vector2Int(4, -2);
            int changes = 0;
            marks.Changed += region => changes++;
            for (int i = 0; i < ChalkMarks.MaxPerRegion + 5; i++)
            {
                marks.Add(here, Mark(new Vector3(i, 1.4f, 0f)));
            }

            marks.Add(there, Mark(new Vector3(400f, 1.4f, 0f)));
            Assert.AreEqual(ChalkMarks.MaxPerRegion, marks.In(here).Count);
            Assert.AreEqual(5f, marks.In(here)[0].Position.x, "the five oldest are gone");
            Assert.AreEqual(1, marks.In(there).Count);
            Assert.AreEqual(ChalkMarks.MaxPerRegion + 1, marks.Count);
            Assert.AreEqual(ChalkMarks.MaxPerRegion + 6, changes);
            Assert.AreEqual(0, marks.In(new Vector2Int(9, 9)).Count);
        }

        [Test]
        public void Chalk_PressingOnAMarkChangesItsShape_OnlyOnTheSameWall()
        {
            var marks = new ChalkMarks();
            Vector2Int region = Vector2Int.zero;
            marks.Add(region, Mark(new Vector3(1f, 1.5f, 0f)));
            Assert.AreEqual(0, marks.FindNear(region, new Vector3(1.1f, 1.45f, 0f), Vector3.back, 0.2f));
            Assert.AreEqual(-1, marks.FindNear(region, new Vector3(1.5f, 1.5f, 0f), Vector3.back, 0.2f), "too far");
            Assert.AreEqual(-1, marks.FindNear(region, new Vector3(1f, 1.5f, 0f), Vector3.forward, 0.2f), "the other face of the wall");

            for (int i = 1; i <= ChalkMarks.ShapeCount; i++)
            {
                Assert.AreEqual(i % ChalkMarks.ShapeCount, marks.NextShape(region, 0));
            }

            marks.UseWorld(1977);
            Assert.AreEqual(0, marks.Count, "the marks of another world are wiped");
            marks.Add(region, Mark(Vector3.zero));
            marks.UseWorld(1977);
            Assert.AreEqual(1, marks.Count, "the same world keeps them");
        }

        [Test]
        public void Chalk_TilesCoverTheAtlas_AndArrowsPointTheWayTheEyeTurns()
        {
            Rect first = ChalkMarks.TileRect(0);
            Assert.That(first.xMin, Is.EqualTo(0f).Within(0.002f));
            Assert.That(first.yMax, Is.EqualTo(1f).Within(0.003f), "tile 0 is the top left one");
            Rect fifth = ChalkMarks.TileRect(4);
            Assert.That(fifth.yMin, Is.EqualTo(0f).Within(0.003f));
            Assert.That(fifth.width, Is.EqualTo(0.25f).Within(0.003f));
            Assert.That(fifth.height, Is.EqualTo(0.5f).Within(0.005f));

            // A wall facing -Z: looking at it head-on draws an arrow up, turned right an arrow right.
            Vector3 normal = Vector3.back;
            Assert.AreEqual(Vector3.up, ChalkMarks.PointingFor(Vector3.forward, normal));
            Vector3 right = ChalkMarks.PointingFor(new Vector3(0.6f, -0.2f, 0.77f).normalized, normal);
            Assert.AreEqual(1f, right.x, 1e-4f);
            Vector3 left = ChalkMarks.PointingFor(new Vector3(-0.6f, 0.1f, 0.79f).normalized, normal);
            Assert.AreEqual(-1f, left.x, 1e-4f);
        }

        private static ChalkMark Mark(Vector3 position)
        {
            return new ChalkMark { Position = position, Normal = Vector3.back, Along = Vector3.up, Size = 0.44f };
        }

        [Test]
        public void WorldFlares_LightFallsOffToTheEdge()
        {
            Assert.AreEqual(0f, WorldFlares.LightAt(Vector3.zero));
            var burning = new List<BurningFlare>
            {
                new BurningFlare { Position = Vector3.zero, LightRadius = 20f, SecondsLeft = 30f },
            };
            WorldFlares.Publish(burning);
            Assert.AreEqual(1, WorldFlares.Burning.Count);
            Assert.AreEqual(1f, WorldFlares.LightAt(Vector3.zero), 1e-5f);
            Assert.AreEqual(0.5f, WorldFlares.LightAt(new Vector3(10f, 0f, 0f)), 1e-5f);
            Assert.AreEqual(0f, WorldFlares.LightAt(new Vector3(25f, 0f, 0f)));

            burning.Clear();
            WorldFlares.Publish(burning);
            Assert.AreEqual(0, WorldFlares.Burning.Count);
        }
    }
}
