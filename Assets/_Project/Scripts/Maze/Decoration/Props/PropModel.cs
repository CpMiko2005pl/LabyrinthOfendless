using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>A scanned model as the prop set stores it: its parts and its measured bounds.</summary>
    [Serializable]
    public sealed class PropModel
    {
        [SerializeField] private PropKind _kind;
        [SerializeField] private PropPart[] _parts;
        [SerializeField] private Bounds _bounds;
        [SerializeField] private int _triangles;

        public PropModel(PropKind kind, PropPart[] parts, Bounds bounds, int triangles)
        {
            _kind = kind;
            _parts = parts;
            _bounds = bounds;
            _triangles = triangles;
        }

        public PropKind Kind => _kind;

        public PropPart[] Parts => _parts;

        /// <summary>Bounds of all parts in the model's space, metres; the base is at <c>min.y</c>.</summary>
        public Bounds Bounds => _bounds;

        /// <summary>Triangles of the most detailed level of every part together.</summary>
        public int Triangles => _triangles;

        public bool IsValid
        {
            get
            {
                if (_parts == null || _parts.Length == 0)
                {
                    return false;
                }

                for (int i = 0; i < _parts.Length; i++)
                {
                    if (_parts[i] == null || !_parts[i].IsValid)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
