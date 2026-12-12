using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// What a raven looks and sounds like: the perched and the flying model with their far
    /// versions (Tools/blender/creatures/raven.py), the two materials of the Labyrinth/Raven
    /// shader, the calls and the wing bursts. At <c>Resources/Wildlife/RavenLook</c>; rebuilt by
    /// <c>Tools/Labyrinth/Wildlife/Build Raven Assets</c>.
    /// </summary>
    public sealed class RavenLook : ScriptableObject
    {
        public const string ResourcePath = "Wildlife/RavenLook";

        [SerializeField] private Mesh _perched;
        [SerializeField] private Mesh _perchedFar;
        [SerializeField] private Mesh _flying;
        [SerializeField] private Mesh _flyingFar;
        [SerializeField] private Material _perchedMaterial;
        [SerializeField] private Material _flyingMaterial;
        [SerializeField] private AudioClip[] _calls = new AudioClip[0];
        [SerializeField] private AudioClip[] _wingBursts = new AudioClip[0];

        [Tooltip("Beyond this distance from the camera a bird is drawn with its far model, metres.")]
        [SerializeField, Min(1f)] private float _farDistance = 28f;

        [Tooltip("Loudness of a flock's calls and wing bursts.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;

        public Mesh Perched => _perched;
        public Mesh PerchedFar => _perchedFar != null ? _perchedFar : _perched;
        public Mesh Flying => _flying;
        public Mesh FlyingFar => _flyingFar != null ? _flyingFar : _flying;
        public Material PerchedMaterial => _perchedMaterial;
        public Material FlyingMaterial => _flyingMaterial;
        public AudioClip[] Calls => _calls;
        public AudioClip[] WingBursts => _wingBursts;
        public float FarDistance => _farDistance;
        public float Volume => _volume;

        /// <summary>True when both models and both materials are there; sounds are optional.</summary>
        public bool IsComplete => _perched != null && _flying != null && _perchedMaterial != null && _flyingMaterial != null;

        /// <summary>For the asset builder.</summary>
        public void Assign(Mesh perched, Mesh perchedFar, Mesh flying, Mesh flyingFar, Material perchedMaterial,
            Material flyingMaterial, AudioClip[] calls, AudioClip[] wingBursts)
        {
            _perched = perched;
            _perchedFar = perchedFar;
            _flying = flying;
            _flyingFar = flyingFar;
            _perchedMaterial = perchedMaterial;
            _flyingMaterial = flyingMaterial;
            _calls = calls ?? new AudioClip[0];
            _wingBursts = wingBursts ?? new AudioClip[0];
        }

        private static RavenLook s_loaded;
        private static bool s_tried;

        /// <summary>The asset, or null while it has not been built.</summary>
        public static RavenLook Load()
        {
            if (!s_tried)
            {
                s_tried = true;
                s_loaded = Resources.Load<RavenLook>(ResourcePath);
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
