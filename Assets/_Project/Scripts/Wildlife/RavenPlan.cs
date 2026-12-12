using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>The perches of one region (<see cref="RavenPerches.Plan(Maze.Runtime.RegionBundle)"/>).</summary>
    public sealed class RavenPlan
    {
        public RavenPlan(Vector2Int region, List<RavenPerch> perches, int flockCount)
        {
            Region = region;
            Perches = perches;
            FlockCount = flockCount;
        }

        public Vector2Int Region { get; }

        /// <summary>Every perch, best first; the first <see cref="FlockCount"/> hold a flock at the start.</summary>
        public IReadOnlyList<RavenPerch> Perches { get; }

        public int FlockCount { get; }
    }
}
