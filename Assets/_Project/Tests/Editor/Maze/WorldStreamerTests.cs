using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Loads fragments of the world with all their decoration and lets them go again, the way
    /// the game does while the player walks, and checks that everything returns to its pool
    /// and nothing is left standing.
    /// </summary>
    public sealed class WorldStreamerTests
    {
        private const int WorldSeed = 1977;

        private GameObject _world;
        private WorldStreamer _streamer;
        private VegetationDecorator _vegetation;
        private PropDecorator _props;

        [SetUp]
        public void CreateWorld()
        {
            Assume.That(Resources.Load<PropSet>(PropSet.ResourcePath) != null, "the prop set asset is missing; run Tools/Labyrinth/Build Prop Set");
            Assume.That(Resources.Load<FoliageVisualSettings>(FoliageVisualSettings.ResourcePath) != null, "the foliage materials are missing; run Tools/Labyrinth/Build Foliage Materials");

            _world = new GameObject("Streamer Test World");
            _vegetation = new VegetationDecorator();
            _props = new PropDecorator();
            FragmentDecorators.Register(_vegetation);
            FragmentDecorators.Register(_props);
            _streamer = new WorldStreamer(_world.transform, WorldSeed, null, null, null) { Synchronous = true };
        }

        [TearDown]
        public void DestroyWorld()
        {
            if (_streamer != null)
            {
                _streamer.UnloadAll();
                _streamer.Dispose();
            }

            if (PropSystem.Instance != null && PropSystem.Instance.Builder != null)
            {
                PropSystem.Instance.Builder.DestroyOwnedMeshes();
            }

            FragmentDecorators.Unregister(_vegetation);
            FragmentDecorators.Unregister(_props);
            if (_world != null)
            {
                Object.DestroyImmediate(_world);
            }
        }

        // The fragments of the home region that hold the most chamber dressing, and one of a
        // neighbouring region.
        private List<FragmentKey> BusyFragments(int count)
        {
            RegionBundle home = _streamer.GetBundleNow(WorldLayout.Home);
            var keys = new List<FragmentKey>();
            var amounts = new List<int>();
            for (int fy = 0; fy < home.Region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < home.Region.FragmentsX; fx++)
                {
                    // Fires and pools count for much, so the pick holds some of each.
                    int amount = home.Dressing.GetFragmentProps(fx, fy).Count + 1000 * home.Dressing.GetFragmentPools(fx, fy).Count;
                    foreach (int index in home.Dressing.GetFragmentProps(fx, fy))
                    {
                        amount += home.Dressing.Props[index].Lit ? 1000 : 0;
                    }

                    int at = 0;
                    while (at < amounts.Count && amounts[at] >= amount)
                    {
                        at++;
                    }

                    amounts.Insert(at, amount);
                    keys.Insert(at, new FragmentKey(WorldLayout.Home, new Vector2Int(fx, fy)));
                }
            }

            keys.RemoveRange(count - 1, keys.Count - (count - 1));
            keys.Add(new FragmentKey(new Vector2Int(0, 1), new Vector2Int(3, 0)));
            return keys;
        }

        [Test]
        public void LoadThenUnload_ReturnsEverythingToItsPool_AndLeavesNothingBehind()
        {
            List<FragmentKey> keys = BusyFragments(6);
            foreach (FragmentKey key in keys)
            {
                MazeFragment fragment = _streamer.LoadNow(key);
                Assert.That(fragment, Is.Not.Null);
                Assert.That(fragment.Key, Is.EqualTo(key));
                Assert.That(fragment.HasColliders, Is.True);
                Assert.That(fragment.gameObject.activeInHierarchy, Is.True);
                Assert.That(fragment.transform.localPosition, Is.EqualTo(_streamer.FragmentPosition(key)));
                Assert.That(_streamer.IsLoaded(key), Is.True);
            }

            VegetationSystem vegetation = VegetationSystem.Instance;
            PropSystem props = PropSystem.Instance;
            Assert.That(vegetation, Is.Not.Null);
            Assert.That(props, Is.Not.Null);
            props.PublishIfChanged();

            // Something of every kind stands in the world now.
            Assert.That(_streamer.LoadedFragments.Count, Is.EqualTo(keys.Count));
            Assert.That(vegetation.Fragments.Count, Is.GreaterThan(0));
            Assert.That(vegetation.TriangleCount, Is.GreaterThan(1000));
            Assert.That(props.Builder.PropCount, Is.GreaterThan(20));
            Assert.That(props.Builder.ColliderCount, Is.GreaterThan(5));
            Assert.That(props.Builder.Fires.Count, Is.GreaterThan(0), "the pick holds a burning fire");
            Assert.That(props.Builder.PoolCount, Is.GreaterThan(0), "the pick holds a pool of water");
            Assert.That(_world.GetComponentsInChildren<Light>(true).Length, Is.EqualTo(props.Builder.Fires.Count));
            Assert.That(_world.GetComponentsInChildren<MeshCollider>(false).Length, Is.GreaterThanOrEqualTo(keys.Count));
            Assert.That(_world.GetComponentsInChildren<NavMeshObstacle>(false).Length, Is.EqualTo(props.Builder.ColliderCount));
            Assert.That(WorldProps.Crates.Count + WorldProps.LitFires.Count, Is.GreaterThan(0));

            int createdFragments = _streamer.CreatedFragmentCount;
            int createdVegetation = vegetation.CreatedCount;
            int createdProps = props.Builder.CreatedCount;
            int createdParts = props.Builder.CreatedPartCount;

            _streamer.UnloadAll();
            props.PublishIfChanged();

            // Everything is back in its pool...
            Assert.That(_streamer.LoadedFragments, Is.Empty);
            Assert.That(_streamer.PooledFragmentCount, Is.EqualTo(createdFragments));
            Assert.That(vegetation.Fragments, Is.Empty);
            Assert.That(vegetation.PooledCount, Is.EqualTo(createdVegetation));
            Assert.That(vegetation.TriangleCount, Is.Zero);
            Assert.That(props.Builder.ActiveCount, Is.Zero);
            Assert.That(props.Builder.PooledCount, Is.EqualTo(createdProps));
            Assert.That(props.Builder.PooledPartCount, Is.EqualTo(createdParts));
            Assert.That(props.Builder.PropCount, Is.Zero);
            Assert.That(props.Builder.ColliderCount, Is.Zero);
            Assert.That(props.Builder.RendererCount, Is.Zero);
            Assert.That(props.Builder.Triangles, Is.Zero);
            Assert.That(props.Builder.PoolCount, Is.Zero);
            Assert.That(props.Builder.Fires, Is.Empty);
            Assert.That(props.Builder.WaterSounds, Is.Empty);
            Assert.That(props.FragmentCount, Is.Zero);
            Assert.That(WorldProps.Crates, Is.Empty);
            Assert.That(WorldProps.LitFires, Is.Empty);

            // ...and nothing is left standing in the world: no decoration, collider, light or obstacle.
            Assert.That(_world.GetComponentsInChildren<Renderer>(false), Is.Empty, "renderers");
            Assert.That(_world.GetComponentsInChildren<Collider>(false), Is.Empty, "colliders");
            Assert.That(_world.GetComponentsInChildren<Light>(false), Is.Empty, "lights");
            Assert.That(_world.GetComponentsInChildren<NavMeshObstacle>(false), Is.Empty, "obstacles");
            Assert.That(_world.GetComponentsInChildren<ParticleSystem>(false), Is.Empty, "particles");
            foreach (MazeFragment fragment in _world.GetComponentsInChildren<MazeFragment>(true))
            {
                Assert.That(fragment.gameObject.activeSelf, Is.False);
                Assert.That(fragment.GetComponentInChildren<FragmentVegetation>(true), Is.Null, "plants left on a pooled fragment");
                Assert.That(fragment.GetComponentInChildren<PropFragment>(true), Is.Null, "props left on a pooled fragment");
                Assert.That(fragment.GetComponentInChildren<PropInstance>(true), Is.Null);
                Assert.That(fragment.Walls.GetComponent<MeshCollider>().sharedMesh, Is.Null);
            }

            // The same fragments again need nothing new.
            foreach (FragmentKey key in keys)
            {
                _streamer.LoadNow(key);
            }

            Assert.That(_streamer.CreatedFragmentCount, Is.EqualTo(createdFragments));
            Assert.That(vegetation.CreatedCount, Is.EqualTo(createdVegetation));
            Assert.That(props.Builder.CreatedCount, Is.EqualTo(createdProps));
            Assert.That(props.Builder.CreatedPartCount, Is.EqualTo(createdParts));
            Assert.That(props.Builder.PooledCount, Is.Zero);
            Assert.That(_world.GetComponentsInChildren<NavMeshObstacle>(false).Length, Is.EqualTo(props.Builder.ColliderCount));
        }

        [Test]
        public void APooledFragment_IsRefittedForAnotherPlace()
        {
            var first = new FragmentKey(WorldLayout.Home, new Vector2Int(1, 1));
            var second = new FragmentKey(new Vector2Int(-1, 2), new Vector2Int(5, 6));

            MazeFragment fragment = _streamer.LoadNow(first);
            int triangles = fragment.TriangleCount;
            Assert.That((int)(fragment.WallsMesh.GetIndexCount(0) / 3) + (int)(fragment.GroundMesh.GetIndexCount(0) / 3), Is.EqualTo(triangles));
            _streamer.Unload(first);
            Assert.That(_streamer.IsLoaded(first), Is.False);

            MazeFragment again = _streamer.LoadNow(second);
            Assert.That(again, Is.SameAs(fragment), "the object is reused");
            Assert.That(again.Key, Is.EqualTo(second));
            Assert.That(again.Region.Coordinates, Is.EqualTo(new Vector2Int(-1, 2)));
            Assert.That(again.transform.localPosition, Is.EqualTo(new Vector3(-384f + 5 * 48f, 0f, 2 * 384f + 6 * 48f)));
            Assert.That(again.Walls.GetComponent<MeshCollider>().sharedMesh, Is.SameAs(again.WallsMesh));
            Assert.That((int)(again.WallsMesh.GetIndexCount(0) / 3) + (int)(again.GroundMesh.GetIndexCount(0) / 3), Is.EqualTo(again.TriangleCount));
            Assert.That(_streamer.CreatedFragmentCount, Is.EqualTo(1));
        }

        [Test]
        public void MovingTheViewer_LoadsAheadAndReleasesBehind()
        {
            // Without decoration this is quick enough to walk a long way.
            FragmentDecorators.Unregister(_vegetation);
            FragmentDecorators.Unregister(_props);

            var wanted = new List<FragmentKey>();
            int peak = 0;
            for (int step = 0; step <= 40; step++)
            {
                // North along x = 200 m, from the home region into the third one.
                float z = 20f + step * 24f;
                int regionY = Mathf.FloorToInt(z / _streamer.Grid.PitchZ);
                var viewer = new StreamingPlanner.Viewer(new Vector2Int(0, regionY), new Vector2(200f, z - regionY * _streamer.Grid.PitchZ), Vector2.up);
                _streamer.SetViewer(viewer);

                StreamingPlanner.CollectWanted(_streamer.Grid, viewer, WorldStreamer.LoadRadius, wanted);
                foreach (FragmentKey key in wanted)
                {
                    Assert.That(_streamer.IsLoaded(key), Is.True, $"step {step}: {key} is missing");
                }

                foreach (MazeFragment fragment in _streamer.LoadedFragments)
                {
                    Assert.That(StreamingPlanner.Distance(_streamer.Grid, viewer, fragment.Key), Is.LessThanOrEqualTo(WorldStreamer.UnloadRadius), $"step {step}: {fragment.Key} should be gone");
                }

                peak = Mathf.Max(peak, _streamer.LoadedFragments.Count);
            }

            Assert.That(_streamer.UnloadCount, Is.GreaterThan(60), "fragments were released on the way");
            Assert.That(_streamer.CreatedFragmentCount, Is.LessThanOrEqualTo(peak + 16), "objects are reused, not made anew");
            Assert.That(_streamer.Bundles.Count, Is.LessThanOrEqualTo(9), "regions left far behind are forgotten");
            Assert.That(_streamer.RegionsGenerated, Is.GreaterThanOrEqualTo(9));
        }
    }
}
