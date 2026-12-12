using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>Puts a body under an enemy: a dressed human model from the config, or a capsule while there is none.</summary>
    public static class EnemyAppearance
    {
        public const string ModelObjectName = "Model";

        // Room for poses that reach far from the feet, such as lying dead, so the body is not culled early.
        private const float BoundsSize = 3f;
        private const float BoundsCentreHeight = 0.9f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>Builds the body and returns its animator, or null for the placeholder. <paramref name="body"/> is the variant used, or null.</summary>
        public static Animator Build(Transform root, EnemyConfig config, System.Random random, out EnemyBodyVariant body)
        {
            // Both population systems seed this stream from the world and the persistent spot.
            // Roll before choosing a body so hair and beard options cannot change the outfit.
            double roll = random.NextDouble() * 4;
            int outfit = (int)roll;
            float wear = (float)(roll - outfit);
            body = PickBody(config.Bodies, random);
            if (body == null)
            {
                BuildPlaceholder(root, config);
                return null;
            }

            GameObject model = Object.Instantiate(body.Model, root, false);
            model.name = ModelObjectName;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            SetLayer(model.transform, GameLayers.Enemy);

            var animator = model.GetComponent<Animator>();
            var block = new MaterialPropertyBlock();
            bool hooded = config.Faction == EnemyFaction.Hunter && FitCowl(animator, block, wear);
            ChooseHair(model.transform, body, random, hooded);
            Dress(model, config, body, random, outfit, wear, block);

            if (animator != null)
            {
                animator.runtimeAnimatorController = config.AnimatorController;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }

            return animator;
        }

        private static EnemyBodyVariant PickBody(EnemyBodyVariant[] bodies, System.Random random)
        {
            if (bodies == null)
            {
                return null;
            }

            int usable = 0;
            foreach (EnemyBodyVariant candidate in bodies)
            {
                usable += candidate != null && candidate.Model != null ? 1 : 0;
            }

            int pick = usable > 0 ? random.Next(usable) : -1;
            foreach (EnemyBodyVariant candidate in bodies)
            {
                if (candidate != null && candidate.Model != null && pick-- == 0)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static bool FitCowl(Animator animator, MaterialPropertyBlock block, float wear)
        {
            if (animator == null || !animator.isHuman)
            {
                return false;
            }

            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            GameObject source = Resources.Load<GameObject>("People/Cowl");
            Material wool = Resources.Load<Material>("People/Wool");
            if (head == null || source == null || wool == null)
            {
                return false;
            }

            GameObject cowl = Object.Instantiate(source, head, false);
            cowl.name = "Cowl";
            cowl.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayer(cowl.transform, GameLayers.Enemy);
            var renderer = cowl.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterial = wool;
            block.SetColor(BaseColorId, Color.Lerp(new Color(.41f, .43f, .46f), new Color(.97f, .87f, .64f), wear));
            renderer.SetPropertyBlock(block);
            block.Clear();
            return true;
        }

        private static void ChooseHair(Transform model, EnemyBodyVariant body, System.Random random, bool hooded)
        {
            string[] styles = body.HairStyles;
            int chosen = styles.Length > 0 ? random.Next(styles.Length) : -1;
            for (int i = 0; i < styles.Length; i++)
            {
                Transform hair = string.IsNullOrEmpty(styles[i]) ? null : model.Find(styles[i]);
                if (hair != null && (hooded || i != chosen))
                {
                    hair.gameObject.SetActive(false);
                }
            }

            if (!string.IsNullOrEmpty(body.Beard))
            {
                Transform beard = model.Find(body.Beard);
                if (beard != null)
                {
                    beard.gameObject.SetActive(random.NextDouble() < body.BeardChance);
                }
            }
        }

        private static void Dress(GameObject model, EnemyConfig config, EnemyBodyVariant body, System.Random random,
            int outfit, float wear, MaterialPropertyBlock block)
        {
            bool hunter = config.Faction == EnemyFaction.Hunter;
            string prefix = hunter ? "People/M_Hunter" : "People/M_Lost";
            Material uniform = Resources.Load<Material>(prefix + outfit);
            Material clothes = uniform ?? Pick(body.Clothes, random);
            Material skin = Pick(body.Skins, random);
            if (body.Model.name == "Peasant_Male" || body.Model.name == "Peasant_Female")
            {
                string suffix = body.Model.name == "Peasant_Male" ? "Male" : "Female";
                skin = Resources.Load<Material>(prefix + suffix) ?? skin;
            }
            Color[] hairColors = config.HairColors;
            Color hairColor = hairColors != null && hairColors.Length > 0 ? hairColors[random.Next(hairColors.Length)] : Color.white;
            // Reuse the fractional part of the outfit roll for dye fading without advancing the AI stream.
            Color dye = hunter
                ? Color.Lerp(new Color(1.18f, 1.24f, 1.31f), new Color(1.61f, 1.46f, 1.29f), wear)
                : Color.Lerp(new Color(1.40f, 1.51f, 1.63f), new Color(1.75f, 1.67f, 1.44f), wear);
            Vector3 boundsCentre = model.transform.TransformPoint(new Vector3(0f, BoundsCentreHeight, 0f));

            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (clothes != null && Contains(body.Clothes, materials[i]))
                    {
                        materials[i] = clothes;
                    }
                    else if (skin != null && Contains(body.Skins, materials[i]))
                    {
                        materials[i] = skin;
                    }
                }

                renderer.sharedMaterials = materials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (uniform != null && materials[i] == uniform)
                    {
                        block.Clear();
                        block.SetColor(BaseColorId, dye);
                        renderer.SetPropertyBlock(block, i);
                    }
                    else if (Contains(config.HairMaterials, materials[i]))
                    {
                        block.Clear();
                        block.SetColor(BaseColorId, hairColor);
                        renderer.SetPropertyBlock(block, i);
                    }
                }

                Transform space = renderer.rootBone != null ? renderer.rootBone : renderer.transform;
                renderer.localBounds = new Bounds(space.InverseTransformPoint(boundsCentre), Vector3.one * BoundsSize);
                renderer.updateWhenOffscreen = false;
            }
        }

        private static void BuildPlaceholder(Transform root, EnemyConfig config)
        {
            GameObject capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = ModelObjectName;
            capsule.layer = GameLayers.Enemy;
            Object.Destroy(capsule.GetComponent<Collider>());
            capsule.transform.SetParent(root, false);
            capsule.transform.localPosition = new Vector3(0f, config.Height * 0.5f, 0f);
            capsule.transform.localScale = new Vector3(config.Radius * 2f, config.Height * 0.5f, config.Radius * 2f);
        }

        private static T Pick<T>(T[] items, System.Random random) where T : class
        {
            return items != null && items.Length > 0 ? items[random.Next(items.Length)] : null;
        }

        private static bool Contains(Material[] materials, Material material)
        {
            if (materials == null || material == null)
            {
                return false;
            }

            foreach (Material candidate in materials)
            {
                if (candidate == material)
                {
                    return true;
                }
            }

            return false;
        }

        private static void SetLayer(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            foreach (Transform child in transform)
            {
                SetLayer(child, layer);
            }
        }
    }
}
