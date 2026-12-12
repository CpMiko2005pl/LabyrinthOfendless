using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// One mesh of a scanned model, placed in the model's space (metres, +Y up, the base of
    /// the model near y = 0). <see cref="Lods"/>[0] is the most detailed level.
    /// </summary>
    [Serializable]
    public sealed class PropPart
    {
        [SerializeField] private Mesh[] _lods;
        [SerializeField] private Material[] _materials;
        [SerializeField] private Vector3 _position;
        [SerializeField] private Quaternion _rotation = Quaternion.identity;
        [SerializeField] private Vector3 _scale = Vector3.one;

        public PropPart(Mesh[] lods, Material[] materials, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            _lods = lods;
            _materials = materials;
            _position = position;
            _rotation = rotation;
            _scale = scale;
        }

        public Mesh[] Lods => _lods;

        /// <summary>One material per sub-mesh.</summary>
        public Material[] Materials => _materials;

        public Vector3 Position => _position;

        public Quaternion Rotation => _rotation;

        public Vector3 Scale => _scale;

        public bool IsValid => _lods != null && _lods.Length > 0 && _lods[0] != null && _materials != null && _materials.Length > 0;
    }
}
