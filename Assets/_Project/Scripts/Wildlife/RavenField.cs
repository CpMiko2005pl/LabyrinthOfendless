using System.Collections.Generic;
using System.Diagnostics;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// The ravens of the loaded world. Plans the perches of every streamed region
    /// (<see cref="RavenPerches"/>), keeps a flock sitting on each home perch within
    /// <see cref="ActiveRadius"/> of the player, and a few times a second decides who rises:
    /// someone moving below, a shot, a stone landing near, the omens. A flock that rises circles
    /// over the place and settles on another perch; one that rises above the player gives them
    /// away to every enemy in earshot (<see cref="Noise"/>). Over the dead, flocks gather and
    /// circle silently. Every frame the birds are moved and drawn instanced
    /// (<see cref="RavenDrawer"/>): no GameObject per bird, nothing allocated per frame.
    /// </summary>
    public sealed class RavenField : MonoBehaviour
    {
        /// <summary>Flocks sit and are drawn this far from the player, metres.</summary>
        public const float ActiveRadius = 180f;

        /// <summary>A flock further than this is put away (and remembered where it sat).</summary>
        public const float ReleaseRadius = 215f;

        /// <summary>How often the flocks decide what to do, seconds.</summary>
        public const float TickSeconds = 0.2f;

        /// <summary>Flocks over bodies further than this from the player are not made.</summary>
        public const float GatherRadius = 320f;

        public const int MaxGatherFlocks = 3;

        /// <summary>A dead enemy draws ravens after this long, seconds.</summary>
        public const float CorpseDelay = 60f;

        /// <summary>Perched flocks this close to one that rises go up too, a moment later.</summary>
        public const float ChainRadius = 14f;

        /// <summary>Birds further than this from the camera are not drawn (the fog has them).</summary>
        public const float DrawDistance = 300f;

        private const int MaxPlansPerFrame = 1;
        private const int MaxSpawnsPerTick = 6;
        private const int MaxBodies = 48;
        private const int MaxNoises = 16;
        private const int LoudFlocks = 4;
        private const long DeadKeyTag = 0x7EAD000000000000L;

        private static RavenField s_active;

        private readonly Dictionary<Vector2Int, RavenPlan> _plans = new Dictionary<Vector2Int, RavenPlan>();
        private readonly Dictionary<Vector2Int, RegionData> _regions = new Dictionary<Vector2Int, RegionData>();
        private readonly Dictionary<long, RavenPerch> _perches = new Dictionary<long, RavenPerch>();
        private readonly Dictionary<long, RavenFlock> _byHome = new Dictionary<long, RavenFlock>();
        private readonly Dictionary<long, RavenFlock> _byGathering = new Dictionary<long, RavenFlock>();
        private readonly Dictionary<long, long> _relocated = new Dictionary<long, long>();
        private readonly HashSet<long> _occupied = new HashSet<long>();
        private readonly List<RavenFlock> _flocks = new List<RavenFlock>(128);
        private readonly Stack<RavenFlock> _pool = new Stack<RavenFlock>(128);
        private readonly List<Vector2Int> _stale = new List<Vector2Int>();
        private readonly List<long> _keys = new List<long>();
        private readonly List<RavenPerch> _candidates = new List<RavenPerch>(256);
        private readonly List<Vector3> _candidatePositions = new List<Vector3>(256);
        private readonly List<bool> _candidateFree = new List<bool>(256);
        private readonly Dictionary<int, float> _deadSince = new Dictionary<int, float>();
        private readonly HashSet<int> _deadSeen = new HashSet<int>();
        private readonly List<int> _deadGone = new List<int>();
        private readonly Vector3[] _seats = new Vector3[RavenFlock.MaxBirds];
        private readonly float[] _yaws = new float[RavenFlock.MaxBirds];
        private readonly Vector3[] _bodies = new Vector3[MaxBodies];
        private readonly float[] _triggers = new float[MaxBodies];
        private readonly Vector3[] _noisePositions = new Vector3[MaxNoises];
        private readonly float[] _noiseRadii = new float[MaxNoises];

        private PlayerCharacter _player;
        private RavenLook _look;
        private RavenDrawer _drawer;
        private RavenVoice _voice;
        private RavenTreeSeats _trees;
        private bool _dirty = true;
        private float _nextTick;
        private int _bodyCount;
        private int _noiseCount;
        private float _alarmReadyAt;
        private bool _dreadAway;
        private bool _resolvedTreeThisFrame;
        private bool _logged;
        private uint _rng = 0x2545F491u;

        private readonly Stopwatch _watch = new Stopwatch();
        private double _frameMsSum;
        private double _tickMsSum;
        private int _frames;
        private int _ticks;

        /// <summary>The field of the running game, if any.</summary>
        public static RavenField Active => s_active;

        /// <summary>Turns the drawing off (to measure what it costs); the flocks still live.</summary>
        public static bool DrawingEnabled { get; set; } = true;

        /// <summary>Flocks alive (not away) near the player.</summary>
        public int ActiveFlocks { get; private set; }

        public int PerchedBirds { get; private set; }

        public int FlyingBirds { get; private set; }

        public int DrawCalls => _drawer != null ? _drawer.Calls : 0;

        /// <summary>Main-thread milliseconds per frame (moving and drawing the birds), average since start.</summary>
        public float AverageFrameMs => _frames > 0 ? (float)(_frameMsSum / _frames) : 0f;

        /// <summary>Main-thread milliseconds per decision tick (streaming, triggers, landings), average since start.</summary>
        public float AverageTickMs => _ticks > 0 ? (float)(_tickMsSum / _ticks) : 0f;

        public float MaxTickMs { get; private set; }

        public IReadOnlyList<RavenFlock> Flocks => _flocks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (!GameScenes.IsLabyrinthActive || player == null)
            {
                return;
            }

            if (s_active != null)
            {
                s_active._player = player;
                return;
            }

            var field = new GameObject("Ravens").AddComponent<RavenField>();
            field._player = player;
        }

        private void Awake()
        {
            _look = RavenLook.Load();
            if (_look == null || !_look.IsComplete)
            {
                Debug.LogWarning("[Wildlife] RavenLook is missing; run Tools/Labyrinth/Wildlife/Build Raven Assets. No ravens this run.");
                enabled = false;
                return;
            }

            _drawer = new RavenDrawer(_look);
            _voice = new RavenVoice(transform);
            _trees = new RavenTreeSeats();
        }

        private void OnEnable()
        {
            s_active = this;
            WorldEvents.AreaChanged += MarkDirty;
            WorldEvents.OriginShifted += Shift;
            Noise.Emitted += OnNoise;
            Ravens.AllTakeOffRequested += AllTakeOff;
            WorldEvents.ShiftComing += OnShiftComing;
            WorldEvents.Shifted += OnShifted;
            Dread.EpisodeBegan += OnDreadBegan;
            Dread.EpisodeEnded += OnDreadEnded;
            _dreadAway = Dread.EpisodeActive;
            MarkDirty();
        }

        private void OnDisable()
        {
            if (s_active == this)
            {
                s_active = null;
            }

            WorldEvents.AreaChanged -= MarkDirty;
            WorldEvents.OriginShifted -= Shift;
            Noise.Emitted -= OnNoise;
            Ravens.AllTakeOffRequested -= AllTakeOff;
            WorldEvents.ShiftComing -= OnShiftComing;
            WorldEvents.Shifted -= OnShifted;
            Dread.EpisodeBegan -= OnDreadBegan;
            Dread.EpisodeEnded -= OnDreadEnded;
            Ravens.PublishCounts(0, 0);
        }

        private void OnDestroy()
        {
            _trees?.Dispose();
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private float Random01()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / 16777216f;
        }

        private float Range(float a, float b)
        {
            return a + (b - a) * Random01();
        }

        // ---- Every frame ----

        private void LateUpdate()
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || world.Streamer == null || WorldEvents.Current == null)
            {
                return;
            }

            _resolvedTreeThisFrame = false;
            float now = Time.time;
            if (_dirty)
            {
                SyncPlans(world);
            }

            if (now >= _nextTick)
            {
                _nextTick = now + TickSeconds;
                _watch.Restart();
                Tick(now);
                _watch.Stop();
                double tickMs = _watch.Elapsed.TotalMilliseconds;
                _tickMsSum += tickMs;
                _ticks++;
                MaxTickMs = Mathf.Max(MaxTickMs, (float)tickMs);
            }

            _watch.Restart();
            bool night = RavenRules.IsNight(Atmosphere.Darkness);
            float dt = Time.deltaTime;
            for (int i = 0; i < _flocks.Count; i++)
            {
                RavenFlock flock = _flocks[i];
                if (flock.Simulate(dt, now, night))
                {
                    Landed(flock, now);
                }
            }

            Draw();
            _watch.Stop();
            _frameMsSum += _watch.Elapsed.TotalMilliseconds;
            _frames++;
        }

        private void Draw()
        {
            int perched = 0;
            int flying = 0;
            Camera camera = _player != null && _player.Camera != null ? _player.Camera : Camera.main;
            if (camera == null)
            {
                return;
            }

            Vector3 eye = camera.transform.position;
            float far = _look.FarDistance * _look.FarDistance;
            float limit = DrawDistance * DrawDistance;
            _drawer.Begin();
            for (int f = 0; f < _flocks.Count; f++)
            {
                RavenFlock flock = _flocks[f];
                if (!flock.IsActive)
                {
                    continue;
                }

                for (int i = 0; i < flock.Count; i++)
                {
                    ref RavenBird b = ref flock.Birds[i];
                    float distance = (b.Position - eye).sqrMagnitude;
                    if (b.Seated)
                    {
                        perched++;
                    }
                    else
                    {
                        flying++;
                    }

                    if (distance > limit || !DrawingEnabled)
                    {
                        continue;
                    }

                    float scale = 0.92f + 0.16f * RavenRules.Unit(b.Seed ^ 0xABCDu);
                    if (b.Seated)
                    {
                        Matrix4x4 m = Matrix4x4.TRS(b.Position, Quaternion.Euler(0f, b.SeatYaw, 0f), new Vector3(scale, scale, scale));
                        _drawer.Add(false, distance > far, m, new Vector4(0f, 0f, 0f, b.HeadYaw), new Vector4(b.HeadPitch, b.Tail, b.Brightness, b.Shrug));
                    }
                    else
                    {
                        Matrix4x4 m = Matrix4x4.TRS(b.Position, Quaternion.Euler(b.Pitch, b.Yaw, b.Roll), new Vector3(scale, scale, scale));
                        float nod = Mathf.Sin(b.FlapPhase + 0.6f) * 0.12f * b.FlapAmplitude;
                        _drawer.Add(true, distance > far, m, new Vector4(b.WingRest, b.FlapAmplitude, b.FlapPhase, nod),
                            new Vector4(0f, -b.Roll * Mathf.Deg2Rad * 0.5f, b.Brightness, b.Fold));
                    }
                }
            }

            if (DrawingEnabled)
            {
                _drawer.Draw();
            }

            PerchedBirds = perched;
            FlyingBirds = flying;
            Ravens.PublishCounts(perched, flying);
        }

        // ---- Streaming ----

        private void SyncPlans(MazeWorld world)
        {
            _dirty = false;
            _regions.Clear();
            int planned = 0;
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                _regions[bundle.Coordinates] = bundle.Region;
                if (_plans.ContainsKey(bundle.Coordinates) || bundle.FragmentCount == 0)
                {
                    continue;
                }

                // Planning reads the whole region: one a frame.
                if (planned >= MaxPlansPerFrame)
                {
                    _dirty = true;
                    continue;
                }

                planned++;
                RavenPlan plan = RavenPerches.Plan(bundle);
                _plans.Add(bundle.Coordinates, plan);
                for (int i = 0; i < plan.Perches.Count; i++)
                {
                    _perches[plan.Perches[i].Id] = plan.Perches[i];
                }
            }

            _stale.Clear();
            foreach (KeyValuePair<Vector2Int, RavenPlan> pair in _plans)
            {
                if (!_regions.TryGetValue(pair.Key, out RegionData region) || region == null)
                {
                    _stale.Add(pair.Key);
                }
            }

            for (int s = 0; s < _stale.Count; s++)
            {
                DropPlan(_stale[s]);
            }

            // Flocks sitting on (or flying to) a perch of a region that is gone go with it.
            for (int i = _flocks.Count - 1; i >= 0; i--)
            {
                RavenFlock flock = _flocks[i];
                if (flock.Perch != null && !_regions.ContainsKey(flock.Perch.Region)
                    && (flock.State == RavenFlockState.Perched || flock.State == RavenFlockState.Landing))
                {
                    Release(i);
                }
            }
        }

        private void DropPlan(Vector2Int region)
        {
            if (!_plans.TryGetValue(region, out RavenPlan plan))
            {
                return;
            }

            _plans.Remove(region);
            for (int i = 0; i < plan.Perches.Count; i++)
            {
                long id = plan.Perches[i].Id;
                _perches.Remove(id);
                _relocated.Remove(id);
                _occupied.Remove(id);
            }
        }

        private bool IsLoaded(RavenPerch perch)
        {
            MazeWorld world = MazeWorld.Instance;
            Vector3 p = perch.Position;
            var fragment = new Vector2Int(MazeMetrics.WorldToNode(p.x) / MazeMetrics.FragmentNodes, MazeMetrics.WorldToNode(p.z) / MazeMetrics.FragmentNodes);
            return world != null && world.Streamer != null && world.Streamer.IsLoaded(new FragmentKey(perch.Region, fragment));
        }

        private Vector3 SceneOf(RavenPerch perch)
        {
            return _regions.TryGetValue(perch.Region, out RegionData region) ? region.RegionToWorld(perch.Centre) : Vector3.positiveInfinity;
        }

        // ---- Decisions ----

        private void Tick(float now)
        {
            bool playerAlive = _player != null && _player.Health != null && !_player.Health.IsDead;
            Vector3 playerPosition = _player != null ? _player.transform.position : Vector3.zero;
            bool night = RavenRules.IsNight(Atmosphere.Darkness);
            GatherBodies(playerAlive, playerPosition, night);
            Spawn(playerPosition, now);
            ReleaseFar(playerPosition);
            Decide(playerPosition, playerAlive, night, now);
            Gather(playerPosition, now);
            _noiseCount = 0;

            int active = 0;
            for (int i = 0; i < _flocks.Count; i++)
            {
                active += _flocks[i].IsActive ? 1 : 0;
            }

            ActiveFlocks = active;
            if (!_logged && active > 0)
            {
                _logged = true;
                Debug.Log($"[Wildlife] {active} raven flocks near the player, {_plans.Count} regions planned.");
            }
        }

        private void GatherBodies(bool playerAlive, Vector3 playerPosition, bool night)
        {
            _bodyCount = 0;
            if (playerAlive)
            {
                FirstPersonMotor motor = _player.Motor;
                _bodies[0] = playerPosition;
                _triggers[0] = RavenRules.BodyTrigger(motor.PlanarSpeed, motor.IsCrouching, motor.IsSprinting, night);
                _bodyCount = 1;
            }

            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            float range = ActiveRadius * ActiveRadius;
            for (int i = 0; i < enemies.Count && _bodyCount < MaxBodies; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                Vector3 feet = enemy.transform.position;
                if ((feet - playerPosition).sqrMagnitude > range)
                {
                    continue;
                }

                float speed = enemy.Agent != null && enemy.Agent.enabled ? enemy.Agent.velocity.magnitude : 0f;
                _bodies[_bodyCount] = feet;
                _triggers[_bodyCount] = RavenRules.BodyTrigger(speed, false, speed > 3.5f, night);
                _bodyCount++;
            }
        }

        private void Spawn(Vector3 playerPosition, float now)
        {
            int made = 0;
            float range = ActiveRadius * ActiveRadius;
            foreach (KeyValuePair<Vector2Int, RavenPlan> pair in _plans)
            {
                RavenPlan plan = pair.Value;
                if (!_regions.TryGetValue(pair.Key, out RegionData region))
                {
                    continue;
                }

                for (int i = 0; i < plan.FlockCount && made < MaxSpawnsPerTick; i++)
                {
                    RavenPerch home = plan.Perches[i];
                    if (_byHome.ContainsKey(home.Id))
                    {
                        continue;
                    }

                    RavenPerch perch = home;
                    if (_relocated.TryGetValue(home.Id, out long movedTo) && _perches.TryGetValue(movedTo, out RavenPerch moved)
                        && !_occupied.Contains(movedTo))
                    {
                        perch = moved;
                    }

                    Vector3 scene = SceneOf(perch);
                    if ((scene - playerPosition).sqrMagnitude > range || _occupied.Contains(perch.Id) || !IsLoaded(perch))
                    {
                        continue;
                    }

                    if (perch.Kind == RavenPerchKind.Tree && perch.TreeSeats == null && !ResolveTree(perch))
                    {
                        continue;
                    }

                    RavenFlock flock = Take();
                    flock.Reset(home.Id, home, home.Seed, home.FlockSize);
                    _byHome.Add(home.Id, flock);
                    _flocks.Add(flock);
                    made++;
                    if (_dreadAway)
                    {
                        flock.AwayReason = RavenAway.Dread;
                        flock.State = RavenFlockState.Away;
                        continue;
                    }

                    if (RavenRules.AwayInRain(flock.Seed, Atmosphere.Rain))
                    {
                        flock.AwayReason = RavenAway.Rain;
                        flock.State = RavenFlockState.Away;
                        continue;
                    }

                    int seats = Seats(perch, _regions[perch.Region], flock);
                    if (seats < 2)
                    {
                        flock.State = RavenFlockState.Away;
                        flock.AwayReason = RavenAway.Gone;
                        continue;
                    }

                    flock.SitAt(perch, _regions[perch.Region], _seats, _yaws, seats, now);
                    flock.NextCall = now + Range(5f, 40f);
                    _occupied.Add(perch.Id);
                }
            }
        }

        private void ReleaseFar(Vector3 playerPosition)
        {
            float range = ReleaseRadius * ReleaseRadius;
            for (int i = _flocks.Count - 1; i >= 0; i--)
            {
                RavenFlock flock = _flocks[i];
                bool far;
                switch (flock.State)
                {
                    case RavenFlockState.Perched:
                        far = (flock.SeatCentre - playerPosition).sqrMagnitude > range;
                        break;
                    case RavenFlockState.Away:
                        far = flock.Gathering || flock.AwayReason == RavenAway.Gone
                            || flock.Home == null || (SceneOf(flock.Home) - playerPosition).sqrMagnitude > range;
                        break;
                    default:
                        far = false;
                        break;
                }

                if (far)
                {
                    Release(i);
                }
            }
        }

        private void Decide(Vector3 playerPosition, bool playerAlive, bool night, float now)
        {
            float rain = Atmosphere.Rain;
            bool leftForRain = false;
            for (int f = 0; f < _flocks.Count; f++)
            {
                RavenFlock flock = _flocks[f];
                switch (flock.State)
                {
                    case RavenFlockState.Perched:
                    {
                        if (flock.PendingStartle >= 0f && now >= flock.PendingStartle)
                        {
                            flock.PendingStartle = -1f;
                            Startle(flock, flock.PendingCause, playerPosition, playerAlive, now, false);
                            break;
                        }

                        if (Scared(flock, night, out Vector3 cause))
                        {
                            Startle(flock, cause, playerPosition, playerAlive, now, true);
                            break;
                        }

                        if (!leftForRain && RavenRules.AwayInRain(flock.Seed, rain))
                        {
                            leftForRain = true;
                            flock.AwayReason = RavenAway.Rain;
                            LeaveNow(flock, playerPosition, now, true);
                            break;
                        }

                        Call(flock, now, night, false);
                        break;
                    }

                    case RavenFlockState.Circling:
                    {
                        float circle = night ? Mathf.Min(10f, flock.CircleSeconds) : flock.CircleSeconds;
                        if (flock.Timer >= circle)
                        {
                            Settle(flock, now);
                        }

                        Call(flock, now, night, true);
                        break;
                    }

                    case RavenFlockState.Landing:
                        // Landing on a perch that was taken meanwhile: look for another.
                        if (flock.Timer > 30f)
                        {
                            Settle(flock, now);
                        }

                        break;

                    case RavenFlockState.Leaving:
                        if (flock.Timer > 16f || (flock.Birds[0].Position - playerPosition).sqrMagnitude > ReleaseRadius * ReleaseRadius)
                        {
                            flock.State = RavenFlockState.Away;
                        }

                        break;

                    case RavenFlockState.Away:
                        if (flock.AwayReason == RavenAway.Rain && !RavenRules.AwayInRain(flock.Seed, rain) && !_dreadAway)
                        {
                            Return(flock, playerPosition, now);
                        }
                        else if (flock.AwayReason == RavenAway.Dread && !_dreadAway && now >= flock.ReturnAt)
                        {
                            Return(flock, playerPosition, now);
                        }

                        break;
                }
            }
        }

        private bool Scared(RavenFlock flock, bool night, out Vector3 cause)
        {
            Vector3 seats = flock.SeatCentre;
            for (int i = 0; i < _bodyCount; i++)
            {
                if (RavenRules.Scares(_bodies[i], seats, _triggers[i]))
                {
                    cause = _bodies[i];
                    return true;
                }
            }

            for (int i = 0; i < _noiseCount; i++)
            {
                if (RavenRules.Hears(_noisePositions[i], _noiseRadii[i], seats, night))
                {
                    cause = _noisePositions[i];
                    return true;
                }
            }

            cause = default;
            return false;
        }

        private void Startle(RavenFlock flock, Vector3 cause, Vector3 playerPosition, bool playerAlive, float now, bool chain, bool loud = true)
        {
            if (flock.State != RavenFlockState.Perched)
            {
                return;
            }

            if (flock.Perch != null)
            {
                _occupied.Remove(flock.Perch.Id);
            }

            Vector3 seats = flock.SeatCentre;
            flock.Startle(cause, seats, now, false);
            flock.NextCall = now + Range(0.15f, 0.9f);
            if (loud)
            {
                Burst(flock);
            }

            bool abovePlayer = playerAlive && RavenRules.RisesAbovePlayer(seats, playerPosition);
            Ravens.RaiseFlockTookOff(seats, abovePlayer);
            if (abovePlayer && !RunMode.IsWalk && now >= _alarmReadyAt)
            {
                // The clatter over the player's head carries: enemies come to see.
                _alarmReadyAt = now + 3f;
                Noise.Emit(new Vector3(seats.x, playerPosition.y + 1f, seats.z), RavenRules.AlarmRadius, gameObject);
            }

            if (!chain)
            {
                return;
            }

            for (int i = 0; i < _flocks.Count; i++)
            {
                RavenFlock other = _flocks[i];
                if (other != flock && other.State == RavenFlockState.Perched && other.PendingStartle < 0f
                    && (other.SeatCentre - seats).sqrMagnitude <= ChainRadius * ChainRadius)
                {
                    other.PendingStartle = now + Range(0.3f, 1.1f);
                    other.PendingCause = cause;
                }
            }
        }

        private void Burst(RavenFlock flock)
        {
            AudioClip[] wings = _look.WingBursts;
            if (wings == null || wings.Length == 0)
            {
                return;
            }

            AudioClip clip = wings[(int)(Random01() * wings.Length) % wings.Length];
            float volume = _look.Volume * Mathf.Lerp(0.55f, 1f, flock.Count / (float)RavenFlock.MaxBirds);
            _voice.Play(clip, flock.SeatCentre + Vector3.up * 0.5f, volume, Range(0.92f, 1.1f));
        }

        private void Call(RavenFlock flock, float now, bool night, bool flying)
        {
            if (now < flock.NextCall)
            {
                return;
            }

            flock.NextCall = now + (flying ? Range(1.4f, 4.5f) : Range(14f, 50f));
            AudioClip[] calls = _look.Calls;
            if (flock.Silent || night || Dread.Value > 0.15f || calls == null || calls.Length == 0 || flock.Count == 0)
            {
                return;
            }

            int caller = (int)(Random01() * flock.Count) % flock.Count;
            ref RavenBird bird = ref flock.Birds[caller];
            bird.TailKick = 1f;
            bird.HeadPitchTarget = -0.35f;
            AudioClip clip = calls[(int)(Random01() * calls.Length) % calls.Length];
            float volume = _look.Volume * (flying ? 0.85f : 0.6f) * Dread.WildlifeVolume(Dread.Value);
            _voice.Play(clip, bird.Position, volume, Range(0.9f, 1.08f));
        }

        // ---- Settling ----

        private void Settle(RavenFlock flock, float now)
        {
            if (flock.Perch != null)
            {
                _occupied.Remove(flock.Perch.Id);
            }

            RavenPerch perch = ChooseLanding(flock, flock.Anchor, flock.Cause);
            if (perch == null)
            {
                // Nowhere to go yet: another round, then try again.
                flock.State = RavenFlockState.Circling;
                flock.Timer = Mathf.Max(0f, flock.CircleSeconds - 8f);
                return;
            }

            int seats = Seats(perch, _regions[perch.Region], flock);
            flock.LandAt(perch, _regions[perch.Region], _seats, _yaws, seats);
            _occupied.Add(perch.Id);
            if (flock.Home != null)
            {
                _relocated[flock.Home.Id] = perch.Id;
            }
        }

        private RavenPerch ChooseLanding(RavenFlock flock, Vector3 from, Vector3 cause)
        {
            _candidates.Clear();
            _candidatePositions.Clear();
            _candidateFree.Clear();
            float range = (RavenRules.MaxRelocation + 10f) * (RavenRules.MaxRelocation + 10f);
            foreach (RavenPerch perch in _perches.Values)
            {
                Vector3 scene = SceneOf(perch);
                Vector3 d = scene - from;
                if (d.x * d.x + d.z * d.z > range)
                {
                    continue;
                }

                bool free = !_occupied.Contains(perch.Id) && IsLoaded(perch)
                    && (perch.Kind != RavenPerchKind.Tree || (perch.TreeSeats != null && perch.TreeSeats.Length >= 3));
                _candidates.Add(perch);
                _candidatePositions.Add(scene);
                _candidateFree.Add(free);
            }

            int chosen = RavenRules.ChooseLanding(from, cause, _candidatePositions, _candidateFree, flock.Seed ^ _rng);
            if (chosen >= 0)
            {
                return _candidates[chosen];
            }

            // An unresolved tree within reach can be looked at now, for a later try.
            for (int i = 0; i < _candidates.Count; i++)
            {
                if (_candidates[i].Kind == RavenPerchKind.Tree && _candidates[i].TreeSeats == null && ResolveTree(_candidates[i]))
                {
                    break;
                }
            }

            return null;
        }

        private void Landed(RavenFlock flock, float now)
        {
            flock.State = RavenFlockState.Perched;
            flock.Timer = 0f;
            flock.Silent = false;
            flock.NextCall = now + Range(6f, 30f);
            for (int i = 0; i < flock.Count; i++)
            {
                flock.Birds[i].NextLook = now + Range(0.3f, 2f);
                flock.Birds[i].NextHop = now + Range(6f, 25f);
            }
        }

        private void LeaveNow(RavenFlock flock, Vector3 playerPosition, float now, bool silent)
        {
            if (flock.Perch != null)
            {
                _occupied.Remove(flock.Perch.Id);
            }

            Vector3 from = flock.State == RavenFlockState.Perched ? flock.SeatCentre : flock.Birds[0].Position;
            Vector3 away = from - playerPosition;
            away.y = 0f;
            away = away.sqrMagnitude > 1f ? away.normalized : new Vector3(Range(-1f, 1f), 0f, Range(-1f, 1f)).normalized;
            Vector3 exit = from + away * 220f + Vector3.up * 30f;
            bool wasPerched = flock.State == RavenFlockState.Perched;
            flock.Leave(exit, now, silent);
            if (wasPerched && !silent)
            {
                Burst(flock);
            }
        }

        private void Return(RavenFlock flock, Vector3 playerPosition, float now)
        {
            RavenPerch perch = flock.Home;
            if (perch == null || _occupied.Contains(perch.Id) || !IsLoaded(perch))
            {
                perch = flock.Home != null ? ChooseLanding(flock, SceneOf(flock.Home), playerPosition) : null;
            }

            if (perch == null)
            {
                flock.ReturnAt = now + 10f;
                return;
            }

            int seats = Seats(perch, _regions[perch.Region], flock);
            if (seats < 2)
            {
                flock.ReturnAt = now + 10f;
                return;
            }

            Vector3 target = SceneOf(perch);
            Vector3 from = target - playerPosition;
            from.y = 0f;
            from = from.sqrMagnitude > 1f ? from.normalized : Vector3.forward;
            flock.AwayReason = RavenAway.None;
            flock.Count = Mathf.Max(flock.Count, Mathf.Min(seats, flock.Home != null ? flock.Home.FlockSize : seats));
            flock.AppearAt(target + from * 110f + Vector3.up * 32f);
            flock.LandAt(perch, _regions[perch.Region], _seats, _yaws, seats);
            _occupied.Add(perch.Id);
        }

        // ---- Seats ----

        private bool ResolveTree(RavenPerch perch)
        {
            if (_resolvedTreeThisFrame)
            {
                return false;
            }

            _resolvedTreeThisFrame = true;
            _trees.Resolve(perch);
            return true;
        }

        /// <summary>Fills <see cref="_seats"/> and <see cref="_yaws"/> (scene space, degrees) for the flock on the perch; returns how many.</summary>
        private int Seats(RavenPerch perch, RegionData region, RavenFlock flock)
        {
            int count = Mathf.Min(flock.Count, RavenFlock.MaxBirds);
            float look = Mathf.Atan2(perch.LookOut.x, perch.LookOut.z) * Mathf.Rad2Deg;
            if (perch.Kind == RavenPerchKind.Tree)
            {
                Vector3[] tree = perch.TreeSeats;
                if (tree == null || tree.Length == 0)
                {
                    return 0;
                }

                count = Mathf.Min(count, tree.Length);
                int start = (int)(flock.Random01() * tree.Length);
                for (int i = 0; i < count; i++)
                {
                    _seats[i] = region.RegionToWorld(tree[(start + i) % tree.Length]);
                    _yaws[i] = flock.Range(0f, 360f);
                }

                return count;
            }

            float half = perch.HalfLength;
            float spacing = 2f * half / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                float along = -half + spacing * (i + 0.5f) + flock.Range(-0.3f, 0.3f) * spacing;
                float across = flock.Range(-0.1f, 0.1f);
                Vector3 local = perch.Position + perch.Along * along + perch.LookOut * across;
                _seats[i] = region.RegionToWorld(local);
                // Most look out over the corridor; some along the wall, a few back.
                float r = flock.Random01();
                _yaws[i] = r < 0.6f ? look + flock.Range(-50f, 50f) : r < 0.9f ? look + (flock.Random01() < 0.5f ? 90f : -90f) + flock.Range(-25f, 25f) : look + 180f + flock.Range(-40f, 40f);
            }

            return count;
        }

        // ---- The dead ----

        private void Gather(Vector3 playerPosition, float now)
        {
            WatchTheDead(now);
            IReadOnlyDictionary<long, Vector3> gatherings = Ravens.Gatherings;

            // Flocks whose body is gone fly off.
            _keys.Clear();
            foreach (KeyValuePair<long, RavenFlock> pair in _byGathering)
            {
                if (!gatherings.ContainsKey(pair.Key))
                {
                    _keys.Add(pair.Key);
                }
            }

            for (int i = 0; i < _keys.Count; i++)
            {
                RavenFlock flock = _byGathering[_keys[i]];
                _byGathering.Remove(_keys[i]);
                flock.AwayReason = RavenAway.Gone;
                if (flock.State == RavenFlockState.Gathering)
                {
                    LeaveNow(flock, playerPosition, now, true);
                }
            }

            float range = GatherRadius * GatherRadius;
            foreach (KeyValuePair<long, Vector3> pair in gatherings)
            {
                if (_byGathering.TryGetValue(pair.Key, out RavenFlock existing))
                {
                    if (existing.State == RavenFlockState.Gathering)
                    {
                        existing.Anchor = pair.Value;
                    }

                    continue;
                }

                if (_byGathering.Count >= MaxGatherFlocks || _dreadAway || (pair.Value - playerPosition).sqrMagnitude > range)
                {
                    continue;
                }

                RavenFlock flock = Take();
                uint seed = (uint)(pair.Key ^ (pair.Key >> 32));
                flock.Reset(pair.Key, null, seed, 4 + (int)(seed % 4u));
                flock.Gathering = true;
                flock.GatherKey = pair.Key;
                Vector3 from = pair.Value - playerPosition;
                from.y = 0f;
                from = from.sqrMagnitude > 1f ? from.normalized : Vector3.forward;
                flock.AppearAt(pair.Value + from * 140f + Vector3.up * 40f);
                flock.GatherOver(pair.Value);
                _byGathering.Add(pair.Key, flock);
                _flocks.Add(flock);
            }
        }

        private void WatchTheDead(float now)
        {
            _deadSeen.Clear();
            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy == null || !enemy.IsDead)
                {
                    continue;
                }

                int id = enemy.GetInstanceID();
                _deadSeen.Add(id);
                if (!_deadSince.TryGetValue(id, out float since))
                {
                    _deadSince.Add(id, now);
                }
                else if (now - since >= CorpseDelay)
                {
                    Ravens.GatherOver(DeadKey(id), enemy.transform.position);
                }
            }

            _deadGone.Clear();
            foreach (int id in _deadSince.Keys)
            {
                if (!_deadSeen.Contains(id))
                {
                    _deadGone.Add(id);
                }
            }

            for (int i = 0; i < _deadGone.Count; i++)
            {
                _deadSince.Remove(_deadGone[i]);
                Ravens.Disperse(DeadKey(_deadGone[i]));
            }
        }

        private static long DeadKey(int instanceId)
        {
            return DeadKeyTag | (uint)instanceId;
        }

        // ---- Omens ----

        /// <summary>Every flock near the player rises at once and settles elsewhere (<see cref="Ravens.AllTakeOff"/>).</summary>
        public void AllTakeOff()
        {
            Vector3 playerPosition = _player != null ? _player.transform.position : Vector3.zero;
            float now = Time.time;
            SortByDistance(playerPosition);
            int loud = 0;
            for (int i = 0; i < _flocks.Count; i++)
            {
                RavenFlock flock = _flocks[i];
                if (flock.State != RavenFlockState.Perched)
                {
                    continue;
                }

                Startle(flock, flock.SeatCentre, playerPosition, false, now, false, loud < LoudFlocks);
                loud++;
            }
        }

        /// <summary>The Przesunięcie is coming: the ravens know first.</summary>
        private void OnShiftComing(float seconds)
        {
            AllTakeOff();
        }

        /// <summary>
        /// Shifted regions have new walls: their perches are planned again, and a flock that still
        /// sits or lands on one of them rises (the flock's own home stays its id; it settles elsewhere).
        /// </summary>
        private void OnShifted(IReadOnlyList<Vector2Int> regions)
        {
            if (regions == null)
            {
                return;
            }

            Vector3 playerPosition = _player != null ? _player.transform.position : Vector3.zero;
            float now = Time.time;
            for (int r = 0; r < regions.Count; r++)
            {
                Vector2Int region = regions[r];
                for (int i = _flocks.Count - 1; i >= 0; i--)
                {
                    RavenFlock flock = _flocks[i];
                    if (flock.Perch == null || flock.Perch.Region != region)
                    {
                        continue;
                    }

                    if (flock.State == RavenFlockState.Perched)
                    {
                        Startle(flock, flock.SeatCentre, playerPosition, false, now, false, false);
                    }
                    else if (flock.State == RavenFlockState.Landing)
                    {
                        flock.State = RavenFlockState.Circling;
                        flock.Timer = 0f;
                    }
                }

                DropPlan(region);
            }

            MarkDirty();
        }

        private void OnDreadBegan()
        {
            _dreadAway = true;
            Vector3 playerPosition = _player != null ? _player.transform.position : Vector3.zero;
            float now = Time.time;
            SortByDistance(playerPosition);
            int loud = 0;
            for (int i = 0; i < _flocks.Count; i++)
            {
                RavenFlock flock = _flocks[i];
                if (flock.State == RavenFlockState.Away || flock.State == RavenFlockState.Leaving)
                {
                    continue;
                }

                flock.AwayReason = flock.Gathering ? RavenAway.Gone : RavenAway.Dread;
                LeaveNow(flock, playerPosition, now, loud >= LoudFlocks);
                loud++;
            }
        }

        private void OnDreadEnded()
        {
            _dreadAway = false;
            float now = Time.time;
            for (int i = 0; i < _flocks.Count; i++)
            {
                if (_flocks[i].AwayReason == RavenAway.Dread)
                {
                    _flocks[i].ReturnAt = now + Range(15f, 70f);
                }
            }
        }

        private Vector3 _sortFrom;

        private void SortByDistance(Vector3 from)
        {
            _sortFrom = from;
            _flocks.Sort(CompareDistance);
        }

        private int CompareDistance(RavenFlock a, RavenFlock b)
        {
            return (a.SeatCentre - _sortFrom).sqrMagnitude.CompareTo((b.SeatCentre - _sortFrom).sqrMagnitude);
        }

        // ---- Events ----

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Source == gameObject || _noiseCount >= MaxNoises)
            {
                return;
            }

            _noisePositions[_noiseCount] = noise.Position;
            _noiseRadii[_noiseCount] = noise.Radius;
            _noiseCount++;
        }

        private void Shift(Vector3 offset)
        {
            for (int i = 0; i < _flocks.Count; i++)
            {
                _flocks[i].Shift(offset);
            }

            for (int i = 0; i < _noiseCount; i++)
            {
                _noisePositions[i] += offset;
            }

            _voice?.Shift(offset);
            MarkDirty();
        }

        // ---- Pool ----

        private RavenFlock Take()
        {
            return _pool.Count > 0 ? _pool.Pop() : new RavenFlock();
        }

        private void Release(int index)
        {
            RavenFlock flock = _flocks[index];
            _flocks.RemoveAt(index);
            if (flock.Perch != null && (flock.State == RavenFlockState.Perched || flock.State == RavenFlockState.Landing))
            {
                _occupied.Remove(flock.Perch.Id);
            }

            if (flock.Gathering)
            {
                if (_byGathering.TryGetValue(flock.GatherKey, out RavenFlock gathered) && gathered == flock)
                {
                    _byGathering.Remove(flock.GatherKey);
                }
            }
            else if (flock.Home != null && _byHome.TryGetValue(flock.Home.Id, out RavenFlock owned) && owned == flock)
            {
                _byHome.Remove(flock.Home.Id);
            }

            flock.State = RavenFlockState.Away;
            _pool.Push(flock);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_active = null;
            DrawingEnabled = true;
        }
    }
}
