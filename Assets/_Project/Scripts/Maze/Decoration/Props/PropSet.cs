using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Everything the chamber dressing draws and plays: the scanned models, the materials of
    /// the generated props, fire and water, and the sounds. The prop system loads the asset at
    /// <see cref="ResourcePath"/> inside a Resources folder; while it is missing or incomplete
    /// the chambers stay bare. The asset and its materials are made by the menu item
    /// Tools/Labyrinth/Build Prop Set.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "Labyrinth/Prop Set")]
    public sealed class PropSet : ScriptableObject
    {
        /// <summary>File name of the asset, without extension.</summary>
        public const string ResourceName = "PropSet";

        /// <summary>What the prop system passes to Resources.Load: the asset lies in Resources/World.</summary>
        public const string ResourcePath = "World/" + ResourceName;

        [SerializeField] private PropModel[] _models;

        [Header("Generated props")]
        [SerializeField] private Material _barkMaterial;
        [SerializeField] private Material _charredMaterial;

        [Header("Fallen masonry")]
        [SerializeField] private RubblePiece[] _rubblePieces;
        [SerializeField] private Material _rubbleMaterial;

        [Header("Fire and water")]
        [SerializeField] private Material _flameMaterial;
        [SerializeField] private Material _emberMaterial;
        [SerializeField] private Material _waterMaterial;
        [SerializeField] private Material _wellWaterMaterial;

        [Header("Sound")]
        [SerializeField] private AudioClip[] _fireLoops;
        [SerializeField] private AudioClip _waterLoop;

        private Dictionary<PropKind, PropModel> _byKind;

        public IReadOnlyList<PropModel> Models => _models;

        /// <summary>Bark of the generated dead trees.</summary>
        public Material BarkMaterial { get => _barkMaterial; set => _barkMaterial = value; }

        /// <summary>The burnt logs in a fire pit.</summary>
        public Material CharredMaterial { get => _charredMaterial; set => _charredMaterial = value; }

        /// <summary>The modelled pieces the rubble blocks, column drums and chips are made of.</summary>
        public RubblePiece[] RubblePieces { get => _rubblePieces; set => _rubblePieces = value; }

        /// <summary>The walls' rock scan, projected in world space (Labyrinth/Prop with _RUBBLE).</summary>
        public Material RubbleMaterial { get => _rubbleMaterial; set => _rubbleMaterial = value; }

        public Material FlameMaterial { get => _flameMaterial; set => _flameMaterial = value; }

        public Material EmberMaterial { get => _emberMaterial; set => _emberMaterial = value; }

        public Material WaterMaterial { get => _waterMaterial; set => _waterMaterial = value; }

        /// <summary>The water in the bore of a well: the cistern water, opaque within a few centimetres.</summary>
        public Material WellWaterMaterial { get => _wellWaterMaterial; set => _wellWaterMaterial = value; }

        public AudioClip[] FireLoops { get => _fireLoops; set => _fireLoops = value; }

        public AudioClip WaterLoop { get => _waterLoop; set => _waterLoop = value; }

        /// <summary>True when every model and material is there; sounds are optional.</summary>
        public bool IsComplete
        {
            get
            {
                if (_models == null || _models.Length == 0 || _barkMaterial == null || _charredMaterial == null
                    || _flameMaterial == null || _emberMaterial == null || _waterMaterial == null || _wellWaterMaterial == null
                    || _rubbleMaterial == null || _rubblePieces == null || _rubblePieces.Length == 0)
                {
                    return false;
                }

                bool block = false;
                for (int i = 0; i < _rubblePieces.Length; i++)
                {
                    if (_rubblePieces[i] == null || !_rubblePieces[i].IsValid)
                    {
                        return false;
                    }

                    block |= _rubblePieces[i].Shape == RubbleShape.Block;
                }

                if (!block)
                {
                    return false;
                }

                for (int i = 0; i < _models.Length; i++)
                {
                    if (_models[i] == null || !_models[i].IsValid)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public void SetModels(PropModel[] models)
        {
            _models = models;
            _byKind = null;
        }

        /// <summary>The model of a kind, or null when the set has none.</summary>
        public PropModel GetModel(PropKind kind)
        {
            if (_byKind == null)
            {
                _byKind = new Dictionary<PropKind, PropModel>();
                if (_models != null)
                {
                    for (int i = 0; i < _models.Length; i++)
                    {
                        if (_models[i] != null)
                        {
                            _byKind[_models[i].Kind] = _models[i];
                        }
                    }
                }
            }

            return _byKind.TryGetValue(kind, out PropModel model) ? model : null;
        }

        private void OnValidate()
        {
            _byKind = null;
        }
    }
}
