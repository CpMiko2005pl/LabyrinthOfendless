using System.Collections.Generic;
using LabyrinthOfEndless.Core;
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
    /// Builds the whole planned dressing of a region into GameObjects, as the game does after
    /// the world is ready, and checks what came out: colliders and obstacles on the Prop layer,
    /// burning fires with light and sound, water in every cistern.
    /// </summary>
    public sealed class PropBuildTests
    {
        private GameObject _world;
        private PropFragmentBuilder _builder;
        private RegionDressing _plan;
        private PropSet _set;

        [Test]
        public void PropKinds_AreDistinctAndBelowTheSpecialPoolKeys()
        {
            var seen = new HashSet<int>();
            foreach (string name in System.Enum.GetNames(typeof(PropKind)))
            {
                int number = (int)System.Enum.Parse(typeof(PropKind), name);
                Assert.That(seen.Add(number), Is.True, name + " repeats the number " + number);
                Assert.That(number, Is.LessThan(PropFragmentBuilder.FirstSpecialKey), name + " would share a pool with trees or fires");
            }
        }

        [OneTimeSetUp]
        public void BuildRegion()
        {
            _set = Resources.Load<PropSet>(PropSet.ResourcePath);
            Assume.That(_set != null && _set.IsComplete, "the prop set asset is missing; run Tools/Labyrinth/Build Prop Set");

            RegionData region = RegionGenerator.Generate(1977);
            _plan = ChamberDresser.Plan(region);
            MazeVisualSettings visuals = Resources.Load<MazeVisualSettings>(MazeVisualSettings.ResourcePath);
            var field = new VegetationField(region, VegetationSettings.Default);
            _builder = new PropFragmentBuilder(_set, visuals != null ? visuals.WallMaterial : null);

            _world = new GameObject("Prop Build Test World");
            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    var fragment = new GameObject($"Fragment {fx},{fy}");
                    fragment.transform.SetParent(_world.transform, false);
                    fragment.transform.localPosition = region.GetFragmentOrigin(fx, fy);
                    _builder.BuildAll(_plan, field, new Vector2Int(fx, fy), fragment.transform);
                }
            }
        }

        [OneTimeTearDown]
        public void DestroyRegion()
        {
            if (_world != null)
            {
                Object.DestroyImmediate(_world);
            }

            _builder?.DestroyOwnedMeshes();
        }

        [Test]
        public void EveryPlannedProp_IsBuilt()
        {
            Assert.That(_builder.PropCount, Is.EqualTo(_plan.Props.Count));
            Assert.That(_builder.PoolCount, Is.EqualTo(_plan.Pools.Count));
        }

        [Test]
        public void EverySolidProp_HasAColliderAndAnObstacleOnThePropLayer()
        {
            int solid = 0;
            foreach (PropPlacement prop in _plan.Props)
            {
                solid += prop.Solid ? 1 : 0;
            }

            Collider[] colliders = _world.GetComponentsInChildren<Collider>(true);
            Assert.That(colliders.Length, Is.EqualTo(solid), "one collider per solid prop");
            Assert.That(_builder.ColliderCount, Is.EqualTo(solid));
            foreach (Collider collider in colliders)
            {
                Assert.That(collider.gameObject.layer, Is.EqualTo(GameLayers.Prop), collider.name);
                Assert.That(collider is BoxCollider || collider is CapsuleCollider, Is.True, $"{collider.name} should have a simple collider");

                NavMeshObstacle obstacle = collider.GetComponent<NavMeshObstacle>();
                Assert.That(obstacle, Is.Not.Null, $"{collider.name} has no NavMesh obstacle");
                Assert.That(obstacle.carving && obstacle.carveOnlyStationary, Is.True, $"{collider.name} should carve while it stands still");
            }

            Assert.That(_world.GetComponentsInChildren<MeshCollider>(true), Is.Empty, "no mesh colliders");
        }

        [Test]
        public void EveryLitFire_HasLightEmbersAndSound()
        {
            int lit = 0;
            foreach (PropPlacement prop in _plan.Props)
            {
                lit += prop.Lit ? 1 : 0;
            }

            PropFire[] fires = _world.GetComponentsInChildren<PropFire>(true);
            Assert.That(lit, Is.GreaterThan(0));
            Assert.That(fires.Length, Is.EqualTo(lit));
            foreach (PropFire fire in fires)
            {
                Assert.That(fire.Light, Is.Not.Null);
                Assert.That(fire.Light.type, Is.EqualTo(LightType.Point));
                Assert.That(fire.Light.shadows, Is.EqualTo(LightShadows.None), "fires start without shadows");
                Assert.That(fire.Light.enabled, Is.False, "fires start without a light; the light budget hands them out");
                Assert.That(fire.Flames, Is.Not.Null);
                Assert.That(fire.Flames.sharedMaterial, Is.SameAs(_set.FlameMaterial));
                if (fire.Style == FireStyle.Lamp)
                {
                    Assert.That(fire.Embers, Is.Null, "a lamp has no embers");
                    Assert.That(fire.SoundHost, Is.Null, "a lamp makes no sound");
                    continue;
                }

                Assert.That(fire.Embers, Is.Not.Null);
                Assert.That(fire.SoundHost, Is.Not.Null);
                Assert.That(fire.Clip, Is.Not.Null);
                Assert.That(fire.Clip.name, Does.StartWith("fire_crackle_loop_"));
            }
        }

        [Test]
        public void EveryCistern_HasAWaterSurface()
        {
            var waterChambers = new HashSet<int>();
            foreach (MeshRenderer renderer in _world.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.sharedMaterial != _set.WaterMaterial)
                {
                    continue;
                }

                Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                Bounds bounds = renderer.bounds;
                Vector2Int tile = _plan.Region.WorldToTile(bounds.center);
                waterChambers.Add(_plan.Region.GetChamberIndexAtTile(tile.x, tile.y));
            }

            foreach (Chamber chamber in _plan.Region.Chambers)
            {
                if (chamber.Kind == ChamberKind.Cistern)
                {
                    Assert.That(waterChambers, Does.Contain(chamber.Index), $"cistern {chamber.Index} has no water surface");
                }
            }

            Assert.That(_builder.WaterSounds.Count, Is.EqualTo(_plan.Pools.Count), "a dripping sound per pool");
        }

        [Test]
        public void ScannedModels_UseInstancedPropMaterials()
        {
            foreach (LODGroup group in _world.GetComponentsInChildren<LODGroup>(true))
            {
                foreach (LOD lod in group.GetLODs())
                {
                    foreach (Renderer renderer in lod.renderers)
                    {
                        Assert.That(renderer, Is.Not.Null, group.name);
                        foreach (Material material in renderer.sharedMaterials)
                        {
                            Assert.That(material, Is.Not.Null, group.name);
                            Assert.That(material.shader.name, Is.EqualTo("Labyrinth/Prop"), group.name);
                            Assert.That(material.enableInstancing, Is.True, material.name);
                        }
                    }
                }
            }
        }
    }
}
