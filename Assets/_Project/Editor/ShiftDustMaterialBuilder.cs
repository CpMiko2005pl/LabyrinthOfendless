using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>Writes the Shift dust material into a Resources folder, so a build takes its shader and variants along.</summary>
    public static class ShiftDustMaterialBuilder
    {
        [MenuItem("Tools/Labyrinth/Build/Build Shift Dust Material")]
        public static string Build()
        {
            Shader shader = Shader.Find(ShiftDustLook.ShaderName);
            if (shader == null)
            {
                return "no shader " + ShiftDustLook.ShaderName;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(ShiftDustLook.MaterialAssetPath);
            bool created = material == null;
            if (created)
            {
                material = new Material(shader);
            }
            else
            {
                material.shader = shader;
            }

            string texturePath = "Assets/_Project/VFX/Resources/" + ShiftDustLook.TextureResource + ".png";
            ShiftDustLook.Configure(material, AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            material.name = "M_ShiftDust";
            if (created)
            {
                AssetDatabase.CreateAsset(material, ShiftDustLook.MaterialAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(material);
            }

            AssetDatabase.SaveAssets();
            return (created ? "created " : "updated ") + ShiftDustLook.MaterialAssetPath + " keywords " + string.Join(",", material.shaderKeywords);
        }
    }
}
