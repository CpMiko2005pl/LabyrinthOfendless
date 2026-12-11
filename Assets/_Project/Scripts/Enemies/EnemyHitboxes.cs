using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Covers an enemy's body with hitboxes that follow the animated bones: a sphere for the head,
    /// capsules for the torso, pelvis and limbs. They are solid, so they also stop the player.
    /// Shapes are measured from the model's bind pose, standing upright.
    /// </summary>
    internal static class EnemyHitboxes
    {
        private const float HeadRadius = 0.12f;
        private const float HeadCentreAboveBone = 0.09f;
        private const float TorsoRadius = 0.16f;
        private const float TorsoTopBelowNeck = 0.1f;
        private const float PelvisRadius = 0.15f;
        private const float UpperArmRadius = 0.06f;
        private const float ForearmRadius = 0.05f;
        private const float HandLength = 0.08f;
        private const float ThighRadius = 0.085f;
        private const float CalfRadius = 0.065f;

        public static List<Collider> Build(Transform root, Animator animator, Health health, EnemyConfig config)
        {
            var colliders = new List<Collider>();
            if (animator == null || !animator.isHuman)
            {
                BuildSimple(root, health, config, colliders);
                return colliders;
            }

            Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
            float limb = config.LimbMultiplier;

            Transform spine = Bone(HumanBodyBones.Spine);
            Transform chest = Bone(HumanBodyBones.Chest) != null ? Bone(HumanBodyBones.Chest) : spine;
            Transform neck = Bone(HumanBodyBones.Neck);
            Transform head = Bone(HumanBodyBones.Head);

            AddCapsule(colliders, "Pelvis", Bone(HumanBodyBones.Hips), Bone(HumanBodyBones.LeftUpperLeg).position, Bone(HumanBodyBones.RightUpperLeg).position, PelvisRadius, health, BodyPart.Body, 1f);
            AddCapsule(colliders, "Torso", chest, spine.position, neck.position + Vector3.down * TorsoTopBelowNeck, TorsoRadius, health, BodyPart.Body, 1f);
            AddSphere(colliders, "Head", head, head.position + Vector3.up * HeadCentreAboveBone, HeadRadius, health, BodyPart.Head, config.HeadMultiplier);

            foreach (bool left in new[] { true, false })
            {
                Transform upperArm = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                Transform forearm = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Transform hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Transform thigh = Bone(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                Transform calf = Bone(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                Transform foot = Bone(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                string side = left ? "_L" : "_R";
                Vector3 fingertips = hand.position + (hand.position - forearm.position).normalized * HandLength;

                AddCapsule(colliders, "UpperArm" + side, upperArm, upperArm.position, forearm.position, UpperArmRadius, health, BodyPart.Limb, limb);
                AddCapsule(colliders, "Forearm" + side, forearm, forearm.position, fingertips, ForearmRadius, health, BodyPart.Limb, limb);
                AddCapsule(colliders, "Thigh" + side, thigh, thigh.position, calf.position, ThighRadius, health, BodyPart.Limb, limb);
                AddCapsule(colliders, "Calf" + side, calf, calf.position, foot.position, CalfRadius, health, BodyPart.Limb, limb);
            }

            return colliders;
        }

        // The placeholder capsule gets one body and one head hitbox.
        private static void BuildSimple(Transform root, Health health, EnemyConfig config, List<Collider> colliders)
        {
            float headCentre = config.Height - HeadRadius - 0.05f;
            Vector3 feet = root.position;
            AddCapsule(colliders, "Body", root, feet + Vector3.up * config.Radius, feet + Vector3.up * (headCentre - HeadRadius - config.Radius), config.Radius, health, BodyPart.Body, 1f);
            AddSphere(colliders, "Head", root, feet + Vector3.up * headCentre, HeadRadius, health, BodyPart.Head, config.HeadMultiplier);
        }

        private static void AddCapsule(List<Collider> colliders, string name, Transform bone, Vector3 from, Vector3 to, float radius, Health health, BodyPart part, float multiplier)
        {
            Transform shape = CreateChild(name, bone);
            Vector3 axis = to - from;
            shape.SetPositionAndRotation((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, axis.sqrMagnitude > 0f ? axis : Vector3.up));

            var capsule = shape.gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = axis.magnitude + radius * 2f;
            shape.gameObject.AddComponent<Hitbox>().Initialize(health, part, multiplier);
            colliders.Add(capsule);
        }

        private static void AddSphere(List<Collider> colliders, string name, Transform bone, Vector3 centre, float radius, Health health, BodyPart part, float multiplier)
        {
            Transform shape = CreateChild(name, bone);
            shape.position = centre;

            var sphere = shape.gameObject.AddComponent<SphereCollider>();
            sphere.radius = radius;
            shape.gameObject.AddComponent<Hitbox>().Initialize(health, part, multiplier);
            colliders.Add(sphere);
        }

        private static Transform CreateChild(string name, Transform parent)
        {
            var child = new GameObject("Hitbox_" + name) { layer = GameLayers.Enemy };
            child.transform.SetParent(parent, false);
            return child.transform;
        }
    }
}
