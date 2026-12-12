using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// One modelled piece of fallen masonry (Tools/blender/props/rubble.py) as the prop set
    /// stores it: its two levels of detail, the transform its file gives the mesh and its
    /// measured bounds. The meshes are readable; the rubble builder copies them, turned and
    /// stretched, into one mesh per group of blocks.
    /// </summary>
    [Serializable]
    public sealed class RubblePiece
    {
        [SerializeField] private string _name;
        [SerializeField] private RubbleShape _shape;
        [SerializeField] private Mesh _detailed;
        [SerializeField] private Mesh _coarse;
        [SerializeField] private Matrix4x4 _matrix = Matrix4x4.identity;
        [SerializeField] private Bounds _bounds;

        public RubblePiece(string name, RubbleShape shape, Mesh detailed, Mesh coarse, Matrix4x4 matrix, Bounds bounds)
        {
            _name = name;
            _shape = shape;
            _detailed = detailed;
            _coarse = coarse;
            _matrix = matrix;
            _bounds = bounds;
        }

        public string Name => _name;

        public RubbleShape Shape => _shape;

        public Mesh Detailed => _detailed;

        public Mesh Coarse => _coarse;

        /// <summary>From the mesh's vertices to the piece as it lies in the file, metres, Y up.</summary>
        public Matrix4x4 Matrix => _matrix;

        /// <summary>Bounds of the piece after <see cref="Matrix"/>.</summary>
        public Bounds Bounds => _bounds;

        public bool IsValid => _detailed != null && _coarse != null && _detailed.isReadable && _coarse.isReadable;
    }
}
