using LabyrinthOfEndless.Combat;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// A tracker's nose for a <see cref="BloodTrail"/> (DESIGN.md 4.3). While searching it picks
    /// up the freshest drop nearby that it has not followed yet; while tracking, each time it
    /// reaches the stretch it walked to, it gives the next one, until the trail breaks off.
    /// Drops it has already followed to a dead end are not picked up again. Plain C#.
    /// </summary>
    public sealed class BloodTrailScent
    {
        /// <summary>How far from a searching tracker a drop is noticed, metres.</summary>
        public const float NoticeRadius = 7f;

        /// <summary>How much trail one stretch covers, metres.</summary>
        public const float Stride = 6f;

        private int _cursor = -1;
        private int _followedTo = -1;

        /// <summary>
        /// Fills <paramref name="point"/> with where to go next on the trail. True only in
        /// <see cref="EnemyState.Search"/> (a fresh drop nearby) and in <see cref="EnemyState.Track"/>
        /// once the last stretch is reached and the trail goes on.
        /// </summary>
        public bool Sniff(BloodTrail trail, EnemyState state, Vector3 position, bool reachedDestination, out Vector3 point)
        {
            point = default;
            if (trail == null || trail.Count == 0)
            {
                return false;
            }

            if (state == EnemyState.Search)
            {
                if (!trail.TryFindFreshestNear(position, NoticeRadius, out int found) || found <= _followedTo)
                {
                    return false;
                }

                _cursor = found;
                if (!trail.TryWalk(ref _cursor, Stride, out point))
                {
                    point = trail.PositionOf(_cursor);
                }

                return true;
            }

            if (state != EnemyState.Track || !reachedDestination)
            {
                return false;
            }

            if (trail.TryWalk(ref _cursor, Stride, out point))
            {
                return true;
            }

            // The stretch behind dried away while it walked; carry on from the oldest drop left.
            if (_cursor < trail.FirstSequence)
            {
                _cursor = trail.FirstSequence;
                point = trail.PositionOf(_cursor);
                return true;
            }

            // The trail ends here (dressed wound, deep water, dried away); do not take it up again.
            _followedTo = Mathf.Max(_followedTo, _cursor);
            return false;
        }

        /// <summary>
        /// The tracker gave the trail up (it got stuck and ran out of time): every drop laid so far
        /// counts as followed, so searching does not pick the same drop up again and loop.
        /// Drops laid later can still be noticed.
        /// </summary>
        public void GiveUp(BloodTrail trail)
        {
            if (trail != null)
            {
                _followedTo = Mathf.Max(_followedTo, Mathf.Max(_cursor, trail.NextSequence - 1));
            }
        }
    }
}
