using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// The pistol model in front of the camera. All its motion is procedural: hip and sight poses,
    /// lowering while sprinting, recoil kick and slide travel, the magazine dropping out and going
    /// back in on reload, tilting to show the magazine, the pistol-whip, sway, shaking hands, pulling
    /// back near walls and the muzzle flash light.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PistolViewModel : MonoBehaviour
    {
        public const string ObjectName = "PistolViewModel";

        // Poses in camera space.
        private static readonly Vector3 HipPosition = new Vector3(0.12f, -0.14f, 0.36f);
        private static readonly Quaternion HipRotation = Quaternion.Euler(0f, -3f, 0f);
        private static readonly Vector3 SprintPosition = new Vector3(0.10f, -0.25f, 0.22f);
        private static readonly Quaternion SprintRotation = Quaternion.Euler(25f, -40f, 10f);
        private static readonly Vector3 ReloadOffset = new Vector3(-0.04f, -0.02f, -0.05f);
        private static readonly Quaternion ReloadTilt = Quaternion.Euler(12f, -12f, 38f);
        private static readonly Vector3 CheckPosition = new Vector3(0.05f, -0.11f, 0.24f);
        private static readonly Quaternion CheckRotation = Quaternion.Euler(-8f, 30f, 60f);
        private static readonly Vector3 DeadPosition = new Vector3(0.12f, -0.6f, 0.2f);
        private static readonly Vector3 WallPushOffset = new Vector3(0f, -0.05f, -0.12f);

        private const float AimDistance = 0.24f;
        private const float WallProbeDistance = 0.75f;
        private const float SlideTravel = 0.022f;
        private const float MagazineDrop = 0.16f;
        private const float FlashDuration = 0.05f;
        private const float FlashIntensity = 6f;

        private readonly List<Transform> _slideParts = new List<Transform>();
        private readonly List<Vector3> _slideRest = new List<Vector3>();
        private readonly List<Vector3> _slideBackAxis = new List<Vector3>();

        private PistolController _pistol;
        private PlayerCharacter _player;
        private Transform _view;
        private Transform _magazine;
        private Renderer[] _magazineRenderers = new Renderer[0];
        private Vector3 _magazineRest;
        private Vector3 _magazineDownAxis;
        private Vector3 _sightLocal;
        private Light _flash;
        private MuzzleFlashPool _flashes;
        private MuzzleSmokePool _smoke;
        private ShellCasingPool _shells;
        private ShotImpacts _impacts;
        private float _flashTimer;
        private int _shotFrame = -1;
        private float _sinceShot = 10f;
        private bool _slideLocked;
        private float _sprint;
        private float _reload;
        private float _check;
        private float _wallPush;
        private float _dead;
        private Vector3 _kickPosition;
        private Vector3 _kickAngles;
        private Vector2 _sway;
        private Quaternion _lastViewRotation;

        public AudioSource AudioSource { get; private set; }

        /// <summary>World position of the muzzle.</summary>
        public Transform Muzzle { get; private set; }

        /// <summary>Builds the model from the config's prefab, or from boxes, under the player's camera.</summary>
        public static PistolViewModel Create(PistolController pistol, PlayerCharacter player)
        {
            GameObject prefab = pistol.Config.ViewModelPrefab;
            GameObject model = prefab != null ? Instantiate(prefab) : BuildPlaceholder();
            model.name = ObjectName;
            model.transform.SetParent(player.Camera.transform, false);
            model.transform.localPosition = HipPosition;
            model.transform.localRotation = HipRotation;

            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.layer = GameLayers.Player;
            }

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var viewModel = model.AddComponent<PistolViewModel>();
            viewModel.Initialize(pistol, player);
            return viewModel;
        }

        private void Initialize(PistolController pistol, PlayerCharacter player)
        {
            _pistol = pistol;
            _player = player;
            _view = player.Camera.transform;
            _lastViewRotation = _view.rotation;

            Vector3 rootBack = -Vector3.forward;
            Vector3 rootDown = Vector3.down;
            foreach (Transform part in GetComponentsInChildren<Transform>(true))
            {
                if (part.name.Contains("Slide"))
                {
                    _slideParts.Add(part);
                    _slideRest.Add(part.localPosition);
                    _slideBackAxis.Add(part.parent.InverseTransformDirection(transform.TransformDirection(rootBack)).normalized);
                }
                else if (_magazine == null && part.name.Contains("Magazine"))
                {
                    _magazine = part;
                }
            }

            if (_magazine != null)
            {
                _magazineRest = _magazine.localPosition;
                _magazineDownAxis = _magazine.parent.InverseTransformDirection(transform.TransformDirection(rootDown)).normalized;
                _magazineRenderers = _magazine.GetComponentsInChildren<Renderer>(true);
            }

            Muzzle = FindPart("Muzzle") ?? CreateMarker("Muzzle", new Vector3(0f, 0.08f, 0.2f));
            Transform sight = FindPart("Sight") ?? CreateMarker("Sight", new Vector3(0f, 0.095f, 0f));
            _sightLocal = transform.InverseTransformPoint(sight.position);

            var flashObject = new GameObject("MuzzleFlash") { layer = GameLayers.Player };
            flashObject.transform.SetParent(Muzzle, false);
            _flash = flashObject.AddComponent<Light>();
            _flash.type = LightType.Point;
            _flash.range = 9f;
            _flash.color = new Color(1f, 0.72f, 0.42f);
            _flash.intensity = 0f;
            _flash.shadows = LightShadows.None;
            _flash.enabled = false;
            _flashes = MuzzleFlashPool.Create(Muzzle);
            _smoke = MuzzleSmokePool.Create(transform);
            _shells = ShellCasingPool.Create(transform);
            _impacts = ShotImpacts.Create(_view);

            AudioSource = gameObject.AddComponent<AudioSource>();
            AudioSource.playOnAwake = false;
            AudioSource.spatialBlend = 0f;

            _pistol.Fired += OnFired;
            _pistol.ReloadFinished += OnReloadFinished;
            _pistol.SlideReleased += OnReloadFinished;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (_pistol == null || deltaTime <= 0f)
            {
                return;
            }

            FirstPersonMotor motor = _player.Motor;
            float aim = Mathf.SmoothStep(0f, 1f, _pistol.AimAmount);
            float blendSpeed = deltaTime * 6f;
            _sprint = Mathf.MoveTowards(_sprint, motor.IsSprinting && !_pistol.IsReloading ? 1f : 0f, blendSpeed);
            _reload = Mathf.MoveTowards(_reload, _pistol.IsReloading ? 1f : 0f, blendSpeed);
            _check = Mathf.MoveTowards(_check, _pistol.IsCheckingAmmo ? 1f : 0f, blendSpeed);
            _dead = Mathf.MoveTowards(_dead, _player.Death.IsDead ? 1f : 0f, deltaTime * 2f);

            // Down the sights the sight line sits exactly on the camera axis.
            Vector3 aimPosition = new Vector3(0f, 0f, AimDistance) - _sightLocal;
            Vector3 position = Vector3.Lerp(HipPosition, aimPosition, aim);
            Quaternion rotation = Quaternion.Slerp(HipRotation, Quaternion.identity, aim);

            position = Vector3.Lerp(position, SprintPosition, _sprint);
            rotation = Quaternion.Slerp(rotation, SprintRotation, _sprint);
            position += ReloadOffset * _reload;
            rotation *= Quaternion.Slerp(Quaternion.identity, ReloadTilt, _reload);
            position = Vector3.Lerp(position, CheckPosition, _check);
            rotation = Quaternion.Slerp(rotation, CheckRotation, _check);

            float swing = Mathf.Sin(_pistol.MeleeProgress * Mathf.PI);
            position += new Vector3(-0.03f, 0.03f, 0.14f) * swing;
            rotation *= Quaternion.Euler(-40f * swing, 0f, -25f * swing);

            UpdateWallPush(deltaTime);
            position += WallPushOffset * _wallPush;
            rotation *= Quaternion.Euler(35f * _wallPush, 0f, 0f);

            UpdateSway(deltaTime, aim);
            float steadiness = Mathf.Lerp(1f, 0.35f, aim);
            rotation *= Quaternion.Euler(_sway.y, _sway.x, _sway.x * 0.5f);
            position += new Vector3(_sway.x, _sway.y, 0f) * 0.0015f * steadiness;

            // Weapon bob on top of the camera bob, and shaking hands after a sprint.
            if (motor.IsGrounded)
            {
                float step = motor.StepProgress;
                float speed = Mathf.Clamp01(motor.PlanarSpeed / 6f);
                position += new Vector3(Mathf.Sin((motor.StepCount + step) * Mathf.PI) * 0.006f, -Mathf.Abs(Mathf.Cos(step * Mathf.PI)) * 0.004f, 0f) * speed * steadiness;
            }

            float tremor = _pistol.Accuracy.Tremor;
            if (tremor > 0f)
            {
                float time = Time.time * 7f;
                rotation *= Quaternion.Euler((Mathf.PerlinNoise(time, 0.3f) - 0.5f) * 3f * tremor, (Mathf.PerlinNoise(0.7f, time) - 0.5f) * 3f * tremor, 0f);
            }

            float settle = 1f - Mathf.Exp(-16f * deltaTime);
            _kickPosition = Vector3.Lerp(_kickPosition, Vector3.zero, settle);
            _kickAngles = Vector3.Lerp(_kickAngles, Vector3.zero, settle);

            position = Vector3.Lerp(position, DeadPosition, _dead);
            transform.localPosition = position + _kickPosition;
            transform.localRotation = rotation * Quaternion.Euler(_kickAngles);

            UpdateSlide(deltaTime);
            UpdateMagazine();
            float flashDelta = Time.frameCount == _shotFrame ? 0f : deltaTime;
            UpdateFlash(flashDelta);
            if (_flashes != null)
            {
                _flashes.Tick(flashDelta, Muzzle, _view);
            }

            if (_smoke != null)
            {
                _smoke.Tick(deltaTime, _view);
            }

            if (_shells != null)
            {
                _shells.Tick(deltaTime);
            }
        }

        private void UpdateWallPush(float deltaTime)
        {
            float target = 0f;
            if (Physics.Raycast(_view.position, _view.forward, out RaycastHit hit, WallProbeDistance, GameLayers.WorldMask | GameLayers.EnemyMask, QueryTriggerInteraction.Ignore))
            {
                target = 1f - hit.distance / WallProbeDistance;
            }

            _wallPush = Mathf.Lerp(_wallPush, target, 1f - Mathf.Exp(-12f * deltaTime));
        }

        private void UpdateSway(float deltaTime, float aim)
        {
            Quaternion delta = Quaternion.Inverse(_lastViewRotation) * _view.rotation;
            _lastViewRotation = _view.rotation;
            Vector3 angles = delta.eulerAngles;
            float yaw = Mathf.DeltaAngle(0f, angles.y);
            float pitch = Mathf.DeltaAngle(0f, angles.x);

            float limit = Mathf.Lerp(4f, 1.5f, aim);
            var target = new Vector2(Mathf.Clamp(-yaw * 0.6f, -limit, limit), Mathf.Clamp(-pitch * 0.6f, -limit, limit));
            _sway = Vector2.Lerp(_sway, target, 1f - Mathf.Exp(-10f * deltaTime));
        }

        private void UpdateSlide(float deltaTime)
        {
            _sinceShot += deltaTime;

            // Back in 30 ms, forward in 70 ms; locked back on the last round until the reload ends.
            float travel = _slideLocked ? 1f
                : _sinceShot < 0.03f ? _sinceShot / 0.03f
                : Mathf.Clamp01(1f - (_sinceShot - 0.03f) / 0.07f);

            for (int i = 0; i < _slideParts.Count; i++)
            {
                _slideParts[i].localPosition = _slideRest[i] + _slideBackAxis[i] * (SlideTravel * travel);
            }
        }

        private void UpdateMagazine()
        {
            if (_magazine == null)
            {
                return;
            }

            float drop = 0f;
            bool visible = true;
            if (_pistol.IsReloading)
            {
                float progress = _pistol.ReloadProgress;
                if (progress >= 0.2f && progress < 0.35f)
                {
                    drop = Mathf.InverseLerp(0.2f, 0.35f, progress) * MagazineDrop;
                }
                else if (progress >= 0.35f && progress < 0.5f)
                {
                    visible = false;
                }
                else if (progress >= 0.5f && progress < 0.65f)
                {
                    drop = (1f - Mathf.InverseLerp(0.5f, 0.65f, progress)) * MagazineDrop * 0.75f;
                }
            }
            else if (_check > 0f)
            {
                drop = 0.035f * _check;
            }

            _magazine.localPosition = _magazineRest + _magazineDownAxis * drop;
            foreach (Renderer renderer in _magazineRenderers)
            {
                renderer.enabled = visible;
            }
        }

        private void UpdateFlash(float deltaTime)
        {
            if (_flashTimer <= 0f)
            {
                return;
            }

            _flashTimer -= deltaTime;
            _flash.intensity = FlashIntensity * Mathf.Clamp01(_flashTimer / FlashDuration);
            _flash.enabled = _flashTimer > 0f;
        }

        private void OnFired(ShotResult shot)
        {
            float strength = Mathf.Lerp(1f, 0.6f, _pistol.AimAmount);
            _kickPosition += new Vector3(0f, 0.008f, -0.04f) * strength;
            _kickAngles += new Vector3(-8f, Random.Range(-1.5f, 1.5f), Random.Range(-3f, 3f)) * strength;
            _sinceShot = 0f;
            _slideLocked = _pistol.Ammo.Loaded == 0;
            _impacts.Play(shot);
            _shotFrame = Time.frameCount;
            _flashTimer = FlashDuration;
            _flash.enabled = true;
            if (_flashes != null)
            {
                _flashes.Play(Muzzle, _view);
            }

            if (_smoke != null)
            {
                _smoke.Play(Muzzle);
            }

            if (_shells != null)
            {
                _shells.Play(Muzzle);
            }
        }

        private void OnReloadFinished()
        {
            _slideLocked = false;
        }

        private Transform FindPart(string partName)
        {
            foreach (Transform part in GetComponentsInChildren<Transform>(true))
            {
                if (part.name == partName)
                {
                    return part;
                }
            }

            return null;
        }

        private Transform CreateMarker(string markerName, Vector3 localPosition)
        {
            var marker = new GameObject(markerName) { layer = GameLayers.Player };
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = localPosition;
            return marker.transform;
        }

        // A stand-in made of boxes, used until the model assets are built.
        private static GameObject BuildPlaceholder()
        {
            var root = new GameObject(ObjectName);
            AddBox(root.transform, "Frame", new Vector3(0f, 0.045f, 0.04f), new Vector3(0.026f, 0.03f, 0.17f));
            AddBox(root.transform, "Grip", new Vector3(0f, -0.005f, -0.035f), new Vector3(0.028f, 0.09f, 0.04f));
            AddBox(root.transform, "Slide", new Vector3(0f, 0.075f, 0.04f), new Vector3(0.022f, 0.03f, 0.2f));
            AddBox(root.transform, "Magazine", new Vector3(0f, -0.02f, -0.035f), new Vector3(0.018f, 0.09f, 0.03f));

            var muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.075f, 0.145f);
            var sight = new GameObject("Sight");
            sight.transform.SetParent(root.transform, false);
            sight.transform.localPosition = new Vector3(0f, 0.093f, -0.05f);
            return root;
        }

        private static void AddBox(Transform parent, string boxName, Vector3 localPosition, Vector3 size)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(box.GetComponent<Collider>());
            box.name = boxName;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localPosition;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().material.color = new Color(0.12f, 0.12f, 0.13f);
        }

        private void OnDestroy()
        {
            if (_impacts) Destroy(_impacts.gameObject);
            if (_pistol != null)
            {
                _pistol.Fired -= OnFired;
                _pistol.ReloadFinished -= OnReloadFinished;
                _pistol.SlideReleased -= OnReloadFinished;
            }
        }
    }
}
