using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    public sealed class HunterQuarterTests
    {
        [TestCase(1977)]
        [TestCase(42)]
        [TestCase(-42)]
        public void QuarterPreservesTheLaneAndRepeatsItsDressing(int seed)
        {
            var coords = new Vector2Int(0, 4);
            while (coords.x < 32 && LandMap.Of(seed, coords) != LandKind.HunterQuarter) coords.x++;
            var bundle = RegionBundle.Generate(seed, coords, null);
            RegionData region = bundle.Region;
            Assert.That(region.Land, Is.EqualTo(LandKind.HunterQuarter));
            Assert.That(region.Water, Is.Null);
            var props = bundle.Dressing.Props;
            var repeated = ChamberDresser.Plan(region).Props;
            Assert.That(repeated.Count, Is.EqualTo(props.Count));
            var occupied = new HashSet<Vector2Int>();
            int gates = 0, pits = 0, watches = 0;
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement p = props[i];
                if (p.Kind == PropKind.FirePit && p.Lit) pits++;
                if (p.Kind < PropKind.HunterScaffold || p.Kind > PropKind.HunterStores) continue;
                Assert.That(repeated[i].Kind, Is.EqualTo(p.Kind));
                Assert.That(repeated[i].Position, Is.EqualTo(p.Position));
                Assert.That(repeated[i].Rotation, Is.EqualTo(p.Rotation));
                Assert.That(repeated[i].Lit, Is.EqualTo(p.Lit));
                if (p.Kind == PropKind.HunterWatch && p.Lit) watches++;
                if (p.Kind == PropKind.HunterDrape)
                {
                    for (int side = 0; side < 4; side++)
                    {
                        Vector3 delta = p.Position - region.GetNodeCenter(region.GetGateNode((MazeDirection)side));
                        if (new Vector2(delta.x, delta.z).magnitude < 4f) gates++;
                    }
                }
                if (!p.Solid || p.Chamber >= 0) continue;
                var node = region.WorldToNode(region.RegionToWorld(p.Position));
                Assert.That(occupied.Add(node), Is.True, "two obstacles in one cell");
                if (p.Kind == PropKind.HunterStakes)
                    Assert.That(region.IsOnMainRoute(node.x, node.y), Is.False);
                var offset = p.Position - region.GetNodeCenter(node);
                float fromCentre = -Vector3.Dot(offset, p.Rotation * Vector3.forward);
                Assert.That(MazeMetrics.CellSize * .5f + fromCentre - p.Size.z * .5f,
                    Is.GreaterThanOrEqualTo(2f), p.Kind.ToString());
                Assert.That(p.Size.x, Is.LessThan(MazeMetrics.CellSize));
            }
            Assert.That(gates, Is.EqualTo(8));
            Assert.That(watches, Is.Positive);
            Assert.That(pits, Is.InRange(1, ChamberDresser.MaxLitFires));
            for (var kind = PropKind.HunterScaffold; kind <= PropKind.HunterStores; kind++)
                Assert.That(bundle.Dressing.Count(kind), Is.Positive, kind.ToString());
        }
    }
}
