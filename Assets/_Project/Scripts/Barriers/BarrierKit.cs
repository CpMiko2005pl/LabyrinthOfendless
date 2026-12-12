using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    public sealed class BarrierKit : ScriptableObject
    {
        [SerializeField] private Material _iron, _wood, _stone, _dust;
        [SerializeField] private AudioClip[] _sounds;
        public Material Dust => _dust;

        public AudioClip Sound(string key)
        {
            foreach (var clip in _sounds)
                if (clip && clip.name == key) return clip;
            return null;
        }

        public void Dress(GameObject model)
        {
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    bool stone = renderer.name == "Pile" || renderer.name.StartsWith("Hang_");
                    slots[i] = stone ? _stone : renderer.name == "Prop" ||
                        (slots[i] && slots[i].name.Contains("wood")) ? _wood : _iron;
                }
                renderer.sharedMaterials = slots;
            }
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Labyrinth/Barriers/Build Kit")]
        public static void Build()
        {
            const string root = "Assets/_Project/";
            const string path = root + "Resources/Barriers/Kit.asset";
            const string dustPath = root + "Materials/Props/M_BarrierDust.mat";
            var kit = UnityEditor.AssetDatabase.LoadAssetAtPath<BarrierKit>(path);
            if (!kit)
            {
                kit = CreateInstance<BarrierKit>();
                UnityEditor.AssetDatabase.CreateAsset(kit, path);
            }
            Material Prop(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                root + "Materials/Props/M_Prop_" + name + ".mat");
            kit._iron = Prop("rusty_iron");
            kit._wood = Prop("wet_wood");
            kit._stone = Prop("Rubble");
            kit._dust = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(dustPath);
            if (!kit._dust)
            {
                kit._dust = new Material(Shader.Find("Labyrinth/Dust"));
                UnityEditor.AssetDatabase.CreateAsset(kit._dust, dustPath);
            }
            kit._dust.mainTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                root + "Textures/Weather/T_SmokePuffs_2x2.png");
            string[] paths = UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { root + "Audio/Barriers" });
            System.Array.Sort(paths, System.StringComparer.Ordinal);
            kit._sounds = System.Array.ConvertAll(paths, guid =>
                UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
            UnityEditor.EditorUtility.SetDirty(kit);
            UnityEditor.EditorUtility.SetDirty(kit._dust);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(kit._dust);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(kit);
        }
#endif
    }
}
