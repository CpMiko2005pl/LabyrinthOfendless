using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// How a Cultist looks and moves: the robed bodies <c>Resources/Cultists/Cultist_Male|Female</c>
    /// (the peasants' skeleton, so every clip of the Lost plays on them) with a deep hood, wide sleeves
    /// and a rope belt; the leader wears a long pointed hood and a pale shoulder cloth, the others one of
    /// two robes (<c>M_CultistRobe0..1</c>, oxblood or near-black) chosen from the procession's seed.
    /// Without those models the Lost's bodies get the older dyed cowl over a sack.
    /// The config is made at run time from the Lost one, so there is no second asset to keep in step.
    /// </summary>
    public static class CultistLook
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Slow, steady walkers; in a chase a little slower than the Lost, never faster than a sprint.
        private const string Tuning = "{\"_faction\":2,\"_allyCallRadius\":0,\"_count\":0,\"_maxHealth\":95," +
            "\"_walkSpeed\":0.95,\"_investigateSpeed\":2.2,\"_chaseSpeed\":4.0,\"_wanderRadius\":4,\"_minIdleTime\":1," +
            "\"_maxIdleTime\":2,\"_sightRange\":26,\"_sightAngle\":120,\"_closeAwareness\":2.5,\"_sprintHearing\":10," +
            "\"_loseSightTime\":2.5,\"_searchDuration\":7,\"_searchRadius\":5,\"_leashRadius\":45,\"_staggerDuration\":0.35}";

        public const string HoodName = "Hood";
        public const string LeaderHoodName = "Hood_Leader";
        public const string LeaderMantleName = "Mantle_Leader";
        public const int RobeVariants = 2;

        // Faces deep in the hood and boots caked dark; multiplies the materials' own colour.
        private static readonly Color FaceShade = new Color(0.2f, 0.19f, 0.19f);
        private static readonly Color BootShade = new Color(0.2f, 0.18f, 0.17f);

        private static EnemyConfig s_config;
        private static MaterialPropertyBlock s_block;
        private static Material[] s_robes;

        /// <summary>The Cultists' config: the Lost's bodies, clips and attacks with the faction's tuning.</summary>
        public static EnemyConfig Config
        {
            get
            {
                if (s_config == null)
                {
                    EnemyConfig lost = EnemyBootstrap.LoadConfig();
                    s_config = Object.Instantiate(lost);
                    JsonUtility.FromJsonOverwrite(Tuning, s_config);
                    Robe(s_config.Bodies);
                    s_config.name = "CultistConfig (runtime)";
                    s_config.hideFlags = HideFlags.DontSave;
                }

                return s_config;
            }
        }

        /// <summary>Which robe a follower wears: from the procession's id and the place in the line.</summary>
        public static int RobeVariant(long processionId, int index)
        {
            ulong h = (ulong)processionId * 0x9E3779B97F4A7C15UL;
            h ^= h >> 29;
            return (int)((h >> (index * 3 % 61)) & 1UL) % RobeVariants;
        }

        // The copy's bodies become the robed models (same rig and avatar mapping as the Lost's peasants).
        private static void Robe(EnemyBodyVariant[] bodies)
        {
            for (int i = 0; i < bodies.Length; i++)
            {
                EnemyBodyVariant lost = bodies[i];
                if (lost == null || lost.Model == null)
                {
                    continue;
                }

                string sex = lost.Model.name.EndsWith("Female") ? "Female" : "Male";
                var robed = Resources.Load<GameObject>("Cultists/Cultist_" + sex);
                if (robed != null)
                {
                    bodies[i] = new EnemyBodyVariant(robed, new Material[0], lost.Skins, new string[0], string.Empty, 0f, lost.PainClips, lost.VoicePitch);
                }
            }
        }

        /// <summary>Dresses a follower: the robe of <see cref="RobeVariant"/> for <paramref name="seed"/>'s procession place.</summary>
        public static void Dress(EnemyCharacter enemy, int seed)
        {
            Dress(enemy, seed, false, (seed >> 4) & 1);
        }

        /// <summary>Puts on the hood (the leader's long one and pale shoulder cloth) and the robe variant.</summary>
        public static void Dress(EnemyCharacter enemy, int seed, bool leader, int robeVariant)
        {
            Transform robed = enemy.transform.Find(EnemyAppearance.ModelObjectName);
            Transform hood = robed != null ? FindPart(robed, HoodName) : null;
            if (hood != null)
            {
                hood.gameObject.SetActive(!leader);
                SetActive(robed, LeaderHoodName, leader);
                SetActive(robed, LeaderMantleName, leader);
                DressRobe(robed, enemy.Body, enemy.Config, leader ? 0 : robeVariant);
                return;
            }

            DressOld(enemy, seed);
        }

        // The imported parts sit under the armature, not directly under the model root.
        private static Transform FindPart(Transform model, string child)
        {
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == child)
                {
                    return part;
                }
            }

            return null;
        }

        private static void SetActive(Transform model, string child, bool on)
        {
            Transform part = FindPart(model, child);
            if (part != null)
            {
                part.gameObject.SetActive(on);
            }
        }

        private static void DressRobe(Transform model, EnemyBodyVariant body, EnemyConfig config, int variant)
        {
            if (s_robes == null)
            {
                s_robes = new Material[RobeVariants];
                for (int i = 0; i < RobeVariants; i++)
                {
                    s_robes[i] = Resources.Load<Material>("Cultists/M_CultistRobe" + i);
                }
            }

            Material robe = s_robes[Mathf.Clamp(variant, 0, RobeVariants - 1)];
            Material[] boots = BootMaterials();
            s_block ??= new MaterialPropertyBlock();
            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (robe != null && materials[i] == s_robes[0] && robe != s_robes[0])
                    {
                        materials[i] = robe;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                }

                for (int i = 0; i < materials.Length; i++)
                {
                    // Skin, brows and eyes all stay in the hood's shadow; this also replaces the
                    // hair colour EnemyAppearance put on the brows.
                    bool face = body != null && System.Array.IndexOf(body.Skins, materials[i]) >= 0
                        || config != null && System.Array.IndexOf(config.HairMaterials, materials[i]) >= 0
                        || materials[i] != null && materials[i].name.Contains("Eyes");
                    bool boot = System.Array.IndexOf(boots, materials[i]) >= 0;
                    if (face || boot)
                    {
                        s_block.Clear();
                        s_block.SetColor(BaseColorId, face ? FaceShade : BootShade);
                        renderer.SetPropertyBlock(s_block, i);
                    }
                }
            }
        }

        // The robed models keep the peasants' boots under the Lost's clothes materials.
        private static Material[] BootMaterials()
        {
            EnemyConfig lost = EnemyBootstrap.LoadConfig();
            if (lost == null || lost.Bodies == null || lost.Bodies.Length == 0 || lost.Bodies[0] == null)
            {
                return new Material[0];
            }

            return lost.Bodies[0].Clothes;
        }

        /// <summary>Hides hair and beard and puts on the dyed cowl and the sack over the face.</summary>
        private static void DressOld(EnemyCharacter enemy, int seed)
        {
            Transform model = enemy.transform.Find(EnemyAppearance.ModelObjectName);
            if (model == null || enemy.Animator == null || !enemy.Animator.isHuman)
            {
                return;
            }

            EnemyBodyVariant body = enemy.Body;
            if (body != null)
            {
                foreach (string style in body.HairStyles)
                {
                    Transform hair = string.IsNullOrEmpty(style) ? null : model.Find(style);
                    if (hair != null)
                    {
                        hair.gameObject.SetActive(false);
                    }
                }

                Transform beard = string.IsNullOrEmpty(body.Beard) ? null : model.Find(body.Beard);
                if (beard != null)
                {
                    beard.gameObject.SetActive(false);
                }
            }

            Transform head = enemy.Animator.GetBoneTransform(HumanBodyBones.Head);
            Material wool = Resources.Load<Material>("People/Wool");
            if (head == null || wool == null)
            {
                return;
            }

            // Old dye, not quite the same on any two: from oxblood to a browner red.
            float shade = 0.85f + 0.3f * ((seed & 0xFF) / 255f);
            Wear(head, "People/Sack", wool, new Color(0.62f, 0.12f, 0.11f) * shade);
            Wear(head, "People/Cowl", wool, new Color(0.95f, 0.2f, 0.17f) * shade);
        }

        private static void Wear(Transform head, string path, Material wool, Color tint)
        {
            GameObject source = Resources.Load<GameObject>(path);
            if (source == null)
            {
                return;
            }

            GameObject piece = Object.Instantiate(source, head, false);
            piece.name = source.name;
            piece.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            SetLayer(piece.transform, GameLayers.Enemy);
            MeshRenderer renderer = piece.GetComponentInChildren<MeshRenderer>();
            if (renderer == null)
            {
                return;
            }

            renderer.sharedMaterial = wool;
            s_block ??= new MaterialPropertyBlock();
            s_block.Clear();
            s_block.SetColor(BaseColorId, tint);
            renderer.SetPropertyBlock(s_block);
        }

        private static void SetLayer(Transform transform, int layer)
        {
            transform.gameObject.layer = layer;
            foreach (Transform child in transform)
            {
                SetLayer(child, layer);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_config = null;
            s_robes = null;
        }
    }
}
