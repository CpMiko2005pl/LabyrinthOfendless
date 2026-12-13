using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// A player: a capsule body standing at its feet, an eye point, health and the components
    /// that move them. <see cref="PlayerBootstrap"/> builds the local one from code when the
    /// world is ready; no part of it lives in a scene.
    /// <para>
    /// Co-op (<c>docs/multiplayer.md</c>): <see cref="SpawnRemote"/> builds a remote player, a
    /// body without camera, input or HUD that the network places with <see cref="ApplyRemotePose"/>.
    /// <see cref="Instance"/> and <see cref="Spawned"/> stay the local player's; world systems
    /// that must see everyone use <see cref="All"/> or <see cref="Core.WorldPlayers"/>.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCharacter : MonoBehaviour, IWorldPlayer
    {
        public const string ObjectName = "Player";
        public const string RemoteObjectName = "RemotePlayer";
        public const string CameraObjectName = "PlayerCamera";

        private static readonly List<PlayerCharacter> Everyone = new List<PlayerCharacter>(WorldPlayers.MaxPlayers);

        private bool _ownsMovementSettings;
        private bool _ownsHealthSettings;
        private Transform _cameraPivot;
        private bool _registered;

        /// <summary>Raised once the local player is fully built, so other systems can equip or follow it.</summary>
        public static event Action<PlayerCharacter> Spawned;

        /// <summary>Raised once a remote player's body is built (co-op).</summary>
        public static event Action<PlayerCharacter> RemoteSpawned;

        /// <summary>The local player that exists right now, or null.</summary>
        public static PlayerCharacter Instance { get; private set; }

        /// <summary>Every player body on this computer, the local one included.</summary>
        public static IReadOnlyList<PlayerCharacter> All => Everyone;

        public FirstPersonMotor Motor { get; private set; }

        public FirstPersonLook Look { get; private set; }

        public HeadBob HeadBob { get; private set; }

        public Health Health { get; private set; }

        public PlayerDeath Death { get; private set; }

        /// <summary>The local player's camera, tagged MainCamera; null for a remote player.</summary>
        public Camera Camera { get; private set; }

        /// <summary>The eye point: the camera for the local player, the head for a remote one.</summary>
        public Transform Eye { get; private set; }

        public PlayerMovementSettings MovementSettings { get; private set; }

        public PlayerHealthSettings HealthSettings { get; private set; }

        /// <summary>Where input comes from. The Input System by default; tests may set their own. Null for a remote player.</summary>
        public IPlayerInputSource InputSource { get; set; }

        /// <summary>False ignores input, for menus and scripted moments. The body still falls and settles.</summary>
        public bool ControlEnabled { get; set; } = true;

        /// <summary>True for the player at this computer.</summary>
        public bool IsLocal { get; private set; }

        /// <summary>Session number of this player: 0 for the host or the only player.</summary>
        public int PlayerId { get; private set; }

        public bool IsAlive => Health != null && !Health.IsDead;

        public Vector3 FeetPosition => transform.position;

        public Vector3 EyePosition => Eye != null ? Eye.position : transform.position + Vector3.up * 1.6f;

        public Vector3 LookDirection => Eye != null ? Eye.forward : transform.forward;

        /// <summary>
        /// Builds the local player standing at <paramref name="feetPosition"/>, facing the yaw of
        /// <paramref name="rotation"/>, with the tuning assets from Resources or their defaults.
        /// </summary>
        public static PlayerCharacter Spawn(Vector3 feetPosition, Quaternion rotation)
        {
            PlayerCharacter character = Build(feetPosition, rotation, true, 0);
            Spawned?.Invoke(character);
            return character;
        }

        /// <summary>
        /// Builds a remote player's body (co-op): collider, health and stance, no camera, no audio
        /// listener, no input. It does not move by itself; the network calls <see cref="ApplyRemotePose"/>.
        /// </summary>
        public static PlayerCharacter SpawnRemote(Vector3 feetPosition, Quaternion rotation, int playerId)
        {
            PlayerCharacter character = Build(feetPosition, rotation, false, playerId);
            RemoteSpawned?.Invoke(character);
            return character;
        }

        private static PlayerCharacter Build(Vector3 feetPosition, Quaternion rotation, bool local, int playerId)
        {
            PlayerMovementSettings movement = SettingsAsset.LoadOrDefault<PlayerMovementSettings>(PlayerMovementSettings.ResourceName, out bool ownsMovement);
            PlayerHealthSettings vitals = SettingsAsset.LoadOrDefault<PlayerHealthSettings>(PlayerHealthSettings.ResourceName, out bool ownsVitals);

            var root = new GameObject(local ? ObjectName : RemoteObjectName + playerId) { tag = "Player", layer = GameLayers.Player };
            root.transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));

            root.AddComponent<CharacterController>();
            var motor = root.AddComponent<FirstPersonMotor>();
            motor.Initialize(movement);

            Transform pivot = CreateChild("CameraPivot", root.transform);
            pivot.localPosition = new Vector3(0f, motor.EyeHeight, 0f);
            Transform offset = CreateChild("CameraOffset", pivot);
            Transform eye = offset;
            Camera camera = null;
            if (local)
            {
                Transform cameraTransform = CreateChild(CameraObjectName, offset);
                cameraTransform.gameObject.tag = "MainCamera";

                camera = cameraTransform.gameObject.AddComponent<Camera>();
                camera.fieldOfView = movement.FieldOfView;
                camera.nearClipPlane = movement.NearClipPlane;
                camera.farClipPlane = movement.FarClipPlane;
                PlayerBootstrap.AttachListener(cameraTransform);

                UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;
                eye = cameraTransform;
            }

            var look = root.AddComponent<FirstPersonLook>();
            look.Initialize(pivot, movement.PitchLimit);

            var headBob = root.AddComponent<HeadBob>();
            headBob.Initialize(motor, movement, offset);

            var health = root.AddComponent<Health>();
            health.Initialize(vitals.MaxHealth);

            // Falls are judged where the body is simulated: on the remote player's own computer.
            if (local)
            {
                root.AddComponent<PlayerFallDamage>().Initialize(motor, health, vitals);
            }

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
            character.Eye = eye;
            character.IsLocal = local;
            character.PlayerId = playerId;
            character.ControlEnabled = local;
            character.InputSource = local ? new InputSystemPlayerInput(movement.MouseDegreesPerPixel, movement.StickDegreesPerSecond) : null;
            character.Register();
            return character;
        }

        /// <summary>Moves the player somewhere else at once, standing, at rest and looking level.</summary>
        public void PlaceAt(Vector3 feetPosition, Quaternion rotation)
        {
            Motor.Teleport(feetPosition, rotation);
            Look.SetPitch(0f);
        }

        /// <summary>
        /// Places a remote player where the network says they are (scene position of this computer).
        /// Ignored for the local player, whose body is simulated here.
        /// </summary>
        public void ApplyRemotePose(Vector3 feetPosition, float yaw, float pitch, Vector3 velocity, bool sprinting, bool crouching)
        {
            if (IsLocal)
            {
                return;
            }

            Motor.ApplyRemote(feetPosition, yaw, velocity, sprinting, crouching);
            Look.SetPitch(pitch);
            _cameraPivot.localPosition = new Vector3(0f, Motor.EyeHeight, 0f);
        }

        private static Transform CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name) { layer = GameLayers.Player };
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private void Register()
        {
            if (_registered)
            {
                return;
            }

            _registered = true;
            if (IsLocal)
            {
                Instance = this;
            }

            Everyone.Add(this);
            WorldPlayers.Register(this);
        }

        private void Unregister()
        {
            if (!_registered)
            {
                return;
            }

            _registered = false;
            if (Instance == this)
            {
                Instance = null;
            }

            Everyone.Remove(this);
            WorldPlayers.Unregister(this);
        }

        // One place decides the order: turn, then move, then place the camera.
        private void Update()
        {
            float deltaTime = Time.deltaTime;

            if (deltaTime <= 0f) return;

            if (!IsLocal)
            {
                // The network moves the body; only the fall of the view after death plays here.
                if (Death.IsDead)
                {
                    Death.Tick(deltaTime);
                }

                return;
            }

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
            Unregister();

            if (_ownsMovementSettings && MovementSettings != null)
            {
                Destroy(MovementSettings);
            }

            if (_ownsHealthSettings && HealthSettings != null)
            {
                Destroy(HealthSettings);
            }
        }

        /// <summary>Destroys a body at once and takes it off the registers (edit-mode tests, where OnDestroy does not run).</summary>
        public void DestroyNow()
        {
            Unregister();
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                if (_ownsMovementSettings && MovementSettings != null) DestroyImmediate(MovementSettings);
                if (_ownsHealthSettings && HealthSettings != null) DestroyImmediate(HealthSettings);
                DestroyImmediate(gameObject);
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Spawned = null;
            RemoteSpawned = null;
            Everyone.Clear();
        }
    }
}
