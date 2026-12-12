using LabyrinthOfEndless.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Weapons
{
    public sealed class ShotImpactTests
    {
        private GameObject _target, _floor;
        private ShotImpacts _pool;
        private RaycastHit _hit;

        [SetUp]
        public void SetUp()
        {
            _target = new GameObject("TestDoor");
            _target.transform.position = new Vector3(1500f, 900f, 1500f);
            var box = _target.AddComponent<BoxCollider>();
            _floor = new GameObject("Test floor") { layer = LabyrinthOfEndless.Core.GameLayers.Ground };
            _floor.transform.position = _target.transform.position - Vector3.up * 2f;
            _floor.AddComponent<BoxCollider>().size = new Vector3(4, 1, 4);
            Physics.SyncTransforms();
            var ray = new Ray(_target.transform.position - Vector3.forward * 2f, Vector3.forward);
            Assert.That(box.Raycast(ray, out _hit, 4f), Is.True);
            _pool = ShotImpacts.Create(_target.transform);
        }

        [TearDown]
        public void TearDown()
        {
            if (_pool) Object.DestroyImmediate(_pool.gameObject);
            Object.DestroyImmediate(_target);
            Object.DestroyImmediate(_floor);
        }

        private int Active(string label)
        {
            int count = 0;
            foreach (MeshRenderer renderer in _pool.GetComponentsInChildren<MeshRenderer>())
                if (renderer.enabled && renderer.name == label) count++;
            return count;
        }

        [Test]
        public void RepeatedImpactsReuseCardsAndKeepSeparateLimits()
        {
            int initial = _pool.transform.childCount;
            for (int i = 0; i < 80; i++)
            {
                _pool.Play(new ShotResult(Vector3.zero, Vector3.forward, true, _hit, false));
                _pool.Play(new ShotResult(Vector3.zero, Vector3.forward, true, _hit, true));
            }
            Assert.That(_pool.transform.childCount, Is.EqualTo(initial));
            Assert.That(Active("Scar"), Is.EqualTo(40));
            Assert.That(Active("Blood stain"), Is.EqualTo(20));
            Assert.That(Active("Debris"), Is.EqualTo(ShotImpacts.BurstLimit));
        }

        [Test]
        public void WaterSplashDoesNotLeaveAMarkOnTheBottom()
        {
            System.Func<Vector3, float> depth = _ => .25f;
            LabyrinthOfEndless.Core.WorldWater.SetSource(depth, _ => _hit.point.y);
            try
            {
                _pool.Play(new ShotResult(Vector3.zero, Vector3.forward, true, _hit, false));
                Assert.That(Active("Scar"), Is.Zero);
                Assert.That(Active("Debris"), Is.EqualTo(2));
            }
            finally
            {
                LabyrinthOfEndless.Core.WorldWater.ClearSource(depth);
            }
        }

        [TestCase("HideoutDoor", "dirt_02")]
        [TestCase("IronGrate", "dirt_01")]
        [TestCase("Stone", "dirt_02")]
        public void ImpactUsesTheExpectedParticleMask(string surface, string expected)
        {
            _target.name = surface;
            _pool.Play(new ShotResult(Vector3.zero, Vector3.forward, true, _hit, false));
            foreach (MeshRenderer renderer in _pool.GetComponentsInChildren<MeshRenderer>())
                if (renderer.enabled && renderer.name == "Debris" &&
                    renderer.sharedMaterial.GetTexture("_BaseMap").name == expected)
                    return;
            Assert.Fail("Missing impact mask for " + surface);
        }

        [Test]
        public void MissDoesNotStartABurst()
        {
            _pool.Play(new ShotResult(Vector3.zero, Vector3.forward, false, default, false));
            Assert.That(Active("Debris"), Is.Zero);
            Assert.That(Active("Scar"), Is.Zero);
        }
    }
}

