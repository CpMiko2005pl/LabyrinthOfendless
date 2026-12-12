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
            switch (Kind)
            {
                case SupplyKind.Ammo:
                    Box(.28f, .103f, .17f, 0, .0515f, new Color(.22f, .28f, .18f));
                    Box(.29f, .029f, .18f, 0, .115f, new Color(.43f, .48f, .27f));
                    Box(.078f, .131f, .182f, -.052f, .0655f, new Color(.93f, .69f, .32f));
                    Box(.033f, .004f, .09f, .063f, .13f, new Color(.21f, .25f, .16f));
                    break;
                case SupplyKind.Bandage:
                    var cloth = new Color(.94f, .89f, .75f);
                    Roll(.22f, .152f, 0, .08f, cloth);
                    Roll(.048f, .16f, 0, .08f, new Color(.53f, .23f, .12f));
                    Roll(.222f, .06f, 0, .08f, new Color(.31f, .25f, .2f));
                    break;
                case SupplyKind.Battery:
                    Roll(.195f, .107f, -.022f, .056f, new Color(.12f, .17f, .22f));
                    Roll(.034f, .112f, .025f, .056f, new Color(.43f, .82f, .92f));
                    Roll(.052f, .11f, .102f, .056f, new Color(.84f, .57f, .31f));
                    Roll(.016f, .042f, .135f, .056f, new Color(.79f, .79f, .74f));
                    break;
            }
        }

        private void Box(float width, float height, float depth, float x, float y, Color color)
        {
            Part(PrimitiveType.Cube, new Vector3(width, height, depth), new Vector3(x, y, 0), color);
        }

        private void Roll(float length, float diameter, float x, float y, Color color)
        {
            Part(PrimitiveType.Cylinder, new Vector3(diameter, length * .5f, diameter), new Vector3(x, y, 0), color);
        }

        private void Part(PrimitiveType shape, Vector3 size, Vector3 center, Color color)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.layer = GameLayers.Interactable;
            part.GetComponent<Collider>().enabled = false;
            part.transform.SetParent(transform, false);
            part.transform.localScale = size;
            part.transform.localPosition = center;
            if (shape == PrimitiveType.Cylinder)
                part.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            part.GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
