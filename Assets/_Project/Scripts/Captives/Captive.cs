using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>Where a prisoner is in its short story.</summary>
    public enum CaptivePhase
    {
        Caged,
        /// <summary>Stepping out through the door, before it has the NavMesh under it.</summary>
        Leaving,
        /// <summary>A helper walking with the player.</summary>
        Following,
        /// <summary>A helper drawing the hunters off.</summary>
        Luring,
        /// <summary>A thief going for the player's pockets.</summary>
        Stealing,
        /// <summary>Running off, deeper in; gone once out of sight and far enough.</summary>
        Fleeing,
    }

    /// <summary>
    /// A prisoner of the hunters: a dressed human (EnemyAppearance, the Lost's clothes) with the
    /// prisoner animator. In the cage it huddles or stands at the bars. Let go, it does what its
    /// <see cref="CaptiveFate"/> says: walks with the player for two minutes and draws the hunters
    /// off once (shouting, or with a thrown stone), runs off deeper in, or takes one thing out of the
    /// player's pockets and runs. Not an enemy: nothing hunts it and it cannot be hurt.
    /// </summary>
    public sealed class Captive : MonoBehaviour
    {
        public const float FollowSeconds = 120f;
        public const float HunterRange = 28f;

        private const float WalkSpeed = 1.5f;
        private const float JogSpeed = 3.6f;
        private const float RunSpeed = 5.4f;
        private const float StepOutSpeed = 1.2f;
        private const float FollowGap = 2.6f;
        private const float CatchUp = 7f;
        private const float StealReach = 1.5f;
        private const float StealGiveUp = 9f;
        private const float GrabAt = 0.55f;
        private const float GrabDone = 1.15f;
        private const float ThrowAt = 0.62f;
        private const float ThrowDone = 1.3f;
        private const float StoneSpeed = 15f;
        private const float ShoutRadius = 34f;
        private const float AlertRange = 36f;
        private const int Shouts = 3;
        private const float ShoutEvery = 2.6f;
        private const float FleeLeg = 38f;
        private const float GoneDistance = 42f;
        private const float GoneAlways = 95f;
        private const float RepathSeconds = 0.35f;
        private const float HeadHeight = 1.6f;

        private static readonly List<EnemyCharacter> s_hunters = new List<EnemyCharacter>();

        private CaptiveSite _site;
        private Animator _animator;
        private NavMeshAgent _agent;
        private Vector3 _previousFeet;
        private float _stride;
        private bool _hasFooting;
        private Renderer[] _renderers;
        private System.Random _random;
        private float _phaseTime;
        private float _repath;
        private float _freedFor;
        private Vector3 _stepFrom;
        private Vector3 _stepTo;
        private bool _lured;
        private LureKind _lure;
        private int _shoutsLeft;
        private float _nextShout;
        private bool _acted;
        private bool _stealDone;
        private ThrownStone _stone;
        private float _stoneLife;
        private Vector3 _stoneTarget;
        private float _alertAt = -1f;
        private float _radius = 0.3f;
        private float _height = 1.8f;

        public CaptivePhase State { get; private set; } = CaptivePhase.Caged;

        public CaptiveFate Fate => _site.Fate;

        public CaptiveSite Site => _site;

        /// <summary>Seconds since it stepped out of the cage.</summary>
        public float FreedFor => _freedFor;

        internal void Initialize(CaptiveSite site, Animator animator, EnemyConfig looks)
        {
            _site = site;
            _animator = animator;
            _random = new System.Random(site.Seed ^ 0x1D2C3B);
            _renderers = GetComponentsInChildren<Renderer>(true);
            if (looks != null)
            {
                _radius = looks.Radius;
                _height = looks.Height;
            }

            Play(site.Pose == CaptivePose.Crouched ? CaptiveAnimator.CrouchedHash : CaptiveAnimator.AtBarsHash, 0f);
            // Not everyone in the same frame of the loop.
            if (_animator != null)
            {
                _animator.Update((float)_random.NextDouble() * 3f);
            }
        }

        /// <summary>Calls out to the player through the bars (once, the cage decides when).</summary>
        internal void Call()
        {
            Play(CaptiveAnimator.CallHash, 0.25f);
            CaptiveEvents.RaisePrisonerCalled(transform.position + Vector3.up * HeadHeight);
        }

        /// <summary>The door is open: steps out to <paramref name="doorway"/>, in the scene.</summary>
        internal void Release(Vector3 doorway)
        {
            transform.SetParent(null, true);
            _stepFrom = transform.position;
            _stepTo = doorway;
            SetPhase(CaptivePhase.Leaving);
            Play(CaptiveAnimator.LocomotionHash, 0.45f);
        }

        /// <summary>The world origin moved by <paramref name="offset"/>.</summary>
        public void Shift(Vector3 offset)
        {
            _stepFrom += offset;
            _stepTo += offset;
            _stoneTarget += offset;
            if (_stone != null)
            {
                _stone.Shift(offset);
            }

            if (_agent != null && _agent.enabled)
            {
                Vector3 shifted = transform.position + offset;
                // Off the loaded NavMesh a Warp only fails loudly; the agent has no mesh under
                // it either way, so the body is just moved and the agent stays on. Update puts
                // it back on the mesh (TryRecoverAgent) once ground is under it again.
                if (!NavMesh.SamplePosition(shifted, out _, 2f, NavMesh.AllAreas) || !_agent.Warp(shifted))
                {
                    transform.position = shifted;
                }

                _repath = 0f;
            }
            else
            {
                transform.position += offset;
            }
        }

        private void OnDestroy()
        {
            if (_stone != null)
            {
                Destroy(_stone.gameObject);
            }
        }

        private void Update()
        {
            if (State == CaptivePhase.Caged)
            {
                return;
            }

            float delta = Time.deltaTime;
            _phaseTime += delta;
            if (delta > 0f)
            {
                Vector3 feet = transform.position;
                float distance = Vector3.Distance(feet, _previousFeet);
                _previousFeet = feet;
                if (!_hasFooting || distance > 2f) _stride = 0f;
                else
                {
                    _stride += distance;
                    float speed = distance / delta;
                    float step = Mathf.Lerp(.75f, 1.4f, Mathf.InverseLerp(WalkSpeed, RunSpeed, speed));
                    if (_stride >= step)
                    {
                        _stride %= step;
                        CaptiveEvents.RaiseStep(feet, speed);
                    }
                }
                _hasFooting = true;
            }
            _freedFor += delta;
            TryRecoverAgent();
            TickStone(delta);
            PlayerCharacter player = PlayerCharacter.Instance;
            switch (State)
            {
                case CaptivePhase.Leaving:
                    StepOut(delta);
                    break;
                case CaptivePhase.Following:
                    Follow(player);
                    break;
                case CaptivePhase.Luring:
                    Lure(player);
                    break;
                case CaptivePhase.Stealing:
                    Steal(player);
                    break;
                case CaptivePhase.Fleeing:
                    Flee(player);
                    break;
            }

            if (_animator != null && _agent != null && _agent.enabled && State != CaptivePhase.Leaving)
            {
                _animator.SetFloat(CaptiveAnimator.SpeedHash, _agent.velocity.magnitude, 0.12f, delta);
            }
        }

        // After a Shift off the mesh (or any other loss of ground) the agent is enabled but not
        // on the NavMesh: as soon as the mesh is under the body again, warp back onto it.
        private void TryRecoverAgent()
        {
            if (_agent == null || State == CaptivePhase.Leaving)
            {
                return;
            }

            if (!_agent.enabled)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                {
                    _agent.enabled = true;
                    if (!_agent.Warp(hit.position))
                    {
                        _agent.enabled = false;
                    }

                    _repath = 0f;
                }

                return;
            }

            if (!_agent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit onMesh, 2.5f, NavMesh.AllAreas))
            {
                _agent.Warp(onMesh.position);
                _repath = 0f;
            }
        }

        // Out of the door by hand: inside the cage there is no NavMesh (the cage carves it away).
        private void StepOut(float delta)
        {
            Vector3 to = _stepTo - _stepFrom;
            to.y = 0f;
            float length = Mathf.Max(0.1f, to.magnitude);
            float t = Mathf.Clamp01(_phaseTime * StepOutSpeed / length);
            Vector3 position = Vector3.Lerp(_stepFrom, _stepTo, t);
            transform.position = position;
            if (to.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), delta * 6f);
            }

            if (_animator != null)
            {
                _animator.SetFloat(CaptiveAnimator.SpeedHash, t < 1f ? StepOutSpeed : 0f, 0.15f, delta);
            }

            if (t < 1f)
            {
                return;
            }

            if (!TakeAgent())
            {
                SetPhase(CaptivePhase.Fleeing);
                return;
            }

            switch (_site.Fate)
            {
                case CaptiveFate.Helps:
                    SetPhase(CaptivePhase.Following);
                    break;
                case CaptiveFate.Robs:
                    SetPhase(CaptivePhase.Stealing);
                    break;
                default:
                    RunOff();
                    break;
            }
        }

        private bool TakeAgent()
        {
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                return false;
            }

            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.radius = _radius;
            _agent.height = _height;
            _agent.speed = WalkSpeed;
            _agent.acceleration = 14f;
            _agent.angularSpeed = 540f;
            _agent.stoppingDistance = 0.4f;
            _agent.autoBraking = true;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            _agent.avoidancePriority = 70;
            return _agent.Warp(hit.position);
        }

        private void Follow(PlayerCharacter player)
        {
            if (player == null || player.Health.IsDead || _freedFor >= FollowSeconds)
            {
                RunOff();
                return;
            }

            if (!_lured && FindHunters(player.transform.position, HunterRange, true) > 0)
            {
                StartLure(player);
                return;
            }

            if ((_repath -= Time.deltaTime) > 0f || !_agent.isOnNavMesh)
            {
                return;
            }

            _repath = RepathSeconds;
            Vector3 me = transform.position;
            Vector3 target = player.transform.position;
            float distance = Vector3.Distance(me, target);
            _agent.stoppingDistance = FollowGap;
            _agent.speed = distance > CatchUp ? JogSpeed : WalkSpeed;
            _agent.SetDestination(target);
        }

        private void StartLure(PlayerCharacter player)
        {
            _lured = true;
            _lure = CaptiveChoices.PickLure(_site.Seed);
            SetPhase(CaptivePhase.Luring);
            _acted = false;
            if (_lure == LureKind.Shout)
            {
                _shoutsLeft = Shouts;
                _nextShout = 0f;
                RunAwayFrom(player.transform.position, 20f);
            }
            else
            {
                _agent.isStopped = true;
                EnemyCharacter hunter = s_hunters[0];
                float side = _random.NextDouble() < 0.5 ? -1f : 1f;
                _stoneTarget = CaptiveChoices.StoneTarget(hunter.transform.position, player.transform.position, 12f * side, 5f);
                if (NavMesh.SamplePosition(_stoneTarget, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    _stoneTarget = hit.position;
                }

                Vector3 look = _stoneTarget - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(look);
                }

                Play(CaptiveAnimator.ThrowHash, 0.15f);
            }
        }

        private void Lure(PlayerCharacter player)
        {
            if (_lure == LureKind.Shout)
            {
                _agent.speed = RunSpeed;
                if (_phaseTime >= _nextShout && _shoutsLeft > 0)
                {
                    _shoutsLeft--;
                    _nextShout = _phaseTime + ShoutEvery;
                    Vector3 me = transform.position;
                    CaptiveEvents.RaiseHelperShouted(me + Vector3.up * HeadHeight);
                    Noise.Emit(me, ShoutRadius, gameObject);
                    AlertHunters(me, AlertRange);
                }

                if (_shoutsLeft == 0 && _phaseTime > ShoutEvery * Shouts)
                {
                    // It has them on its heels now; it keeps running and does not come back.
                    RunOff();
                }
                else if (_agent.isOnNavMesh && !_agent.pathPending && _agent.remainingDistance < 1.5f && player != null)
                {
                    RunAwayFrom(player.transform.position, 20f);
                }

                return;
            }

            if (!_acted && _phaseTime >= ThrowAt)
            {
                _acted = true;
                ThrowStone();
            }

            if (_phaseTime >= ThrowDone)
            {
                _agent.isStopped = false;
                Play(CaptiveAnimator.LocomotionHash, 0.25f);
                SetPhase(CaptivePhase.Following);
            }
        }

        private void ThrowStone()
        {
            Vector3 hand = transform.position + Vector3.up * 1.7f + transform.forward * 0.3f;
            Vector3 velocity = CaptiveChoices.ThrowVelocity(hand, _stoneTarget, StoneSpeed, out float flight);
            ItemResources items = ItemResources.Load();
            if (items != null)
            {
                _stone = ThrownStone.Create(null, items, (uint)_site.Seed);
                _stone.Launch(hand, velocity, null);
                _stoneLife = 0f;
            }

            CaptiveEvents.RaiseHelperThrewStone(hand, _stoneTarget);
            // The hunters go where they hear it land, even past the reach of the stone's own noise.
            _alertAt = flight;
        }

        private void TickStone(float delta)
        {
            if (_alertAt >= 0f)
            {
                _alertAt -= delta;
                if (_alertAt < 0f)
                {
                    AlertHunters(_stoneTarget, AlertRange);
                }
            }

            if (_stone != null)
            {
                _stoneLife += delta;
                if (_stoneLife > 90f)
                {
                    Destroy(_stone.gameObject);
                    _stone = null;
                }
            }
        }

        private void Steal(PlayerCharacter player)
        {
            if (player == null || player.Health.IsDead)
            {
                RunOff();
                return;
            }

            Vector3 me = transform.position;
            Vector3 them = player.transform.position;
            if (!_acted)
            {
                if (_phaseTime > StealGiveUp)
                {
                    RunOff();
                    return;
                }

                if ((them - me).sqrMagnitude > StealReach * StealReach)
                {
                    if ((_repath -= Time.deltaTime) <= 0f && _agent.isOnNavMesh)
                    {
                        _repath = RepathSeconds * 0.5f;
                        _agent.stoppingDistance = StealReach * 0.6f;
                        _agent.speed = JogSpeed;
                        _agent.SetDestination(them);
                    }

                    return;
                }

                _acted = true;
                _agent.isStopped = true;
                Vector3 look = them - me;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(look);
                }

                Play(CaptiveAnimator.GrabHash, 0.12f);
                _phaseTime = 0f;
                _stealDone = false;
                return;
            }

            if (!_stealDone && _phaseTime >= GrabAt)
            {
                _stealDone = true;
                if (player.TryGetComponent(out PlayerSupplies supplies)
                    && CaptiveTheft.Steal(supplies.Bag, (float)_random.NextDouble()) != null)
                {
                    CaptiveEvents.RaiseItemStolen(them);
                }
            }

            if (_phaseTime >= GrabDone)
            {
                _agent.isStopped = false;
                Play(CaptiveAnimator.LocomotionHash, 0.2f);
                RunOff();
            }
        }

        private void RunOff()
        {
            if (State != CaptivePhase.Fleeing)
            {
                CaptiveEvents.RaisePrisonerRanOff(transform.position);
            }

            SetPhase(CaptivePhase.Fleeing);
            if (_agent != null && _agent.enabled)
            {
                _agent.isStopped = false;
            }

            NextFleeLeg();
        }

        private void Flee(PlayerCharacter player)
        {
            Vector3 me = transform.position;
            float far = player != null ? (player.transform.position - me).magnitude : float.MaxValue;
            if (far > GoneAlways || (far > GoneDistance && !Seen()) || ((_agent == null || !_agent.enabled || !_agent.isOnNavMesh) && !Seen()))
            {
                Destroy(gameObject);
                return;
            }

            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
            {
                return;
            }

            _agent.speed = RunSpeed;
            if (!_agent.pathPending && (_agent.remainingDistance < 2f || _phaseTime > 8f))
            {
                _phaseTime = 0f;
                NextFleeLeg();
            }
        }

        // Deeper in (+Z), a different way each leg.
        private void NextFleeLeg()
        {
            if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh)
            {
                return;
            }

            for (int attempt = 0; attempt < 6; attempt++)
            {
                float turn = ((float)_random.NextDouble() - 0.5f) * (80f + attempt * 30f);
                Vector3 goal = transform.position + CaptiveChoices.FleeHeading(turn) * FleeLeg;
                if (NavMesh.SamplePosition(goal, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                {
                    _agent.stoppingDistance = 0.5f;
                    _agent.speed = RunSpeed;
                    _agent.SetDestination(hit.position);
                    return;
                }
            }
        }

        // Away from the player: of eight ways round, the one that ends farthest from them.
        private void RunAwayFrom(Vector3 player, float distance)
        {
            if (_agent == null || !_agent.isOnNavMesh)
            {
                return;
            }

            Vector3 me = transform.position;
            Vector3 best = me;
            float bestScore = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 goal = me + Quaternion.Euler(0f, i * 45f + (float)_random.NextDouble() * 20f, 0f) * Vector3.forward * distance;
                if (!NavMesh.SamplePosition(goal, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    continue;
                }

                float score = (hit.position - player).sqrMagnitude;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = hit.position;
                }
            }

            _agent.isStopped = false;
            _agent.stoppingDistance = 0.5f;
            _agent.speed = RunSpeed;
            _agent.SetDestination(best);
        }

        // Living hunters near a point; with alertOnly, only those already after someone.
        private static int FindHunters(Vector3 point, float range, bool alertOnly)
        {
            s_hunters.Clear();
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            float sqr = range * range;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                if (enemy == null || enemy.IsDead || enemy.Faction != EnemyFaction.Hunter
                    || (enemy.transform.position - point).sqrMagnitude > sqr
                    || (alertOnly && (enemy.Brain == null || !CaptiveChoices.IsHunting(enemy.Brain.State))))
                {
                    continue;
                }

                s_hunters.Add(enemy);
            }

            return s_hunters.Count;
        }

        /// <summary>Sends every living hunter within <paramref name="range"/> of <paramref name="point"/> to look there.</summary>
        public static int AlertHunters(Vector3 point, float range)
        {
            int count = FindHunters(point, range, false);
            for (int i = 0; i < count; i++)
            {
                s_hunters[i].Brain?.AlertTo(point);
            }

            return count;
        }

        private bool Seen()
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null && _renderers[i].isVisible)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetPhase(CaptivePhase phase)
        {
            State = phase;
            _phaseTime = 0f;
            _repath = 0f;
        }

        private void Play(int state, float fade)
        {
            if (_animator != null && _animator.runtimeAnimatorController != null && _animator.HasState(0, state))
            {
                _animator.CrossFadeInFixedTime(state, fade, 0);
            }
        }
    }
}
