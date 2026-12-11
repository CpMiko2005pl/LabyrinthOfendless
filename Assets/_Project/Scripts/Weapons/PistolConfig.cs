using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// Everything that makes the pistol what it is (DESIGN.md, chapter 4.2). The player loads the
    /// asset at Resources/<see cref="ResourcePath"/>; while there is none, the defaults below and
    /// a placeholder model are used. Tools/Labyrinth/Weapons/Build Pistol Assets creates the asset.
    /// </summary>
    [CreateAssetMenu(fileName = "PistolConfig", menuName = "Labyrinth/Pistol Config")]
    public sealed class PistolConfig : ScriptableObject
    {
        /// <summary>Path of the asset under a Resources folder, without extension.</summary>
        public const string ResourcePath = "Weapons/PistolConfig";

        [Header("Model")]
        [SerializeField] private GameObject _viewModelPrefab;

        [Header("Ammunition")]
        [SerializeField, Min(1)] private int _magazineSize = 8;
        [SerializeField, Min(0)] private int _startingReserve = 8;

        [Header("Damage")]
        [SerializeField, Min(0f)] private float _minDamage = 40f;
        [SerializeField, Min(0f)] private float _maxDamage = 55f;
        [SerializeField, Min(1f)] private float _range = 120f;

        [Header("Handling (s)")]
        [SerializeField, Min(0.05f)] private float _fireInterval = 0.2f;
        [SerializeField, Min(0.1f)] private float _reloadDuration = 1.9f;
        [SerializeField, Min(0f)] private float _emptyReloadExtra = 0.35f;
        [SerializeField, Min(0.05f)] private float _ammoCheckHoldTime = 0.35f;
        [SerializeField, Min(0.01f)] private float _aimTime = 0.18f;
        [SerializeField, Range(30f, 90f)] private float _aimFieldOfView = 55f;

        [Header("Accuracy (degrees, s)")]
        [SerializeField, Min(0f)] private float _hipSpread = 1.5f;
        [SerializeField, Min(0f)] private float _aimSpread = 0.25f;
        [SerializeField, Min(0f)] private float _heatSpread = 3f;
        [SerializeField, Range(0f, 1f)] private float _heatPerShot = 0.35f;
        [SerializeField, Min(0f)] private float _heatDecayPerSecond = 1f;
        [SerializeField, Min(0f)] private float _movingSpread = 1.2f;
        [SerializeField, Min(0f)] private float _airborneSpread = 3f;
        [SerializeField, Min(0f)] private float _tremorSpread = 2f;
        [SerializeField, Min(0.1f)] private float _tremorBuildUp = 3f;
        [SerializeField, Min(0.1f)] private float _tremorDuration = 4f;

        [Header("Recoil (degrees)")]
        [SerializeField, Min(0f)] private float _recoilPitch = 1.4f;
        [SerializeField, Min(0f)] private float _recoilYaw = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _aimRecoilMultiplier = 0.6f;

        [Header("Pistol-whip when out of ammunition")]
        [SerializeField, Min(0f)] private float _meleeDamage = 25f;
        [SerializeField, Min(0.1f)] private float _meleeRange = 1.6f;
        [SerializeField, Min(0.01f)] private float _meleeRadius = 0.3f;
        [SerializeField, Min(0.1f)] private float _meleeInterval = 0.7f;
        [SerializeField, Min(0f)] private float _meleeImpactDelay = 0.15f;

        [Header("Noise (m)")]
        [SerializeField, Min(0f)] private float _shotNoiseRadius = 80f;
        [SerializeField, Min(0f)] private float _meleeNoiseRadius = 8f;
        [SerializeField, Min(0f)] private float _dryFireNoiseRadius = 3f;

        [Header("Sound")]
        [SerializeField] private AudioClip[] _shotClips = new AudioClip[0];
        [SerializeField] private AudioClip[] _dryFireClips = new AudioClip[0];
        [SerializeField] private AudioClip _magazineOutClip;
        [SerializeField, Min(0f)] private float _magazineOutLeadIn;
        [SerializeField] private AudioClip _magazineInClip;
        [SerializeField, Min(0f)] private float _magazineInLeadIn;
        [SerializeField] private AudioClip _slideReleaseClip;
        [SerializeField] private AudioClip[] _meleeHitClips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _shotVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _handlingVolume = 0.7f;

        /// <summary>Model held in front of the camera. Null uses a placeholder built from boxes.</summary>
        public GameObject ViewModelPrefab => _viewModelPrefab;

        public int MagazineSize => _magazineSize;

        /// <summary>Loose rounds carried besides the loaded magazine: one spare magazine by default.</summary>
        public int StartingReserve => _startingReserve;

        public float MinDamage => _minDamage;
        public float MaxDamage => Mathf.Max(_minDamage, _maxDamage);
        public float Range => _range;

        /// <summary>Shortest time between two shots. The pistol fires once per click.</summary>
        public float FireInterval => _fireInterval;

        public float ReloadDuration => _reloadDuration;

        /// <summary>Extra time to release the slide when reloading an empty pistol.</summary>
        public float EmptyReloadExtra => _emptyReloadExtra;

        /// <summary>Holding reload this long shows the magazine instead of reloading.</summary>
        public float AmmoCheckHoldTime => _ammoCheckHoldTime;

        public float AimTime => _aimTime;
        public float AimFieldOfView => _aimFieldOfView;

        public float HipSpread => _hipSpread;
        public float AimSpread => _aimSpread;

        /// <summary>Extra spread at full heat; heat builds with quick shots.</summary>
        public float HeatSpread => _heatSpread;

        public float HeatPerShot => _heatPerShot;
        public float HeatDecayPerSecond => _heatDecayPerSecond;

        /// <summary>Extra spread when moving at walking speed or faster.</summary>
        public float MovingSpread => _movingSpread;

        public float AirborneSpread => _airborneSpread;

        /// <summary>Extra spread from shaking hands at full tremor, which sprinting builds.</summary>
        public float TremorSpread => _tremorSpread;

        /// <summary>Seconds of sprinting until the hands shake fully.</summary>
        public float TremorBuildUp => _tremorBuildUp;

        /// <summary>Seconds for full tremor to settle after sprinting stops.</summary>
        public float TremorDuration => _tremorDuration;

        public float RecoilPitch => _recoilPitch;
        public float RecoilYaw => _recoilYaw;
        public float AimRecoilMultiplier => _aimRecoilMultiplier;

        public float MeleeDamage => _meleeDamage;
        public float MeleeRange => _meleeRange;
        public float MeleeRadius => _meleeRadius;
        public float MeleeInterval => _meleeInterval;
        public float MeleeImpactDelay => Mathf.Min(_meleeImpactDelay, _meleeInterval);

        public float ShotNoiseRadius => _shotNoiseRadius;
        public float MeleeNoiseRadius => _meleeNoiseRadius;
        public float DryFireNoiseRadius => _dryFireNoiseRadius;

        public AudioClip[] ShotClips => _shotClips;
        public AudioClip[] DryFireClips => _dryFireClips;
        public AudioClip MagazineOutClip => _magazineOutClip;

        /// <summary>Seconds of silence before the sound in <see cref="MagazineOutClip"/>; the clip starts this much early.</summary>
        public float MagazineOutLeadIn => _magazineOutLeadIn;

        public AudioClip MagazineInClip => _magazineInClip;

        /// <summary>Seconds of silence before the sound in <see cref="MagazineInClip"/>; the clip starts this much early.</summary>
        public float MagazineInLeadIn => _magazineInLeadIn;
        public AudioClip SlideReleaseClip => _slideReleaseClip;
        public AudioClip[] MeleeHitClips => _meleeHitClips;
        public float ShotVolume => _shotVolume;
        public float HandlingVolume => _handlingVolume;
    }
}
