using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class Pickup : MonoBehaviour
    {
        public SupplyKind Kind { get; private set; }
        public string Prompt => Kind == SupplyKind.Ammo ? "E   Amunicja +2" : "E   Banda?";

        public static Pickup Create(Transform parent, Vector3 surface, SupplyKind kind)
        {
            var root = new GameObject(kind.ToString()) { layer = GameLayers.Interactable };
            root.transform.SetParent(parent, false);
            root.transform.position = surface;
            var pickup = root.AddComponent<Pickup>();
            pickup.Kind = kind;
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(.43f, .28f, .35f);
            trigger.center = Vector3.up * .14f;

            bool medical = kind == SupplyKind.Bandage;
            pickup.Part(new Vector3(.27f, .11f, .16f), .055f,
                medical ? new Color(.86f, .8f, .68f) : new Color(.25f, .31f, .21f));
            pickup.Part(new Vector3(.055f, .114f, .164f), .057f,
                medical ? new Color(.42f, .24f, .14f) : new Color(.96f, .69f, .25f));
            return pickup;
        }

        private void Part(Vector3 size, float height, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.layer = GameLayers.Interactable;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(transform, false);
            part.transform.localScale = size;
            part.transform.localPosition = Vector3.up * height;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            part.GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
