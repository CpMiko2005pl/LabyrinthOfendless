using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class Pickup : MonoBehaviour
    {
        public SupplyKind Kind { get; private set; }
        public string Prompt => Kind switch
        {
            SupplyKind.Ammo => "[E]  Amunicja +2",
            SupplyKind.Battery => "[E]  Bateria",
            _ => "[E]  Bandaż"
        };

        public (bool, long) Key { get; internal set; }

        public static Pickup Create(Transform parent, SupplyKind kind)
        {
            var root = new GameObject("Supply") { layer = GameLayers.Interactable };
            root.transform.SetParent(parent, false);
            var pickup = root.AddComponent<Pickup>();
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(.43f, .28f, .35f);
            trigger.center = Vector3.up * .14f;

            pickup.Kind = kind;
            pickup.BuildModel();
            return pickup;
        }

        private void BuildModel()
        {
            // Blender exports one mesh in metres with the pivot on the ground.
            // Pool instances share the imported mesh and material, with no extra colliders.
            string path = "Supplies/" + Kind;
            var model = Resources.Load<GameObject>(path);
            var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            var material = Resources.Load<Material>(path + "Surface");
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
