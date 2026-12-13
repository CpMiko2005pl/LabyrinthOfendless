using System;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;
using Random = UnityEngine.Random;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// The pistol in the player's hand: single shots, aiming down the sights, recoil, reloading,
    /// a held reload key that shows the magazine, and a pistol-whip once every round is gone.
    /// It lives on the player object; <see cref="PistolViewModel"/> shows it and <see cref="PistolAudio"/> voices it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PistolController : MonoBehaviour
    {
        private const int ShotMask = GameLayers.BulletMask & ~GameLayers.PlayerMask;
        private const int MeleeMask = GameLayers.WorldMask | GameLayers.EnemyMask;
        /// <summary>Point of a reload, from 0 to 1, at which the old magazine comes out.</summary>
        public const float MagazineOutAt = 0.3f;

        /// <summary>Point of a reload, from 0 to 1, at which the new magazine goes in and the rounds move.</summary>
        public const float MagazineInAt = 0.65f;

        private const float SlideReleaseAt = 0.85f;
        private const float TapAmmoCheckDuration = 1f;

        private PlayerCharacter _player;
        private bool _ownsConfig;
        private Camera _camera;
        public float BaseFieldOfView { get; set; }
        private float _cooldown;
        private float _aim;
        private float _reloadElapsed = -1f;
        private float _reloadDuration;
        private bool _reloadFromEmpty;
        private bool _magazineOut;
        private bool _magazineIn;
        private bool _slideReleased;
        private bool _reloadKeyDown;
        private float _reloadKeyHeld;
        private float _ammoCheckTimer;
        private float _meleeElapsed = -1f;
        private bool _meleeResolved;

        public event Action<ShotResult> Fired;

        /// <summary>The trigger was pulled on an empty magazine while rounds remain in reserve.</summary>
        public event Action DryFired;

        public event Action ReloadStarted;

        public event Action MagazineRemoved;

        /// <summary>The new magazine is in; the rounds have moved.</summary>
        public event Action MagazineInserted;

        /// <summary>The slide went forward at the end of a reload from empty.</summary>
        public event Action SlideReleased;

        public event Action ReloadFinished;

        public event Action MeleeSwung;

        public event Action<Collider> MeleeHit;

        /// <summary>The pistol of the current player, or null.</summary>
        public static PistolController Instance { get; private set; }

        public PistolConfig Config { get; private set; }

        public PistolAmmo Ammo { get; private set; }

        public PistolAccuracy Accuracy { get; private set; }

        public PistolViewModel ViewModel { get; private set; }

        /// <summary>Where input comes from. The Input System by default; tests may set their own.</summary>
        public IPistolInputSource InputSource { get; set; }

        /// <summary>0 from the hip, 1 down the sights.</summary>
        public float AimAmount => _aim;

        public bool IsAiming => _aim > 0.5f;

        public bool IsReloading => _reloadElapsed >= 0f;

        /// <summary>Length of the current or last reload; longer from empty.</summary>
        public float CurrentReloadDuration => _reloadDuration;

        /// <summary>0 to 1 through the current reload, 0 when not reloading.</summary>
        public float ReloadProgress => IsReloading ? Mathf.Clamp01(_reloadElapsed / _reloadDuration) : 0f;

        /// <summary>The current or last reload started with an empty magazine, so it ends by releasing the slide.</summary>
        public bool IsReloadingFromEmpty => _reloadFromEmpty;

        /// <summary>True while the player looks at the magazine; the HUD shows the rounds left.</summary>
        public bool IsCheckingAmmo => !IsReloading && ((_reloadKeyDown && _reloadKeyHeld >= Config.AmmoCheckHoldTime) || _ammoCheckTimer > 0f);

        public bool IsMeleeing => _meleeElapsed >= 0f;

        /// <summary>0 to 1 through the current pistol-whip, 0 when not swinging.</summary>
        public float MeleeProgress => IsMeleeing ? Mathf.Clamp01(_meleeElapsed / Config.MeleeInterval) : 0f;

        /// <summary>Spread cone half-angle in degrees right now; the HUD may show it.</summary>
        public float CurrentSpread { get; private set; }

        /// <summary>Gives <paramref name="player"/> the pistol, with the config from Resources or the defaults.</summary>
        public static PistolController Equip(PlayerCharacter player)
        {
            var config = Resources.Load<PistolConfig>(PistolConfig.ResourcePath);
            bool ownsConfig = config == null;
            if (ownsConfig)
            {
                config = ScriptableObject.CreateInstance<PistolConfig>();
                config.name = "PistolConfig (defaults)";
                config.hideFlags = HideFlags.DontSave;
            }

            var pistol = player.gameObject.AddComponent<PistolController>();
            pistol.Initialize(player, config, ownsConfig);
            return pistol;
        }

        private void Initialize(PlayerCharacter player, PistolConfig config, bool ownsConfig)
        {
            _player = player;
            _ownsConfig = ownsConfig;
            _camera = player.Camera;
            BaseFieldOfView = _camera.fieldOfView;
            Config = config;
            Ammo = new PistolAmmo(config.MagazineSize, config.MagazineSize, config.StartingReserve);
            Accuracy = new PistolAccuracy(config);
            InputSource = new InputSystemPistolInput();
            ViewModel = PistolViewModel.Create(this, player);
            ViewModel.gameObject.AddComponent<PistolAudio>().Initialize(this);
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f || _player == null)
            {
                return;
            }

            bool canAct = _player.ControlEnabled && !_player.Death.IsDead;
            PistolInputFrame input = canAct && InputSource != null ? InputSource.Read() : default;

            FirstPersonMotor motor = _player.Motor;
            Accuracy.Tick(deltaTime, motor.IsSprinting);
            _cooldown = Mathf.Max(0f, _cooldown - deltaTime);
            _ammoCheckTimer = Mathf.Max(0f, _ammoCheckTimer - deltaTime);

            UpdateReloadKey(input, deltaTime);
            UpdateReload(deltaTime);
            UpdateMelee(deltaTime);

            bool wantsAim = input.AimHeld && !IsReloading && !IsMeleeing && !IsCheckingAmmo && !motor.IsSprinting;
            _aim = Mathf.MoveTowards(_aim, wantsAim ? 1f : 0f, deltaTime / Config.AimTime);
            float aimBlend = Mathf.SmoothStep(0f, 1f, _aim);
            _camera.fieldOfView = Mathf.Lerp(BaseFieldOfView, Config.AimFieldOfView, aimBlend);

            float moveFactor = motor.PlanarSpeed / Mathf.Max(0.1f, _player.MovementSettings.WalkSpeed);
            CurrentSpread = Accuracy.Spread(aimBlend, moveFactor, !motor.IsGrounded);

            if (input.FirePressed)
            {
                TryFire();
            }
        }

        private void TryFire()
        {
            if (_cooldown > 0f || IsReloading || IsMeleeing || IsCheckingAmmo)
            {
                return;
            }

            if (Ammo.Loaded > 0)
            {
                Fire();
            }
            else if (Ammo.Reserve > 0)
            {
                _cooldown = Config.FireInterval;
                Noise.Emit(_camera.transform.position, Config.DryFireNoiseRadius, gameObject);
                DryFired?.Invoke();
            }
            else
            {
                StartMelee();
            }
        }

        private void Fire()
        {
            Ammo.TryUseRound();
            _cooldown = Config.FireInterval;

            Transform view = _camera.transform;
            Vector3 direction = PistolAccuracy.Deviate(view.forward, view.up, view.right, CurrentSpread, Random.value, Random.value);
            bool hitSomething = Physics.Raycast(view.position, direction, out RaycastHit hit, Config.Range, ShotMask, QueryTriggerInteraction.Ignore);
            bool hitDamageable = hitSomething && Damage.TryApply(
                hit.collider,
                new DamageInfo(Random.Range(Config.MinDamage, Config.MaxDamage), DamageKind.Bullet, hit.point, direction, gameObject));

            Accuracy.OnShot();
            float recoil = Mathf.Lerp(1f, Config.AimRecoilMultiplier, _aim);
            _player.Look.AddRotation(Random.Range(-Config.RecoilYaw, Config.RecoilYaw) * recoil, Config.RecoilPitch * recoil);

            Noise.Emit(view.position, Config.ShotNoiseRadius, gameObject);
            Fired?.Invoke(new ShotResult(view.position, direction, hitSomething, hit, hitDamageable));
        }

        private void UpdateReloadKey(in PistolInputFrame input, float deltaTime)
        {
            if (input.ReloadPressed)
            {
                _reloadKeyDown = true;
                _reloadKeyHeld = 0f;
            }

            if (!_reloadKeyDown)
            {
                return;
            }

            if (input.ReloadHeld)
            {
                _reloadKeyHeld += deltaTime;
                return;
            }

            // Released: a tap reloads, a hold only looked at the magazine.
            bool wasHold = _reloadKeyHeld >= Config.AmmoCheckHoldTime;
            _reloadKeyDown = false;
            if (!wasHold && !TryStartReload() && !IsReloading)
            {
                _ammoCheckTimer = TapAmmoCheckDuration;
            }
        }

        private bool TryStartReload()
        {
            if (IsReloading || IsMeleeing || !Ammo.CanReload)
            {
                return false;
            }

            _reloadFromEmpty = Ammo.Loaded == 0;
            _reloadDuration = Config.ReloadDuration + (_reloadFromEmpty ? Config.EmptyReloadExtra : 0f);
            _reloadElapsed = 0f;
            _magazineOut = false;
            _magazineIn = false;
            _slideReleased = false;
            _ammoCheckTimer = 0f;
            ReloadStarted?.Invoke();
            return true;
        }

        private void UpdateReload(float deltaTime)
        {
            if (!IsReloading)
            {
                return;
            }

            _reloadElapsed += deltaTime;
            float progress = _reloadElapsed / _reloadDuration;

            if (!_magazineOut && progress >= MagazineOutAt)
            {
                _magazineOut = true;
                MagazineRemoved?.Invoke();
            }

            if (!_magazineIn && progress >= MagazineInAt)
            {
                _magazineIn = true;
                Ammo.Reload();
                MagazineInserted?.Invoke();
            }

            if (_reloadFromEmpty && !_slideReleased && progress >= SlideReleaseAt)
            {
                _slideReleased = true;
                SlideReleased?.Invoke();
            }

            if (progress >= 1f)
            {
                _reloadElapsed = -1f;
                ReloadFinished?.Invoke();
            }
        }

        private void StartMelee()
        {
            _meleeElapsed = 0f;
            _meleeResolved = false;
            _cooldown = Config.MeleeInterval;
            MeleeSwung?.Invoke();
        }

        private void UpdateMelee(float deltaTime)
        {
            if (!IsMeleeing)
            {
                return;
            }

            _meleeElapsed += deltaTime;
            if (!_meleeResolved && _meleeElapsed >= Config.MeleeImpactDelay)
            {
                _meleeResolved = true;
                Transform view = _camera.transform;
                if (Physics.SphereCast(view.position, Config.MeleeRadius, view.forward, out RaycastHit hit, Config.MeleeRange, MeleeMask, QueryTriggerInteraction.Ignore))
                {
                    Damage.TryApply(hit.collider, new DamageInfo(Config.MeleeDamage, DamageKind.Melee, hit.point, view.forward, gameObject));
                    Noise.Emit(hit.point, Config.MeleeNoiseRadius, gameObject);
                    MeleeHit?.Invoke(hit.collider);
                }
            }

            if (_meleeElapsed >= Config.MeleeInterval)
            {
                _meleeElapsed = -1f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_ownsConfig && Config != null)
            {
                Destroy(Config);
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
    }
}
