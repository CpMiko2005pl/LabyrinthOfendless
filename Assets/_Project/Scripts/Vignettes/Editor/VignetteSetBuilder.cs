using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes.Editor
{
    /// <summary>
    /// Makes Resources/Vignettes/VignetteSet: the remains models of claude13's
    /// Tools/blender/props/remains.py (their materials come from RemainsModelBuilder) and the
    /// tally material, a copy of the chalk material (Materials/Items/M_Chalk) on the tally atlas
    /// Textures/Vignettes/T_ChalkTally.png (Tools/vignettes/tally_atlas.py). Safe to run again.
    /// </summary>
    public static class VignetteSetBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Vignettes/Build Vignette Set";

        private const string SetPath = "Assets/_Project/Resources/Vignettes/VignetteSet.asset";
        private const string SkeletonPath = "Assets/_Project/Models/Props/Generated/remains/remains_skeleton.fbx";
        private const string SeatedPath = "Assets/_Project/Models/Props/Generated/remains/remains_seated.fbx";
        private const string ChalkPath = "Assets/_Project/Materials/Items/M_Chalk.mat";
        private const string TallyTexturePath = "Assets/_Project/Textures/Vignettes/T_ChalkTally.png";
        private const string TallyMaterialPath = "Assets/_Project/Materials/Vignettes/M_ChalkTally.mat";

        [MenuItem(MenuPath)]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        public static string Build()
        {
            EnsureFolder("Assets/_Project/Resources", "Vignettes");
            EnsureFolder("Assets/_Project/Materials", "Vignettes");

            var importer = AssetImporter.GetAtPath(TallyTexturePath) as TextureImporter;
            if (importer != null && (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp))
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TallyTexturePath);
            var chalk = AssetDatabase.LoadAssetAtPath<Material>(ChalkPath);
            Material tally = null;
            if (texture != null && chalk != null)
            {
                tally = AssetDatabase.LoadAssetAtPath<Material>(TallyMaterialPath);
                if (tally == null)
                {
                    tally = new Material(chalk) { name = "M_ChalkTally" };
                    AssetDatabase.CreateAsset(tally, TallyMaterialPath);
                }
                else
                {
                    tally.CopyPropertiesFromMaterial(chalk);
                }

                tally.SetTexture("_MainTex", texture);
                EditorUtility.SetDirty(tally);
            }

            var set = AssetDatabase.LoadAssetAtPath<VignetteSet>(SetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<VignetteSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }

            set.Skeleton = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonPath);
            set.Seated = AssetDatabase.LoadAssetAtPath<GameObject>(SeatedPath);
            set.Tally = tally;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return "[Vignettes] VignetteSet: skeleton " + (set.Skeleton != null) + ", seated " + (set.Seated != null)
                + ", tally " + (set.Tally != null) + (texture == null ? " (no " + TallyTexturePath + ")" : string.Empty);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
