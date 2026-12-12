using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>What a Lost does next about a flare (see <see cref="LostFlareDetour.Next"/>).</summary>
    public enum LostFlareMoveKind
    {
        /// <summary>No flare in the way: the state machine steers.</summary>
        None,

        /// <summary>Runs out of the light.</summary>
        Flee,

        /// <summary>Walks to a point outside the light on the way round it.</summary>
        Detour,

        /// <summary>No way round: backs off and waits for the flare to die.</summary>
        Retreat,

        /// <summary>Stands at the edge for a moment while a way round is looked for.</summary>
        Hold,
    }

    /// <summary>
    /// The way round a flare for one Lost (DESIGN 4.3): when its path leads into the light it looks
    /// for a point outside, from which complete paths lead in and on to its goal without entering
    /// the light, and walks there. With no such way, or with a goal inside the light, it backs off
    /// out of the light and waits; once the flare is out it goes back to the place it wanted.
    /// The choice itself is <see cref="FlareFear.PickDetour"/>; this class asks the NavMesh.
    /// </summary>
    public sealed class LostFlareDetour
    {
        // A way round is looked for at most this often, seconds; a waypoint is given up after this long.
        private const float ReplanInterval = 2f;
        private const float WaypointTimeout = 30f;
        private const float ReachSlack = 1.5f;
        private const float SampleRadius = 2f;

        private readonly NavMeshPath _path = new NavMeshPath();
        private readonly Vector3[] _corners = new Vector3[64];
        private readonly List<Vector3> _ring = new List<Vector3>(FlareFear.DetourPoints);
        private readonly List<DetourOption> _options = new List<DetourOption>(FlareFear.DetourPoints);

        private bool _hasWaypoint;
        private Vector3 _waypoint;
        private float _waypointUntil;
        private float _nextPlan;
        private bool _waiting;
        private Vector3 _retreat;
        private Vector3 _returnTo;

        /// <summary>Whether it backs off and waits for the flares to die.</summary>
        public bool Waiting => _waiting;

        /// <summary>Whether it walks a way round.</summary>
        public bool OnDetour => _hasWaypoint;

        /// <summary>The next move and where to (<paramref name="point"/>).</summary>
        public LostFlareMoveKind Next(in LostFlareStep step, Vector3 position, Vector3 goal, IReadOnlyList<BurningFlare> flares, float now, out Vector3 point)
        {
            point = position;
            if (step.Flee)
            {
                _hasWaypoint = false;
                point = step.Goal;
                return LostFlareMoveKind.Flee;
            }

            if (_waiting)
            {
                point = _retreat;
                return LostFlareMoveKind.Retreat;
            }

            if (_hasWaypoint)
            {
                Vector3 off = _waypoint - position;
                off.y = 0f;
                if (off.sqrMagnitude > ReachSlack * ReachSlack && now < _waypointUntil)
                {
                    point = _waypoint;
                    return LostFlareMoveKind.Detour;
                }

                // There: the rest of the way was planned clear, so the state machine takes over.
                _hasWaypoint = false;
                _nextPlan = now + ReplanInterval;
                return LostFlareMoveKind.None;
            }

            if (step.GoalLit && step.FlareIndex >= 0)
            {
                return BackOff(flares[step.FlareIndex], position, goal, out point);
            }

            if (!step.Hold)
            {
                return LostFlareMoveKind.None;
            }

            if (now < _nextPlan || step.FlareIndex < 0)
            {
                return LostFlareMoveKind.Hold;
            }

            _nextPlan = now + ReplanInterval;
            if (FindWayRound(flares[step.FlareIndex], position, goal, flares, out Vector3 waypoint))
            {
                _hasWaypoint = true;
                _waypoint = waypoint;
                _waypointUntil = now + WaypointTimeout;
                point = waypoint;
                return LostFlareMoveKind.Detour;
            }

            return BackOff(flares[step.FlareIndex], position, goal, out point);
        }

        /// <summary>
        /// The flares are out: true once, with the place the Lost wanted before it backed off.
        /// Forgets the way round either way.
        /// </summary>
        public bool TakeReturn(out Vector3 returnTo)
        {
            returnTo = _returnTo;
            bool back = _waiting;
            Reset();
            return back;
        }

        public void Reset()
        {
            _hasWaypoint = false;
            _waiting = false;
            _nextPlan = 0f;
        }

        /// <summary>The world has re-centred itself.</summary>
        public void Shift(Vector3 offset)
        {
            _waypoint += offset;
            _retreat += offset;
            _returnTo += offset;
        }

        private LostFlareMoveKind BackOff(in BurningFlare flare, Vector3 position, Vector3 goal, out Vector3 point)
        {
            _waiting = true;
            _hasWaypoint = false;
            _returnTo = goal;
            _retreat = FlareFear.RetreatPoint(flare, position);
            if (NavMesh.SamplePosition(_retreat, out NavMeshHit hit, SampleRadius * 2f, NavMesh.AllAreas)
                && !FlareFear.InLight(hit.position, WorldFlares.Burning, 0f, out _))
            {
                _retreat = hit.position;
            }

            point = _retreat;
            return LostFlareMoveKind.Retreat;
        }

        private bool FindWayRound(in BurningFlare flare, Vector3 position, Vector3 goal, IReadOnlyList<BurningFlare> flares, out Vector3 waypoint)
        {
            waypoint = position;
            FlareFear.RingPoints(flare.Position, position, FlareFear.KeepOut(flare) + FlareFear.DetourMargin, FlareFear.DetourPoints, _ring);
            _options.Clear();
            for (int i = 0; i < _ring.Count; i++)
            {
                var option = new DetourOption { Point = _ring[i] };
                if (NavMesh.SamplePosition(_ring[i], out NavMeshHit hit, SampleRadius, NavMesh.AllAreas)
                    && !FlareFear.InLight(hit.position, flares, 0f, out _))
                {
                    option.Point = hit.position;
                    float first = Leg(position, hit.position, flares);
                    float second = first >= 0f ? Leg(hit.position, goal, flares) : -1f;
                    option.Clear = first >= 0f && second >= 0f;
                    option.Length = first + second;
                }

                _options.Add(option);
            }

            int best = FlareFear.PickDetour(_options);
            if (best < 0)
            {
                return false;
            }

            waypoint = _options[best].Point;
            return true;
        }

        // Length of a complete path that keeps out of the light, or -1.
        private float Leg(Vector3 from, Vector3 to, IReadOnlyList<BurningFlare> flares)
        {
            if (NavMesh.SamplePosition(to, out NavMeshHit hit, SampleRadius, NavMesh.AllAreas))
            {
                to = hit.position;
            }

            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, _path) || _path.status != NavMeshPathStatus.PathComplete)
            {
                return -1f;
            }

            int count = _path.GetCornersNonAlloc(_corners);
            return FlareFear.PathClear(_corners, count, flares) ? FlareFear.PathLength(_corners, count) : -1f;
        }
    }
}
