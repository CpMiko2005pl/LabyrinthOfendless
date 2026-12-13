using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// The numbers of the mechanic, in one place, as plain functions so EditMode tests can
    /// pin them (DESIGN 3.5: prints in the ash give everyone away).
    /// <para>
    /// The decisions the design leaves open, taken here:
    /// a print is laid at every footfall, spaced by the gait's step length (crouch
    /// 0.65 m, walk 0.8 m, sprint 1.6 m), enemies by their speed on the same scale.
    /// The walk length was 1.1 m (the player motor's bob step); on real ash the
    /// prints then sat too sparse to read as a stride (muse10/muse-koord, Popielisko
    /// look), so walking now prints at a normal step of about 0.8 m. Running presses deeper than walking,
    /// walking deeper than crouching. A careful crouch-creep — crouching and moving
    /// slower than <see cref="CarefulSpeed"/> — lays no print at all: the foot is placed
    /// so softly that the ash springs back and keeps no readable mark. That is the one
    /// way to cross Popielisko without writing your route down, and it is slow. Standing
    /// still and shuffling below <see cref="StillSpeed"/> also lay nothing. A print fades
    /// over about four minutes (<see cref="Lifetime"/>); trackers follow only prints
    /// fresher than <see cref="TrackableWear"/>, the player reads the rest by eye.
    /// </para>
    /// </summary>
    public static class FootprintRules
    {
        /// <summary>Seconds a print lasts in still air; about four minutes.</summary>
        public const float Lifetime = 240f;

        /// <summary>Below this planar speed (m/s) a walker counts as standing still.</summary>
        public const float StillSpeed = 0.3f;

        /// <summary>Crouching slower than this (m/s) treads too softly to leave a readable print.</summary>
        public const float CarefulSpeed = 1.0f;

        /// <summary>Above this planar speed (m/s) a walker counts as running and presses deepest.</summary>
        public const float RunSpeed = 4.5f;

        /// <summary>How far apart the feet stand: each print sits this far off the walker's centre line.</summary>
        public const float LateralOffset = 0.11f;

        /// <summary>Older than this wear (0 fresh, 1 gone) a tracker no longer trusts a print.</summary>
        public const float TrackableWear = 0.5f;

        // Depth a gait presses into ash, 0 a ghost of a mark to 1 a deep print.
        public const float RunDepth = 1f;
        public const float WalkDepth = 0.65f;
        public const float CrouchDepth = 0.35f;

        // Wear at which a print starts to fade from sight, like a drying blood drop.
        public const float FadeFrom = 0.55f;

        /// <summary>The length of one step (footfall to footfall) at a gait, metres.</summary>
        public static float StepLength(float speed, bool crouching)
        {
            if (crouching)
            {
                return 0.65f;
            }

            return speed >= RunSpeed ? 1.6f : 0.8f;
        }

        /// <summary>How deep a step at this gait presses, 0 to 1.</summary>
        public static float DepthFor(float speed, bool crouching)
        {
            if (crouching)
            {
                return CrouchDepth;
            }

            return speed >= RunSpeed ? RunDepth : WalkDepth;
        }

        /// <summary>
        /// Whether a footfall at this gait leaves a print at all. The careful crouch-creep
        /// and near-standing leave nothing; see the class remarks.
        /// </summary>
        public static bool LeavesPrint(float speed, bool crouching, bool grounded)
        {
            if (!grounded || speed < StillSpeed)
            {
                return false;
            }

            return !crouching || speed >= CarefulSpeed;
        }

        /// <summary>
        /// How visible a print is (0 gone, 1 just laid and deep): its depth, dimming as it
        /// wears and fading out over the last stretch. Older prints are fainter — that is
        /// how the player reads how long ago someone passed.
        /// </summary>
        public static float Visibility(float wear, float depth)
        {
            float worn = Mathf.Clamp01(wear);
            float dim = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(worn / FadeFrom));
            float fade = 1f - Mathf.Clamp01((worn - FadeFrom) / (1f - FadeFrom));
            return Mathf.Clamp01(depth) * dim * fade;
        }

        /// <summary>
        /// How much a print darkens the ground under it (a vertex-colour multiplier,
        /// 1 leaves the atlas colour alone). The design wants a fresh print clearly
        /// darker than the ash it sits in — about a 0.55 multiplier at the deepest
        /// (running) press — fading back to 1 as the print wears, so an old print
        /// melts into the ground colour instead of staying a dark decal. muse15:
        /// the view used to multiply by 0.75..1 with the FRESHEST print brightest,
        /// and with the pale first atlas the prints read as white outlines.
        /// </summary>
        public static float Darkness(float wear, float depth)
        {
            return 1f - 0.45f * Visibility(wear, depth);
        }

        /// <summary>
        /// Opacity of a print (0 gone, 1 solid). The raw visibility is scaled up so
        /// an ordinary walking print (depth 0.65) lands almost solid when fresh and
        /// the 0.55 darkness multiplier actually reaches the ash; the fade-out over
        /// the last stretch of life is unchanged.
        /// </summary>
        public static float Alpha(float wear, float depth)
        {
            return Mathf.Clamp01(Visibility(wear, depth) * 1.35f);
        }
    }

    /// <summary>
    /// One walker's stride: distance walked in, a footfall out whenever a step length has
    /// accumulated, feet alternating. A step longer than a teleport in one call restarts
    /// the stride instead of spraying prints across the jump (placement, capture,
    /// a warp). Plain C#, no allocations.
    /// </summary>
    public sealed class StrideAccumulator
    {
        /// <summary>A single frame's move longer than this (m) is a teleport, not a walk.</summary>
        public const float TeleportDistance = 4f;

        private float _accumulated;
        private FootSide _foot = FootSide.Right;

        /// <summary>The foot of the most recent footfall; the first footfall is the left foot.</summary>
        public FootSide Foot => _foot;

        /// <summary>Footfalls so far.</summary>
        public int StepCount { get; private set; }

        /// <summary>
        /// Feeds the distance walked since the last call; true when a footfall falls due.
        /// At most one footfall per call, however far the move was.
        /// </summary>
        public bool Advance(float distance, float stepLength)
        {
            if (distance > TeleportDistance)
            {
                _accumulated = 0f;
                return false;
            }

            if (distance <= 0f || stepLength <= 0f)
            {
                return false;
            }

            _accumulated += distance;
            if (_accumulated < stepLength)
            {
                return false;
            }

            _accumulated %= stepLength;
            StepCount++;
            _foot = _foot == FootSide.Left ? FootSide.Right : FootSide.Left;
            return true;
        }

        /// <summary>Starts the stride over (a new body, a teleport, a long stop off the ash).</summary>
        public void Reset()
        {
            _accumulated = 0f;
        }
    }
}
