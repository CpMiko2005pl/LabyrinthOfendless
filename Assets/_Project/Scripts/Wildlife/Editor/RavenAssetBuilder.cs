using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Wildlife.Editor
{
    /// <summary>
    /// Builds <c>Resources/Wildlife/RavenLook.asset</c>: sets the import rules of the raven models
    /// and texture (<c>Tools/blender/creatures/raven.py</c>), makes the two Labyrinth/Raven
    /// materials and gathers the calls and wing bursts from <c>Audio/Wildlife</c>.
    /// </summary>
    public static class RavenAssetBuilder
    {
        public const string ModelFolder = "Assets/_Project/Models/Wildlife/raven";
        private const string MaterialFolder = "Assets/_Project/Materials/Wildlife";
        private const string AudioFolder = "Assets/_Project/Audio/Wildlife";
        private const string ResourceFolder = "Assets/_Project/Resources/Wildlife";
        private const string AssetPath = ResourceFolder + "/RavenLook.asset";
        private const string TexturePath = ModelFolder + "/T_Raven.png";
        private const string ShaderName = "Labyrinth/Raven";

        [MenuItem("Tools/Labyrinth/Wildlife/Build Raven Assets")]
        public static void Build()
        {
            EnsureFolder("Assets/_Project/Materials", "Wildlife");
            EnsureFolder("Assets/_Project/Resources", "Wildlife");

            ConfigureTexture();
            Mesh perched = LoadMesh("raven_perched");
            Mesh perchedFar = LoadMesh("raven_perched_lod");
            Mesh flying = LoadMesh("raven_flight");
            Mesh flyingFar = LoadMesh("raven_flight_lod");
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            Material perchedMaterial = MakeMaterial("M_Raven_Perched", texture, true);
            Material flyingMaterial = MakeMaterial("M_Raven_Flying", texture, false);
            AudioClip[] calls = Clips("raven_call_");
            AudioClip[] wings = Clips("raven_wings_");

            var look = AssetDatabase.LoadAssetAtPath<RavenLook>(AssetPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<RavenLook>();
                AssetDatabase.CreateAsset(look, AssetPath);
            }

            look.Assign(perched, perchedFar, flying, flyingFar, perchedMaterial, flyingMaterial, calls, wings);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Wildlife] Built {AssetPath}: perched {Describe(perched)} / {Describe(perchedFar)}, flying {Describe(flying)} / " +
                $"{Describe(flyingFar)}, {calls.Length} calls, {wings.Length} wing bursts, complete: {look.IsComplete}.");
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static void ConfigureTexture()
        {
            if (!(AssetImporter.GetAtPath(TexturePath) is TextureImporter importer))
            {
                Debug.LogError($"[Wildlife] Missing texture {TexturePath}");
                return;
            }

            bool changed = importer.sRGBTexture != true || importer.alphaSource != TextureImporterAlphaSource.FromInput
                || importer.alphaIsTransparency || importer.maxTextureSize != 512 || !importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.CompressedHQ;
            if (!changed)
            {
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.maxTextureSize = 512;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private static Mesh LoadMesh(string name)
        {
            string path = $"{ModelFolder}/{name}.fbx";
            if (AssetImporter.GetAtPath(path) is ModelImporter importer)
            {
                bool changed = importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importAnimation
                    || importer.importCameras || importer.importLights || importer.isReadable
                    || importer.meshCompression != ModelImporterMeshCompression.Off
                    || importer.importNormals != ModelImporterNormals.Import || importer.importTangents != ModelImporterTangents.None
                    || importer.globalScale != 1f || !importer.useFileScale || importer.bakeAxisConversion;
                if (changed)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.importAnimation = false;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.isReadable = false;
                    importer.meshCompression = ModelImporterMeshCompression.Off;
                    importer.importNormals = ModelImporterNormals.Import;
                    importer.importTangents = ModelImporterTangents.None;
                    importer.globalScale = 1f;
                    importer.useFileScale = true;
                    importer.bakeAxisConversion = false;
                    importer.SaveAndReimport();
                }
            }

            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
            if (mesh == null)
            {
                Debug.LogError($"[Wildlife] Missing model {path}");
            }

            return mesh;
        }

        private static Material MakeMaterial(string name, Texture2D texture, bool perched)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Wildlife] Missing shader {ShaderName}");
                return null;
            }

            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            // Back to the shader's defaults, so the look is tuned in the shader, not in the Inspector.
            material.shader = shader;
            Material defaults = new Material(shader);
            material.CopyPropertiesFromMaterial(defaults);
            Object.DestroyImmediate(defaults);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Perched", perched ? 1f : 0f);
            if (perched)
            {
                material.EnableKeyword("_RAVEN_PERCHED");
            }
            else
            {
                material.DisableKeyword("_RAVEN_PERCHED");
            }

            material.enableInstancing = true;
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static AudioClip[] Clips(string prefix)
        {
            if (!AssetDatabase.IsValidFolder(AudioFolder))
            {
                return new AudioClip[0];
            }

            var found = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path).StartsWith(prefix))
                {
                    found.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
                }
            }

            return found.Where(c => c != null).OrderBy(c => c.name).ToArray();
        }

        private static string Describe(Mesh mesh)
        {
            return mesh == null ? "missing" : $"{mesh.name} ({mesh.GetIndexCount(0) / 3} tris)";
        }
    }
}
