using System;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Moves the player's body: walking, sprinting on stamina, crouching, jumping, gravity and
    /// climbing onto obstacles up to <see cref="PlayerMovementSettings.MantleMaxHeight"/>.
    /// The transform sits at the feet. <see cref="PlayerCharacter"/> calls <see cref="Tick"/> once per frame.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class FirstPersonMotor : MonoBehaviour
    {
        private const float GroundStickSpeed = 2f;
        private const float MinLandingSpeed = 1.5f;
        private const float Clearance = 0.05f;
        private const float MinWalkableNormalY = 0.7f;
        private const float MaxSteepFaceNormalY = 0.5f;

        // Things the body cannot pass through when standing up or climbing.
        private const int BlockingMask = GameLayers.WorldMask | GameLayers.EnemyMask;

        private CharacterController _controller;
        private PlayerMovementSettings _settings;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private float _height;
        private bool _crouchWanted;
        private float _timeSinceGrounded = float.MaxValue;
        private float _timeSinceJumpPressed = float.MaxValue;
        private float _stepDistance;
        private bool _groundStateStale;

        private bool _mantling;
        private Vector3 _mantleFrom;
        private Vector3 _mantleTo;
        private float _mantleElapsed;
        private float _mantleDuration;

        /// <summary>Raised when the body lands after a fall, with the fall speed in m/s.</summary>
        public event Action<float> Landed;

        /// <summary>Raised at every footfall: while walking, on landing and at the end of a climb.</summary>
        public event Action Footstep;

        public Stamina Stamina { get; private set; }

        public bool IsGrounded { get; private set; }

        public bool IsSprinting { get; private set; }

        /// <summary>True while the body is lower than standing height, including while getting up.</summary>
        public bool IsCrouching { get; private set; }

        public bool IsMantling => _mantling;

        /// <summary>Actual velocity of the last frame, in m/s.</summary>
        public Vector3 Velocity { get; private set; }

        public float PlanarSpeed => new Vector2(Velocity.x, Velocity.z).magnitude;

        /// <summary>Current eye height above the feet; it follows crouching smoothly.</summary>
        public float EyeHeight => _height - _settings.EyeBelowTop;

        /// <summary>Length of a step at the current gait.</summary>
        public float StepLength => IsCrouching ? _settings.CrouchStepLength : IsSprinting ? _settings.SprintStepLength : _settings.WalkStepLength;

        /// <summary>How far the current step has got, from 0 at a footfall to 1 at the next one.</summary>
        public float StepProgress => Mathf.Clamp01(_stepDistance / StepLength);

        /// <summary>Number of footfalls so far; its parity tells the left foot from the right.</summary>
        public int StepCount { get; private set; }

        public void Initialize(PlayerMovementSettings settings)
        {
            _settings = settings;
            _controller = GetComponent<CharacterController>();
            _controller.radius = settings.Radius;
            _controller.stepOffset = settings.StepOffset;
            _controller.slopeLimit = settings.SlopeLimit;
            _controller.skinWidth = settings.Radius * 0.1f;
            _controller.minMoveDistance = 0f;

            _height = settings.StandingHeight;
            ApplyHeight();

            Stamina = new Stamina(settings.SprintDuration, settings.StaminaRecoveryDuration, settings.StaminaRecoveryDelay, settings.SprintResumeThreshold);
        }

        /// <summary>Puts the body somewhere else at once, standing and at rest.</summary>
        public void Teleport(Vector3 feetPosition, Quaternion rotation)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            _controller.enabled = true;

            _mantling = false;
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _crouchWanted = false;
            _height = _settings.StandingHeight;
            ApplyHeight();
            Velocity = Vector3.zero;

            // The controller keeps reporting where it stood before until it moves again.
            IsGrounded = false;
            _timeSinceGrounded = float.MaxValue;
            _groundStateStale = true;
        }

        /// <summary>
        /// The world has re-centred itself (<c>WorldEvents.OriginShifted</c>): the body moves by
        /// the same offset and keeps its speed, stance and footing, so nothing is felt.
        /// </summary>
        public void Shift(Vector3 offset)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.position += offset;
            _controller.enabled = wasEnabled;
            _mantleFrom += offset;
            _mantleTo += offset;
        }

        /// <summary>
        /// A remote player's body (co-op): the network says where it is and how it moves, nothing
        /// is simulated here. Stance and speed are kept so enemies, footprints and sound read them
        /// the same way as for the local player.
        /// </summary>
        public void ApplyRemote(Vector3 feetPosition, float yaw, Vector3 velocity, bool sprinting, bool crouching)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.SetPositionAndRotation(feetPosition, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = wasEnabled;

            _mantling = false;
            Velocity = velocity;
            IsSprinting = sprinting;
            float height = crouching ? _settings.CrouchHeight : _settings.StandingHeight;
            if (!Mathf.Approximately(height, _height))
            {
                _height = height;
                ApplyHeight();
            }

            IsCrouching = crouching;
            IsGrounded = true;
        }

        // A wet first step costs little. Knee-deep water halves ground speed.
        public static float WadingMultiplier(float depth) => Mathf.Lerp(1f, .5f, depth / .52f);

        public void Tick(in PlayerInputFrame input, float deltaTime)
        {
            if (deltaTime <= 0f || _settings == null)
            {
                return;
            }

            _timeSinceJumpPressed = input.JumpPressed ? 0f : _timeSinceJumpPressed + deltaTime;

            if (_mantling)
            {
                UpdateMantle(deltaTime);
                return;
            }

            bool grounded = _controller.isGrounded && !_groundStateStale;
            _groundStateStale = false;
            _timeSinceGrounded = grounded ? 0f : _timeSinceGrounded + deltaTime;

            UpdateCrouch(input, deltaTime);

            Vector2 move = Vector2.ClampMagnitude(input.Move, 1f);
            bool moving = move.sqrMagnitude > 0.01f;
            bool wantsSprint = input.SprintHeld && move.y > 0.1f && !IsCrouching;
            IsSprinting = wantsSprint && Stamina.CanSprint;
            Stamina.Tick(deltaTime, IsSprinting && grounded && moving);

            float speed = IsCrouching ? _settings.CrouchSpeed : IsSprinting ? _settings.SprintSpeed : _settings.WalkSpeed;
            if (grounded && moving)
                speed *= WadingMultiplier(WorldWater.DepthAt(transform.position));

            if (move.y < 0f)
            {
                speed *= Mathf.Lerp(1f, _settings.BackwardSpeedMultiplier, -move.y);
            }

            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
            float rate = grounded ? (moving ? _settings.GroundAcceleration : _settings.GroundDeceleration) : _settings.AirAcceleration;
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, wish, rate * deltaTime);

            bool jumpBuffered = _timeSinceJumpPressed <= _settings.JumpBufferTime;

            // Jump at an obstacle, or keep pushing forward against it in the air, to climb it.
            if ((jumpBuffered || (!grounded && move.y > 0.5f && _verticalVelocity < 1f)) && TryStartMantle())
            {
                _timeSinceJumpPressed = float.MaxValue;
                return;
            }

            if (jumpBuffered && _timeSinceGrounded <= _settings.CoyoteTime)
            {
                _timeSinceJumpPressed = float.MaxValue;
                if (IsCrouching)
                {
                    _crouchWanted = false;
                }
                else
                {
                    _verticalVelocity = _settings.JumpVelocity;
                    _timeSinceGrounded = float.MaxValue;
                    grounded = false;
                }
            }

            if (grounded && _verticalVelocity <= 0f)
            {
                _verticalVelocity = -GroundStickSpeed;
            }
            else
            {
                _verticalVelocity -= _settings.Gravity * deltaTime;
            }

            float fallSpeed = -_verticalVelocity;
            Vector3 before = transform.position;
            UpdateStepOffset(_planarVelocity * deltaTime);
            CollisionFlags flags = _controller.Move((_planarVelocity + Vector3.up * _verticalVelocity) * deltaTime);
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }

            Velocity = (transform.position - before) / deltaTime;

            // Speed lost against a wall stays lost, so pushing into it does not store momentum.
            var planarActual = new Vector3(Velocity.x, 0f, Velocity.z);
            if (planarActual.sqrMagnitude < _planarVelocity.sqrMagnitude)
            {
                _planarVelocity = planarActual;
            }

            bool nowGrounded = _controller.isGrounded;
            if (nowGrounded && !grounded && fallSpeed >= MinLandingSpeed)
            {
                _stepDistance = 0f;
                Landed?.Invoke(fallSpeed);
                RaiseFootstep();
            }

            IsGrounded = nowGrounded;
            if (nowGrounded)
            {
                AdvanceSteps(planarActual.magnitude * deltaTime);
            }
        }

        private void UpdateCrouch(in PlayerInputFrame input, float deltaTime)
        {
            if (_settings.CrouchToggles)
            {
                if (input.CrouchPressed)
                {
                    _crouchWanted = !_crouchWanted;
                }

                // Sprinting gets you up.
                if (_crouchWanted && input.SprintHeld && input.Move.y > 0.1f)
                {
                    _crouchWanted = false;
                }
            }
            else
            {
                _crouchWanted = input.CrouchHeld;
            }

            float target = _crouchWanted ? _settings.CrouchHeight : _settings.StandingHeight;
            if (target > _height && !HasHeadroom(target))
            {
                target = _height;
            }

            float range = Mathf.Max(0.01f, _settings.StandingHeight - _settings.CrouchHeight);
            _height = Mathf.MoveTowards(_height, target, range / _settings.CrouchTransitionTime * deltaTime);
            ApplyHeight();
            IsCrouching = _height < _settings.StandingHeight - 0.01f;
        }

        private void ApplyHeight()
        {
            _controller.height = _height;
            _controller.center = new Vector3(0f, _height * 0.5f, 0f);
        }

        // The controller lifts the body by the step offset before every move. Under a low beam or
        // a ceiling just above the head that lift hits its edge and stops the body dead, so the
        // lift is dropped whenever the lifted body would not fit where the move ends.
        private void UpdateStepOffset(Vector3 planarMotion)
        {
            float step = _settings.StepOffset;
            float distance = planarMotion.magnitude;
            if (distance > 1e-4f)
            {
                float radius = _controller.radius;
                float skin = _controller.skinWidth;
                Vector3 end = transform.position + planarMotion / distance * (distance + skin);
                Vector3 bottom = end + Vector3.up * (radius + skin + step);
                Vector3 top = end + Vector3.up * (_height - radius + step);
                if (Physics.CheckCapsule(bottom, top, radius + skin, BlockingMask, QueryTriggerInteraction.Ignore))
                {
                    step = 0f;
                }
            }

            _controller.stepOffset = step;
        }

        private bool HasHeadroom(float targetHeight)
        {
            float radius = _controller.radius * 0.95f;
            Vector3 feet = transform.position;
            Vector3 from = feet + Vector3.up * (_height - radius);
            Vector3 to = feet + Vector3.up * (targetHeight - radius);
            return !Physics.CheckCapsule(from, to, radius, BlockingMask, QueryTriggerInteraction.Ignore);
        }

        private bool TryStartMantle()
        {
            if (IsCrouching)
            {
                return false;
            }

            float radius = _controller.radius;
            Vector3 feet = transform.position;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                return false;
            }

            forward.Normalize();

            // A steep face in front of the body, above what a plain step handles.
            Vector3 low = feet + Vector3.up * (_settings.StepOffset + Clearance);
            if (!Physics.Raycast(low, forward, out RaycastHit face, radius + _settings.MantleReach, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                || face.normal.y > MaxSteepFaceNormalY)
            {
                return false;
            }

            // Its top, found from above just past the face. Inside a high wall the ray finds nothing.
            var into = new Vector3(-face.normal.x, 0f, -face.normal.z);
            into = into.sqrMagnitude > 0.01f ? into.normalized : forward;
            Vector3 above = face.point + into * (radius + Clearance);
            above.y = feet.y + _settings.MantleMaxHeight + Clearance;
            if (!Physics.Raycast(above, Vector3.down, out RaycastHit top, _settings.MantleMaxHeight + Clearance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            float height = top.point.y - feet.y;
            if (height < _settings.MantleMinHeight || height > _settings.MantleMaxHeight || top.normal.y < MinWalkableNormalY)
            {
                return false;
            }

            // Room above the head on the way up, and room to stand on top.
            if (Physics.Raycast(feet + Vector3.up * (_height - radius), Vector3.up, height + radius, BlockingMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            Vector3 destination = top.point + Vector3.up * Clearance;
            float checkRadius = radius * 0.95f;
            Vector3 bottomSphere = destination + Vector3.up * (radius + Clearance);
            Vector3 topSphere = destination + Vector3.up * (_settings.StandingHeight - radius);
            if (Physics.CheckCapsule(bottomSphere, topSphere, checkRadius, BlockingMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            _mantling = true;
            _mantleFrom = feet;
            _mantleTo = destination;
            _mantleElapsed = 0f;
            float lowness = Mathf.InverseLerp(_settings.MantleMinHeight, _settings.MantleMaxHeight, height);
            _mantleDuration = _settings.MantleDuration * Mathf.Lerp(0.6f, 1f, lowness);

            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            IsSprinting = false;
            IsGrounded = false;
            _controller.enabled = false;
            return true;
        }

        // Up first, then over the edge, so the body clears the lip before moving onto it.
        private void UpdateMantle(float deltaTime)
        {
            _mantleElapsed += deltaTime;
            float t = Mathf.Clamp01(_mantleElapsed / _mantleDuration);
            float riseProgress = Mathf.Clamp01(t / 0.7f);
            float rise = 1f - (1f - riseProgress) * (1f - riseProgress);
            float advance = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f));

            Vector3 previous = transform.position;
            Vector3 position = Vector3.Lerp(_mantleFrom, _mantleTo, advance);
            position.y = Mathf.Lerp(_mantleFrom.y, _mantleTo.y, rise);
            transform.position = position;
            Velocity = (position - previous) / deltaTime;

            if (t >= 1f)
            {
                _mantling = false;
                _controller.enabled = true;
                _verticalVelocity = -GroundStickSpeed;
                _timeSinceGrounded = 0f;
                _stepDistance = 0f;
                RaiseFootstep();
            }
        }

        private void AdvanceSteps(float distance)
        {
            _stepDistance += distance;
            float length = StepLength;
            if (_stepDistance >= length)
            {
                _stepDistance %= length;
                RaiseFootstep();
            }
        }

        private void RaiseFootstep()
        {
            StepCount++;
            Footstep?.Invoke();
        }
    }
}
