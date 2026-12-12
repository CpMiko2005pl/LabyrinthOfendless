using System.Collections.Generic;
using System.Diagnostics;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// Footprints in the ash (DESIGN 3.5, Popielisko). Everyone who walks on ash writes
    /// their route down — the player, the Lost, Hunters and Cultists alike — one print
    /// per footfall, feet alternating either side of the line of walk, deeper at a run.
    /// Prints fade over about four minutes. Hunters and Cultists who cross the player's
    /// fresh trail take it up for a while through the public
    /// <see cref="EnemyBrain.AlertTo"/> (the footprint counterpart of the blood trail's
    /// scent, which lives inside the brain); the Lost never look down. Cultists read
    /// prints only once roused out of their procession, because in formation their brain
    /// sleeps and no public hook wakes the procession onto a trail (asked for on the
    /// board). Where ash lies is <see cref="AshGround"/>'s business alone.
    /// <para>
    /// The trail is per attempt: this system is built new for every player
    /// (<see cref="Attach"/> destroys the previous one), nothing is written to the save,
    /// and a scene change takes it all away. It answers
    /// <see cref="WorldEvents.OriginShifted"/> by moving every print, and
    /// <see cref="WorldEvents.Shifted"/> by taking the prints of rebuilt regions away.
    /// In walk mode prints are still laid (they are part of the view) but nobody follows
    /// them. Cost is measured, not guessed: <see cref="AverageUpdateMs"/>.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FootprintSystem : MonoBehaviour
    {
        // A print lies this far above the ground along its normal, so it does not flicker with it.
        private const float Lift = 0.02f;
        private const float RayStart = 0.4f;
        private const float RayLength = 1.1f;

        // How often one enemy may look for the player's trail, and how close to a stretch
        // goal counts as having walked it.
        private const float TrackPollInterval = 0.35f;
        private const float TrackGoalReached = 1.6f;
        private const float TrackGoalStale = 12f;

        private static FootprintSystem s_instance;

        private readonly FootprintTrail _trail = new FootprintTrail();
        private readonly List<Walker> _walkers = new List<Walker>(16);
        private readonly Stopwatch _watch = new Stopwatch();
        private PlayerCharacter _player;
        private FootprintView _view;
        private int _nextSegment = 1;

        /// <summary>The footprint system of this scene, or null outside a labyrinth.</summary>
        public static FootprintSystem Active => s_instance;

        /// <summary>Every print lying now, or null outside a labyrinth. Read it freely; only the system lays prints.</summary>
        public static FootprintTrail Trail => s_instance != null ? s_instance._trail : null;

        /// <summary>Prints lying now.</summary>
        public int PrintCount => _trail.Count;

        /// <summary>Mean cost of one Update of this system, milliseconds, measured over the attempt.</summary>
        public float AverageUpdateMs { get; private set; }

        /// <summary>The dearest single Update of this system, milliseconds.</summary>
        public float MaxUpdateMs { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
        }

        /// <summary>
        /// A falling-ash gust buries every print at once. Nothing in the world raises
        /// gusts yet; when Popielisko's weather grows them, this is the call to make.
        /// </summary>
        public static void WipeAll()
        {
            s_instance?.WipeByGust();
        }

        /// <summary>The gust, on this system: prints gone, trackers lose the trail.</summary>
        public void WipeByGust()
        {
            _trail.Wipe();
            for (int i = 0; i < _walkers.Count; i++)
            {
                Walker walker = _walkers[i];
                walker.Tracker?.GiveUp(_trail);
                walker.HasTrackGoal = false;
            }
        }

        /// <summary>Starts the footprints for a fresh player; any previous system goes with its trail.</summary>
        public static FootprintSystem Attach(PlayerCharacter player)
        {
            if (s_instance != null)
            {
                Destroy(s_instance.gameObject);
            }

            var system = new GameObject("Footprints").AddComponent<FootprintSystem>();
            system.Bind(player);
            return system;
        }

        private void Bind(PlayerCharacter player)
        {
            s_instance = this;
            _player = player;
            _view = gameObject.AddComponent<FootprintView>();
            _view.Show(_trail);

            _walkers.Add(new Walker
            {
                Body = player.transform,
                Owner = player.GetInstanceID(),
                Kind = FootprintWalker.Player,
                Print = FootprintKind.Boot,
                LastFeet = player.transform.position,
            });

            IReadOnlyList<EnemyCharacter> existing = EnemyCharacter.All;
            for (int i = 0; i < existing.Count; i++)
            {
                AddEnemy(existing[i]);
            }

            EnemyCharacter.Spawned += AddEnemy;
            WorldEvents.OriginShifted += OnOriginShifted;
            WorldEvents.Shifted += OnShifted;
        }

        private void OnDestroy()
        {
            EnemyCharacter.Spawned -= AddEnemy;
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.Shifted -= OnShifted;
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void AddEnemy(EnemyCharacter enemy)
        {
            if (enemy == null)
            {
                return;
            }

            for (int i = 0; i < _walkers.Count; i++)
            {
                if (_walkers[i].Enemy == enemy)
                {
                    return;
                }
            }

            FootprintWalker kind;
            FootprintKind print;
            switch (enemy.Faction)
            {
                case EnemyFaction.Hunter:
                    kind = FootprintWalker.Hunter;
                    print = FootprintKind.Boot;
                    break;
                case EnemyFaction.Cultist:
                    // The robed bodies keep the peasant's boots, so a boot print.
                    kind = FootprintWalker.Cultist;
                    print = FootprintKind.Boot;
                    break;
                default:
                    // The Lost go barefoot through the labyrinth.
                    kind = FootprintWalker.Lost;
                    print = FootprintKind.Bare;
                    break;
            }

            _walkers.Add(new Walker
            {
                Body = enemy.transform,
                Enemy = enemy,
                Owner = enemy.GetInstanceID(),
                Kind = kind,
                Print = print,
                LastFeet = enemy.transform.position,
                Tracker = kind == FootprintWalker.Lost ? null : new FootprintTracker(),
                NextTrackPoll = Time.time + TrackPollInterval * (_walkers.Count % 4),
            });
        }

        private void OnOriginShifted(Vector3 offset)
        {
            _trail.Shift(offset);
            for (int i = 0; i < _walkers.Count; i++)
            {
                _walkers[i].LastFeet += offset;
                _walkers[i].TrackGoal += offset;
                _walkers[i].Tracker?.Shift(offset);
            }
        }

        private void OnShifted(IReadOnlyList<Vector2Int> regions)
        {
            _trail.RemoveRegions(regions);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            _watch.Restart();
            _trail.Tick(deltaTime);
            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                Walker walker = _walkers[i];
                if (walker.Body == null)
                {
                    _walkers.RemoveAt(i);
                    continue;
                }

                StepWalker(walker, deltaTime);
                if (walker.Tracker != null)
                {
                    TrackWith(walker);
                }
            }

            _watch.Stop();
            float ms = (float)(_watch.ElapsedTicks * 1000.0 / Stopwatch.Frequency);
            AverageUpdateMs = AverageUpdateMs <= 0f ? ms : Mathf.Lerp(AverageUpdateMs, ms, 0.05f);
            if (ms > MaxUpdateMs)
            {
                MaxUpdateMs = ms;
            }
        }

        private void StepWalker(Walker walker, float deltaTime)
        {
            Vector3 feet = walker.Body.position;
            Vector3 step = feet - walker.LastFeet;
            walker.LastFeet = feet;
            step.y = 0f;
            float moved = step.magnitude;

            bool dead = walker.Enemy != null ? walker.Enemy.IsDead
                : _player == null || _player.Health == null || _player.Health.IsDead;
            bool crouching = walker.Enemy == null && _player != null && _player.Motor != null && _player.Motor.IsCrouching;
            bool grounded = walker.Enemy != null || (_player != null && _player.Motor != null && _player.Motor.IsGrounded);
            float speed = moved / deltaTime;

            bool printing = !dead && FootprintRules.LeavesPrint(speed, crouching, grounded) && AshGround.IsAshAt(feet);
            if (!printing)
            {
                if (walker.WasPrinting)
                {
                    walker.WasPrinting = false;
                    walker.Stride.Reset();
                }

                // A teleport while off the ash still has to not spray prints later.
                if (moved > StrideAccumulator.TeleportDistance)
                {
                    walker.Stride.Reset();
                }

                return;
            }

            if (!walker.WasPrinting)
            {
                walker.WasPrinting = true;
                walker.Segment = _nextSegment++;
            }

            if (!walker.Stride.Advance(moved, FootprintRules.StepLength(speed, crouching)))
            {
                if (moved > StrideAccumulator.TeleportDistance)
                {
                    walker.Segment = _nextSegment++;
                }

                return;
            }

            Vector3 heading = moved > 0.001f ? step / moved : PlanarForward(walker.Body);
            LayPrint(walker, feet, heading, FootprintRules.DepthFor(speed, crouching));
        }

        private void LayPrint(Walker walker, Vector3 feet, Vector3 heading, float depth)
        {
            const int mask = GameLayers.GroundMask | (1 << GameLayers.Prop);
            if (!Physics.Raycast(feet + Vector3.up * RayStart, Vector3.down, out RaycastHit hit, RayLength, mask,
                    QueryTriggerInteraction.Ignore))
            {
                return;
            }

            Vector3 right = Vector3.Cross(Vector3.up, heading);
            float side = walker.Stride.Foot == FootSide.Left ? -FootprintRules.LateralOffset : FootprintRules.LateralOffset;
            Vector3 point = hit.point + Vector3.ProjectOnPlane(right * side, hit.normal) + hit.normal * Lift;
            if (!AshGround.TryRegionAt(feet, out Vector2Int region))
            {
                IWorld world = WorldEvents.Current;
                region = world != null ? world.PlayerRegion : default;
            }

            _trail.Add(point, hit.normal, new Vector2(heading.x, heading.z), depth, walker.Owner, walker.Segment,
                walker.Kind, walker.Print, walker.Stride.Foot, region);
        }

        // A Hunter or a roused Cultist reads the player's prints. The brain is steered
        // only through its public AlertTo, the same door a horn or a whistle uses.
        private void TrackWith(Walker walker)
        {
            EnemyCharacter enemy = walker.Enemy;
            EnemyBrain brain = enemy.Brain;
            if (brain == null || enemy.IsDead || RunMode.IsWalk)
            {
                return;
            }

            float now = Time.time;
            if (now < walker.NextTrackPoll)
            {
                return;
            }

            walker.NextTrackPoll = now + TrackPollInterval;

            // In formation a Cultist's brain sleeps; a fighting tracker has better to do.
            EnemyState state = brain.State;
            bool busy = !brain.enabled || state == EnemyState.Chase || state == EnemyState.Attack
                || state == EnemyState.Stagger || state == EnemyState.Track || brain.IsSeeingPlayer;
            if (busy)
            {
                if (walker.Tracker.IsFollowing)
                {
                    walker.Tracker.GiveUp(_trail);
                    walker.HasTrackGoal = false;
                }

                return;
            }

            Vector3 feet = walker.Body.position;
            bool reached = !walker.HasTrackGoal
                || HorizontalDistance(feet, walker.TrackGoal) <= TrackGoalReached
                || now - walker.TrackGoalAt >= TrackGoalStale
                || state == EnemyState.Idle || state == EnemyState.Wander || state == EnemyState.Return;

            if (!walker.Tracker.Poll(_trail, feet, now, reached, out Vector3 point))
            {
                if (!walker.Tracker.IsFollowing)
                {
                    walker.HasTrackGoal = false;
                }

                return;
            }

            brain.AlertTo(point);
            walker.TrackGoal = point;
            walker.TrackGoalAt = now;
            walker.HasTrackGoal = true;
        }

        private static Vector3 PlanarForward(Transform body)
        {
            Vector3 forward = body.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private sealed class Walker
        {
            public Transform Body;
            public EnemyCharacter Enemy;
            public int Owner;
            public FootprintWalker Kind;
            public FootprintKind Print;
            public readonly StrideAccumulator Stride = new StrideAccumulator();
            public Vector3 LastFeet;
            public int Segment;
            public bool WasPrinting;
            public FootprintTracker Tracker;
            public float NextTrackPoll;
            public Vector3 TrackGoal;
            public float TrackGoalAt;
            public bool HasTrackGoal;
        }
    }
}
