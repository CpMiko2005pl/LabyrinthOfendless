using System;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// The player: a capsule body standing at its feet, a camera at eye height, health and the
    /// components that move them. <see cref="PlayerBootstrap"/> builds it from code when the
    /// world is ready; no part of it lives in a scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCharacter : MonoBehaviour
    {
        public const string ObjectName = "Player";
        public const string CameraObjectName = "PlayerCamera";

        private bool _ownsMovementSettings;
        private bool _ownsHealthSettings;
        private Transform _cameraPivot;

        /// <summary>Raised once a new player is fully built, so other systems can equip or follow it.</summary>
        public static event Action<PlayerCharacter> Spawned;

        /// <summary>The player that exists right now, or null.</summary>
        public static PlayerCharacter Instance { get; private set; }

        public FirstPersonMotor Motor { get; private set; }

        public FirstPersonLook Look { get; private set; }

        public HeadBob HeadBob { get; private set; }

        public Health Health { get; private set; }

        public PlayerDeath Death { get; private set; }

        /// <summary>The player's camera, tagged MainCamera.</summary>
        public Camera Camera { get; private set; }

        public PlayerMovementSettings MovementSettings { get; private set; }

        public PlayerHealthSettings HealthSettings { get; private set; }

        /// <summary>Where input comes from. The Input System by default; tests may set their own.</summary>
        public IPlayerInputSource InputSource { get; set; }

        /// <summary>False ignores input, for menus and scripted moments. The body still falls and settles.</summary>
        public bool ControlEnabled { get; set; } = true;

        /// <summary>
        /// Builds the player standing at <paramref name="feetPosition"/>, facing the yaw of
        /// <paramref name="rotation"/>, with the tuning assets from Resources or their defaults.
        /// </summary>
        public static PlayerCharacter Spawn(Vector3 feetPosition, Quaternion rotation)
        {
            PlayerMovementSettings movement = SettingsAsset.LoadOrDefault<PlayerMovementSettings>(PlayerMovementSettings.ResourceName, out bool ownsMovement);
            PlayerHealthSettings vitals = SettingsAsset.LoadOrDefault<PlayerHealthSettings>(PlayerHealthSettings.ResourceName, out bool ownsVitals);

            var root = new GameObject(ObjectName) { tag = "Player", layer = GameLayers.Player };
            root.transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));

            root.AddComponent<CharacterController>();
            var motor = root.AddComponent<FirstPersonMotor>();
            motor.Initialize(movement);

            Transform pivot = CreateChild("CameraPivot", root.transform);
            pivot.localPosition = new Vector3(0f, motor.EyeHeight, 0f);
            Transform offset = CreateChild("CameraOffset", pivot);
            Transform cameraTransform = CreateChild(CameraObjectName, offset);
            cameraTransform.gameObject.tag = "MainCamera";

            var camera = cameraTransform.gameObject.AddComponent<Camera>();
            camera.fieldOfView = movement.FieldOfView;
            camera.nearClipPlane = movement.NearClipPlane;
            camera.farClipPlane = movement.FarClipPlane;
            cameraTransform.gameObject.AddComponent<AudioListener>();

            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;

            var look = root.AddComponent<FirstPersonLook>();
            look.Initialize(pivot, movement.PitchLimit);

            var headBob = root.AddComponent<HeadBob>();
            headBob.Initialize(motor, movement, offset);

            var health = root.AddComponent<Health>();
            health.Initialize(vitals.MaxHealth);

            root.AddComponent<PlayerFallDamage>().Initialize(motor, health, vitals);

            var death = root.AddComponent<PlayerDeath>();
            death.Initialize(health, vitals, pivot);

            var character = root.AddComponent<PlayerCharacter>();
            character._ownsMovementSettings = ownsMovement;
            character._ownsHealthSettings = ownsVitals;
            character._cameraPivot = pivot;
            character.MovementSettings = movement;
            character.HealthSettings = vitals;
            character.Motor = motor;
            character.Look = look;
            character.HeadBob = headBob;
            character.Health = health;
            character.Death = death;
            character.Camera = camera;
            character.InputSource = new InputSystemPlayerInput(movement.MouseDegreesPerPixel, movement.StickDegreesPerSecond);
            Spawned?.Invoke(character);
            return character;
        }

        /// <summary>Moves the player somewhere else at once, standing, at rest and looking level.</summary>
        public void PlaceAt(Vector3 feetPosition, Quaternion rotation)
        {
            Motor.Teleport(feetPosition, rotation);
            Look.SetPitch(0f);
        }

        private static Transform CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name) { layer = GameLayers.Player };
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private void Awake()
        {
            Instance = this;
        }

        // One place decides the order: turn, then move, then place the camera.
        private void Update()
        {
            float deltaTime = Time.deltaTime;

            if (deltaTime <= 0f) return;

            if (Death.IsDead)
            {
                Motor.Tick(default, deltaTime);
                Death.Tick(deltaTime);
                return;
            }

            PlayerInputFrame input = ControlEnabled && InputSource != null ? InputSource.Read(deltaTime) : default;

            Look.Tick(input);
            Motor.Tick(input, deltaTime);
            _cameraPivot.localPosition = new Vector3(0f, Motor.EyeHeight, 0f);
            HeadBob.Tick(deltaTime);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_ownsMovementSettings && MovementSettings != null)
            {
                Destroy(MovementSettings);
            }

            if (_ownsHealthSettings && HealthSettings != null)
            {
                Destroy(HealthSettings);
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Spawned = null;
        }
    }
}
