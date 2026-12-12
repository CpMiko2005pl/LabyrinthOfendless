using System;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// The enemy's senses and hands. Every frame it gathers what the enemy sees and hears, lets
    /// <see cref="EnemyStateMachine"/> decide, then steers the NavMesh agent, swings at the player
    /// and plays the matching animation. Hits stagger it; death drops the body where it stands.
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
        private Vector3 _seenTargetPosition;
        private bool _heardNoise;
        private Vector3 _noisePosition;
        private bool _damaged;
        private Vector3 _damageOrigin;
        private BodyPart _lastHitPart;

        private int _appliedDestinationVersion = -1;
        private float _repathTimer;
        private Vector3 _lastChaseTarget;
        private bool _forceRepath;
        private NavMeshPath _hearingPath;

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
            Machine.Changed += OnStateChanged;
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            Noise.Emitted += OnNoise;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (Machine == null || Machine.State == EnemyState.Dead || deltaTime <= 0f)
            {
                return;
            }

            PlayerCharacter player = PlayerCharacter.Instance;
            bool targetAlive = player != null && !player.Health.IsDead;
            Vector3 targetFeet = targetAlive ? player.transform.position : Vector3.zero;
            float targetDistance = targetAlive ? Vector3.Distance(transform.position, targetFeet) : float.PositiveInfinity;

            _senseTimer -= deltaTime;
            if (_senseTimer <= 0f)
            {
                _senseTimer = _config.SenseInterval;
                Sense(player, targetAlive, targetDistance);
            }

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
                ReachedDestination = HasReachedDestination(),
                Position = transform.position,
            };
            _heardNoise = false;
            _damaged = false;

            Machine.Tick(senses, deltaTime);
            Act(player, deltaTime);
            _animation.SetSpeed(PlanarSpeed(), deltaTime);
        }

        private void Sense(PlayerCharacter player, bool targetAlive, float targetDistance)
        {
            _targetVisible = false;
            if (!targetAlive)
            {
                return;
            }

            Vector3 eye = transform.position + Vector3.up * _config.EyeHeight;
            Vector3 targetEye = player.Camera.transform.position;
            Vector3 targetChest = player.transform.position + Vector3.up * PlayerChestHeight;

            // Once alerted it keeps track of the player all around, as long as nothing is in between.
            float coneAngle = Machine.IsAlerted ? 360f : _config.SightAngle;
            bool inView = targetDistance <= _config.CloseAwareness
                || EnemyPerception.InSightCone(eye, transform.forward, targetEye, coneAngle, _config.SightRange);
            _targetVisible = inView && (HasLineOfSight(eye, targetEye) || HasLineOfSight(eye, targetChest));
            if (_targetVisible)
            {
                _seenTargetPosition = player.transform.position;
            }

            if (!_targetVisible && !Machine.IsAlerted && player.Motor.IsSprinting)
            {
                bool behindWall = Physics.Linecast(eye, targetEye, GameLayers.WallMask, QueryTriggerInteraction.Ignore);
                if (EnemyPerception.CanHear(targetDistance, _config.SprintHearing, behindWall, _config.OccludedHearing))
                {
                    _heardNoise = true;
                    _noisePosition = player.transform.position;
                }
            }
        }

        private void Act(PlayerCharacter player, float deltaTime)
        {
            EnemyState state = Machine.State;
            if (state == EnemyState.Attack)
            {
                UpdateAttack(player, deltaTime);
                return;
            }

            if (!Machine.IsMoving || !CanSteer())
            {
                Stop();
                return;
            }

            _agent.isStopped = false;
            _agent.speed = state == EnemyState.Chase ? _config.ChaseSpeed
                : state == EnemyState.Investigate ? _config.InvestigateSpeed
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

        private void UpdateAttack(PlayerCharacter player, float deltaTime)
        {
            _attackElapsed += deltaTime;
            Vector3 target = player != null && !player.Health.IsDead ? player.transform.position : Machine.LastKnownTargetPosition;
            Face(target, deltaTime);

            if (!_attackResolved && _attackElapsed >= _attack.StrikeTime)
            {
                _attackResolved = true;
                Strike(player);
            }

            if (_attackElapsed >= _attack.Duration)
            {
                Machine.FinishAttack();
            }
        }

        // The blow lands only if the player is still in reach, in front and not behind cover.
        private void Strike(PlayerCharacter player)
        {
            if (player == null || player.Health.IsDead)
            {
                return;
            }

            Vector3 feet = transform.position;
            Vector3 targetFeet = player.transform.position;
            if (!EnemyPerception.InReach(feet, transform.forward, targetFeet, _config.AttackReach, _config.AttackAngle))
            {
                return;
            }

            Vector3 chest = feet + Vector3.up * OwnChestHeight;
            Vector3 targetChest = targetFeet + Vector3.up * PlayerChestHeight;
            if (!HasLineOfSight(chest, targetChest))
            {
                return;
            }

            Vector3 direction = (targetChest - chest).normalized;
            float amount = Mathf.Lerp(_attack.MinDamage, _attack.MaxDamage, (float)_random.NextDouble());
            var damage = new DamageInfo(amount, DamageKind.Melee, targetChest - direction * 0.3f, direction, gameObject);
            if (Damage.TryApply(player.GetComponent<CharacterController>(), damage))
            {
                PlayerHit?.Invoke(damage);
            }
        }

        private void OnStateChanged(EnemyState previous, EnemyState current)
        {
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

            if (_agent.pathPending)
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
            if (_agent != null && _agent.enabled)
            {
                _agent.Warp(transform.position + offset);
            }
            else
            {
                transform.position += offset;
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
