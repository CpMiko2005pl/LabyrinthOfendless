using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    public sealed class TensionDirectorTests
    {
        [Test]
        public void CampingIncreasesPressureButNeverCancelsRest()
        {
            Assert.AreEqual(1, TensionDirector.Pressure(0, 0));
            Assert.AreEqual(2, TensionDirector.Pressure(45, 0));
            Assert.AreEqual(3, TensionDirector.Pressure(45, 40));
            Assert.AreEqual(0, TensionDirector.Pressure(65, 65));
            Assert.AreEqual(1, TensionDirector.Pressure(90, 0));
        }

        [Test]
        public void FrustumIncludesPartiallyVisibleBodies()
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(90, 1, 0.1f, 100));
            Assert.IsTrue(EnemyBootstrap.InView(planes, new Vector3(40.5f, 0, -40)));
            Assert.IsFalse(EnemyBootstrap.InView(planes, new Vector3(0, 0, 40)));
        }

        [Test]
        public void ApproachFollowsGraphDistanceEvenOutsideLocalNavigation()
        {
            var region = RegionGenerator.Generate(1977);
            var route = new RegionApproach();
            Assert.IsTrue(route.Plan(region, region.StartNode));
            Assert.IsTrue(route.TryAdvance(region.GateNode, out var next));
            Assert.AreEqual(region.GetPathSteps(region.GateNode.x, region.GateNode.y) - 4,
                region.GetPathSteps(next.x, next.y));
            Assert.IsFalse(route.TryAdvance(region.StartNode, out _));
            Assert.IsFalse(route.Plan(region, new Vector2Int(-1, 0)));
            Assert.IsFalse(route.TryAdvance(region.GateNode, out _));
        }
    }
}
