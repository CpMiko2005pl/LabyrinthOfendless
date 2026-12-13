using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// What others see and hear of a player: a dressed person who walks, runs, crouches, looks
    /// where they look, carries a lamp and a pistol that flashes and bangs. The body itself is
    /// placed by <see cref="PlayerSync"/>; footsteps come from the audio system, which treats
    /// every <see cref="PlayerCharacter"/> alike.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class FriendBody : MonoBehaviour
    {
        private const float SpeedDamp = 0.1f;
        private const float Fade = 0.18f;
        private const float TurnRate = 9f;
        private const float MaxTwist = 70f;
        private const float ShotHearing = 140f;
        private const float HandlingHearing = 14f;

        private PlayerCharacter _player;
        private Transform _model;
        private Animator _animator;
        private Transform _spine;
        private Transform _chest;
        private Light _lamp;
        private Transform _muzzle;
        private MuzzleFlashPool _flashes;
        private Light _flashLight;
        private float _flashLeft;
        private AudioSource _voice;
        private PistolConfig _pistol;
        private NameTag _tag;
        private PlayerPose _pose;
        private float _bodyYaw;
        private int _baseState;
        private int _armsState;
        private float _armsBusy;

        /// <summary>Lying on the ground, waiting for help.</summary>
        public bool IsDown { get; set; }

        /// <summary>Kneeling over somebody who is down.</summary>
        public bool IsHelping { get; set; }

        public static FriendBody Dress(PlayerCharacter player, byte id, string name)
        {
            var body = player.gameObject.AddComponent<FriendBody>();
            body._player = player;
            body._bodyYaw = player.transform.eulerAngles.y;
            body.Build(id);
            body._tag = NameTag.Create(player.transform, name);
            return body;
        }

        public void Follow(in PlayerPose pose, float deltaTime)
        {
            _pose = pose;
            if (_animator == null) return;

            Vector3 planar = new Vector3(pose.Velocity.x, 0f, pose.Velocity.z);
            float speed = planar.magnitude;
            TurnBody(planar, speed, deltaTime);

            // Walking backwards plays the steps in reverse.
            bool backwards = speed > 0.3f && Vector3.Dot(planar, Quaternion.Euler(0f, _bodyYaw, 0f) * Vector3.forward) < 0f;
            _animator.SetFloat(FriendAnimatorStates.SpeedHash, backwards ? -speed : speed, SpeedDamp, deltaTime);
            int state = IsDown ? FriendAnimatorStates.DownHash
                : IsHelping ? FriendAnimatorStates.HelpHash
                : pose.Has(PlayerPoseFlags.Crouching) ? FriendAnimatorStates.CrouchHash
                : FriendAnimatorStates.StandHash;
            if (state != _baseState)
            {
                _baseState = state;
                _animator.CrossFadeInFixedTime(state, Fade, 0);
            }

            _armsBusy -= deltaTime;
            _animator.SetLayerWeight(1, Mathf.MoveTowards(_animator.GetLayerWeight(1), IsDown || IsHelping ? 0f : 1f, deltaTime / Fade));
            if (_armsBusy <= 0f) PlayArms(pose.Has(PlayerPoseFlags.Aiming) ? FriendAnimatorStates.ArmsAimHash : FriendAnimatorStates.ArmsLowHash, Fade);

            _lamp.enabled = pose.Has(PlayerPoseFlags.Lamp) && !IsDown;
            if (_flashLeft > 0f)
            {
                _flashLeft -= deltaTime;
                _flashLight.enabled = _flashLeft > 0f;
            }
        }

        public void Show(PlayerSync.Act act, Vector3 point)
        {
            switch (act)
            {
                case PlayerSync.Act.Shot:
                    PlayArms(FriendAnimatorStates.ArmsShootHash, 0.03f, 0.35f);
                    Sound(_pistol.ShotClips, _pistol.ShotVolume, ShotHearing);
                    _flashLeft = MuzzleFlashPool.Duration;
                    if (_flashLight != null) _flashLight.enabled = true;
                    if (_flashes != null && Camera.main != null) _flashes.Play(_muzzle, Camera.main.transform);
                    break;
                case PlayerSync.Act.DryShot:
                    Sound(_pistol.DryFireClips, _pistol.HandlingVolume, HandlingHearing);
                    break;
                case PlayerSync.Act.Reload:
                    PlayArms(FriendAnimatorStates.ArmsReloadHash, 0.1f, _pistol.ReloadDuration);
                    Invoke(nameof(MagazineOut), PistolController.MagazineOutAt * _pistol.ReloadDuration);
                    Invoke(nameof(MagazineIn), PistolController.MagazineInAt * _pistol.ReloadDuration);
                    break;
                case PlayerSync.Act.Blow:
                    PlayArms(FriendAnimatorStates.ArmsBlowHash, 0.05f, 0.6f);
                    break;
            }
        }

        // The spine bends toward what the player looks at, after the animation has posed it.
        private void LateUpdate()
        {
            if (_animator == null || Time.timeScale <= 0f) return;
            if (_flashes != null && Camera.main != null) _flashes.Tick(Time.deltaTime, _muzzle, Camera.main.transform);
            if (IsDown || IsHelping || _spine == null) return;
            float twist = Mathf.Clamp(Mathf.DeltaAngle(_bodyYaw, _pose.Yaw), -MaxTwist, MaxTwist);
            Vector3 right = Quaternion.Euler(0f, _pose.Yaw, 0f) * Vector3.right;
            // Pitch is positive upwards; a turn around the right axis is positive downwards.
            Quaternion half = Quaternion.AngleAxis(-_pose.Pitch * 0.4f, right) * Quaternion.AngleAxis(twist * 0.5f, Vector3.up);
            _spine.rotation = half * _spine.rotation;
            if (_chest != null) _chest.rotation = half * _chest.rotation;
        }

        private void OnDestroy()
        {
            CancelInvoke();
        }

        // The legs follow the way the player walks, the chest the way they look.
        private void TurnBody(Vector3 planar, float speed, float deltaTime)
        {
            float wanted = _pose.Yaw;
            if (speed > 0.4f && !IsDown)
            {
                float way = Quaternion.LookRotation(planar).eulerAngles.y;
                float off = Mathf.DeltaAngle(_pose.Yaw, way);
                if (Mathf.Abs(off) > 100f) off = Mathf.DeltaAngle(_pose.Yaw, way + 180f);
                wanted = _pose.Yaw + Mathf.Clamp(off, -60f, 60f);
            }
            else if (!IsDown && Mathf.Abs(Mathf.DeltaAngle(_bodyYaw, _pose.Yaw)) < 45f)
            {
                // Standing still, the feet stay until the look has turned far enough.
                wanted = _bodyYaw;
            }

            _bodyYaw = Mathf.LerpAngle(_bodyYaw, wanted, 1f - Mathf.Exp(-TurnRate * deltaTime));
            _model.rotation = Quaternion.Euler(0f, _bodyYaw, 0f);
        }

        private void PlayArms(int state, float fade, float busy = 0f)
        {
            if (busy > 0f) _armsBusy = busy;
            else if (state == _armsState) return;
            _armsState = state;
            _animator.CrossFadeInFixedTime(state, fade, 1, 0f);
        }

        private void MagazineOut() => Sound(_pistol.MagazineOutClip, _pistol.HandlingVolume, HandlingHearing);

        private void MagazineIn() => Sound(_pistol.MagazineInClip, _pistol.HandlingVolume, HandlingHearing);

        private void Sound(AudioClip[] clips, float volume, float hearing)
        {
            if (clips != null && clips.Length > 0) Sound(clips[Random.Range(0, clips.Length)], volume, hearing);
        }

        private void Sound(AudioClip clip, float volume, float hearing)
        {
            if (clip == null) return;
            _voice.maxDistance = hearing;
            _voice.minDistance = hearing * 0.05f;
            _voice.pitch = Random.Range(0.95f, 1.05f);
            _voice.PlayOneShot(clip, volume);
        }

        private void Build(byte id)
        {
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 1f;
            _voice.rolloffMode = AudioRolloffMode.Logarithmic;
            _voice.dopplerLevel = 0f;
            _pistol = Resources.Load<PistolConfig>(PistolConfig.ResourcePath);
            _lamp = Flashlight.Mount(_player.Eye);
            _lamp.intensity = Flashlight.IntensityAt(5f);

            var resources = Resources.Load<FriendResources>(FriendResources.ResourcePath);
            if (resources == null || resources.Models.Length == 0)
            {
                Debug.LogWarning("[Coop] No friend assets: run Tools/Labyrinth/Co-op/Build Friend Assets.");
                return;
            }

            GameObject model = Instantiate(resources.Models[id % resources.Models.Length], transform, false);
            model.name = "Model";
            _model = model.transform;
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = GameLayers.Player;
            ChooseLook(model, resources, id);
            _animator = model.GetComponent<Animator>();
            _animator.runtimeAnimatorController = resources.Controller;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            MountPistol(resources);
        }

        private static void ChooseLook(GameObject model, FriendResources resources, byte id)
        {
            Material clothes = resources.Clothes.Length > 0 ? resources.Clothes[id % resources.Clothes.Length] : null;
            string keep = resources.Hair.Length > 0 ? resources.Hair[id % resources.Hair.Length] : string.Empty;
            foreach (SkinnedMeshRenderer part in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (part.name.StartsWith("Hair_")) part.gameObject.SetActive(part.name == keep);
                Material[] materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (clothes != null && materials[i] != null && materials[i].name.StartsWith(resources.ClothesPrefix)) materials[i] = clothes;
                }

                part.sharedMaterials = materials;
                // Room for a body lying far from its feet.
                Transform space = part.rootBone != null ? part.rootBone : part.transform;
                part.localBounds = new Bounds(space.InverseTransformPoint(model.transform.TransformPoint(new Vector3(0f, 0.9f, 0f))), Vector3.one * 3f);
            }
        }

        private void MountPistol(FriendResources resources)
        {
            Transform hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null || _pistol == null || _pistol.ViewModelPrefab == null) return;
            GameObject gun = Instantiate(_pistol.ViewModelPrefab, hand, false);
            gun.name = "Pistol";
            gun.transform.localPosition = resources.PistolPosition;
            gun.transform.localRotation = Quaternion.Euler(resources.PistolRotation);
            foreach (Transform part in gun.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.layer = GameLayers.Player;
                if (part.name == "Muzzle") _muzzle = part;
                if (part.TryGetComponent(out MeshRenderer renderer)) renderer.shadowCastingMode = ShadowCastingMode.On;
            }

            if (_muzzle == null) return;
            _flashes = MuzzleFlashPool.Create(_muzzle);
            _flashLight = new GameObject("Muzzle light").AddComponent<Light>();
            _flashLight.transform.SetParent(_muzzle, false);
            _flashLight.type = LightType.Point;
            _flashLight.range = 9f;
            _flashLight.intensity = 14f;
            _flashLight.color = new Color(1f, 0.78f, 0.5f);
            _flashLight.enabled = false;
        }
    }
}
