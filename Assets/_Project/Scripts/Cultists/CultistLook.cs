using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// How a Cultist looks and moves: the Lost's humanoid bodies and animations in dark red robes
    /// (<c>Resources/Cultists/M_Cultist0..3</c>, picked by <see cref="EnemyAppearance"/>), a wool
    /// cowl over a sack that hides the face, both dyed dark red, and the tuning of the faction.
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

        private static EnemyConfig s_config;
        private static MaterialPropertyBlock s_block;

        /// <summary>The Cultists' config: the Lost's bodies, clips and attacks with the faction's tuning.</summary>
        public static EnemyConfig Config
        {
            get
            {
                if (s_config == null)
                {
                    s_config = Object.Instantiate(EnemyBootstrap.LoadConfig());
                    JsonUtility.FromJsonOverwrite(Tuning, s_config);
                    s_config.name = "CultistConfig (runtime)";
                    s_config.hideFlags = HideFlags.DontSave;
                }

                return s_config;
            }
        }

        /// <summary>Hides hair and beard and puts on the dyed cowl and the sack over the face.</summary>
        public static void Dress(EnemyCharacter enemy, int seed)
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
        }
    }
}
