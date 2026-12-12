using System;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Decides what an enemy does from what it senses. Plain C# without physics or navigation,
    /// so it can be tested; <see cref="EnemyBrain"/> feeds it every frame and carries out the result.
    /// </summary>
    public sealed class EnemyStateMachine
    {
        private const float WanderTimeout = 20f;
        private const float InvestigateTimeout = 30f;
        private const float ReturnTimeout = 60f;
        private const float SearchPause = 1.2f;

        /// <summary>Seconds a search round a dead ally lasts: longer than one after a noise.</summary>
        public const float AllySearchDuration = 20f;

        // A blood trail is followed this long at most, then searched around where the tracker stands.
        private const float TrackTimeout = 150f;

        // A stretch of trail not reached in this long (blocked, cut off) is given up.
        private const float TrackLegTimeout = 20f;

        // A player who cannot be reached is given up on after this long out of sight.
        private const float ChaseTimeoutOutOfSight = 8f;

        // After giving up, the enemy ignores a distant player this long, so it does not turn back at once.
        private const float ReturnDeafTime = 5f;

        private readonly EnemyConfig _config;
        private readonly System.Random _random;
        private readonly Func<Vector3, float, Vector3> _pickPointNear;
        private Vector3 _position;
        private float _idleDuration;
        private float _attackCooldown;
        private float _nextSearchMoveAt = -1f;
        private float _searchFor;
        private float _legStartedAt;

        /// <param name="pickPointNear">Returns a reachable point within a radius of a centre.</param>
        public EnemyStateMachine(EnemyConfig config, Vector3 home, int seed, Func<Vector3, float, Vector3> pickPointNear)
        {
            _config = config;
            _random = new System.Random(seed);
            _pickPointNear = pickPointNear;
            _position = home;
            Home = home;
            Destination = home;
            TimeSinceTargetSeen = float.PositiveInfinity;
            Enter(EnemyState.Idle);
        }

        /// <summary>Raised on every change of state, with the previous state and the new one.</summary>
        public event Action<EnemyState, EnemyState> Changed;

        public EnemyState State { get; private set; }

        public float TimeInState { get; private set; }

        /// <summary>The lair the enemy wanders around and returns to.</summary>
        public Vector3 Home { get; private set; }

        /// <summary>Where the player was last seen, or where the last hit came from.</summary>
        public Vector3 LastKnownTargetPosition { get; private set; }

        public float TimeSinceTargetSeen { get; private set; }

        /// <summary>Where the current chase began; the leash is measured from here.</summary>
        public Vector3 ChaseOrigin { get; private set; }

        /// <summary>The noise or spot checked during Investigate and Search.</summary>
        public Vector3 PointOfInterest { get; private set; }

        /// <summary>Where to walk now: the last known player position while chasing, otherwise the current waypoint.</summary>
        public Vector3 MoveTarget => State == EnemyState.Chase ? LastKnownTargetPosition : Destination;

        /// <summary>The waypoint in Wander, Investigate, Search and Return.</summary>
        public Vector3 Destination { get; private set; }

        /// <summary>Grows each time <see cref="Destination"/> is replaced, so the brain knows to plan a new path.</summary>
        public int DestinationVersion { get; private set; }

        public bool IsAlerted => State == EnemyState.Chase || State == EnemyState.Attack || State == EnemyState.Stagger;

        /// <summary>True in states that walk or run somewhere.</summary>
        public bool IsMoving => State == EnemyState.Wander || State == EnemyState.Investigate || State == EnemyState.Chase
            || State == EnemyState.Search || State == EnemyState.Return || State == EnemyState.Track;

        public void Tick(in EnemySenses senses, float deltaTime)
        {
            if (State == EnemyState.Dead)
            {
                return;
            }

            _position = senses.Position;
            TimeInState += deltaTime;
            _attackCooldown -= deltaTime;

            bool sees = senses.TargetVisible && senses.TargetAlive;
            if (sees)
            {
                LastKnownTargetPosition = senses.TargetPosition;
                TimeSinceTargetSeen = 0f;
            }
            else
            {
                TimeSinceTargetSeen += deltaTime;
            }

            if (senses.Damaged)
            {
                OnDamaged(senses, sees);
                return;
            }

            switch (State)
            {
                case EnemyState.Stagger:
                    if (TimeInState >= _config.StaggerDuration)
                    {
                        Enter(EnemyState.Chase);
                    }

                    return;
                case EnemyState.Attack:
                    return;
                case EnemyState.Chase:
                    UpdateChase(senses, sees);
                    return;
            }

            if (sees && WillEngage(senses))
            {
                Enter(EnemyState.Chase);
                return;
            }

            if (senses.HeardNoise && State != EnemyState.Return)
            {
                BeginInvestigation(senses.NoisePosition);
                return;
            }

            UpdateCalm(senses);
        }

        /// <summary>The brain calls this when the swing animation is over.</summary>
        public void FinishAttack()
        {
            if (State == EnemyState.Attack)
            {
                _attackCooldown = _config.AttackCooldown;
                Enter(EnemyState.Chase);
            }
        }

        /// <summary>
        /// Starts a search around <paramref name="point"/> at once (a dead ally lies there).
        /// Ignored while dead, fighting or already searching or tracking.
        /// </summary>
        public void SearchAround(Vector3 point)
        {
            if (State == EnemyState.Dead || IsAlerted || State == EnemyState.Search || State == EnemyState.Track)
            {
                return;
            }

            BeginSearch(point);
            _searchFor = Mathf.Max(_searchFor, AllySearchDuration);
        }

        public void Kill()
        {
            if (State != EnemyState.Dead)
            {
                Enter(EnemyState.Dead);
            }
        }

        private void OnDamaged(in EnemySenses senses, bool sees)
        {
            if (!sees)
            {
                LastKnownTargetPosition = senses.DamageOrigin;
                TimeSinceTargetSeen = 0f;
            }

            if (_config.StaggerDuration > 0f)
            {
                // A hit buys the player a moment before the next swing.
                _attackCooldown = Mathf.Max(_attackCooldown, _config.StaggerDuration + _config.AttackCooldown);
                Enter(EnemyState.Stagger);
            }
            else if (!IsAlerted)
            {
                Enter(EnemyState.Chase);
            }
        }

        private bool WillEngage(in EnemySenses senses)
        {
            return State != EnemyState.Return
                || TimeInState >= ReturnDeafTime
                || senses.TargetDistance <= _config.AttackRange * 3f;
        }

        private void UpdateChase(in EnemySenses senses, bool sees)
        {
            if (!senses.TargetAlive)
            {
                BeginSearch(LastKnownTargetPosition);
                return;
            }

            if (sees && senses.TargetDistance <= _config.AttackRange && _attackCooldown <= 0f)
            {
                Enter(EnemyState.Attack);
                return;
            }

            bool closeFight = sees && senses.TargetDistance <= _config.AttackRange * 3f;
            if (!closeFight && Flat(_position - ChaseOrigin).sqrMagnitude > _config.LeashRadius * _config.LeashRadius)
            {
                SetDestination(Home);
                Enter(EnemyState.Return);
                return;
            }

            if (!sees && TimeSinceTargetSeen >= _config.LoseSightTime
                && (senses.ReachedDestination || TimeSinceTargetSeen >= ChaseTimeoutOutOfSight))
            {
                BeginSearch(LastKnownTargetPosition);
            }
        }

        private void UpdateCalm(in EnemySenses senses)
        {
            switch (State)
            {
                case EnemyState.Idle:
                    if (TimeInState >= _idleDuration)
                    {
                        SetDestination(_pickPointNear(Home, _config.WanderRadius));
                        Enter(EnemyState.Wander);
                    }

                    break;
                case EnemyState.Wander:
                    if (senses.ReachedDestination || TimeInState >= WanderTimeout)
                    {
                        Enter(EnemyState.Idle);
                    }

                    break;
                case EnemyState.Investigate:
                    if (senses.ReachedDestination || TimeInState >= InvestigateTimeout)
                    {
                        BeginSearch(PointOfInterest);
                    }

                    break;
                case EnemyState.Search:
                    if (senses.ScentAvailable)
                    {
                        BeginTrack(senses.ScentPosition);
                    }
                    else
                    {
                        UpdateSearch(senses);
                    }

                    break;
                case EnemyState.Track:
                    UpdateTrack(senses);
                    break;
                case EnemyState.Return:
                    if (senses.ReachedDestination || TimeInState >= ReturnTimeout)
                    {
                        Enter(EnemyState.Idle);
                    }

                    break;
            }
        }

        // Walks from spot to spot around the point of interest, pausing at each, until time is up.
        private void UpdateSearch(in EnemySenses senses)
        {
            if (TimeInState >= _searchFor)
            {
                SetDestination(Home);
                Enter(EnemyState.Return);
                return;
            }

            if (!senses.ReachedDestination)
            {
                return;
            }

            if (_nextSearchMoveAt < 0f)
            {
                _nextSearchMoveAt = TimeInState + SearchPause;
            }
            else if (TimeInState >= _nextSearchMoveAt)
            {
                _nextSearchMoveAt = -1f;
                SetDestination(_pickPointNear(PointOfInterest, _config.SearchRadius));
            }
        }

        // Walks the trail stretch by stretch; where it ends, the search starts again.
        private void UpdateTrack(in EnemySenses senses)
        {
            if (TimeInState >= TrackTimeout || TimeInState - _legStartedAt >= TrackLegTimeout)
            {
                BeginSearch(_position);
                return;
            }

            if (!senses.ReachedDestination)
            {
                return;
            }

            if (senses.ScentAvailable)
            {
                _legStartedAt = TimeInState;
                SetDestination(senses.ScentPosition);
            }
            else
            {
                BeginSearch(_position);
            }
        }

        private void BeginTrack(Vector3 point)
        {
            PointOfInterest = point;
            SetDestination(point);
            Enter(EnemyState.Track);
            _legStartedAt = 0f;
        }

        private void BeginInvestigation(Vector3 point)
        {
            PointOfInterest = point;
            SetDestination(point);
            Enter(EnemyState.Investigate);
        }

        private void BeginSearch(Vector3 point)
        {
            PointOfInterest = point;
            SetDestination(point);
            _nextSearchMoveAt = -1f;
            _searchFor = _config.SearchDuration;
            Enter(EnemyState.Search);
        }

        /// <summary>The world has re-centred itself: every remembered place moves by the same offset.</summary>
        public void Shift(Vector3 offset)
        {
            _position += offset;
            Home += offset;
            LastKnownTargetPosition += offset;
            ChaseOrigin += offset;
            PointOfInterest += offset;
            Destination += offset;
        }

        private void SetDestination(Vector3 point)
        {
            Destination = point;
            DestinationVersion++;
        }

        private void Enter(EnemyState state)
        {
            EnemyState previous = State;
            bool wasAlerted = IsAlerted;
            State = state;
            TimeInState = 0f;

            if (state == EnemyState.Idle)
            {
                _idleDuration = Mathf.Lerp(_config.MinIdleTime, _config.MaxIdleTime, (float)_random.NextDouble());
            }
            else if (state == EnemyState.Chase && !wasAlerted)
            {
                ChaseOrigin = _position;
            }

            Changed?.Invoke(previous, state);
        }

        private static Vector3 Flat(Vector3 vector) => new Vector3(vector.x, 0f, vector.z);
    }
}
