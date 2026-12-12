using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// A procession of Cultists walking in single file along the main route of their region, a
    /// torch in every hand and a real light only at the front. In every chamber on the way they
    /// stand in a circle for a while (the ritual); at each end of their stretch they turn back.
    /// They ignore faint noise and anything farther than a few metres: a player who walks into
    /// their light, blocks the way or fires close by is chased by two or three of them while the
    /// rest walk on. A ritual is not broken except by a hit or someone at arm's length. A chaser
    /// who reaches the player takes them alive (<see cref="CultistCapture"/>); they never strike
    /// the player. Members are placed by <see cref="CultistDirector"/>, one a frame.
    /// </summary>
    public sealed class CultistProcession : MonoBehaviour
    {
        private const float SenseInterval = 0.25f;
        private const float HostileInterval = 0.5f;
        private const float RepathInterval = 0.3f;
        private const float RepathMove = 0.35f;
        private const float SlotStop = 0.15f;
        private const float WaitForSlot = 4f;
        private const float StragglerDistance = 15f;
        private const float RouseGrace = 3f;
        private const float BlockedSeconds = 3f;
        private const float MaxCatchUpSpeed = 2.6f;
        private const float FaceTurnSpeed = 160f;
        private const float EyeHeight = 1.6f;
        private const float ChestHeight = 1.2f;

        private static readonly List<CultistProcession> s_all = new List<CultistProcession>();
        private static readonly ProfilerMarker s_updateMarker = new ProfilerMarker("Cultists.Procession");

        private readonly List<ProcessionMember> _members = new List<ProcessionMember>(CultistRules.MaxGroup);
        private readonly List<ProcessionMember> _formation = new List<ProcessionMember>(CultistRules.MaxGroup);
        private readonly List<ProcessionMember> _pick = new List<ProcessionMember>(CultistRules.MaxGroup);

        private float _leader;
        private int _direction = 1;
        private int _stop = -1;
        private bool _ritual;
        private float _ritualLeft;
        private Vector3 _ritualCentre;
        private float _phase;
        private float _senseTimer;
        private float _hostileTimer;
        private System.Random _random;
        private bool _noiseHeard;
        private Vector3 _noisePosition;
        private bool _noiseFromPlayer;
        private float _blocked;

        /// <summary>Every procession in the loaded area.</summary>
        public static IReadOnlyList<CultistProcession> All => s_all;

        public ProcessionPlan Plan { get; private set; }

        public ProcessionRoute Route { get; private set; }

        /// <summary>True once every member planned has been placed.</summary>
        public bool IsComplete { get; private set; }

        /// <summary>True while the procession stands in a circle.</summary>
        public bool InRitual => _ritual;

        /// <summary>Centre of the current ritual circle (meaningful while <see cref="InRitual"/>).</summary>
        public Vector3 RitualCentre => _ritualCentre;

        /// <summary>The one walking in front with the light, or null when none is left in formation.</summary>
        public Transform Leader { get; private set; }

        /// <summary>Members alive.</summary>
        public int Living
        {
            get
            {
                int living = 0;
                for (int i = 0; i < _members.Count; i++)
                {
                    living += _members[i].IsDown ? 0 : 1;
                }

                return living;
            }
        }

        /// <summary>Members hunting out of formation.</summary>
        public int RousedCount
        {
            get
            {
                int roused = 0;
                for (int i = 0; i < _members.Count; i++)
                {
                    roused += !_members[i].IsDown && _members[i].Roused ? 1 : 0;
                }

                return roused;
            }
        }

        /// <summary>Where the leader is on the route, metres from its start.</summary>
        public float LeaderDistance => _leader;

        /// <summary>
        /// How far the chant carries now, metres: farther in a ritual and when the player's head
        /// is not clear (<see cref="Sanity"/>). For the sound of the procession.
        /// </summary>
        public float ChantReach => CultistRules.ChantReach(_ritual, Sanity.Value);

        internal void Begin(ProcessionPlan plan, ProcessionRoute route, float leaderDistance, int direction, int seed)
        {
            Plan = plan;
            Route = route;
            _leader = Mathf.Clamp(leaderDistance, 0f, route.Length);
            _direction = direction >= 0 ? 1 : -1;
            _random = new System.Random(seed);
            _phase = (float)_random.NextDouble() * Mathf.PI * 2f;
            _senseTimer = (float)_random.NextDouble() * SenseInterval;
            PickNextStop();
        }

        /// <summary>Where the member at <paramref name="slot"/> (0 leads) stands when placed.</summary>
        internal Vector3 SlotPoint(int slot)
        {
            return Route.PointAt(ProcessionRoute.SlotDistance(_leader, _direction, slot, CultistRules.Spacing, Route.Length));
        }

        /// <summary>The way the procession faces, at the leader.</summary>
        internal Vector3 Heading => Route.DirectionAt(_leader) * _direction;

        internal void AddMember(int index, EnemyCharacter enemy, CultistTorch torch)
        {
            var member = new ProcessionMember(index, enemy, torch);
            _members.Add(member);
            if (enemy.Brain != null)
            {
                enemy.Brain.enabled = false;
                enemy.Brain.AttackStarted += _ => OnAttackStarted(member);
            }

            enemy.Health.Damaged += damage => OnHurt(member, damage);
            enemy.Health.Died += _ => OnDied(member);
            enemy.Agent.stoppingDistance = SlotStop;
            enemy.Agent.speed = CultistRules.Pace;
            UpdateLight();
        }

        internal void Complete()
        {
            IsComplete = true;
            UpdateLight();
            CultistEvents.RaiseProcessionStarted(this);
        }

        /// <summary>Calls every chaser back into formation (after the player was taken).</summary>
        public void CallBack()
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (!_members[i].IsDown && _members[i].Roused)
                {
                    Calm(_members[i]);
                }
            }
        }

        /// <summary>True when one of the living members stands within <paramref name="radius"/> of <paramref name="point"/>.</summary>
        public bool AnyWithin(Vector3 point, float radius)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (!_members[i].IsDown && (_members[i].Enemy.transform.position - point).sqrMagnitude <= radius * radius)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Nearest living member to <paramref name="point"/> (squared distance), or infinity.</summary>
        public float NearestSqr(Vector3 point)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < _members.Count; i++)
            {
                if (!_members[i].IsDown)
                {
                    best = Mathf.Min(best, (_members[i].Enemy.transform.position - point).sqrMagnitude);
                }
            }

            return best;
        }

        /// <summary>True when any living member is inside the frustum.</summary>
        internal bool AnyInView(Plane[] frustum)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (!_members[i].IsDown && EnemyBootstrap.InView(frustum, _members[i].Enemy.transform.position))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>True when any member (alive or dead) still has NavMesh under its feet.</summary>
        internal bool AnyOnNavMesh()
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].Enemy != null && NavMesh.SamplePosition(_members[i].Enemy.transform.position, out _, 1.5f, NavMesh.AllAreas))
                {
                    return true;
                }
            }

            return _members.Count == 0 && NavMesh.SamplePosition(SlotPoint(0), out _, 1.5f, NavMesh.AllAreas);
        }

        /// <summary>Takes the procession away with everyone in it, the dead included.</summary>
        public void Despawn()
        {
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].Enemy != null)
                {
                    Destroy(_members[i].Enemy.gameObject);
                }
            }

            _members.Clear();
            Destroy(gameObject);
        }

        internal void Shift(Vector3 offset)
        {
            Route?.Shift(offset);
            _ritualCentre += offset;
            _noisePosition += offset;
            for (int i = 0; i < _members.Count; i++)
            {
                _members[i].LastDestination = new Vector3(float.MaxValue, 0f, 0f);
            }
        }

        private void OnEnable()
        {
            s_all.Add(this);
            Noise.Emitted += OnNoise;
        }

        private void OnDisable()
        {
            s_all.Remove(this);
            Noise.Emitted -= OnNoise;
        }

        private void Update()
        {
            using (s_updateMarker.Auto())
            {
                Tick();
            }
        }

        private void Tick()
        {
            float deltaTime = Time.deltaTime;
            if (Route == null || deltaTime <= 0f)
            {
                return;
            }

            CollectFormation();
            Advance(deltaTime);
            Steer(deltaTime);

            _senseTimer -= deltaTime;
            if (_senseTimer <= 0f)
            {
                _senseTimer = SenseInterval;
                SenseThreats();
            }

            WatchChasers();
        }

        // ---- Walking ----

        private void CollectFormation()
        {
            _formation.Clear();
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].InFormation)
                {
                    _formation.Add(_members[i]);
                }
            }

            Transform leader = _formation.Count > 0 ? _formation[0].Enemy.transform : null;
            if (leader != Leader)
            {
                Leader = leader;
                UpdateLight();
            }
        }

        private void Advance(float deltaTime)
        {
            if (!IsComplete || _formation.Count == 0)
            {
                return;
            }

            if (_ritual)
            {
                _ritualLeft -= deltaTime;
                if (_ritualLeft <= 0f)
                {
                    EndRitual();
                }

                return;
            }

            // A shut gate or a fallen ceiling cuts the way (the NavMesh is carved): turn back.
            if (LeaderBlocked(deltaTime))
            {
                TurnBack();
                return;
            }

            // The leader waits for those behind to keep their places; stragglers are not waited for.
            for (int k = 0; k < _formation.Count; k++)
            {
                Vector3 slot = SlotPoint(k);
                float off = Flat(_formation[k].Enemy.transform.position - slot);
                if (off > WaitForSlot && off < StragglerDistance)
                {
                    return;
                }
            }

            float stopAt = _stop >= 0 ? Route.DistanceOf(Plan.Stops[_stop]) : (_direction > 0 ? Route.Length : 0f);
            _leader += _direction * CultistRules.Pace * deltaTime;
            if ((_direction > 0 && _leader >= stopAt) || (_direction < 0 && _leader <= stopAt))
            {
                _leader = stopAt;
                BeginRitual();
            }
        }

        private bool LeaderBlocked(float deltaTime)
        {
            ProcessionMember head = _formation[0];
            NavMeshAgent agent = head.Enemy.Agent;
            bool stuck = agent != null && agent.enabled && agent.isOnNavMesh && !agent.pathPending
                && CultistRules.RouteBlocked(
                    Flat(head.Enemy.transform.position - SlotPoint(0)),
                    agent.pathStatus == NavMeshPathStatus.PathComplete,
                    agent.velocity.magnitude,
                    agent.pathStatus == NavMeshPathStatus.PathComplete ? agent.remainingDistance : 0f);
            _blocked = stuck ? _blocked + deltaTime : 0f;
            return _blocked > BlockedSeconds;
        }

        /// <summary>
        /// The whole file turns round where it stands: the last one leads back, so nobody has
        /// to pass the others or the blocked way.
        /// </summary>
        private void TurnBack()
        {
            _blocked = 0f;
            ProcessionMember head = _formation[0];
            float behind = Flat(head.Enemy.transform.position - SlotPoint(0));
            float tail = _leader - _direction * (behind + (_formation.Count - 1) * CultistRules.Spacing);
            _leader = Mathf.Clamp(tail, 0f, Route.Length);
            _direction = -_direction;
            _members.Reverse();
            PickNextStop();
            for (int i = 0; i < _members.Count; i++)
            {
                _members[i].RepathTimer = 0f;
            }

            CollectFormation();
        }

        private void BeginRitual()
        {
            _blocked = 0f;
            _ritual = true;
            _ritualCentre = Route.PointAt(_leader);
            _ritualLeft = Mathf.Lerp(CultistRules.MinRitualSeconds, CultistRules.MaxRitualSeconds, (float)_random.NextDouble());
            _phase += 1.3f;
            CultistEvents.RaiseRitualStarted(this, _ritualCentre);
        }

        private void EndRitual()
        {
            _ritual = false;
            bool atEnd = _stop < 0 || (_direction > 0 ? _stop == Plan.Stops.Count - 1 : _stop == 0);
            if (atEnd)
            {
                _direction = -_direction;
            }

            PickNextStop();
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].InFormation)
                {
                    _members[i].Enemy.Agent.updateRotation = true;
                }
            }

            CultistEvents.RaiseRitualEnded(this, _ritualCentre);
        }

        // The next stop ahead of the leader in the walking direction, or -1 at the end of the route.
        private void PickNextStop()
        {
            _stop = -1;
            IReadOnlyList<int> stops = Plan.Stops;
            if (_direction > 0)
            {
                for (int i = 0; i < stops.Count; i++)
                {
                    if (Route.DistanceOf(stops[i]) > _leader + 0.01f)
                    {
                        _stop = i;
                        return;
                    }
                }
            }
            else
            {
                for (int i = stops.Count - 1; i >= 0; i--)
                {
                    if (Route.DistanceOf(stops[i]) < _leader - 0.01f)
                    {
                        _stop = i;
                        return;
                    }
                }
            }
        }

        private void Steer(float deltaTime)
        {
            int count = _formation.Count;
            float radius = ProcessionRoute.RitualRadius(count);
            for (int k = 0; k < count; k++)
            {
                ProcessionMember member = _formation[k];
                NavMeshAgent agent = member.Enemy.Agent;
                if (agent == null || !agent.enabled || !agent.isOnNavMesh)
                {
                    continue;
                }

                Vector3 target = _ritual
                    ? ProcessionRoute.CircleSlot(_ritualCentre, k, count, radius, _phase)
                    : SlotPoint(k);
                Vector3 feet = member.Enemy.transform.position;
                float off = Flat(target - feet);

                member.RepathTimer -= deltaTime;
                if (member.RepathTimer <= 0f && (target - member.LastDestination).sqrMagnitude > RepathMove * RepathMove)
                {
                    member.RepathTimer = RepathInterval;
                    member.LastDestination = target;
                    if (NavMesh.SamplePosition(target, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                    {
                        target = hit.position;
                    }

                    agent.isStopped = false;
                    agent.SetDestination(target);
                }

                // Keep the gaps: a little faster when behind, slower when close to the place.
                agent.speed = Mathf.Clamp(CultistRules.Pace + (off - 0.6f) * 0.8f, 0.25f, MaxCatchUpSpeed);

                bool standing = _ritual && off < 0.5f;
                agent.updateRotation = !standing;
                if (standing)
                {
                    Vector3 look = _ritualCentre - feet;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                    {
                        Transform body = member.Enemy.transform;
                        body.rotation = Quaternion.RotateTowards(body.rotation, Quaternion.LookRotation(look), FaceTurnSpeed * deltaTime);
                    }
                }

                Vector3 velocity = agent.velocity;
                member.Animation.SetSpeed(new Vector2(velocity.x, velocity.z).magnitude, deltaTime);
            }
        }

        private void UpdateLight()
        {
            bool given = false;
            for (int i = 0; i < _members.Count; i++)
            {
                ProcessionMember member = _members[i];
                if (member.Torch == null)
                {
                    continue;
                }

                bool light = !given && member.InFormation;
                given |= light;
                member.Torch.SetLight(light);
            }
        }

        // ---- Senses ----

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Radius < CultistRules.LoudNoise || (noise.Source != null && noise.Source.layer == GameLayers.Enemy))
            {
                return;
            }

            _noiseHeard = true;
            _noisePosition = noise.Position;
            PlayerCharacter player = PlayerCharacter.Instance;
            _noiseFromPlayer = player != null && noise.Source != null && noise.Source.transform.IsChildOf(player.transform);
        }

        private void SenseThreats()
        {
            if (!IsComplete || _formation.Count == 0)
            {
                _noiseHeard = false;
                return;
            }

            PlayerCharacter player = PlayerCharacter.Instance;
            // While the player may not be taken (just taken, an Ono episode) they let them be.
            bool playerFair = player != null && player.ControlEnabled && CultistCapture.Allowed;
            if (playerFair)
            {
                Vector3 feet = player.transform.position;
                if (Noticed(player, feet))
                {
                    Rouse(feet);
                    _noiseHeard = false;
                    return;
                }
            }

            // A shot (or any loud noise) close by; never during a ritual.
            if (_noiseHeard)
            {
                _noiseHeard = false;
                if (!_ritual && AnyFormationWithin(_noisePosition, CultistRules.ShotReach))
                {
                    Rouse(_noiseFromPlayer && playerFair ? player.transform.position : _noisePosition);
                    return;
                }
            }

            _hostileTimer -= SenseInterval;
            if (_hostileTimer <= 0f)
            {
                _hostileTimer = HostileInterval;
                EnemyCharacter hostile = FindHostile(_ritual ? CultistRules.RitualTouch : CultistRules.HostileReach);
                if (hostile != null)
                {
                    Rouse(hostile.transform.position);
                }
            }
        }

        // In their light, in their way, or (during a ritual) at arm's length.
        private bool Noticed(PlayerCharacter player, Vector3 feet)
        {
            Vector3 chest = feet + Vector3.up * ChestHeight;
            for (int k = 0; k < _formation.Count; k++)
            {
                Vector3 body = _formation[k].Enemy.transform.position;
                float reach = _ritual ? CultistRules.RitualTouch
                    : _formation[k].Torch != null && _formation[k].Torch.HasLight ? CultistRules.LeaderLightReach
                    : CultistRules.TorchLightReach;
                if ((body - feet).sqrMagnitude <= reach * reach && Clear(body + Vector3.up * EyeHeight, chest))
                {
                    return true;
                }
            }

            if (_ritual)
            {
                return false;
            }

            for (int step = 1; step <= 3; step++)
            {
                Vector3 ahead = Route.PointAt(_leader + _direction * step * 1.5f);
                if (Flat(ahead - feet) <= CultistRules.BlockReach)
                {
                    return true;
                }
            }

            return false;
        }

        private bool AnyFormationWithin(Vector3 point, float radius)
        {
            for (int k = 0; k < _formation.Count; k++)
            {
                if ((_formation[k].Enemy.transform.position - point).sqrMagnitude <= radius * radius)
                {
                    return true;
                }
            }

            return false;
        }

        private EnemyCharacter FindHostile(float reach)
        {
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter other = all[i];
                if (other == null || other.IsDead || !EnemyHostility.IsHostile(EnemyFaction.Cultist, other.Faction))
                {
                    continue;
                }

                Vector3 feet = other.transform.position;
                for (int k = 0; k < _formation.Count; k++)
                {
                    Vector3 body = _formation[k].Enemy.transform.position;
                    if ((body - feet).sqrMagnitude <= reach * reach
                        && Clear(body + Vector3.up * EyeHeight, feet + Vector3.up * ChestHeight))
                    {
                        return other;
                    }
                }
            }

            return null;
        }

        // ---- Breaking formation ----

        private void OnHurt(ProcessionMember member, DamageInfo damage)
        {
            if (member.IsDown)
            {
                return;
            }

            Vector3 threat = damage.Source != null ? damage.Source.transform.position : member.Enemy.transform.position;
            if (!member.Roused)
            {
                RouseMember(member, threat);
            }

            Rouse(threat);
        }

        private void OnDied(ProcessionMember member)
        {
            member.Roused = false;
            if (member.Torch != null)
            {
                member.Torch.Drop();
                member.Torch.SetLight(false);
            }

            CultistDirector.RememberDead(ProcessionPlan.MemberId(Plan.Id, member.Index));
            UpdateLight();
        }

        // Two or three nearest the threat break formation, the leader last of all.
        private void Rouse(Vector3 threat)
        {
            int wanted = CultistRules.ChasersFor(Plan.Size) - RousedCount;
            if (wanted <= 0)
            {
                return;
            }

            _pick.Clear();
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].InFormation)
                {
                    _pick.Add(_members[i]);
                }
            }

            bool roused = false;
            while (wanted > 0 && _pick.Count > 0)
            {
                int best = -1;
                float bestScore = float.PositiveInfinity;
                for (int i = 0; i < _pick.Count; i++)
                {
                    float score = (_pick[i].Enemy.transform.position - threat).sqrMagnitude;
                    if (_pick[i].Enemy.transform == Leader && _pick.Count > 1)
                    {
                        score += 1e6f;
                    }

                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }

                RouseMember(_pick[best], threat);
                _pick.RemoveAt(best);
                wanted--;
                roused = true;
            }

            if (roused)
            {
                CultistEvents.RaiseRoused(this, threat);
            }
        }

        private static void RouseMember(ProcessionMember member, Vector3 threat)
        {
            EnemyBrain brain = member.Enemy.Brain;
            if (brain == null || brain.Machine == null)
            {
                return;
            }

            member.Roused = true;
            member.RousedAt = Time.time;
            NavMeshAgent agent = member.Enemy.Agent;
            if (agent != null && agent.enabled)
            {
                agent.updateRotation = true;
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                }
            }

            // The brain was asleep since it was placed: its home is here now, so the leash holds.
            brain.Machine.Shift(member.Enemy.transform.position - brain.Machine.Home);
            brain.enabled = true;
            brain.AlertTo(threat);
        }

        private void Calm(ProcessionMember member)
        {
            member.Roused = false;
            member.LastDestination = new Vector3(float.MaxValue, 0f, 0f);
            member.RepathTimer = 0f;
            if (member.IsDown)
            {
                return;
            }

            EnemyBrain brain = member.Enemy.Brain;
            if (brain != null)
            {
                brain.enabled = false;
            }

            NavMeshAgent agent = member.Enemy.Agent;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.stoppingDistance = SlotStop;
                agent.updateRotation = true;
            }

            UpdateLight();
        }

        // Chasers who reach the player take them; those who have given up walk back.
        private void WatchChasers()
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            for (int i = 0; i < _members.Count; i++)
            {
                ProcessionMember member = _members[i];
                if (member.IsDown || !member.Roused)
                {
                    continue;
                }

                EnemyBrain brain = member.Enemy.Brain;
                if (brain.IsPlayerFocused && player != null && Reaches(member, player))
                {
                    Reached(member);
                    continue;
                }

                EnemyState state = brain.State;
                // AlertTo only takes effect at the brain's next think: give it time before reading
                // an idle state as giving up.
                bool givenUp = Time.time - member.RousedAt > RouseGrace
                    && (state == EnemyState.Idle || state == EnemyState.Wander || state == EnemyState.Return);
                if (givenUp || (Time.time - member.RousedAt > CultistRules.MaxChaseSeconds && !brain.IsSeeingPlayer))
                {
                    Calm(member);
                }
            }
        }

        private static bool Reaches(ProcessionMember member, PlayerCharacter player)
        {
            Vector3 body = member.Enemy.transform.position;
            Vector3 feet = player.transform.position;
            return Flat(feet - body) <= CultistRules.CaptureReach
                && Clear(body + Vector3.up * ChestHeight, feet + Vector3.up * ChestHeight);
        }

        // A swing at the player never lands: the brain is put to sleep before the blow.
        private void OnAttackStarted(ProcessionMember member)
        {
            if (!member.IsDown && member.Roused && member.Enemy.Brain.IsPlayerFocused)
            {
                Reached(member);
            }
        }

        private void Reached(ProcessionMember member)
        {
            // Taken, or not now (an Ono episode, taken a moment ago): either way the chase is over
            // for this one, and the brain sleeps before any blow can land.
            CultistCapture.TryBegin(member.Enemy.transform.position);
            Calm(member);
        }

        private static bool Clear(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, GameLayers.SightBlockingMask, QueryTriggerInteraction.Ignore);
        }

        private static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_all.Clear();
        }
    }
}
