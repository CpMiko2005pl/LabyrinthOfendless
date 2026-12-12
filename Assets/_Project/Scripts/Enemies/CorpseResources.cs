using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// The crows over the bodies: the raven model with its flight loop, its material and the
    /// caws, at Resources/Enemies/CorpseResources. Filled by Tools/Labyrinth/Enemies/Build Corpse Assets.
    /// </summary>
    public sealed class CorpseResources : ScriptableObject
    {
        public const string ResourcePath = "Enemies/CorpseResources";

        [SerializeField] private GameObject _raven;
        [SerializeField] private Material _ravenMaterial;
        [SerializeField] private AudioClip[] _caws = new AudioClip[0];
        [SerializeField] private AudioClip _flock;
        [Tooltip("Turn about Y that makes the model fly along its +Z, degrees.")]
        [SerializeField] private float _modelYaw;

        public GameObject Raven { get => _raven; set => _raven = value; }

        public Material RavenMaterial { get => _ravenMaterial; set => _ravenMaterial = value; }

        public AudioClip[] Caws { get => _caws; set => _caws = value ?? new AudioClip[0]; }

        /// <summary>Wings of several birds settling, played once when a flock arrives.</summary>
        public AudioClip Flock { get => _flock; set => _flock = value; }

        public float ModelYaw { get => _modelYaw; set => _modelYaw = value; }

        private static CorpseResources s_loaded;
        private static bool s_tried;

        /// <summary>The asset, or null while it has not been built.</summary>
        public static CorpseResources Load()
        {
            if (!s_tried)
            {
                s_tried = true;
                s_loaded = Resources.Load<CorpseResources>(ResourcePath);
            }

            return s_loaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_loaded = null;
            s_tried = false;
        }
    }
}
