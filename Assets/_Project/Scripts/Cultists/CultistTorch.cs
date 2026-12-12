using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// The torch a Cultist carries: the hand torch model (<c>Resources/Cultists/CultistTorch</c>,
    /// wood and rag head of the wall torch) held out to the right and forward at chest height, the
    /// flame well clear of the hood; the right arm is bent onto the grip after the animation (two-bone
    /// reach in <see cref="LateUpdate"/>), so the fist holds it in every clip. It has the flame of the
    /// wall torches (<see cref="FireMeshes"/>, the props' flame material). Only the one who leads
    /// has a real light, which takes a slot of <see cref="FireLightBudget"/> while it burns; the
    /// others glow by their flames alone. A fallen torch lies burning beside the body.
    /// </summary>
    public sealed class CultistTorch : MonoBehaviour
    {
        public const string PrefabPath = "Cultists/CultistTorch";

        /// <summary>Height of the flame above the grip, metres.</summary>
        public const float FlameHeight = 0.44f;

        private const float LightIntensity = 6f;
        private const float LightRange = 10f;

        /// <summary>Where the torch is gripped, in the bearer's space (right, up, forward), metres.</summary>
        public static readonly Vector3 CarryPoint = new Vector3(0.36f, 1.1f, 0.3f);

        // Leaning out and a little forward, so the flame stands beside the hood, never before the face.
        private const float LeanOut = 14f;
        private const float LeanForward = 8f;
        // From the wrist bone to the middle of the fist.
        private const float FistReach = 0.07f;

        private static GameObject s_prefab;
        private static bool s_prefabMissingLogged;
        private static Mesh s_flameMesh;
        private static Material s_flameMaterial;

        private Transform _body;
        private Transform _hand;
        private Transform _upperArm;
        private Transform _lowerArm;
        private Light _light;
        private float _seed;
        private bool _reserved;
        private bool _dropped;

        /// <summary>True while this torch has the procession's light.</summary>
        public bool HasLight => _light != null && _light.enabled;

        /// <summary>Puts a burning torch into the right hand of <paramref name="animator"/>'s body.</summary>
        public static CultistTorch Give(Transform body, Animator animator, uint seed)
        {
            if (s_prefab == null)
            {
                s_prefab = Resources.Load<GameObject>(PrefabPath);
                if (s_prefab == null)
                {
                    if (!s_prefabMissingLogged)
                    {
                        s_prefabMissingLogged = true;
                        Debug.LogWarning("[Cultists] Resources/" + PrefabPath + " is missing; run Tools/Labyrinth/Cultists/Build Cultist Assets.");
                    }

                    return null;
                }
            }

            GameObject root = Instantiate(s_prefab, body, false);
            root.name = "Torch";
            var torch = root.AddComponent<CultistTorch>();
            torch._body = body;
            if (animator != null && animator.isHuman)
            {
                torch._hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                torch._lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                torch._upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }

            torch._seed = (seed & 0xFFFF) / 655.36f;

            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                // The head glows where it burns, as on the wall torches.
                renderer.SetShaderUserValue(PropShading.Pack(0.6f, seed, true));
            }

            torch.BuildFlame(seed);
            torch.LateUpdate();
            return torch;
        }

        /// <summary>Gives the torch the procession's light or takes it away.</summary>
        public void SetLight(bool on)
        {
            if (on && _light == null)
            {
                var host = new GameObject("Light");
                host.transform.SetParent(transform, false);
                host.transform.localPosition = new Vector3(0f, FlameHeight + 0.12f, 0f);
                _light = host.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.color = PropFire.LightColor;
                _light.range = LightRange;
                _light.intensity = LightIntensity;
                _light.shadows = LightShadows.None;
                _light.renderMode = LightRenderMode.ForcePixel;
            }

            if (_light == null)
            {
                return;
            }

            _light.enabled = on;
            if (on != _reserved)
            {
                _reserved = on;
                if (on)
                {
                    FireLightBudget.Reserve(false);
                }
                else
                {
                    FireLightBudget.Release(false);
                }
            }
        }

        /// <summary>The bearer fell: the torch lies on the ground beside the body and burns on.</summary>
        public void Drop()
        {
            if (_dropped)
            {
                return;
            }

            _dropped = true;
            Vector3 side = _body.right * 0.45f + _body.forward * 0.3f;
            Vector3 ground = _body.position + side;
            // Lying almost flat, the head a little raised on the rags.
            Vector3 along = (_body.right + Vector3.up * 0.15f).normalized;
            transform.SetPositionAndRotation(ground + Vector3.up * 0.05f, Quaternion.FromToRotation(Vector3.up, along));
        }

        private void BuildFlame(uint seed)
        {
            if (s_flameMesh == null)
            {
                s_flameMesh = FireMeshes.BuildFlames(FireStyle.Torch);
            }

            if (s_flameMaterial == null)
            {
                PropSet set = Resources.Load<PropSet>(PropSet.ResourcePath);
                s_flameMaterial = set != null ? set.FlameMaterial : null;
            }

            if (s_flameMaterial == null)
            {
                return;
            }

            var flame = new GameObject("Flame");
            flame.transform.SetParent(transform, false);
            flame.transform.localPosition = new Vector3(0f, FlameHeight, 0f);
            flame.AddComponent<MeshFilter>().sharedMesh = s_flameMesh;
            var renderer = flame.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = s_flameMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        }

        private void LateUpdate()
        {
            if (!_dropped && _body != null)
            {
                Vector3 grip = _body.TransformPoint(CarryPoint);
                Quaternion upright = Quaternion.AngleAxis(LeanForward, _body.right) * Quaternion.AngleAxis(-LeanOut, _body.forward)
                    * Quaternion.Euler(0f, _body.eulerAngles.y, 0f);
                if (_upperArm != null && _lowerArm != null && _hand != null)
                {
                    Reach(grip);
                    // The torch sits in the fist the arm actually reached, a hair from the planned grip at most.
                    grip = _hand.position + (_hand.position - _lowerArm.position).normalized * FistReach;
                }

                transform.SetPositionAndRotation(grip, upright);
            }

            if (_light != null && _light.enabled)
            {
                float time = Time.time;
                float slow = Mathf.PerlinNoise(time * 1.3f, _seed);
                float fast = Mathf.PerlinNoise(time * 7.1f, _seed + 17.3f);
                _light.intensity = LightIntensity * (0.8f + 0.2f * slow + 0.15f * fast) * Dread.FireLight(Dread.Value);
            }
        }

        // Two-bone reach of the right arm: the fist to the grip, the elbow bent down and out.
        private void Reach(Vector3 grip)
        {
            Vector3 shoulder = _upperArm.position;
            float upper = Vector3.Distance(shoulder, _lowerArm.position);
            float lower = Vector3.Distance(_lowerArm.position, _hand.position);
            Vector3 toGrip = grip - shoulder;
            Vector3 wrist = grip - toGrip.normalized * FistReach;
            Vector3 toWrist = wrist - shoulder;
            float reach = Mathf.Clamp(toWrist.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.005f);
            Vector3 along = toWrist.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(_body.right * 0.6f - _body.up - _body.forward * 0.2f, along);
            if (pole.sqrMagnitude < 1e-6f)
            {
                pole = Vector3.ProjectOnPlane(-_body.up, along);
            }

            float cos = Mathf.Clamp((upper * upper + reach * reach - lower * lower) / (2f * upper * reach), -1f, 1f);
            Vector3 elbow = shoulder + along * (upper * cos) + pole.normalized * (upper * Mathf.Sqrt(1f - cos * cos));
            _upperArm.rotation = Quaternion.FromToRotation(_lowerArm.position - shoulder, elbow - shoulder) * _upperArm.rotation;
            _lowerArm.rotation = Quaternion.FromToRotation(_hand.position - _lowerArm.position, shoulder + along * reach - _lowerArm.position) * _lowerArm.rotation;
        }

        private void OnDestroy()
        {
            if (_reserved)
            {
                _reserved = false;
                FireLightBudget.Release(false);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_prefab = null;
            s_prefabMissingLogged = false;
            s_flameMaterial = null;
            s_flameMesh = null;
        }
    }
}
