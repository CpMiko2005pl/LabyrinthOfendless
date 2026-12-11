using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// The player: a capsule body standing at its feet, a camera at eye height and the
    /// components that move them. <see cref="PlayerBootstrap"/> builds it from code when the
    /// world is ready; no part of it lives in a scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerCharacter : MonoBehaviour
    {
        public const string ObjectName = "Player";
        public const string CameraObjectName = "PlayerCamera";

        private PlayerMovementSettings _settings;
        private bool _ownsSettings;
        private Transform _cameraPivot;

        /// <summary>The player that exists right now, or null.</summary>
        public static PlayerCharacter Instance { get; private set; }

        public FirstPersonMotor Motor { get; private set; }

        public FirstPersonLook Look { get; private set; }

        public HeadBob HeadBob { get; private set; }

        /// <summary>The player's camera, tagged MainCamera.</summary>
        public Camera Camera { get; private set; }

        public PlayerMovementSettings Settings => _settings;

        /// <summary>Where input comes from. The Input System by default; tests may set their own.</summary>
        public IPlayerInputSource InputSource { get; set; }

        /// <summary>
        /// Builds the player standing at <paramref name="feetPosition"/>, facing the yaw of
        /// <paramref name="rotation"/>. With <paramref name="ownsSettings"/> the player destroys
        /// the settings instance together with itself.
        /// </summary>
        public static PlayerCharacter Spawn(Vector3 feetPosition, Quaternion rotation, PlayerMovementSettings settings, bool ownsSettings)
        {
            var root = new GameObject(ObjectName) { tag = "Player", layer = GameLayers.Player };
            root.transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));

            root.AddComponent<CharacterController>();
            var motor = root.AddComponent<FirstPersonMotor>();
            motor.Initialize(settings);

            Transform pivot = CreateChild("CameraPivot", root.transform);
            pivot.localPosition = new Vector3(0f, motor.EyeHeight, 0f);
            Transform offset = CreateChild("CameraOffset", pivot);
            Transform cameraTransform = CreateChild(CameraObjectName, offset);
            cameraTransform.gameObject.tag = "MainCamera";

            var camera = cameraTransform.gameObject.AddComponent<Camera>();
            camera.fieldOfView = settings.FieldOfView;
            camera.nearClipPlane = settings.NearClipPlane;
            camera.farClipPlane = settings.FarClipPlane;
            cameraTransform.gameObject.AddComponent<AudioListener>();

            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.TemporalAntiAliasing;

            var look = root.AddComponent<FirstPersonLook>();
            look.Initialize(pivot, settings.PitchLimit);

            var headBob = root.AddComponent<HeadBob>();
            headBob.Initialize(motor, settings, offset);

            var character = root.AddComponent<PlayerCharacter>();
            character._settings = settings;
            character._ownsSettings = ownsSettings;
            character._cameraPivot = pivot;
            character.Motor = motor;
            character.Look = look;
            character.HeadBob = headBob;
            character.Camera = camera;
            character.InputSource = new InputSystemPlayerInput(settings.MouseDegreesPerPixel, settings.StickDegreesPerSecond);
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
            PlayerInputFrame input = InputSource != null ? InputSource.Read(deltaTime) : default;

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

            if (_ownsSettings && _settings != null)
            {
                Destroy(_settings);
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
