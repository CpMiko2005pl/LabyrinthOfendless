using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Enemies.Editor
{
    /// <summary>
    /// Turns the CC0 Quaternius humans and animation libraries into the first enemy: Humanoid rigs,
    /// clip settings, URP Lit materials with darkened, grimy clothes, the animator controller and
    /// the enemy config with blow timings measured from the clips and its sounds.
    /// Safe to run again; it updates what it made before and reimports only what changed.
    /// </summary>
    public static class EnemyAssetBuilder
    {
        private const string CharacterFolder = "Assets/_Project/Models/Characters/QuaterniusPeasant";
        private const string SourceTextures = CharacterFolder + "/Textures/";
        private const string MaleModelPath = CharacterFolder + "/Peasant_Male.fbx";
        private const string FemaleModelPath = CharacterFolder + "/Peasant_Female.fbx";
        private const string AnimationLibrary1 = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary/UAL1_Standard.fbx";
        private const string AnimationLibrary2 = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary2/UAL2_Standard.fbx";
        private const string TextureFolder = "Assets/_Project/Textures/Enemies";
        private const string MaterialFolder = "Assets/_Project/Materials/Enemies";
        private const string AnimationFolder = "Assets/_Project/Animations/Enemies";
        private const string ResourcesFolder = "Assets/_Project/Resources/Enemies";
        private const string AudioFolder = "Assets/_Project/Audio";
        private const string MaskPath = TextureFolder + "/T_Peasant_MetallicOcclusionSmoothness.png";
        private const string GrimePath = TextureFolder + "/T_Grime_Detail.png";
        private const string ControllerPath = AnimationFolder + "/EnemyHuman.controller";
        private const string ConfigPath = ResourcesFolder + "/EnemyConfig.asset";

        private const string ClipPrefix = "Armature|";
        private const int MaskSize = 1024;
        private const int GrimeSize = 256;
        private const float GrimeTiling = 6f;

        // Ground speed of the feet in each locomotion clip, in m/s: the walk is measured from the
        // planted foot, jog and sprint are judged from their cadence because the stance is too short to measure.
        private const float WalkClipSpeed = 1f;
        private const float JogClipSpeed = 4f;
        private const float SprintClipSpeed = 6.5f;

        // Blows play a little slower than authored, so the player sees them coming.
        private const float AttackPlaybackSpeed = 0.85f;
        private const float StrikeSampleRate = 120f;

        private static readonly Color ClothesTint = new Color(0.76f, 0.73f, 0.68f);
        private static readonly Color SkinTint = new Color(0.86f, 0.8f, 0.76f);

        [MenuItem("Tools/Labyrinth/Enemies/Build Enemy Assets")]
        public static string Build()
        {
            var log = new StringBuilder();
            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(AnimationFolder);
            EnsureFolder(ResourcesFolder);

            ConfigureSourceTextures();
            Texture2D mask = BuildClothesMask();
            Texture2D grime = BuildGrimeDetail();

            Material[] clothes =
            {
                BuildClothes("Enemy_Clothes_1", "T_Peasant_BaseColor.png", mask, grime),
                BuildClothes("Enemy_Clothes_2", "T_Peasant_2_BaseColor.png", mask, grime),
                BuildClothes("Enemy_Clothes_3", "T_Peasant_3_BaseColor.png", mask, grime),
            };
            Material maleLight = BuildSkin("Enemy_Skin_Male_Light", "T_Superhero_Male_Ligh.png", "T_Superhero_Male_Normal.png");
            Material maleDark = BuildSkin("Enemy_Skin_Male_Dark", "T_Superhero_Male_Dark.png", "T_Superhero_Male_Normal.png");
            Material femaleLight = BuildSkin("Enemy_Skin_Female_Light", "T_Superhero_Female_Light_BaseColor.png", "T_Superhero_Female_Normal.png");
            Material femaleDark = BuildSkin("Enemy_Skin_Female_Dark", "T_Superhero_Female_Dark_BaseColor.png", "T_Superhero_Female_Normal.png");
            Material hair1 = BuildSimple("Enemy_Hair_1", "T_Hair_1_BaseColor.png", "T_Hair_1_Normal.png", Color.white, 0.25f);
            Material hair2 = BuildSimple("Enemy_Hair_2", "T_Hair_2_BaseColor.png", "T_Hair_2_Normal.png", Color.white, 0.25f);
            Material eyes = BuildSimple("Enemy_Eyes", "T_Eye_Brown.png", "T_Eye_Normal.png", new Color(0.85f, 0.85f, 0.85f), 0.8f);

            ConfigureModel(MaleModelPath, log, new Dictionary<string, Material>
            {
                { "MI_Peasant", clothes[0] }, { "MI_Hair_1", hair1 }, { "MI_Hair_2", hair2 }, { "MI_Eyes", eyes }, { "MI_Superhero_Male", maleLight },
            });
            ConfigureModel(FemaleModelPath, log, new Dictionary<string, Material>
            {
                { "MI_Peasant", clothes[0] }, { "MI_Hair_1", hair1 }, { "MI_Hair_2", hair2 }, { "MI_Eyes", eyes }, { "MI_Superhero_Female", femaleLight },
            });
            ConfigureAnimationLibrary(AnimationLibrary1, log);
            ConfigureAnimationLibrary(AnimationLibrary2, log);

            var attackClips = new[] { ("Attack_Jab", "Punch_Jab", 12f, 16f), ("Attack_Cross", "Punch_Cross", 16f, 22f) };
            AnimatorController controller = BuildController(attackClips);
            EnemyAttackMove[] attacks = MeasureAttacks(attackClips, log);

            var maleModel = AssetDatabase.LoadAssetAtPath<GameObject>(MaleModelPath);
            var femaleModel = AssetDatabase.LoadAssetAtPath<GameObject>(FemaleModelPath);
            EnemyBodyVariant[] bodies =
            {
                new EnemyBodyVariant(maleModel, clothes, new[] { maleLight, maleDark }, new[] { "Hair_Buzzed", "Hair_SimpleParted", "Hair_Long", string.Empty }, "Hair_Beard", 0.5f, Clips(log, "grunt_pain_male_01", "grunt_pain_male_02"), 1f),
                new EnemyBodyVariant(femaleModel, clothes, new[] { femaleLight, femaleDark }, new[] { "Hair_Buns", "Hair_BuzzedFemale", "Hair_Long" }, string.Empty, 0f, new AudioClip[0], 1f),
            };
            BuildConfig(bodies, controller, new[] { hair1, hair2 }, attacks, log);

            AssetDatabase.SaveAssets();
            Debug.Log("[Enemies] Assets built.\n" + log);
            return log.ToString();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void ConfigureSourceTextures()
        {
            foreach (string name in new[] { "T_Peasant_BaseColor", "T_Peasant_2_BaseColor", "T_Peasant_3_BaseColor", "T_Superhero_Male_Ligh", "T_Superhero_Male_Dark", "T_Superhero_Female_Light_BaseColor", "T_Superhero_Female_Dark_BaseColor" })
            {
                ConfigureTexture(SourceTextures + name + ".png", TextureImporterType.Default, true, 2048);
            }

            foreach (string name in new[] { "T_Peasant_Normal", "T_Superhero_Male_Normal", "T_Superhero_Female_Normal" })
            {
                ConfigureTexture(SourceTextures + name + ".png", TextureImporterType.NormalMap, false, 2048);
            }

            foreach (string name in new[] { "T_Peasant_ORM", "T_Superhero_Male_Roughness", "T_Superhero_Female_Roughness" })
            {
                ConfigureTexture(SourceTextures + name + ".png", TextureImporterType.Default, false, 1024);
            }

            ConfigureTexture(SourceTextures + "T_Hair_1_BaseColor.png", TextureImporterType.Default, true, 1024);
            ConfigureTexture(SourceTextures + "T_Hair_2_BaseColor.png", TextureImporterType.Default, true, 1024);
            ConfigureTexture(SourceTextures + "T_Hair_1_Normal.png", TextureImporterType.NormalMap, false, 1024);
            ConfigureTexture(SourceTextures + "T_Hair_2_Normal.png", TextureImporterType.NormalMap, false, 1024);
            ConfigureTexture(SourceTextures + "T_Eye_Brown.png", TextureImporterType.Default, true, 256);
            ConfigureTexture(SourceTextures + "T_Eye_Normal.png", TextureImporterType.NormalMap, false, 256);
        }

        private static void ConfigureTexture(string path, TextureImporterType type, bool sRGB, int maxSize)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                throw new FileNotFoundException("Missing texture " + path);
            }

            if (importer.textureType == type && importer.sRGBTexture == sRGB && importer.maxTextureSize == maxSize)
            {
                return;
            }

            importer.textureType = type;
            importer.sRGBTexture = sRGB;
            importer.maxTextureSize = maxSize;
            importer.SaveAndReimport();
        }

        // URP Lit reads metallic from red and smoothness from alpha of one map, and occlusion from
        // green of another, so one packed map serves both: R metallic, G occlusion, A smoothness.
        private static Texture2D BuildClothesMask()
        {
            Texture2D orm = LoadPixels(SourceTextures + "T_Peasant_ORM.png");
            Color32[] source = orm.GetPixels32();
            int step = Mathf.Max(1, orm.width / MaskSize);
            int size = orm.width / step;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int occlusion = 0, roughness = 0, metallic = 0;
                    for (int dy = 0; dy < step; dy++)
                    {
                        for (int dx = 0; dx < step; dx++)
                        {
                            Color32 texel = source[(y * step + dy) * orm.width + x * step + dx];
                            occlusion += texel.r;
                            roughness += texel.g;
                            metallic += texel.b;
                        }
                    }

                    int count = step * step;
                    pixels[y * size + x] = new Color32((byte)(metallic / count), (byte)(occlusion / count), 0, (byte)(255 - roughness / count));
                }
            }

            Object.DestroyImmediate(orm);
            WritePng(MaskPath, size, pixels);
            ConfigureGenerated(MaskPath, size, TextureWrapMode.Clamp);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
        }

        // Tileable blotches around mid grey: URP's detail albedo doubles it, so 0.5 leaves the cloth
        // as it is and darker patches look like dirt and old stains.
        private static Texture2D BuildGrimeDetail()
        {
            var random = new System.Random(4711);
            int[] periods = { 4, 8, 16, 32 };
            float[] weights = { 0.45f, 0.27f, 0.17f, 0.11f };
            var lattices = periods.Select(period => Enumerable.Range(0, period * period).Select(_ => (float)random.NextDouble()).ToArray()).ToArray();

            var pixels = new Color32[GrimeSize * GrimeSize];
            for (int y = 0; y < GrimeSize; y++)
            {
                for (int x = 0; x < GrimeSize; x++)
                {
                    float noise = 0f;
                    for (int octave = 0; octave < periods.Length; octave++)
                    {
                        noise += weights[octave] * PeriodicNoise(lattices[octave], periods[octave], (float)x / GrimeSize, (float)y / GrimeSize);
                    }

                    float dirt = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.75f, noise));
                    byte value = (byte)Mathf.RoundToInt(Mathf.Lerp(0.5f, 0.28f, dirt) * 255f);
                    pixels[y * GrimeSize + x] = new Color32(value, value, value, 255);
                }
            }

            WritePng(GrimePath, GrimeSize, pixels);
            ConfigureGenerated(GrimePath, GrimeSize, TextureWrapMode.Repeat);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GrimePath);
        }

        private static float PeriodicNoise(float[] lattice, int period, float u, float v)
        {
            float fx = u * period, fy = v * period;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = Mathf.SmoothStep(0f, 1f, fx - x0), ty = Mathf.SmoothStep(0f, 1f, fy - y0);
            float Sample(int x, int y) => lattice[((y % period + period) % period) * period + (x % period + period) % period];
            return Mathf.Lerp(Mathf.Lerp(Sample(x0, y0), Sample(x0 + 1, y0), tx), Mathf.Lerp(Sample(x0, y0 + 1), Sample(x0 + 1, y0 + 1), tx), ty);
        }

        private static void WritePng(string path, int size, Color32[] pixels)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static void ConfigureGenerated(string path, int size, TextureWrapMode wrap)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.wrapMode = wrap;
            importer.maxTextureSize = size;
            importer.SaveAndReimport();
        }

        private static Texture2D LoadPixels(string path)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }

        private static Material BuildClothes(string name, string baseMap, Texture2D mask, Texture2D grime)
        {
            Material material = LoadOrCreateMaterial(name);
            SetSurface(material, Source(baseMap), ClothesTint, Source("T_Peasant_Normal.png"));
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Smoothness", 1f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_OCCLUSIONMAP");
            material.SetTexture("_DetailAlbedoMap", grime);
            material.SetTextureScale("_DetailAlbedoMap", Vector2.one * GrimeTiling);
            material.SetFloat("_DetailAlbedoMapScale", 1f);
            material.EnableKeyword("_DETAIL_MULX2");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material BuildSkin(string name, string baseMap, string normalMap)
        {
            return BuildSimple(name, baseMap, normalMap, SkinTint, 0.38f);
        }

        private static Material BuildSimple(string name, string baseMap, string normalMap, Color tint, float smoothness)
        {
            Material material = LoadOrCreateMaterial(name);
            SetSurface(material, Source(baseMap), tint, Source(normalMap));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreateMaterial(string name)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static void SetSurface(Material material, Texture2D baseMap, Color tint, Texture2D normalMap)
        {
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", tint);
            material.SetColor("_Color", tint);
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
        }

        private static Texture2D Source(string fileName)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SourceTextures + fileName);
            if (texture == null)
            {
                throw new FileNotFoundException("Missing texture " + SourceTextures + fileName);
            }

            return texture;
        }

        private static void ConfigureModel(string path, StringBuilder log, Dictionary<string, Material> remaps)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = SetHumanoid(importer, false);
            Dictionary<AssetImporter.SourceAssetIdentifier, Object> current = importer.GetExternalObjectMap();
            foreach (KeyValuePair<string, Material> remap in remaps)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), remap.Key);
                if (!current.TryGetValue(id, out Object existing) || existing != remap.Value)
                {
                    importer.AddRemap(id, remap.Value);
                    changed = true;
                }
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }

            log.AppendLine($"{Path.GetFileName(path)}: {(changed ? "reimported" : "unchanged")}, {DescribeAvatar(path)}");
        }

        private static void ConfigureAnimationLibrary(string path, StringBuilder log)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            bool changed = SetHumanoid(importer, true);
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }

            // The clips play in place: the root is baked into the pose and the authored height kept.
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = clip.takeName.StartsWith(ClipPrefix) ? clip.takeName.Substring(ClipPrefix.Length) : clip.takeName;
                clip.loopTime = clip.name.EndsWith("_Loop");
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }

            bool clipsChanged = !SameClips(importer.clipAnimations, clips);
            if (clipsChanged)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }

            log.AppendLine($"{Path.GetFileName(path)}: {(changed || clipsChanged ? "reimported" : "unchanged")}, {clips.Length} clips, {DescribeAvatar(path)}");
        }

        private static bool SetHumanoid(ModelImporter importer, bool importAnimation)
        {
            bool changed = importer.animationType != ModelImporterAnimationType.Human
                || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                || !importer.bakeAxisConversion
                || importer.importAnimation != importAnimation
                || importer.importCameras
                || importer.importLights;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.bakeAxisConversion = true;
            importer.importAnimation = importAnimation;
            importer.importCameras = false;
            importer.importLights = false;
            return changed;
        }

        private static bool SameClips(ModelImporterClipAnimation[] current, ModelImporterClipAnimation[] wanted)
        {
            if (current == null || current.Length != wanted.Length)
            {
                return false;
            }

            for (int i = 0; i < wanted.Length; i++)
            {
                ModelImporterClipAnimation a = current[i], b = wanted[i];
                if (a.name != b.name || a.takeName != b.takeName || a.loopTime != b.loopTime
                    || a.lockRootRotation != b.lockRootRotation || a.lockRootHeightY != b.lockRootHeightY || a.lockRootPositionXZ != b.lockRootPositionXZ
                    || a.keepOriginalOrientation != b.keepOriginalOrientation || a.keepOriginalPositionY != b.keepOriginalPositionY || a.keepOriginalPositionXZ != b.keepOriginalPositionXZ)
                {
                    return false;
                }
            }

            return true;
        }

        private static string DescribeAvatar(string path)
        {
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
            {
                throw new System.InvalidOperationException($"{path} has no valid Humanoid avatar; check the bone mapping in its Rig tab.");
            }

            return $"Humanoid avatar with {avatar.humanDescription.human.Length} bones";
        }

        private static AnimationClip Clip(string name)
        {
            foreach (string path in new[] { AnimationLibrary1, AnimationLibrary2 })
            {
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
                if (clip != null)
                {
                    return clip;
                }
            }

            throw new System.InvalidOperationException("No animation clip named " + name);
        }

        private static AnimatorController BuildController((string state, string clip, float minDamage, float maxDamage)[] attacks)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            ClearController(controller);
            controller.AddParameter(EnemyAnimatorStates.SpeedParameter, AnimatorControllerParameterType.Float);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState locomotion = controller.CreateBlendTreeInController(EnemyAnimatorStates.Locomotion, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = EnemyAnimatorStates.SpeedParameter;
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle_Loop"), 0f);
            tree.AddChild(Clip("Walk_Loop"), WalkClipSpeed);
            tree.AddChild(Clip("Jog_Fwd_Loop"), JogClipSpeed);
            tree.AddChild(Clip("Sprint_Loop"), SprintClipSpeed);
            machine.defaultState = locomotion;

            for (int i = 0; i < attacks.Length; i++)
            {
                AddOneShot(machine, attacks[i].state, Clip(attacks[i].clip), AttackPlaybackSpeed, locomotion, new Vector3(300f, 60f * (i + 1), 0f));
            }

            AddOneShot(machine, EnemyAnimatorStates.HitBody, Clip("Hit_Chest"), 1f, locomotion, new Vector3(550f, 60f, 0f));
            AddOneShot(machine, EnemyAnimatorStates.HitHead, Clip("Hit_Head"), 1f, locomotion, new Vector3(550f, 120f, 0f));
            AnimatorState death = machine.AddState(EnemyAnimatorStates.Death, new Vector3(550f, 220f, 0f));
            death.motion = Clip("Death01");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        // Empties the controller in place, so its GUID and the config's reference to it survive a rebuild.
        private static void ClearController(AnimatorController controller)
        {
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }

            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                machine.RemoveAnyStateTransition(transition);
            }

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (asset is BlendTree)
                {
                    AssetDatabase.RemoveObjectFromAsset(asset);
                    Object.DestroyImmediate(asset, true);
                }
            }

            while (controller.parameters.Length > 0)
            {
                controller.RemoveParameter(0);
            }
        }

        private static void AddOneShot(AnimatorStateMachine machine, string name, AnimationClip clip, float speed, AnimatorState back, Vector3 position)
        {
            AnimatorState state = machine.AddState(name, position);
            state.motion = clip;
            state.speed = speed;
            AnimatorStateTransition transition = state.AddTransition(back);
            transition.hasExitTime = true;
            transition.exitTime = 0.85f;
            transition.hasFixedDuration = true;
            transition.duration = 0.15f;
        }

        // A blow lands when a hand is farthest in front of the body; that moment is found by
        // posing the male model through the clip.
        private static EnemyAttackMove[] MeasureAttacks((string state, string clip, float minDamage, float maxDamage)[] attacks, StringBuilder log)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MaleModelPath), preview);
                var animator = model.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var moves = new EnemyAttackMove[attacks.Length];
                for (int i = 0; i < attacks.Length; i++)
                {
                    AnimationClip clip = Clip(attacks[i].clip);
                    float strike = FindStrikeTime(animator, clip, out float reach);
                    moves[i] = new EnemyAttackMove(attacks[i].state, clip.length / AttackPlaybackSpeed, strike / AttackPlaybackSpeed, attacks[i].minDamage, attacks[i].maxDamage);
                    log.AppendLine($"{attacks[i].state}: {clip.name} {clip.length:F2} s, fist {reach:F2} m ahead at {strike:F2} s; plays in {moves[i].Duration:F2} s, lands at {moves[i].StrikeTime:F2} s");
                }

                return moves;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static float FindStrikeTime(Animator animator, AnimationClip clip, out float reach)
        {
            PlayableGraph graph = PlayableGraph.Create("EnemyStrikeTiming");
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, clip);
                AnimationPlayableOutput.Create(graph, "Pose", animator).SetSourcePlayable(playable);
                graph.Play();

                Transform root = animator.transform;
                Transform left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform right = animator.GetBoneTransform(HumanBodyBones.RightHand);
                int steps = Mathf.Max(2, Mathf.RoundToInt(clip.length * StrikeSampleRate));
                float bestTime = 0f;
                reach = float.NegativeInfinity;
                for (int i = 0; i <= steps; i++)
                {
                    float time = clip.length * i / steps;
                    playable.SetTime(time);
                    graph.Evaluate();
                    float ahead = Mathf.Max(root.InverseTransformPoint(left.position).z, root.InverseTransformPoint(right.position).z);
                    if (ahead > reach)
                    {
                        reach = ahead;
                        bestTime = time;
                    }
                }

                return bestTime;
            }
            finally
            {
                graph.Destroy();
            }
        }

        private static void BuildConfig(EnemyBodyVariant[] bodies, AnimatorController controller, Material[] hairMaterials, EnemyAttackMove[] attacks, StringBuilder log)
        {
            var config = AssetDatabase.LoadAssetAtPath<EnemyConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<EnemyConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            config.SetGeneratedContent(
                bodies,
                controller,
                hairMaterials,
                attacks,
                Clips(log, "body_fall_01", "body_fall_02", "body_fall_03"),
                Clips(log, "melee_punch_01", "melee_punch_02", "melee_punch_03", "melee_punch_04", "melee_punch_05"));
            EditorUtility.SetDirty(config);
        }

        private static AudioClip[] Clips(StringBuilder log, params string[] names)
        {
            var clips = new List<AudioClip>();
            foreach (string name in names)
            {
                AudioClip clip = AssetDatabase.FindAssets(name + " t:AudioClip", new[] { AudioFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(path => Path.GetFileNameWithoutExtension(path) == name)
                    .Select(path => AssetDatabase.LoadAssetAtPath<AudioClip>(path))
                    .FirstOrDefault();
                if (clip != null)
                {
                    clips.Add(clip);
                }
                else
                {
                    log.AppendLine("missing sound " + name);
                }
            }

            return clips.ToArray();
        }
    }
}
