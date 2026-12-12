using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// What the vignettes are built from besides the world's prop set: the remains models of
    /// Tools/blender/props/remains.py (Models/Props/Generated/remains, materials from
    /// RemainsModelBuilder) and the chalk tally. Made by Tools/Labyrinth/Vignettes/Build Vignette
    /// Set; lies in Resources/Vignettes.
    /// <para>
    /// Both bodies face Unity +Z: the skeleton lies on its back with its head towards +Z and its
    /// origin on the ground under the pelvis; the seated remains look towards +Z with their
    /// origin on the ground at the back, where the wall is.
    /// </para>
    /// </summary>
    public sealed class VignetteSet : ScriptableObject
    {
        public const string ResourcePath = "Vignettes/VignetteSet";

        [SerializeField] private GameObject _skeleton;
        [SerializeField] private GameObject _seated;
        [SerializeField] private Material _tally;

        public GameObject Skeleton { get => _skeleton; set => _skeleton = value; }

        public GameObject Seated { get => _seated; set => _seated = value; }

        /// <summary>Labyrinth/Chalk with the tally atlas (4 x 2 tiles: one to four strokes, then four fives).</summary>
        public Material Tally { get => _tally; set => _tally = value; }

        public static VignetteSet Load() => Resources.Load<VignetteSet>(ResourcePath);
    }
}
