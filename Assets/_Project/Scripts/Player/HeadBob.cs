using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Sways the camera in step with the footfalls reported by <see cref="FirstPersonMotor"/>
    /// and dips it on landing. It moves only its target, the camera offset under the pitch pivot.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeadBob : MonoBehaviour
    {
        private const float AmplitudeSharpness = 8f;
        private const float LandingStiffness = 120f;
        private const float LandingDamping = 16f;
        private const float MaxLandingOffset = 0.25f;
        private const float MaxDeltaTime = 0.05f;

        private FirstPersonMotor _motor;
        private PlayerMovementSettings _settings;
        private Transform _target;
        private float _amplitude;
        private float _landingOffset;
        private float _landingVelocity;

        public void Initialize(FirstPersonMotor motor, PlayerMovementSettings settings, Transform target)
        {
            _motor = motor;
            _settings = settings;
            _target = target;
            _motor.Landed += OnLanded;
        }

        public void Tick(float deltaTime)
        {
            if (_motor == null || deltaTime <= 0f)
            {
                return;
            }

            deltaTime = Mathf.Min(deltaTime, MaxDeltaTime);

            float targetAmplitude = 0f;
            if (_motor.IsGrounded)
            {
                float gaitSpeed;
                float gaitAmplitude;
                if (_motor.IsCrouching)
                {
                    gaitSpeed = _settings.CrouchSpeed;
                    gaitAmplitude = _settings.CrouchBobAmplitude;
                }
                else if (_motor.IsSprinting)
                {
                    gaitSpeed = _settings.SprintSpeed;
                    gaitAmplitude = _settings.SprintBobAmplitude;
                }
                else
                {
                    gaitSpeed = _settings.WalkSpeed;
                    gaitAmplitude = _settings.WalkBobAmplitude;
                }

                targetAmplitude = gaitAmplitude * Mathf.Clamp01(_motor.PlanarSpeed / Mathf.Max(0.1f, gaitSpeed));
            }

            _amplitude = Mathf.Lerp(_amplitude, targetAmplitude, 1f - Mathf.Exp(-AmplitudeSharpness * deltaTime));

            // Lowest at every footfall; one sideways swing for every two steps.
            float step = _motor.StepProgress;
            float vertical = -Mathf.Cos(step * 2f * Mathf.PI) * _amplitude;
            float sideways = Mathf.Sin((_motor.StepCount + step) * Mathf.PI) * _amplitude * 0.5f;

            _landingVelocity += (-LandingStiffness * _landingOffset - LandingDamping * _landingVelocity) * deltaTime;
            _landingOffset = Mathf.Clamp(_landingOffset + _landingVelocity * deltaTime, -MaxLandingOffset, MaxLandingOffset);

            float rollPerMetre = _settings.BobRollDegrees / Mathf.Max(0.001f, _settings.SprintBobAmplitude * 0.5f);
            // The ground shakes while the labyrinth shifts (Core.WorldTremor, published by the world).
            Vector3 tremor = LabyrinthOfEndless.Core.WorldTremor.CameraOffset(Time.time, out float tremorRoll);
            _target.localPosition = new Vector3(sideways, vertical + _landingOffset, 0f) + tremor;
            _target.localRotation = Quaternion.Euler(0f, 0f, -sideways * rollPerMetre + tremorRoll);
        }

        private void OnLanded(float fallSpeed)
        {
            _landingVelocity -= Mathf.Min(fallSpeed * _settings.LandingDipPerFallSpeed, _settings.MaxLandingDipSpeed);
        }

        private void OnDestroy()
        {
            if (_motor != null)
            {
                _motor.Landed -= OnLanded;
            }
        }
    }
}
