using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Entity;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// A tall veiled figure glimpsed at the very edge of sight, standing still down the corridor.
    /// It is Ono's own shape, but only an image: no collider, not on any layer that blocks sight
    /// or bullets, unknown to <see cref="Dread"/> and to the enemies. It is gone the moment the
    /// player turns to look at it, when it leaves the picture, when the player comes close, or
    /// after a few seconds. Never shown while the real Ono is about.
    /// </summary>
    public sealed class PhantomFigure
    {
        private const float Shortest = 45f;
        private const float Longest = 130f;
        private const float MinDistance = 8f;
        private const float MaxDistance = 24f;
        private const float NightMaxDistance = 13f;
        private const float EdgeMargin = 4f;
        private const float EdgeDepth = 7f;
        private const float LookedAtAngle = 14f;
        private const float VanishDistance = 5f;
        private const float MaxSeconds = 7f;
        private const float RetrySeconds = 4f;
        private const int Attempts = 6;
        private const float ChestHeight = 1.5f;
        private const float WallClearance = 1.2f;
        private const float FigureRadius = 0.4f;
        private const int IgnoreRaycastLayer = 2;

        private readonly System.Random _random;
        private OnoFigure _figure;
        private float _next = float.PositiveInfinity;
        private float _shownSeconds;

        public PhantomFigure(int seed)
        {
            _random = new System.Random(seed);
        }

        /// <summary>True while the figure stands in the world.</summary>
        public bool Shown => _figure != null && _figure.gameObject.activeSelf;

        /// <summary>Figures glimpsed since the run began.</summary>
        public int Count { get; private set; }

        /// <summary>How the last one went away, for the log.</summary>
        public string LastVanish { get; private set; } = "none";

        /// <summary>One frame: shows or hides the figure for a sanity of <paramref name="sanity"/>.</summary>
        public void Tick(float deltaTime, float sanity, Camera camera)
        {
            if (Shown)
            {
                _shownSeconds += deltaTime;
                string reason = RealOnoAbout() ? "ono" : VanishReason(camera);
                if (reason != null)
                {
                    Hide(reason);
                }

                return;
            }

            float strength = SanityRules.Figure(sanity);
            if (strength <= 0f || RealOnoAbout())
            {
                _next = float.PositiveInfinity;
                return;
            }

            if (float.IsPositiveInfinity(_next))
            {
                _next = SanityRules.Interval(strength, Shortest, Longest, (float)_random.NextDouble());
                return;
            }

            _next -= deltaTime;
            if (_next > 0f)
            {
                return;
            }

            // A failed placement (walls too close, no ground) tries again shortly.
            _next = TryShow(camera) ? float.PositiveInfinity : RetrySeconds;
        }

        /// <summary>For tools: tries to show the figure now, whatever the sanity; false if no place was found.</summary>
        public bool ShowNow(Camera camera)
        {
            return !Shown && TryShow(camera);
        }

        /// <summary>
        /// True while the real Ono is about (an episode, or its figure in the scene): then no
        /// phantom is shown, and one already standing goes at once rather than beside the real one.
        /// </summary>
        public static bool RealOnoAbout()
        {
            return Dread.EpisodeActive || Dread.FigurePresent;
        }

        /// <summary>Takes the figure away at once.</summary>
        public void Hide(string reason)
        {
            if (Shown)
            {
                _figure.gameObject.SetActive(false);
                LastVanish = reason;
            }
        }

        /// <summary>Moves the figure with the world origin.</summary>
        public void Shift(Vector3 offset)
        {
            if (_figure != null)
            {
                _figure.transform.position += offset;
            }
        }

        /// <summary>Destroys the figure's object.</summary>
        public void Dispose()
        {
            if (_figure != null)
            {
                Object.Destroy(_figure.gameObject);
                _figure = null;
            }
        }

        private string VanishReason(Camera camera)
        {
            if (camera == null)
            {
                return "no camera";
            }

            Vector3 eye = camera.transform.position;
            Vector3 chest = _figure.transform.position + Vector3.up * ChestHeight;
            Vector3 to = chest - eye;
            if (Vector3.Angle(camera.transform.forward, to) < LookedAtAngle)
            {
                return "looked at";
            }

            Vector3 viewport = camera.WorldToViewportPoint(chest);
            if (viewport.z <= 0f || viewport.x < -0.05f || viewport.x > 1.05f)
            {
                return "out of sight";
            }

            Vector3 flat = to;
            flat.y = 0f;
            if (flat.magnitude < VanishDistance)
            {
                return "came close";
            }

            return _shownSeconds > MaxSeconds ? "faded" : null;
        }

        private bool TryShow(Camera camera)
        {
            if (camera == null)
            {
                return false;
            }

            Transform view = camera.transform;
            Vector3 eye = view.position;
            Vector3 forward = view.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                return false;
            }

            forward.Normalize();
            float halfFov = HalfHorizontalFov(camera);
            float far = Mathf.Min(MaxDistance, Mathf.Lerp(MaxDistance, NightMaxDistance, Atmosphere.Darkness), Atmosphere.VisibilityRange * 0.7f);
            if (far < MinDistance)
            {
                return false;
            }

            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                float side = _random.Next(2) == 0 ? -1f : 1f;
                float angle = side * (halfFov - EdgeMargin - (float)_random.NextDouble() * EdgeDepth);
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * forward;
                float distance = Mathf.Lerp(MinDistance, far, (float)_random.NextDouble());
                if (Physics.Raycast(eye, direction, out RaycastHit wall, distance + WallClearance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    distance = wall.distance - WallClearance;
                    if (distance < MinDistance)
                    {
                        continue;
                    }
                }

                Vector3 above = eye + direction * distance + Vector3.up * 1.5f;
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit ground, 6f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                Vector3 feet = ground.point;
                Vector3 chest = feet + Vector3.up * ChestHeight;
                if (Physics.CheckCapsule(feet + Vector3.up * (FigureRadius + 0.05f), feet + Vector3.up * 2.2f, FigureRadius, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ||
                    Physics.Linecast(eye, chest, GameLayers.SightBlockingMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                Show(feet, eye);
                return true;
            }

            return false;
        }

        private void Show(Vector3 feet, Vector3 eye)
        {
            if (_figure == null)
            {
                _figure = Build();
            }

            Vector3 face = eye - feet;
            face.y = 0f;
            _figure.transform.SetPositionAndRotation(feet, face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face) : Quaternion.identity);
            _figure.gameObject.SetActive(true);
            _shownSeconds = 0f;
            Count++;
        }

        // Ono's shape without its body: no collider, and a layer nothing tests against.
        private static OnoFigure Build()
        {
            OnoFigure figure = OnoFigure.Create();
            figure.gameObject.name = "PhantomFigure";
            foreach (Collider collider in figure.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
                Object.Destroy(collider);
            }

            foreach (Transform child in figure.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = IgnoreRaycastLayer;
            }

            return figure;
        }

        private static float HalfHorizontalFov(Camera camera)
        {
            float halfVertical = camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            return Mathf.Atan(Mathf.Tan(halfVertical) * camera.aspect) * Mathf.Rad2Deg;
        }
    }
}
