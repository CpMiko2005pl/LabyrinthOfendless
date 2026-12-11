using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// The first enemy (DESIGN.md 5 and 12): a lost human who wanders near its lair, notices the
    /// player by sight or sound, chases and beats them at close range. Enemies load the asset at
    /// Resources/<see cref="ResourcePath"/>; while there is none, the defaults below and a
    /// placeholder capsule are used. Tools/Labyrinth/Enemies/Build Enemy Assets creates the asset.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyConfig", menuName = "Labyrinth/Enemy Config")]
    public sealed class EnemyConfig : ScriptableObject
    {
        /// <summary>Path of the asset under a Resources folder, without extension.</summary>
        public const string ResourcePath = "Enemies/EnemyConfig";

        [Header("Appearance")]
        [SerializeField] private EnemyBodyVariant[] _bodies = new EnemyBodyVariant[0];
        [SerializeField] private RuntimeAnimatorController _animatorController;
        [Tooltip("Materials tinted with the hair colour wherever they appear: hair and eyebrows.")]
        [SerializeField] private Material[] _hairMaterials = new Material[0];
        [SerializeField] private Color[] _hairColors =
        {
            new Color(0.45f, 0.31f, 0.21f),
            new Color(0.23f, 0.21f, 0.19f),
            new Color(0.78f, 0.75f, 0.72f),
            new Color(0.92f, 0.75f, 0.52f),
            new Color(0.65f, 0.35f, 0.21f),
        };

        [Header("Population")]
        [SerializeField, Min(0)] private int _count = 6;

        [Header("Body")]
        [SerializeField, Min(1f)] private float _maxHealth = 100f;
        [SerializeField, Min(0f)] private float _headMultiplier = 3f;
        [SerializeField, Min(0f)] private float _limbMultiplier = 0.6f;
        [SerializeField, Min(0.1f)] private float _radius = 0.35f;
        [SerializeField, Min(0.5f)] private float _height = 1.8f;

        [Header("Movement (m/s, degrees/s)")]
        [SerializeField, Min(0.1f)] private float _walkSpeed = 1.1f;
        [SerializeField, Min(0.1f)] private float _investigateSpeed = 2.4f;
        [SerializeField, Min(0.1f)] private float _chaseSpeed = 4.4f;
        [SerializeField, Min(0.1f)] private float _acceleration = 16f;
        [SerializeField, Min(10f)] private float _turnSpeed = 540f;

        [Header("Wandering (m, s)")]
        [SerializeField, Min(1f)] private float _wanderRadius = 10f;
        [SerializeField, Min(0f)] private float _minIdleTime = 2f;
        [SerializeField, Min(0f)] private float _maxIdleTime = 6f;

        [Header("Senses (m, degrees)")]
        [SerializeField, Min(0.5f)] private float _eyeHeight = 1.6f;
        [SerializeField, Min(1f)] private float _sightRange = 28f;
        [SerializeField, Range(10f, 360f)] private float _sightAngle = 120f;
        [Tooltip("Closer than this the enemy notices the player in any direction, if nothing is in between.")]
        [SerializeField, Min(0f)] private float _closeAwareness = 2.5f;
        [Tooltip("A sprinting player is heard this far away.")]
        [SerializeField, Min(0f)] private float _sprintHearing = 12f;
        [Tooltip("Footsteps behind a wall carry only this part of their range.")]
        [SerializeField, Range(0f, 1f)] private float _occludedHearing = 0.5f;
        [SerializeField, Min(0.02f)] private float _senseInterval = 0.1f;

        [Header("Pursuit (m, s)")]
        [SerializeField, Min(0f)] private float _loseSightTime = 1.5f;
        [SerializeField, Min(0f)] private float _searchDuration = 8f;
        [SerializeField, Min(1f)] private float _searchRadius = 6f;
        [Tooltip("Farther than this from its lair the enemy gives up the chase. Lost humans do not chase far.")]
        [SerializeField, Min(5f)] private float _leashRadius = 45f;
        [SerializeField, Min(0.05f)] private float _repathInterval = 0.25f;

        [Header("Attack (m, degrees, s)")]
        [Tooltip("The enemy stops and swings when the player is this close.")]
        [SerializeField, Min(0.5f)] private float _attackRange = 1.5f;
        [Tooltip("A swing lands if the player is still this close when the fist arrives.")]
        [SerializeField, Min(0.5f)] private float _attackReach = 1.9f;
        [SerializeField, Range(10f, 180f)] private float _attackAngle = 60f;
        [SerializeField, Min(0f)] private float _attackCooldown = 0.35f;
        [SerializeField] private EnemyAttackMove[] _attacks = { new EnemyAttackMove() };

        [Header("Hit reaction (s)")]
        [SerializeField, Min(0f)] private float _staggerDuration = 0.4f;

        [Header("Sound")]
        [SerializeField] private AudioClip[] _deathClips = new AudioClip[0];
        [Tooltip("Seconds into the death until the body hits the ground.")]
        [SerializeField, Min(0f)] private float _deathSoundDelay = 1.1f;
        [SerializeField] private AudioClip[] _punchHitClips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _voiceVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _impactVolume = 0.8f;
        [SerializeField, Min(1f)] private float _audioMaxDistance = 35f;

        /// <summary>Models to choose from. Empty uses a placeholder capsule.</summary>
        public EnemyBodyVariant[] Bodies => _bodies;

        public RuntimeAnimatorController AnimatorController => _animatorController;
        public Material[] HairMaterials => _hairMaterials;
        public Color[] HairColors => _hairColors;

        /// <summary>Enemies placed in each new world.</summary>
        public int Count => _count;

        public float MaxHealth => _maxHealth;
        public float HeadMultiplier => _headMultiplier;
        public float LimbMultiplier => _limbMultiplier;
        public float Radius => _radius;
        public float Height => _height;

        public float WalkSpeed => _walkSpeed;
        public float InvestigateSpeed => _investigateSpeed;

        /// <summary>Faster than the player walks, slower than they sprint: running away works while stamina lasts.</summary>
        public float ChaseSpeed => _chaseSpeed;

        public float Acceleration => _acceleration;
        public float TurnSpeed => _turnSpeed;

        public float WanderRadius => _wanderRadius;
        public float MinIdleTime => _minIdleTime;
        public float MaxIdleTime => Mathf.Max(_minIdleTime, _maxIdleTime);

        public float EyeHeight => _eyeHeight;
        public float SightRange => _sightRange;

        /// <summary>Full width of the cone of sight, in degrees.</summary>
        public float SightAngle => _sightAngle;

        public float CloseAwareness => _closeAwareness;
        public float SprintHearing => _sprintHearing;
        public float OccludedHearing => _occludedHearing;
        public float SenseInterval => _senseInterval;

        /// <summary>Seconds without seeing the player before the chase turns into a search.</summary>
        public float LoseSightTime => _loseSightTime;

        public float SearchDuration => _searchDuration;
        public float SearchRadius => _searchRadius;
        public float LeashRadius => _leashRadius;
        public float RepathInterval => _repathInterval;

        public float AttackRange => _attackRange;
        public float AttackReach => Mathf.Max(_attackRange, _attackReach);

        /// <summary>Half-angle in degrees around the facing within which a swing can land.</summary>
        public float AttackAngle => _attackAngle;

        public float AttackCooldown => _attackCooldown;
        public EnemyAttackMove[] Attacks => _attacks;

        public float StaggerDuration => _staggerDuration;

        public AudioClip[] DeathClips => _deathClips;
        public float DeathSoundDelay => _deathSoundDelay;
        public AudioClip[] PunchHitClips => _punchHitClips;
        public float VoiceVolume => _voiceVolume;
        public float ImpactVolume => _impactVolume;
        public float AudioMaxDistance => _audioMaxDistance;

#if UNITY_EDITOR
        /// <summary>Fills in what the asset builder generates. Tuning values are left alone.</summary>
        public void SetGeneratedContent(EnemyBodyVariant[] bodies, RuntimeAnimatorController animatorController, Material[] hairMaterials, EnemyAttackMove[] attacks, AudioClip[] deathClips, AudioClip[] punchHitClips)
        {
            _bodies = bodies;
            _animatorController = animatorController;
            _hairMaterials = hairMaterials;
            _attacks = attacks;
            _deathClips = deathClips;
            _punchHitClips = punchHitClips;
        }
#endif
    }
}
