using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// What Ono looks like: a model and the material it is drawn with, sized to a height.
    /// Built by <c>Tools/Labyrinth/Ono/Build Figure</c> into <c>Resources/Entity/OnoFigure</c>;
    /// to swap in another model, change the source path in that builder and build again.
    /// </summary>
    [CreateAssetMenu(menuName = "Labyrinth/Ono Figure", fileName = "OnoFigure")]
    public sealed class OnoFigureAsset : ScriptableObject
    {
        /// <summary>Resources path of the asset.</summary>
        public const string ResourcePath = "Entity/OnoFigure";

        [SerializeField] private GameObject _model;
        [SerializeField] private Material _material;
        [SerializeField, Min(0.5f)] private float _height = 2.6f;
        [SerializeField] private float _sink = 0.04f;

        /// <summary>The model to instantiate (an imported model or a prefab).</summary>
        public GameObject Model { get => _model; set => _model = value; }

        /// <summary>The material every renderer of the model is drawn with; null keeps the model's own.</summary>
        public Material Material { get => _material; set => _material = value; }

        /// <summary>Height the model is scaled to, metres.</summary>
        public float Height { get => _height; set => _height = value; }

        /// <summary>How far the model is sunk into the ground, metres.</summary>
        public float Sink { get => _sink; set => _sink = value; }
    }
}
