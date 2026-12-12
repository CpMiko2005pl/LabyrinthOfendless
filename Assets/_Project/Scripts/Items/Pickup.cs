using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class Pickup : MonoBehaviour
    {
        // A small find is hard to aim at: its trigger is at least this big on every side.
        private const float MinTriggerSize = 0.26f;

        public SupplyKind Kind { get; private set; }
        public string Prompt => Loose ? "[E]  Kamień" : Kind switch
        {
            SupplyKind.Ammo => "[E]  Amunicja +2",
            SupplyKind.Battery => "[E]  Bateria",
            SupplyKind.Stone => "[E]  Kamienie +2",
            SupplyKind.Flare => "[E]  Flara",
            SupplyKind.Chalk => "[E]  Kreda",
            _ => "[E]  Bandaż"
        };

        public (bool, long) Key { get; internal set; }

        /// <summary>
        /// A thrown stone lying where it came to rest: not part of the loot field, picked up
        /// through <see cref="PlayerThrowing"/>, and worth one stone, not a find.
        /// </summary>
        public bool Loose { get; internal set; }

        public static Pickup Create(Transform parent, SupplyKind kind)
        {
            var root = new GameObject("Supply") { layer = GameLayers.Interactable };
            root.transform.SetParent(parent, false);
            var pickup = root.AddComponent<Pickup>();
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;

            pickup.Kind = kind;
            Bounds bounds = pickup.BuildModel();
            if (kind <= SupplyKind.Battery)
            {
                // The first supplies keep the box they were tuned with.
                trigger.size = new Vector3(.43f, .28f, .35f);
                trigger.center = Vector3.up * .14f;
                return pickup;
            }

            Vector3 size = Vector3.Max(bounds.size, Vector3.one * MinTriggerSize);
            trigger.size = size;
            trigger.center = new Vector3(bounds.center.x, size.y * 0.5f, bounds.center.z);
            return pickup;
        }

        private Bounds BuildModel()
        {
            // Blender exports one mesh in metres with the pivot on the ground.
            // Pool instances share the imported mesh and material, with no extra colliders.
            string path = "Supplies/" + Kind;
            var model = Resources.Load<GameObject>(path);
            var material = Resources.Load<Material>(path + "Surface");
            if (model == null || material == null)
            {
                Debug.LogError("[Items] Resources/" + path + " or its Surface material is missing.");
                return new Bounds(Vector3.up * 0.1f, Vector3.one * 0.2f);
            }

            var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return mesh.bounds;
        }
    }
}
