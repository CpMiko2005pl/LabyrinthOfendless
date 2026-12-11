using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Tuning of walking, sprinting, crouching, jumping, climbing and the camera. The player
    /// loads the asset named <see cref="ResourceName"/> from a Resources folder; while there is
    /// none, the defaults below (DESIGN.md, chapter 4.1) are used.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "Labyrinth/Player Movement Settings")]
    public sealed class PlayerMovementSettings : ScriptableObject
    {
        /// <summary>Name to give the asset, and the name the player passes to Resources.Load.</summary>
        public const string ResourceName = "PlayerMovementSettings";

        [Header("Speed (m/s)")]
        [SerializeField, Min(0f)] private float _walkSpeed = 3.5f;
        [SerializeField, Min(0f)] private float _sprintSpeed = 6f;
        [SerializeField, Min(0f)] private float _crouchSpeed = 1.8f;
        [SerializeField, Range(0.1f, 1f)] private float _backwardSpeedMultiplier = 0.75f;
        [SerializeField, Min(0f)] private float _groundAcceleration = 30f;
        [SerializeField, Min(0f)] private float _groundDeceleration = 40f;
        [SerializeField, Min(0f)] private float _airAcceleration = 5f;

        [Header("Stamina")]
        [SerializeField, Min(0.1f)] private float _sprintDuration = 10f;
        [SerializeField, Min(0.1f)] private float _staminaRecoveryDuration = 8f;
        [SerializeField, Min(0f)] private float _staminaRecoveryDelay = 1f;
        [SerializeField, Range(0f, 1f)] private float _sprintResumeThreshold = 0.25f;

        [Header("Jump and gravity")]
        [SerializeField, Min(0.1f)] private float _gravity = 20f;
        [SerializeField, Min(0f)] private float _jumpHeight = 0.9f;
        [SerializeField, Min(0f)] private float _coyoteTime = 0.12f;
        [SerializeField, Min(0f)] private float _jumpBufferTime = 0.15f;

        [Header("Climbing onto obstacles (m, s)")]
        [SerializeField, Min(0f)] private float _mantleMinHeight = 0.45f;
        [SerializeField, Min(0f)] private float _mantleMaxHeight = 1.5f;
        [SerializeField, Min(0f)] private float _mantleReach = 0.6f;
        [SerializeField, Min(0.05f)] private float _mantleDuration = 0.55f;

        [Header("Body (m)")]
        [SerializeField, Min(0.8f)] private float _standingHeight = 1.8f;
        [SerializeField, Min(0.8f)] private float _crouchHeight = 1.15f;
        [SerializeField, Range(0.1f, 0.4f)] private float _radius = 0.35f;
        [SerializeField, Min(0f)] private float _eyeBelowTop = 0.15f;
        [SerializeField, Min(0.01f)] private float _crouchTransitionTime = 0.2f;
        [SerializeField, Min(0f)] private float _stepOffset = 0.4f;
        [SerializeField, Range(0f, 89f)] private float _slopeLimit = 45f;
        [SerializeField] private bool _crouchToggles = true;

        [Header("Camera")]
        [SerializeField, Range(40f, 100f)] private float _fieldOfView = 70f;
        [SerializeField, Min(0.01f)] private float _nearClipPlane = 0.05f;
        [SerializeField, Min(10f)] private float _farClipPlane = 1500f;
        [SerializeField, Min(0f)] private float _mouseDegreesPerPixel = 0.1f;
        [SerializeField, Min(0f)] private float _stickDegreesPerSecond = 160f;
        [SerializeField, Range(0f, 89f)] private float _pitchLimit = 85f;

        [Header("Head bob (m, degrees)")]
        [SerializeField, Min(0.1f)] private float _walkStepLength = 1.1f;
        [SerializeField, Min(0.1f)] private float _sprintStepLength = 1.6f;
        [SerializeField, Min(0.1f)] private float _crouchStepLength = 0.65f;
        [SerializeField, Min(0f)] private float _walkBobAmplitude = 0.035f;
        [SerializeField, Min(0f)] private float _sprintBobAmplitude = 0.06f;
        [SerializeField, Min(0f)] private float _crouchBobAmplitude = 0.02f;
        [SerializeField, Min(0f)] private float _bobRollDegrees = 0.6f;
        [SerializeField, Min(0f)] private float _landingDipPerFallSpeed = 0.08f;
        [SerializeField, Min(0f)] private float _maxLandingDipSpeed = 1.5f;

        public float WalkSpeed => _walkSpeed;
        public float SprintSpeed => _sprintSpeed;
        public float CrouchSpeed => _crouchSpeed;
        public float BackwardSpeedMultiplier => _backwardSpeedMultiplier;
        public float GroundAcceleration => _groundAcceleration;
        public float GroundDeceleration => _groundDeceleration;
        public float AirAcceleration => _airAcceleration;

        /// <summary>Seconds of sprinting on full stamina.</summary>
        public float SprintDuration => _sprintDuration;

        /// <summary>Seconds to refill stamina from empty, after the delay.</summary>
        public float StaminaRecoveryDuration => _staminaRecoveryDuration;

        public float StaminaRecoveryDelay => _staminaRecoveryDelay;
        public float SprintResumeThreshold => _sprintResumeThreshold;

        public float Gravity => _gravity;
        public float JumpHeight => _jumpHeight;
        public float CoyoteTime => _coyoteTime;
        public float JumpBufferTime => _jumpBufferTime;

        /// <summary>Take-off speed that lifts the feet exactly <see cref="JumpHeight"/>.</summary>
        public float JumpVelocity => Mathf.Sqrt(2f * _gravity * _jumpHeight);

        /// <summary>Lowest obstacle, measured from the feet, that is climbed rather than stepped over.</summary>
        public float MantleMinHeight => _mantleMinHeight;

        /// <summary>Highest obstacle, measured from the feet, that can be climbed.</summary>
        public float MantleMaxHeight => _mantleMaxHeight;

        /// <summary>How far in front of the body an obstacle may be and still be climbed.</summary>
        public float MantleReach => _mantleReach;

        /// <summary>Duration of a climb onto the highest obstacle; lower ones are quicker.</summary>
        public float MantleDuration => _mantleDuration;

        public float StandingHeight => _standingHeight;
        public float CrouchHeight => Mathf.Min(_crouchHeight, _standingHeight);
        public float Radius => _radius;

        /// <summary>Distance from the top of the head down to the eyes.</summary>
        public float EyeBelowTop => _eyeBelowTop;

        public float StandingEyeHeight => _standingHeight - _eyeBelowTop;
        public float CrouchEyeHeight => CrouchHeight - _eyeBelowTop;
        public float CrouchTransitionTime => _crouchTransitionTime;
        public float StepOffset => Mathf.Min(_stepOffset, CrouchHeight - 2f * _radius);
        public float SlopeLimit => _slopeLimit;

        /// <summary>True: the crouch key toggles. False: crouch only while it is held.</summary>
        public bool CrouchToggles => _crouchToggles;

        public float FieldOfView => _fieldOfView;
        public float NearClipPlane => _nearClipPlane;
        public float FarClipPlane => _farClipPlane;
        public float MouseDegreesPerPixel => _mouseDegreesPerPixel;
        public float StickDegreesPerSecond => _stickDegreesPerSecond;
        public float PitchLimit => _pitchLimit;

        public float WalkStepLength => _walkStepLength;
        public float SprintStepLength => _sprintStepLength;
        public float CrouchStepLength => _crouchStepLength;
        public float WalkBobAmplitude => _walkBobAmplitude;
        public float SprintBobAmplitude => _sprintBobAmplitude;
        public float CrouchBobAmplitude => _crouchBobAmplitude;

        /// <summary>Camera roll at the widest sideways sway of a sprint.</summary>
        public float BobRollDegrees => _bobRollDegrees;

        /// <summary>Downward camera speed (m/s) given on landing per m/s of fall speed.</summary>
        public float LandingDipPerFallSpeed => _landingDipPerFallSpeed;

        public float MaxLandingDipSpeed => _maxLandingDipSpeed;

        /// <summary>
        /// The asset from Resources if there is one, otherwise a new instance with the defaults.
        /// <paramref name="isNewInstance"/> tells the caller it owns the instance and should destroy it.
        /// </summary>
        public static PlayerMovementSettings LoadOrDefault(out bool isNewInstance)
        {
            var settings = Resources.Load<PlayerMovementSettings>(ResourceName);
            isNewInstance = settings == null;
            if (isNewInstance)
            {
                settings = CreateInstance<PlayerMovementSettings>();
                settings.name = ResourceName + " (defaults)";
                settings.hideFlags = HideFlags.DontSave;
            }

            return settings;
        }
    }
}
