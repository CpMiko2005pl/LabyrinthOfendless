using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// Models, materials and sounds of a bell line, built by <c>Tools/Labyrinth/Traps/Build Trap Assets</c>
    /// into <c>Resources/Traps/TrapLook.asset</c>. Meshes come from <c>Tools/blender/props/bell_tripwire.py</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Labyrinth/Trap Look", fileName = "TrapLook")]
    public sealed class TrapLook : ScriptableObject
    {
        public const string ResourcePath = "Traps/TrapLook";

        [SerializeField] private Mesh _stake;
        [SerializeField] private Material[] _stakeMaterials;
        [SerializeField] private Mesh _cord;
        [SerializeField] private Material[] _cordMaterials;
        [SerializeField] private Mesh _bell;
        [SerializeField] private Material[] _bellMaterials;
        [SerializeField] private AudioClip[] _ring;
        [SerializeField] private AudioClip _tink;
        [SerializeField, Range(0f, 1f)] private float _ringVolume = 0.9f;
        [SerializeField, Min(1f)] private float _ringAudibleDistance = 45f;

        public Mesh Stake => _stake;
        public Material[] StakeMaterials => _stakeMaterials;
        public Mesh Cord => _cord;
        public Material[] CordMaterials => _cordMaterials;
        public Mesh Bell => _bell;
        public Material[] BellMaterials => _bellMaterials;
        public AudioClip[] Ring => _ring;
        public AudioClip Tink => _tink;
        public float RingVolume => _ringVolume;
        public float RingAudibleDistance => _ringAudibleDistance;

        public bool IsComplete => _stake != null && _cord != null && _bell != null;

#if UNITY_EDITOR
        public void Assign(Mesh stake, Material[] stakeMaterials, Mesh cord, Material[] cordMaterials, Mesh bell,
            Material[] bellMaterials, AudioClip[] ring, AudioClip tink)
        {
            _stake = stake;
            _stakeMaterials = stakeMaterials;
            _cord = cord;
            _cordMaterials = cordMaterials;
            _bell = bell;
            _bellMaterials = bellMaterials;
            _ring = ring;
            _tink = tink;
        }
#endif
    }
}
