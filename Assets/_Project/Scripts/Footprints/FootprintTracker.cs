using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// One tracker's reading of the player's footprints, after the manner of
    /// <c>Enemies.BloodTrailScent</c> but from outside the enemy assembly: the footprint
    /// system polls it and feeds the points to the public <c>EnemyBrain.AlertTo</c>. A
    /// tracker notices the trail only by crossing it (a fresh print within
    /// <see cref="NoticeRadius"/>), then follows the prints in the order they were laid —
    /// the toes point the way the player went, and where a segment holds a single print
    /// the heading of that print carries the tracker one stride on. It loses the trail
    /// where the prints end, where they have worn past
    /// <see cref="FootprintRules.TrackableWear"/>, or after <see cref="MaxFollowSeconds"/>
    /// of following. Prints it has followed to a dead end are not picked up again; prints
    /// laid later can be. Only the player's prints are read. Plain C#.
    /// </summary>
    public sealed class FootprintTracker
    {
        /// <summary>How close a tracker must step to a fresh print to notice the trail, metres.</summary>
        public const float NoticeRadius = 3f;

        /// <summary>How much trail one stretch covers, metres.</summary>
        public const float Stride = 6f;

        /// <summary>The longest one pick-up is followed, seconds.</summary>
        public const float MaxFollowSeconds = 60f;

        private int _cursor = -1;
        private int _followedTo = -1;
        private float _followEndsAt;
        private Vector3 _cursorPoint;

        /// <summary>Whether the tracker is on a trail right now.</summary>
        public bool IsFollowing { get; private set; }

        /// <summary>
        /// Fills <paramref name="point"/> with where to go next: on pick-up at once, and
        /// while following each time the last stretch is reached and the trail goes on.
        /// <paramref name="now"/> is any growing clock (game seconds).
        /// </summary>
        public bool Poll(FootprintTrail trail, Vector3 position, float now, bool reachedDestination, out Vector3 point)
        {
            point = default;
            if (trail == null || trail.Count == 0)
            {
                IsFollowing = false;
                return false;
            }

            if (!IsFollowing)
            {
                if (!trail.TryFindFreshestNear(position, NoticeRadius, FootprintWalker.Player,
                        FootprintRules.TrackableWear, out int found) || found <= _followedTo)
                {
                    return false;
                }

                _cursor = found;
                IsFollowing = true;
                _followEndsAt = now + MaxFollowSeconds;
                if (!trail.TryWalk(ref _cursor, Stride, FootprintRules.TrackableWear, out point))
                {
                    // A lone trusted print: the toes say where the player went.
                    Vector2 heading = trail.HeadingOf(_cursor);
                    point = trail.PositionOf(_cursor) + new Vector3(heading.x, 0f, heading.y) * Stride;
                }

                _cursorPoint = trail.PositionOf(_cursor);
                return true;
            }

            if (now >= _followEndsAt)
            {
                Lose();
                return false;
            }

            if (!reachedDestination)
            {
                return false;
            }

            // The print under the cursor must still be the one it was left on: a wipe or
            // the Shift's compaction moves numbers, and a moved number loses the trail.
            if (!trail.Contains(_cursor) || trail.WalkerOf(_cursor) != FootprintWalker.Player
                || (trail.PositionOf(_cursor) - _cursorPoint).sqrMagnitude > 1f)
            {
                IsFollowing = false;
                return false;
            }

            if (trail.TryWalk(ref _cursor, Stride, FootprintRules.TrackableWear, out point))
            {
                _cursorPoint = trail.PositionOf(_cursor);
                return true;
            }

            // The trail ends here (faded, wiped, or the player crossed off the ash).
            Lose();
            return false;
        }

        /// <summary>The world has re-centred itself: the remembered print moves with it.</summary>
        public void Shift(Vector3 offset)
        {
            _cursorPoint += offset;
        }

        /// <summary>
        /// The tracker gives the trail up from outside (it saw the player, left the ash,
        /// or is being reused): every print laid so far counts as followed, so the same
        /// trail is not picked straight up again. Prints laid later can still be noticed.
        /// </summary>
        public void GiveUp(FootprintTrail trail)
        {
            if (trail != null)
            {
                _followedTo = Mathf.Max(_followedTo, Mathf.Max(_cursor, trail.NextSequence - 1));
            }

            IsFollowing = false;
        }

        private void Lose()
        {
            _followedTo = Mathf.Max(_followedTo, _cursor);
            IsFollowing = false;
        }
    }
}
