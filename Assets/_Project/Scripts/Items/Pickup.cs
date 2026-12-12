using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class Pickup : MonoBehaviour
    {
        public SupplyKind Kind { get; private set; }
        public string Prompt => Kind switch
        {
            SupplyKind.Ammo => "E   Amunicja +2",
            SupplyKind.Battery => "E   Bateria",
            _ => "E   Bandaż"
        };

        public (bool, long) Key { get; private set; }

        public static Pickup Create(Transform parent)
        {
            var root = new GameObject("Supply") { layer = GameLayers.Interactable };
            root.transform.SetParent(parent, false);
            var pickup = root.AddComponent<Pickup>();
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(.43f, .28f, .35f);
            trigger.center = Vector3.up * .14f;

            pickup.Part(new Vector3(.27f, .11f, .16f), .055f);
            pickup.Part(new Vector3(.055f, .114f, .164f), .057f);
            return pickup;
        }

        public void Configure((bool, long) key, SupplyKind kind)
        {
            Key = key;
            Kind = kind;
            if (kind == SupplyKind.Battery)
            {
                Tint(0, new Color(.14f, .17f, .2f));
                Tint(1, new Color(.42f, .8f, .96f));
                return;
            }
            bool medical = kind == SupplyKind.Bandage;
            Tint(0,
                medical ? new Color(.86f, .8f, .68f) : new Color(.25f, .31f, .21f));
            Tint(1,
                medical ? new Color(.42f, .24f, .14f) : new Color(.96f, .69f, .25f));
        }

        private void Part(Vector3 size, float height)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.layer = GameLayers.Interactable;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            part.transform.SetParent(transform, false);
            part.transform.localScale = size;
            part.transform.localPosition = Vector3.up * height;
        }

        private void Tint(int index, Color color)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            transform.GetChild(index).GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
