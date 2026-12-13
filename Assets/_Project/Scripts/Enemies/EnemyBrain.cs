using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// The enemy's senses and hands. Every frame it gathers what the enemy sees and hears, lets
    /// <see cref="EnemyStateMachine"/> decide, then steers the NavMesh agent, swings at the focus
    /// (player first, then a hostile of another faction) and plays the matching animation.
    /// Hits stagger it; death drops the body where it stands.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyBrain : MonoBehaviour
    {
        private const float ReachedSlack = 0.25f;
        private const float DestinationSampleRadius = 2f;
        private const float RepathDistance = 1f;
        private const float MinRepathMove = 0.1f;

        // When no full path is known, a sound is taken to travel this many times the straight distance.
        private const float DetourFactor = 1.5f;
        private const float ChaseStoppingFraction = 0.6f;
        private const float WaypointStoppingDistance = 0.3f;
        private const float PlayerChestHeight = 1.2f;
        private const float OwnChestHeight = 1.3f;
        private const float NoiseSourceFallbackDistance = 10f;
        private const float AttackFade = 0.1f;
        private const float HitFade = 0.05f;
        private const float DeathFade = 0.12f;
        private const int WaypointAttempts = 8;

        private EnemyCharacter _enemy;
        private EnemyConfig _config;
        private NavMeshAgent _agent;
        private Health _health;
        private EnemyAnimation _animation;
        private System.Random _random;

        private float _senseTimer;
        private bool _targetVisible;
        private bool _playerWasVisible;
        private Vector3 _seenTargetPosition;
        private Transform _focusTransform;
        private Health _focusHealth;
        private Collider _focusHurtCollider;
        private bool _focusIsPlayer;
        private PlayerCharacter _focusPlayer;
        private bool _heardNoise;

        // Per-sense scratch for choosing among players; shared, enemies sense one at a time.
        private static readonly List<bool> s_alive = new List<bool>(4);
        private static readonly List<bool> s_visible = new List<bool>(4);
        private static readonly List<bool> s_heard = new List<bool>(4);
        private static readonly List<float> s_distance = new List<float>(4);
        private Vector3 _noisePosition;
        private bool _damaged;
        private Vector3 _damageOrigin;
        private BodyPart _lastHitPart;

        private int _appliedDestinationVersion = -1;
        private float _repathTimer;
        private Vector3 _lastChaseTarget;
        private bool _forceRepath;
        private NavMeshPath _hearingPath;
        private BloodTrailScent _scent;
        private Vector3 _scentPosition;

        // Flares: the Lost keep out of the light, hunters come to look (FlareFear).
        private bool _flareEngaged;
        private bool _flareGoalSet;
        private Vector3 _flareGoal;
        private float _nextFlareCall;
        private LostFlareDetour _detour;

        private EnemyAttackMove _attack;
        private int _lastAttackIndex = -1;
        private float _attackElapsed;
        private bool _attackResolved;

        /// <summary>Raised when a swing begins.</summary>
        public event Action<EnemyAttackMove> AttackStarted;

        /// <summary>Raised when a swing lands on the player, with the damage dealt.</summary>
        public event Action<DamageInfo> PlayerHit;

        public EnemyStateMachine Machine { get; private set; }

        public EnemyState State => Machine != null ? Machine.State : EnemyState.Dead;

        /// <summary>Whether the current living focus is the player.</summary>
        public bool IsPlayerFocused => _focusIsPlayer && HasLivingFocus();

        /// <summary>Whether the focused player is visible right now.</summary>
        public bool IsSeeingPlayer => IsPlayerFocused && _targetVisible;

        /// <summary>The player this enemy is after (any player in co-op), or null.</summary>
        public PlayerCharacter FocusedPlayer => IsPlayerFocused ? _focusPlayer : null;

        /// <summary>Whether the focus is the player at this computer (chase music, HUD).</summary>
        public bool IsLocalPlayerFocused => IsPlayerFocused && _focusPlayer != null && _focusPlayer.IsLocal;

        /// <summary>The swing in progress, or null.</summary>
        public EnemyAttackMove CurrentAttack => _attack;

        public void Initialize(EnemyCharacter enemy, int seed)
        {
            _enemy = enemy;
            _config = enemy.Config;
            _agent = enemy.Agent;
            _health = enemy.Health;
            _animation = new EnemyAnimation(enemy.Animator);
            _random = new System.Random(seed);
            _senseTimer = (float)_random.NextDouble() * _config.SenseInterval;
            _hearingPath = new NavMeshPath();

            Machine = new EnemyStateMachine(_config, transform.position, _random.Next(), PickPointNear);

            // Hunters read blood trails; the Lost do not.
            _scent = _config.Faction == EnemyFaction.Hunter ? new BloodTrailScent() : null;
            _detour = _config.Faction == EnemyFaction.Lost ? new LostFlareDetour() : null;
            Machine.Changed += OnStateChanged;
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            Noise.Emitted += OnNoise;
        }

        /// <summary>
        /// Forces this enemy to investigate <paramref name="point"/> (pair call, horn, whistle).
        /// Ignored while dead or already fighting up close.
        /// </summary>
        public void AlertTo(Vector3 point)
        {
            if (Machine == null || Machine.State == EnemyState.Dead || Machine.State == EnemyState.Attack)
            {
                return;
            }

            _heardNoise = true;
            _noisePosition = point;
        }

        /// <summary>
        /// Searches around <paramref name="point"/> at once (a dead ally found there).
        /// Ignored while dead or fighting.
        /// </summary>
        public void SearchAround(Vector3 point)
        {
            Machine?.SearchAround(point);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (Machine == null || Machine.State == EnemyState.Dead || deltaTime <= 0f)
            {
                return;
            }

            _senseTimer -= deltaTime;
            if (_senseTimer <= 0f)
            {
                _senseTimer = _config.SenseInterval;
                Sense();
            }

            bool targetAlive = HasLivingFocus();
            float targetDistance = targetAlive
                ? Vector3.Distance(transform.position, _focusTransform.position)
                : float.PositiveInfinity;

            bool reached = HasReachedDestination();
            bool scent = _scent != null
                && _scent.Sniff(BloodTrailSystem.Trail, Machine.State, transform.position, reached, out _scentPosition);

            var senses = new EnemySenses
            {
                TargetVisible = targetAlive && _targetVisible,
                TargetAlive = targetAlive,
                TargetPosition = _seenTargetPosition,
                TargetDistance = targetDistance,
                HeardNoise = _heardNoise,
                NoisePosition = _noisePosition,
                Damaged = _damaged,
                DamageOrigin = _damageOrigin,
                ReachedDestination = reached,
                ScentAvailable = scent,
                ScentPosition = _scentPosition,
                Position = transform.position,
            };
            _heardNoise = false;
            _damaged = false;

            Machine.Tick(senses, deltaTime);
            Act(deltaTime);
            _animation.SetSpeed(PlanarSpeed(), deltaTime);
        }

        private void Sense()
        {
            _targetVisible = false;
            if (_config.Faction == EnemyFaction.Hunter)
            {
                DrawToFlares();
            }

            Vector3 eye = transform.position + Vector3.up * _config.EyeHeight;
            float coneAngle = Machine.IsAlerted ? 360f : _config.SightAngle;

            // Every player is seen and heard the same way (co-op); EnemyTargeting picks one.
            IReadOnlyList<PlayerCharacter> players = PlayerCharacter.All;
            int count = players.Count;
            s_alive.Clear();
            s_visible.Clear();
            s_heard.Clear();
            s_distance.Clear();
            int current = -1;
            for (int i = 0; i < count; i++)
            {
                PlayerCharacter candidate = players[i];
                bool alive = candidate != null && candidate.Health != null && !candidate.Health.IsDead;
                float distance = alive ? Vector3.Distance(transform.position, candidate.transform.position) : float.PositiveInfinity;
                bool visible = false;
                bool heard = false;
                if (alive)
                {
                    Vector3 targetEye = candidate.EyePosition;
                    Vector3 targetChest = candidate.transform.position + Vector3.up * PlayerChestHeight;
                    bool inView = distance <= _config.CloseAwareness
                        || EnemyPerception.InSightCone(eye, transform.forward, targetEye, coneAngle, _config.SightRange);
                    visible = inView && (HasLineOfSight(eye, targetEye) || HasLineOfSight(eye, targetChest));

                    if (!visible && !Machine.IsAlerted && candidate.Motor.IsSprinting)
                    {
                        bool behindWall = Physics.Linecast(eye, targetEye, GameLayers.WallMask, QueryTriggerInteraction.Ignore);
                        heard = EnemyPerception.CanHear(distance, _config.SprintHearing, behindWall, _config.OccludedHearing);
                    }
                }

                if (_focusIsPlayer && candidate == _focusPlayer)
                {
                    current = i;
                }

                s_alive.Add(alive);
                s_visible.Add(visible);
                s_heard.Add(heard);
                s_distance.Add(distance);
            }

            int seen = EnemyTargeting.PickVisible(current, s_visible, s_distance, count);
            if (seen < 0)
            {
                int heardIndex = EnemyTargeting.PickHeard(s_heard, s_distance, count);
                if (heardIndex >= 0)
                {
                    _heardNoise = true;
                    _noisePosition = players[heardIndex].transform.position;
                }
            }

            bool playerVisible = seen >= 0;
            bool justSpottedPlayer = playerVisible && !_playerWasVisible;
            _playerWasVisible = playerVisible;

            // A visible player always wins, even mid-fight with another faction.
            if (playerVisible)
            {
                PlayerCharacter player = players[seen];
                SetFocusPlayer(player);
                _targetVisible = true;
                _seenTargetPosition = player.transform.position;
                if (justSpottedPlayer && _config.Faction == EnemyFaction.Hunter)
                {
                    EnemyEvents.ReportHunterSpotted(_enemy.GetInstanceID(), transform.position);
                }

                return;
            }

            EnemyCharacter hostile = FindVisibleHostile(eye, coneAngle);

            // Keep the current chase while the player is out of sight, so a corner does not drop it.
            if (Machine.IsAlerted && HasLivingFocus() && _focusIsPlayer && current >= 0 && s_alive[current])
            {
                return;
            }

            if (Machine.IsAlerted && HasLivingFocus() && !_focusIsPlayer)
            {
                if (hostile != null && hostile.Health == _focusHealth)
                {
                    _targetVisible = true;
                    _seenTargetPosition = hostile.transform.position;
                }

                return;
            }

            if (hostile != null)
            {
                SetFocusEnemy(hostile);
                _targetVisible = true;
                _seenTargetPosition = hostile.transform.position;
                return;
            }

            int fallback = EnemyTargeting.PickFallback(current, s_alive, s_distance, count);
            if (fallback >= 0)
            {
                SetFocusPlayer(players[fallback]);
                return;
            }

            ClearFocus();
        }

        private EnemyCharacter FindVisibleHostile(Vector3 eye, float coneAngle)
        {
            EnemyCharacter best = null;
            float bestDistance = float.PositiveInfinity;
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter other = all[i];
                if (!EnemyHostility.IsHostile(_enemy, other))
                {
                    continue;
                }

                Vector3 feet = other.transform.position;
                float distance = Vector3.Distance(transform.position, feet);
                if (distance >= bestDistance || distance > _config.SightRange)
                {
                    continue;
                }

                Vector3 otherEye = feet + Vector3.up * other.Config.EyeHeight;
                Vector3 otherChest = feet + Vector3.up * OwnChestHeight;
                bool inView = distance <= _config.CloseAwareness
                    || EnemyPerception.InSightCone(eye, transform.forward, otherEye, coneAngle, _config.SightRange);
                if (!inView || (!HasLineOfSight(eye, otherEye) && !HasLineOfSight(eye, otherChest)))
                {
                    continue;
                }

                best = other;
                bestDistance = distance;
            }

            return best;
        }

        private void SetFocusPlayer(PlayerCharacter player)
        {
            _focusIsPlayer = true;
            _focusPlayer = player;
            _focusTransform = player.transform;
            _focusHealth = player.Health;
            _focusHurtCollider = player.GetComponent<CharacterController>();
        }

        private void SetFocusEnemy(EnemyCharacter enemy)
        {
            _focusIsPlayer = false;
            _focusPlayer = null;
            _focusTransform = enemy.transform;
            _focusHealth = enemy.Health;
            _focusHurtCollider = enemy.Hitboxes.Count > 0 ? enemy.Hitboxes[0] : null;
        }

        private void ClearFocus()
        {
            _focusIsPlayer = false;
            _focusPlayer = null;
            _focusTransform = null;
            _focusHealth = null;
            _focusHurtCollider = null;
        }

        private bool HasLivingFocus() => _focusTransform != null && _focusHealth != null && !_focusHealth.IsDead;

        private void Act(float deltaTime)
        {
            EnemyState state = Machine.State;
            if (state == EnemyState.Attack)
            {
                UpdateAttack(deltaTime);
                return;
            }

            if (_config.Faction == EnemyFaction.Lost && SteerAroundFlares(state))
            {
                return;
            }

            if (!Machine.IsMoving || !CanSteer())
            {
                Stop();
                return;
            }

            _agent.isStopped = false;
            _agent.speed = state == EnemyState.Chase ? _config.ChaseSpeed
                : state == EnemyState.Investigate || state == EnemyState.Track ? _config.InvestigateSpeed
                : _config.WalkSpeed;
            _agent.stoppingDistance = state == EnemyState.Chase ? _config.AttackRange * ChaseStoppingFraction : WaypointStoppingDistance;

            if (state == EnemyState.Chase)
            {
                // A new path only when the target has moved: far at once, a little after a while.
                _repathTimer -= deltaTime;
                Vector3 target = Machine.MoveTarget;
                float moved = (target - _lastChaseTarget).sqrMagnitude;
                if (_forceRepath || moved > RepathDistance * RepathDistance || (_repathTimer <= 0f && moved > MinRepathMove * MinRepathMove))
                {
                    _forceRepath = false;
                    _repathTimer = _config.RepathInterval;
                    _lastChaseTarget = target;
                    SetAgentDestination(target);
                }
            }
            else if (_appliedDestinationVersion != Machine.DestinationVersion)
            {
                _appliedDestinationVersion = Machine.DestinationVersion;
                SetAgentDestination(Machine.Destination);
            }
        }

        // The Lost never step into flare light: out of it at a run, round it by a point outside
        // (LostFlareDetour), or back off and wait for it to die. True while a flare decides the move.
        private bool SteerAroundFlares(EnemyState state)
        {
            IReadOnlyList<BurningFlare> flares = WorldFlares.Burning;
            if (flares.Count == 0 || !CanSteer())
            {
                // The flare is out: back to the place it wanted before it backed off.
                if (_detour.TakeReturn(out Vector3 back))
                {
                    ReleaseFlare();
                    AlertTo(back);
                }
                else
                {
                    ReleaseFlare();
                }

                return false;
            }

            // A path asked for is not walked yet: keep the last decision until it is, or the check
            // below would see no stretch into the light and let go (review 12-12c, item 6).
            if (_flareEngaged && _agent.pathPending)
            {
                return true;
            }

            Vector3 position = transform.position;
            Vector3 goal = Machine.IsMoving ? Machine.MoveTarget : position;
            Vector3 steering = _agent.hasPath && !_agent.pathPending ? _agent.steeringTarget : position;
            LostFlareStep step = FlareFear.DecideLost(position, goal, steering, flares);
            LostFlareMoveKind move = _detour.Next(step, position, goal, flares, Time.time, out Vector3 point);
            if (move == LostFlareMoveKind.None)
            {
                ReleaseFlare();
                return false;
            }

            _flareEngaged = true;
            if (move == LostFlareMoveKind.Hold)
            {
                Stop();
                Face(step.Flare, Time.deltaTime);
                return true;
            }

            if (!_flareGoalSet || (point - _flareGoal).sqrMagnitude > RepathDistance * RepathDistance)
            {
                _flareGoal = point;
                _flareGoalSet = true;
                SetAgentDestination(point);
            }

            _agent.isStopped = false;
            _agent.speed = move == LostFlareMoveKind.Flee || state == EnemyState.Chase ? _config.ChaseSpeed : _config.WalkSpeed;
            _agent.stoppingDistance = WaypointStoppingDistance;
            return true;
        }

        // Back to the state machine's own goal, planned again.
        private void ReleaseFlare()
        {
            if (!_flareEngaged)
            {
                return;
            }

            _flareEngaged = false;
            _flareGoalSet = false;
            _appliedDestinationVersion = -1;
            _forceRepath = true;
        }

        // Hunters see the red glow over the walls and come to search round it, unless they are
        // fighting or already searching there.
        private void DrawToFlares()
        {
            if (Machine.IsAlerted || Time.time < _nextFlareCall
                || !FlareFear.HunterDrawnTo(transform.position, WorldFlares.Burning, out Vector3 flare))
            {
                return;
            }

            EnemyState state = Machine.State;
            bool searchingThere = (state == EnemyState.Investigate || state == EnemyState.Search)
                && (Machine.PointOfInterest - flare).sqrMagnitude < FlareFear.HunterSearchingNear * FlareFear.HunterSearchingNear;
            if (!searchingThere)
            {
                _nextFlareCall = Time.time + FlareFear.HunterRecall;
                AlertTo(flare);
            }
        }

        private void BeginAttack()
        {
            EnemyAttackMove[] moves = _config.Attacks;
            if (moves == null || moves.Length == 0)
            {
                moves = new[] { new EnemyAttackMove() };
            }

            // Never the same blow twice in a row when there is a choice.
            int index = moves.Length == 1 || _lastAttackIndex < 0
                ? _random.Next(moves.Length)
                : (_lastAttackIndex + 1 + _random.Next(moves.Length - 1)) % moves.Length;
            _lastAttackIndex = index;
            _attack = moves[index];
            _attackElapsed = 0f;
            _attackResolved = false;

            Stop();
            if (CanSteer())
            {
                _agent.updateRotation = false;
            }

            _animation.Play(_attack.State, AttackFade);
            AttackStarted?.Invoke(_attack);
        }

        private void UpdateAttack(float deltaTime)
        {
            _attackElapsed += deltaTime;
            Vector3 target = HasLivingFocus() ? _focusTransform.position : Machine.LastKnownTargetPosition;
            Face(target, deltaTime);

            if (!_attackResolved && _attackElapsed >= _attack.StrikeTime)
            {
                _attackResolved = true;
                Strike();
            }

            if (_attackElapsed >= _attack.Duration)
            {
                Machine.FinishAttack();
            }
        }

        // The blow lands only if the focus is still in reach, in front and not behind cover.
        private void Strike()
        {
            if (!HasLivingFocus() || _focusHurtCollider == null)
            {
                return;
            }

            Vector3 feet = transform.position;
            Vector3 targetFeet = _focusTransform.position;
            if (!EnemyPerception.InReach(feet, transform.forward, targetFeet, _config.AttackReach, _config.AttackAngle))
            {
                return;
            }

            Vector3 chest = feet + Vector3.up * OwnChestHeight;
            float targetChestHeight = _focusIsPlayer ? PlayerChestHeight : OwnChestHeight;
            Vector3 targetChest = targetFeet + Vector3.up * targetChestHeight;
            if (!HasLineOfSight(chest, targetChest))
            {
                return;
            }

            Vector3 direction = (targetChest - chest).normalized;
            float amount = Mathf.Lerp(_attack.MinDamage, _attack.MaxDamage, (float)_random.NextDouble());
            var damage = new DamageInfo(amount, DamageKind.Melee, targetChest - direction * 0.3f, direction, gameObject);
            if (Damage.TryApply(_focusHurtCollider, damage) && _focusIsPlayer)
            {
                PlayerHit?.Invoke(damage);
            }
        }

        private void OnStateChanged(EnemyState previous, EnemyState current)
        {
            // Track ends in Search only at the trail's end or on a timeout (stuck): either way,
            // the drops laid so far are done with, or the search would take them up again at once.
            if (previous == EnemyState.Track && current == EnemyState.Search)
            {
                _scent?.GiveUp(BloodTrailSystem.Trail);
            }

            if (previous == EnemyState.Attack)
            {
                _attack = null;
                if (CanSteer())
                {
                    _agent.updateRotation = true;
                }
            }

            switch (current)
            {
                case EnemyState.Attack:
                    BeginAttack();
                    break;
                case EnemyState.Stagger:
                    Stop();
                    _animation.Play(_lastHitPart == BodyPart.Head ? EnemyAnimatorStates.HitHeadHash : EnemyAnimatorStates.HitBodyHash, HitFade);
                    break;
                case EnemyState.Chase:
                    _forceRepath = true;
                    break;
            }
        }

        private void OnDamaged(DamageInfo damage)
        {
            if (Machine == null || Machine.State == EnemyState.Dead)
            {
                return;
            }

            _damaged = true;
            _lastHitPart = damage.BodyPart;
            _damageOrigin = damage.Source != null
                ? damage.Source.transform.position
                : transform.position - damage.Direction.normalized * NoiseSourceFallbackDistance;
        }

        private void OnDied(DamageInfo damage)
        {
            Machine.Kill();
            _attack = null;
            _animation.Play(EnemyAnimatorStates.DeathHash, DeathFade);

            if (CanSteer())
            {
                _agent.isStopped = true;
                _agent.velocity = Vector3.zero;
            }

            _agent.enabled = false;
            foreach (Collider hitbox in _enemy.Hitboxes)
            {
                hitbox.enabled = false;
            }

            Noise.Emitted -= OnNoise;
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (Machine == null || Machine.State == EnemyState.Dead || noise.Source == gameObject)
            {
                return;
            }

            Vector3 ear = transform.position + Vector3.up * _config.EyeHeight;
            float distance = Vector3.Distance(ear, noise.Position);
            if (distance > noise.Radius)
            {
                return;
            }

            // Sound travels along the corridors, so behind walls the walking distance counts.
            if (Physics.Linecast(ear, noise.Position, GameLayers.WallMask, QueryTriggerInteraction.Ignore))
            {
                distance = CorridorDistance(noise.Position, distance);
            }

            if (distance <= noise.Radius)
            {
                _heardNoise = true;
                _noisePosition = noise.Position;
            }
        }

        private float CorridorDistance(Vector3 point, float straightDistance)
        {
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, DestinationSampleRadius, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, _hearingPath)
                || _hearingPath.status != NavMeshPathStatus.PathComplete)
            {
                return straightDistance * DetourFactor;
            }

            Vector3[] corners = _hearingPath.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return length;
        }

        private bool HasReachedDestination()
        {
            if (!CanSteer())
            {
                return true;
            }

            // Warp clears the old path. A chase must request its replacement before testing arrival.
            if ((Machine.State == EnemyState.Chase && _forceRepath) || _agent.pathPending)
            {
                return false;
            }

            if (Machine.State != EnemyState.Chase && _appliedDestinationVersion != Machine.DestinationVersion)
            {
                return false;
            }

            if (_agent.pathStatus == NavMeshPathStatus.PathInvalid)
            {
                return true;
            }

            // Long paths report an unknown remaining distance; the end of the path still tells.
            float remaining = float.IsInfinity(_agent.remainingDistance)
                ? Vector3.Distance(transform.position, _agent.pathEndPosition)
                : _agent.remainingDistance;
            return remaining <= _agent.stoppingDistance + ReachedSlack;
        }

        /// <summary>
        /// The world has re-centred itself (<c>WorldEvents.OriginShifted</c>): the body and
        /// everything it remembers move by the same offset, and the path is planned again on
        /// the NavMesh, which has moved as well.
        /// </summary>
        public void Shift(Vector3 offset)
        {
            Machine?.Shift(offset);
            _seenTargetPosition += offset;
            _noisePosition += offset;
            _damageOrigin += offset;
            _lastChaseTarget += offset;
            _flareGoal += offset;
            _detour?.Shift(offset);
            Vector3 shifted = transform.position + offset;
            // Off the loaded NavMesh a Warp only fails loudly ("not close enough to the NavMesh");
            // the agent has no mesh under it either way, so the body is just moved.
            if (_agent == null || !_agent.enabled
                || !NavMesh.SamplePosition(shifted, out _, 2f, NavMesh.AllAreas)
                || !_agent.Warp(shifted))
            {
                transform.position = shifted;
            }

            _appliedDestinationVersion = -1;
            _forceRepath = true;
        }

        private void SetAgentDestination(Vector3 point)
        {
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, DestinationSampleRadius, NavMesh.AllAreas))
            {
                point = hit.position;
            }

            _agent.SetDestination(point);
        }

        private Vector3 PickPointNear(Vector3 centre, float radius)
        {
            for (int attempt = 0; attempt < WaypointAttempts; attempt++)
            {
                float angle = (float)(_random.NextDouble() * Math.PI * 2.0);
                float distance = radius * Mathf.Sqrt((float)_random.NextDouble());
                Vector3 candidate = centre + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, DestinationSampleRadius, NavMesh.AllAreas))
                {
                    return hit.position;
                }
            }

            return centre;
        }

        private void Face(Vector3 target, float deltaTime)
        {
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion goal = Quaternion.LookRotation(flat);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, _config.TurnSpeed * deltaTime);
        }

        private void Stop()
        {
            if (CanSteer() && !_agent.isStopped)
            {
                _agent.isStopped = true;
                _agent.velocity = Vector3.zero;
            }
        }

        private bool CanSteer() => _agent != null && _agent.enabled && _agent.isOnNavMesh;

        private float PlanarSpeed()
        {
            if (!CanSteer() || _agent.isStopped)
            {
                return 0f;
            }

            Vector3 velocity = _agent.velocity;
            return new Vector2(velocity.x, velocity.z).magnitude;
        }

        private static bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            return !Physics.Linecast(from, to, GameLayers.SightBlockingMask, QueryTriggerInteraction.Ignore);
        }

        private void OnDestroy()
        {
            Noise.Emitted -= OnNoise;
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= OnDied;
            }

            if (Machine != null)
            {
                Machine.Changed -= OnStateChanged;
            }
        }
    }
}
