using UnityEngine;
using UnityEngine.InputSystem;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// A free camera for looking at the generated world before the player exists.
    /// WASD moves, holding the right mouse button looks around, Shift is fast, Q and E go
    /// down and up. It removes itself as soon as another enabled MainCamera appears.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PreviewFlyCamera : MonoBehaviour
    {
        public const string ObjectName = "PreviewCamera";

        [SerializeField] private float _speed = 8f;
        [SerializeField] private float _fastMultiplier = 5f;
        [SerializeField] private float _lookSensitivity = 0.12f;

        private static Camera[] s_cameras = new Camera[8];

        private Camera _camera;

        /// <summary>Creates the preview camera at an eye position.</summary>
        public static PreviewFlyCamera Create(Vector3 eyePosition, Quaternion rotation)
        {
            var cameraObject = new GameObject(ObjectName) { tag = "MainCamera" };
            cameraObject.transform.SetPositionAndRotation(eyePosition, rotation);

            var camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 1500f;
            camera.fieldOfView = 70f;

            cameraObject.AddComponent<AudioListener>();
            return cameraObject.AddComponent<PreviewFlyCamera>();
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            LabyrinthOfEndless.Core.WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDisable()
        {
            LabyrinthOfEndless.Core.WorldEvents.OriginShifted -= OnOriginShifted;
        }

        // The world has re-centred itself; the camera moves along, so nothing changes on screen.
        private void OnOriginShifted(Vector3 offset)
        {
            transform.position += offset;
        }

        private void Update()
        {
            if (AnotherMainCameraExists())
            {
                Destroy(gameObject);
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                // Read the angles back from the transform, so anything else may move the camera too.
                Vector3 angles = transform.eulerAngles;
                float pitch = angles.x > 180f ? angles.x - 360f : angles.x;
                Vector2 delta = mouse.delta.ReadValue();
                float yaw = angles.y + delta.x * _lookSensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * _lookSensitivity, -89f, 89f);
                transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            Vector3 move = Vector3.zero;
            if (keyboard.wKey.isPressed)
            {
                move.z += 1f;
            }

            if (keyboard.sKey.isPressed)
            {
                move.z -= 1f;
            }

            if (keyboard.dKey.isPressed)
            {
                move.x += 1f;
            }

            if (keyboard.aKey.isPressed)
            {
                move.x -= 1f;
            }

            float vertical = 0f;
            if (keyboard.eKey.isPressed)
            {
                vertical += 1f;
            }

            if (keyboard.qKey.isPressed)
            {
                vertical -= 1f;
            }

            if (move == Vector3.zero && vertical == 0f)
            {
                return;
            }

            float speed = _speed * (keyboard.shiftKey.isPressed ? _fastMultiplier : 1f);
            Vector3 offset = transform.TransformDirection(move.normalized) + Vector3.up * vertical;
            transform.position += offset * (speed * deltaTime);
        }

        private bool AnotherMainCameraExists()
        {
            int count = Camera.allCamerasCount;
            if (count > s_cameras.Length)
            {
                s_cameras = new Camera[count * 2];
            }

            count = Camera.GetAllCameras(s_cameras);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Camera other = s_cameras[i];
                if (other != null && other != _camera && other.CompareTag("MainCamera"))
                {
                    found = true;
                }

                s_cameras[i] = null;
            }

            return found;
        }
    }
}
