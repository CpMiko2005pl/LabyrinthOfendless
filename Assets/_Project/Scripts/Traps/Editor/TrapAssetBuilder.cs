using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Traps.Editor
{
    /// <summary>
    /// Builds <c>Resources/Traps/TrapLook.asset</c> from the bell line models
    /// (<c>Tools/blender/props/bell_tripwire.py</c>), the shared prop materials and the bell sounds.
    /// </summary>
    public static class TrapAssetBuilder
    {
        private const string ModelFolder = "Assets/_Project/Models/Props/bell_tripwire";
        private const string MaterialFolder = "Assets/_Project/Materials/Props";
        private const string AudioFolder = "Assets/_Project/Audio/Traps";
        private const string ResourceFolder = "Assets/_Project/Resources/Traps";
        private const string AssetPath = ResourceFolder + "/TrapLook.asset";

        [MenuItem("Tools/Labyrinth/Traps/Build Trap Assets")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(ResourceFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Traps");
            }

            Mesh stake = LoadMesh("tripwire_stake", out Material[] stakeMaterials);
            Mesh cord = LoadMesh("tripwire_cord_1m", out Material[] cordMaterials);
            Mesh bell = LoadMesh("tripwire_bell", out Material[] bellMaterials);
            AudioClip[] ring = Clips("trap_bells_");
            AudioClip tink = Clips("trap_bell_tink_").FirstOrDefault();

            var look = AssetDatabase.LoadAssetAtPath<TrapLook>(AssetPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<TrapLook>();
                AssetDatabase.CreateAsset(look, AssetPath);
            }

            look.Assign(stake, stakeMaterials, cord, cordMaterials, bell, bellMaterials, ring, tink);
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Traps] Built {AssetPath}: stake {Describe(stake, stakeMaterials)}, cord {Describe(cord, cordMaterials)}, " +
                $"bell {Describe(bell, bellMaterials)}, {ring.Length} ring clips, tink {(tink != null ? tink.name : "none")}.");
        }

        private static Mesh LoadMesh(string name, out Material[] materials)
        {
            string path = $"{ModelFolder}/{name}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            materials = System.Array.Empty<Material>();
            if (model == null)
            {
                Debug.LogError($"[Traps] Missing model {path}");
                return null;
            }

            var filter = model.GetComponentInChildren<MeshFilter>();
            var renderer = model.GetComponentInChildren<MeshRenderer>();
            if (filter == null || renderer == null)
            {
                Debug.LogError($"[Traps] {path} has no mesh");
                return null;
            }

            materials = renderer.sharedMaterials.Select(PropMaterial).ToArray();
            return filter.sharedMesh;
        }

        // The FBX names its materials after the texture sets; the game uses the shared Labyrinth/Prop materials.
        private static Material PropMaterial(Material imported)
        {
            string set = imported != null ? imported.name : "wet_wood";
            int dot = set.IndexOf('.');
            if (dot > 0)
            {
                set = set.Substring(0, dot);
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_Prop_{set}.mat");
            if (material == null)
            {
                Debug.LogError($"[Traps] No prop material M_Prop_{set} for the imported material '{imported?.name}'");
            }

            return material;
        }

        private static AudioClip[] Clips(string prefix)
        {
            if (!AssetDatabase.IsValidFolder(AudioFolder))
            {
                return System.Array.Empty<AudioClip>();
            }

            var clips = new List<AudioClip>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(path).StartsWith(prefix))
                {
                    clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
                }
            }

            clips.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return clips.ToArray();
        }

        private static string Describe(Mesh mesh, Material[] materials)
        {
            if (mesh == null)
            {
                return "missing";
            }

            return $"{mesh.triangles.Length / 3} tris [{string.Join(", ", materials.Select(m => m != null ? m.name : "none"))}]";
        }
    }
}
