using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Hideouts;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// Ono ("It", DESIGN.md 5): the one thing in the labyrinth that cannot be killed. The
    /// director decides when an episode begins (<see cref="OnoSchedule"/>), announces it
    /// (silence, fog, fires burning low, through <see cref="Dread"/>), places the figure out
    /// of sight along the corridors and moves it toward the player only while nobody watches
    /// it (<see cref="OnoSight"/>). Reaching the player kills them. Water, tall grass and a
    /// barred hideout make it lose the trail; dawn sends it away.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OnoDirector : MonoBehaviour
    {
        public const string ObjectName = "Ono Director";

        // Walls, ground and props, and the default layer, where the door leaves are.
        private const int OcclusionMask = GameLayers.SightBlockingMask | 1;
        private const float ScreenMargin = 0.02f;
        private const float RepathSeconds = 0.35f;
        private const float AtDoorDistance = 0.7f;
        private const float NavMeshReach = 2.5f;
        private const float SpawnRetrySeconds = 0.5f;
        private const float SpawnGiveUpSeconds = 40f;
        private const float WithdrawUnseenSeconds = 0.5f;
        private const float KillHeight = 1.8f;
        private const float BeamSearchSeconds = 1f;
        private const string BeamName = "Flashlight";

        private readonly OnoTuning _tuning = new OnoTuning();
        private readonly OnoTrail _trail = new OnoTrail();
        private readonly OnoPlacement _placement = new OnoPlacement();
        private readonly OnoGround _ground = new OnoGround();
        private readonly Vector3[] _corners = new Vector3[48];

        private NavMeshPath _path;
        private OnoSchedule _schedule;
        private OnoFigure _figure;
        private PlayerCharacter _player;
        private Light _beam;
        private float _beamSearch;

        private float _dread;
        private float _episodeSeconds;
        private float _announceSeconds;
        private float _announceLength;
        private float _unwatched;
        private float _repath;
        private float _noPath;
        private float _spawnRetry;
        private float _withdrawUnseen;
        private bool _first;
        private bool _night;
        private int _cornerCount;
        private int _corner;
        private Vector3 _pathTarget;

        public static OnoDirector Instance { get; private set; }

        public OnoTuning Tuning => _tuning;

        public OnoSchedule Schedule => _schedule;

        public OnoPhase Phase { get; private set; }

        public OnoFigure Figure => _figure;

        /// <summary>True while the figure stands in the world.</summary>
        public bool FigureShown => _figure != null && _figure.gameObject.activeSelf;

        /// <summary>True when the player watched the figure in the last frame (so it stood still).</summary>
        public bool Watched { get; private set; }

        /// <summary>Horizontal distance from the figure to the player, metres; infinite while it is not shown.</summary>
        public float Distance { get; private set; } = float.PositiveInfinity;

        /// <summary>How far the player could make it out in the last frame, metres.</summary>
        public float SightRange { get; private set; }

        /// <summary>Length of the current way to its goal, metres.</summary>
        public float PathLength { get; private set; }

        public OnoCover Cover => _trail.Cover;

        public float HiddenSeconds => _trail.Hidden;

        /// <summary>True while it stands at the door of the player's barred hideout.</summary>
        public bool AtDoor { get; private set; }

        public bool FirstEpisode => _first;

        public float EpisodeSeconds => _episodeSeconds;

        public float AnnounceLength => _announceLength;

        /// <summary>Why the last episode ended.</summary>
        public string LastEnd { get; private set; } = string.Empty;

        /// <summary>Metres walked while unobserved in this scene.</summary>
        public float MetresUnwatched { get; private set; }

        public int Kills { get; private set; }

        public int Relocations { get; private set; }

        /// <summary>Bytes allocated by the director's frames since <see cref="ResetMeasure"/>.</summary>
        public long AllocatedBytes { get; private set; }

        /// <summary>Frames measured since <see cref="ResetMeasure"/>.</summary>
        public int MeasuredFrames { get; private set; }

        public static OnoDirector Create(int seed)
        {
            var root = new GameObject(ObjectName);
            var director = root.AddComponent<OnoDirector>();
            director._schedule = new OnoSchedule(director._tuning, seed);
            return director;
        }

        private void Awake()
        {
            Instance = this;
            _path = new NavMeshPath();
            WorldEvents.OriginShifted += OnOriginShifted;
            WorldEvents.Unloaded += OnWorldUnloaded;
            Noise.Emitted += OnNoise;
        }

        private void OnDestroy()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.Unloaded -= OnWorldUnloaded;
            Noise.Emitted -= OnNoise;
            if (Phase != OnoPhase.Dormant)
            {
                Atmosphere.RequestFog(Atmosphere.FogPreset.Normal);
            }

            Dread.EndEpisode();
            Dread.Publish(0f);
            Dread.PublishFigure(null, Vector3.zero);
            if (_figure != null && Application.isPlaying)
            {
                Destroy(_figure.gameObject);
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        // ---- Tools ----

        /// <summary>Begins an episode now, whatever the clock says. A negative announcement keeps the usual length.</summary>
        public void ForceBegin(float announceSeconds = -1f)
        {
            if (Phase != OnoPhase.Dormant)
            {
                return;
            }

            Begin(announceSeconds);
        }

        /// <summary>Ends the episode: it withdraws as soon as it is not watched.</summary>
        public void ForceEnd()
        {
            if (Phase == OnoPhase.Announcing || Phase == OnoPhase.Stalking)
            {
                Withdraw("ended by hand");
            }
        }

        /// <summary>For tools and screenshots: while true the figure does not walk (it still kills at contact).</summary>
        public bool HoldStill { get; set; }

        /// <summary>For tools and screenshots: stands the figure at <paramref name="feet"/>, facing <paramref name="facePoint"/>.</summary>
        public void Pose(Vector3 feet, Vector3 facePoint)
        {
            if (_figure == null)
            {
                _figure = OnoFigure.Create();
            }

            _figure.transform.position = feet;
            FaceToward(facePoint);
            _figure.gameObject.SetActive(true);
            _cornerCount = 0;
        }

        /// <summary>Starts counting allocations and movement anew.</summary>
        public void ResetMeasure()
        {
            AllocatedBytes = 0;
            MeasuredFrames = 0;
            MetresUnwatched = 0f;
        }

        /// <summary>One line of state, for the editor menu and test scripts.</summary>
        public string Describe()
        {
            Vector3 position = FigureShown ? _figure.transform.position : Vector3.zero;
            return $"phase={Phase} first={_first} night={_night} t={_episodeSeconds:0.0}/{_announceLength:0.0} dread={_dread:0.00} " +
                   $"shown={FigureShown} at=({position.x:0.0},{position.y:0.0},{position.z:0.0}) dist={Distance:0.0} sight={SightRange:0.0} " +
                   $"watched={Watched} path={PathLength:0.0} cover={Cover} hidden={HiddenSeconds:0.0} atDoor={AtDoor} " +
                   $"movedUnwatched={MetresUnwatched:0.0} kills={Kills} reloc={Relocations} " +
                   $"episodes={(_schedule != null ? _schedule.Episodes : 0)} nightSeen={(_schedule != null && _schedule.NightSeen)} " +
                   $"last='{LastEnd}' alloc={AllocatedBytes}B/{MeasuredFrames}f darkness={Atmosphere.Darkness:0.00} vis={Atmosphere.VisibilityRange:0.0}";
        }

        // ---- Frame ----

        private void Update()
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            Step(Time.deltaTime);
            AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            MeasuredFrames++;
        }

        private void Step(float deltaTime)
        {
            if (deltaTime <= 0f || _schedule == null)
            {
                return;
            }

            IWorld world = WorldEvents.Current;
            _player = PlayerCharacter.Instance;
            if (world == null || _player == null || _player.Camera == null)
            {
                PublishDread(deltaTime);
                return;
            }

            bool alive = !_player.Health.IsDead;
            switch (Phase)
            {
                case OnoPhase.Dormant:
                    var conditions = new OnoConditions(Time.timeSinceLevelLoad, Atmosphere.Darkness, Atmosphere.VisibilityRange,
                        world.RegionDepth, world.PlayerRegion == Vector2Int.zero);
                    if (alive && _schedule.Tick(deltaTime, conditions))
                    {
                        Begin(-1f);
                    }

                    break;
                case OnoPhase.Announcing:
                    Announce(deltaTime, world);
                    break;
                case OnoPhase.Stalking:
                    if (alive)
                    {
                        Stalk(deltaTime, world);
                    }
                    else
                    {
                        Withdraw("the player is dead");
                    }

                    break;
                case OnoPhase.Withdrawing:
                    UpdateWithdraw(deltaTime);
                    break;
            }

            PublishDread(deltaTime);
        }

        private void Begin(float announceSeconds)
        {
            _first = _schedule.NextIsFirst;
            _schedule.Began();
            _night = _schedule.IsNight(Atmosphere.Darkness);
            _announceLength = announceSeconds >= 0f
                ? announceSeconds
                : _first ? _tuning.FirstAnnounceSeconds : _tuning.AnnounceSeconds + _schedule.NextRandom() * _tuning.AnnounceJitter;
            _announceSeconds = 0f;
            _episodeSeconds = 0f;
            _spawnRetry = 0f;
            _trail.Clear();
            AtDoor = false;
            Phase = OnoPhase.Announcing;
            Atmosphere.RequestFog(Atmosphere.FogPreset.Thick);
            Dread.BeginEpisode();
            Debug.Log($"[Ono] Episode {_schedule.Episodes} begins ({(_night ? "night" : "day")}, {(_first ? "first, gentle" : "ordinary")}), announced for {_announceLength:0.0} s.");
        }

        private void Announce(float deltaTime, IWorld world)
        {
            _announceSeconds += deltaTime;
            _episodeSeconds += deltaTime;
            if (OnoRules.TimeIsUp(_night, Atmosphere.Darkness, _episodeSeconds, _tuning))
            {
                Withdraw(_night ? "dawn" : "time");
                return;
            }

            if (_announceSeconds < _announceLength)
            {
                return;
            }

            _spawnRetry -= deltaTime;
            if (_spawnRetry > 0f)
            {
                return;
            }

            _spawnRetry = SpawnRetrySeconds;
            float min = _first ? _tuning.FirstSpawnMin : _tuning.SpawnMin;
            float max = _first ? _tuning.FirstSpawnMax : _tuning.SpawnMax;
            if (TryAppear(world, min, max))
            {
                Phase = OnoPhase.Stalking;
                _unwatched = 0f;
                Debug.Log("[Ono] Appears " + Distance.ToString("0") + " m away (" + PathLength.ToString("0") + " m of corridor).");
            }
            else if (_announceSeconds > _announceLength + SpawnGiveUpSeconds)
            {
                Withdraw("found no place to appear");
            }
        }

        private void Stalk(float deltaTime, IWorld world)
        {
            _episodeSeconds += deltaTime;
            Vector3 feet = _player.transform.position;
            Vector3 before = _figure.transform.position;
            bool watched = IsWatched(feet);
            Watched = watched;
            _unwatched = watched ? 0f : _unwatched + deltaTime;

            bool barred = InBarredHideout(world, feet, out WorldHideout hideout);
            FirstPersonMotor motor = _player.Motor;
            bool crouched = motor != null && motor.IsCrouching;
            float planarSpeed = motor != null ? motor.PlanarSpeed : 0f;
            RegionData region = MazeWorld.Instance != null ? MazeWorld.Instance.Region : null;
            bool grass = crouched && planarSpeed <= _tuning.StillSpeed && _ground.IsTallGrass(region, feet, _tuning);
            OnoCover cover = OnoRules.Cover(WorldWater.DepthAt(feet), grass, crouched, planarSpeed, barred, Distance, _tuning);

            Vector3 goal = feet;
            if (cover == OnoCover.Hideout)
            {
                goal = hideout.DoorPosition + hideout.DoorOutward * _tuning.DoorStandOff;
            }

            AtDoor = cover == OnoCover.Hideout && Flat(_figure.transform.position - goal).magnitude <= AtDoorDistance;
            if (_trail.Tick(cover, deltaTime, cover != OnoCover.Hideout || AtDoor, _tuning))
            {
                Withdraw(LostReason(cover));
                return;
            }

            if (OnoRules.TimeIsUp(_night, Atmosphere.Darkness, _episodeSeconds, _tuning))
            {
                Withdraw(_night ? "dawn" : "time");
                return;
            }

            if (cover != OnoCover.Hideout && Distance <= _tuning.KillDistance && Mathf.Abs(feet.y - before.y) < KillHeight)
            {
                Kill(feet);
                return;
            }

            bool advancing = cover == OnoCover.None || cover == OnoCover.Hideout;
            if (HoldStill || !advancing || !OnoRules.MayMove(watched, _unwatched, _tuning))
            {
                return;
            }

            if ((_noPath >= _tuning.RelocateAfterNoPath || PathLength > _tuning.RelocateDistance) && TryAppear(world, _tuning.SpawnMin, _tuning.SpawnMax))
            {
                Relocations++;
                return;
            }

            float speed = OnoRules.Speed(Distance, _first, world.RegionDepth, _tuning);
            float moved = Walk(goal, speed * deltaTime, deltaTime);
            if (moved > 0f)
            {
                FaceToward(feet);
                MetresUnwatched += moved;
            }
        }

        private void UpdateWithdraw(float deltaTime)
        {
            if (!FigureShown)
            {
                Finish();
                return;
            }

            Vector3 feet = _player.transform.position;
            Watched = IsWatched(feet);
            _withdrawUnseen = Watched ? 0f : _withdrawUnseen + deltaTime;
            if (_withdrawUnseen >= WithdrawUnseenSeconds)
            {
                Finish();
            }
        }

        private void Withdraw(string reason)
        {
            LastEnd = reason;
            Phase = OnoPhase.Withdrawing;
            AtDoor = false;
            _withdrawUnseen = 0f;
            Atmosphere.RequestFog(Atmosphere.FogPreset.Normal);
            Debug.Log("[Ono] Withdraws: " + reason + ".");
            if (!FigureShown)
            {
                Finish();
            }
        }

        private void Finish()
        {
            if (_figure != null)
            {
                _figure.gameObject.SetActive(false);
            }

            Phase = OnoPhase.Dormant;
            Distance = float.PositiveInfinity;
            Watched = false;
            _schedule.Ended();
            Dread.EndEpisode();
        }

        private void Kill(Vector3 feet)
        {
            Vector3 chest = feet + Vector3.up * 1.3f;
            Vector3 direction = Flat(feet - _figure.transform.position);
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : _figure.transform.forward;
            Health health = _player.Health;
            health.ApplyDamage(new DamageInfo(health.Max * 10f + 100f, DamageKind.Environment, chest, direction, _figure.gameObject));
            Kills++;
            Withdraw("reached the player");
        }

        private static string LostReason(OnoCover cover)
        {
            switch (cover)
            {
                case OnoCover.Water: return "lost the trail in the water";
                case OnoCover.Grass: return "lost the player in the grass";
                case OnoCover.Hideout: return "waited at the barred door";
                default: return "lost the player";
            }
        }

        // ---- Appearing ----

        private bool TryAppear(IWorld world, float minMetres, float maxMetres)
        {
            if (_figure == null)
            {
                _figure = OnoFigure.Create();
            }

            Vector3 feet = _player.transform.position;
            Vector3 goal = feet;
            if (InBarredHideout(world, feet, out WorldHideout hideout))
            {
                goal = hideout.DoorPosition + hideout.DoorOutward * _tuning.DoorStandOff;
            }

            Transform figure = _figure.transform;
            Vector3 keptPosition = figure.position;
            Quaternion keptRotation = figure.rotation;
            RegionData region = MazeWorld.Instance != null ? MazeWorld.Instance.Region : null;
            if (region != null)
            {
                int count = _placement.Collect(region, region.WorldToNode(feet), minMetres, maxMetres);
                IReadOnlyList<Vector2Int> found = _placement.Found;
                int start = count > 0 ? Mathf.Min(count - 1, (int)(_schedule.NextRandom() * count)) : 0;
                for (int k = 0; k < count; k++)
                {
                    Vector3 point = region.RegionToWorld(region.GetNodeCenter(found[(start + k) % count]));
                    if (TryPlace(point, feet, goal, maxMetres))
                    {
                        return true;
                    }
                }
            }

            // Near a region's edge the corridors may run out: the enemy places are on the NavMesh too.
            IReadOnlyList<WorldSpot> spots = world.EnemySpots;
            for (int i = 0; i < spots.Count; i++)
            {
                if (TryPlace(spots[i].Position, feet, goal, maxMetres))
                {
                    return true;
                }
            }

            figure.SetPositionAndRotation(keptPosition, keptRotation);
            return false;
        }

        private bool TryPlace(Vector3 point, Vector3 feet, Vector3 goal, float maxMetres)
        {
            float straight = Flat(point - feet).magnitude;
            if (straight < _tuning.SpawnMinStraight || straight > maxMetres * 1.2f)
            {
                return false;
            }

            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, NavMeshReach, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(goal, out NavMeshHit goalHit, NavMeshReach, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(hit.position, goalHit.position, NavMesh.AllAreas, _path) ||
                _path.status != NavMeshPathStatus.PathComplete)
            {
                return false;
            }

            Transform figure = _figure.transform;
            figure.position = hit.position;
            FaceToward(feet);
            if (IsInViewUnobstructed())
            {
                return false;
            }

            _cornerCount = _path.GetCornersNonAlloc(_corners);
            _corner = 1;
            _pathTarget = goal;
            _repath = RepathSeconds;
            _noPath = 0f;
            PathLength = MeasurePath();
            Distance = straight;
            _figure.gameObject.SetActive(true);
            return true;
        }

        // ---- Walking ----

        private float Walk(Vector3 goal, float step, float deltaTime)
        {
            _repath -= deltaTime;
            if (_repath <= 0f || (goal - _pathTarget).sqrMagnitude > 1f || _corner >= _cornerCount)
            {
                Repath(goal);
            }

            if (_cornerCount < 2)
            {
                _noPath += deltaTime;
                return 0f;
            }

            Transform figure = _figure.transform;
            Vector3 position = figure.position;
            float moved = 0f;
            while (step > 0f && _corner < _cornerCount)
            {
                Vector3 corner = _corners[_corner];
                Vector3 to = corner - position;
                float length = to.magnitude;
                if (length <= step)
                {
                    position = corner;
                    step -= length;
                    moved += length;
                    _corner++;
                }
                else
                {
                    position += to * (step / length);
                    moved += step;
                    step = 0f;
                }
            }

            figure.position = position;
            return moved;
        }

        private void Repath(Vector3 goal)
        {
            _repath = RepathSeconds;
            _pathTarget = goal;
            _cornerCount = 0;
            _corner = 1;
            Vector3 from = _figure.transform.position;
            if (NavMesh.SamplePosition(goal, out NavMeshHit goalHit, NavMeshReach, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(from, out NavMeshHit fromHit, NavMeshReach, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(fromHit.position, goalHit.position, NavMesh.AllAreas, _path) &&
                _path.status != NavMeshPathStatus.PathInvalid)
            {
                _cornerCount = _path.GetCornersNonAlloc(_corners);
            }

            if (_cornerCount >= 2)
            {
                _noPath = 0f;
                PathLength = MeasurePath();
            }
        }

        private float MeasurePath()
        {
            float length = 0f;
            for (int i = 1; i < _cornerCount; i++)
            {
                length += Vector3.Distance(_corners[i - 1], _corners[i]);
            }

            return length;
        }

        private void FaceToward(Vector3 point)
        {
            Vector3 look = Flat(point - _figure.transform.position);
            if (look.sqrMagnitude > 0.0001f)
            {
                _figure.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
            }
        }

        // ---- Seeing ----

        private bool IsWatched(Vector3 playerFeet)
        {
            Transform figure = _figure.transform;
            Distance = Flat(figure.position - playerFeet).magnitude;
            Camera camera = _player.Camera;
            Vector3 eye = camera.transform.position;
            Vector3 chest = _figure.Sample(2);
            Light beam = FindBeam();
            bool inBeam = beam != null && beam.isActiveAndEnabled && beam.intensity > 0.05f &&
                          OnoSight.InCone(beam.transform.position, beam.transform.forward, chest, beam.range, beam.spotAngle * 0.5f);
            SightRange = OnoSight.Range(Atmosphere.VisibilityRange, Atmosphere.Darkness, Atmosphere.Lightning, inBeam, _tuning);
            float eyeDistance = Vector3.Distance(eye, chest);
            if (eyeDistance > SightRange)
            {
                return false;
            }

            Look(camera, eye, out bool inView, out bool clearLine);
            return OnoSight.IsWatched(inView, clearLine, eyeDistance, SightRange);
        }

        private bool IsInViewUnobstructed()
        {
            Camera camera = _player.Camera;
            Look(camera, camera.transform.position, out bool inView, out bool clearLine);
            return inView && clearLine;
        }

        private void Look(Camera camera, Vector3 eye, out bool inView, out bool clearLine)
        {
            inView = false;
            clearLine = false;
            for (int i = 0; i < OnoFigure.SampleCount; i++)
            {
                Vector3 point = _figure.Sample(i);
                if (!OnoSight.OnScreen(camera.WorldToViewportPoint(point), ScreenMargin))
                {
                    continue;
                }

                inView = true;
                if (!Physics.Linecast(eye, point, OcclusionMask, QueryTriggerInteraction.Ignore))
                {
                    clearLine = true;
                    return;
                }
            }
        }

        private Light FindBeam()
        {
            if (_beam != null)
            {
                return _beam;
            }

            _beamSearch -= Time.deltaTime;
            if (_beamSearch > 0f)
            {
                return null;
            }

            _beamSearch = BeamSearchSeconds;
            Transform found = _player.Camera.transform.Find(BeamName);
            _beam = found != null ? found.GetComponent<Light>() : null;
            return _beam;
        }

        private static bool InBarredHideout(IWorld world, Vector3 feet, out WorldHideout hideout)
        {
            IReadOnlyList<WorldHideout> hideouts = world.Hideouts;
            for (int i = 0; i < hideouts.Count; i++)
            {
                WorldHideout candidate = hideouts[i];
                if (!HideoutRestRules.IsInside(candidate.DoorPosition, candidate.DoorOutward, feet))
                {
                    continue;
                }

                hideout = candidate;
                IReadOnlyList<HideoutDoor> doors = HideoutDoor.All;
                for (int d = 0; d < doors.Count; d++)
                {
                    HideoutDoor door = doors[d];
                    if (door != null && door.HideoutId == candidate.Spot.Id)
                    {
                        return door.State == HideoutDoorState.Barred;
                    }
                }

                return false;
            }

            hideout = default;
            return false;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }

        // ---- Dread and events ----

        private void PublishDread(float deltaTime)
        {
            float progress = _announceLength > 0f ? _announceSeconds / _announceLength : 1f;
            float target = OnoRules.TargetDread(Phase, progress, Distance, AtDoor, FigureShown, _tuning);
            _dread = Dread.Step(_dread, target, deltaTime, _tuning.DreadRise, _tuning.DreadFall);
            Dread.Publish(_dread);
            Dread.PublishFigure(FigureShown ? _figure.gameObject : null, FigureShown ? _figure.transform.position : Vector3.zero);
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (Phase != OnoPhase.Stalking || _player == null)
            {
                return;
            }

            float radius = noise.Radius * _tuning.NoiseBreaksHiding;
            if ((noise.Position - _player.transform.position).sqrMagnitude <= radius * radius)
            {
                _trail.Disturb();
            }
        }

        private void OnOriginShifted(Vector3 offset)
        {
            Shift(offset);
        }

        /// <summary>The world moved by <paramref name="offset"/>: the figure and every remembered position move with it.</summary>
        public void Shift(Vector3 offset)
        {
            if (_figure != null)
            {
                _figure.transform.position += offset;
            }

            _pathTarget += offset;
            for (int i = 0; i < _cornerCount; i++)
            {
                _corners[i] += offset;
            }
        }

        private void OnWorldUnloaded()
        {
            if (Phase != OnoPhase.Dormant)
            {
                LastEnd = "the world was unloaded";
                Atmosphere.RequestFog(Atmosphere.FogPreset.Normal);
                Finish();
            }
        }
    }
}
