using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// Sounds and materials of the stones, flares and chalk, at Resources/Items/ItemResources.
    /// Filled by Tools/Labyrinth/Items/Build Item Assets; the files and their sources are in ASSETS.md.
    /// </summary>
    public sealed class ItemResources : ScriptableObject
    {
        public const string ResourcePath = "Items/ItemResources";

        [SerializeField] private AudioClip[] _stoneImpacts = new AudioClip[0];
        [SerializeField] private AudioClip _flareIgnite;
        [SerializeField] private AudioClip _flareBurn;
        [SerializeField] private AudioClip[] _chalkStrokes = new AudioClip[0];
        [SerializeField] private Material _flareFlame;
        [SerializeField] private Material _flareSparks;
        [SerializeField] private Material _flareSmoke;
        [SerializeField] private Material _chalk;

        private static ItemResources s_loaded;

        public AudioClip[] StoneImpacts { get => _stoneImpacts; set => _stoneImpacts = value ?? new AudioClip[0]; }
        public AudioClip FlareIgnite { get => _flareIgnite; set => _flareIgnite = value; }
        public AudioClip FlareBurn { get => _flareBurn; set => _flareBurn = value; }
        public AudioClip[] ChalkStrokes { get => _chalkStrokes; set => _chalkStrokes = value ?? new AudioClip[0]; }

        /// <summary>Labyrinth/Fire in flame mode, red.</summary>
        public Material FlareFlame { get => _flareFlame; set => _flareFlame = value; }

        /// <summary>Labyrinth/Fire in ember mode, for the sparks.</summary>
        public Material FlareSparks { get => _flareSparks; set => _flareSparks = value; }

        /// <summary>Labyrinth/Smoke with the wisp flipbook.</summary>
        public Material FlareSmoke { get => _flareSmoke; set => _flareSmoke = value; }

        /// <summary>Labyrinth/Chalk with the atlas of marks.</summary>
        public Material Chalk { get => _chalk; set => _chalk = value; }

        /// <summary>The asset, loaded once; an empty one with a warning when it has not been built.</summary>
        public static ItemResources Load()
        {
            if (s_loaded != null)
            {
                return s_loaded;
            }

            s_loaded = Resources.Load<ItemResources>(ResourcePath);
            if (s_loaded == null)
            {
                Debug.LogWarning("[Items] Resources/" + ResourcePath + " is missing. Run Tools/Labyrinth/Items/Build Item Assets.");
                s_loaded = CreateInstance<ItemResources>();
                s_loaded.hideFlags = HideFlags.HideAndDontSave;
            }

            return s_loaded;
        }

        /// <summary>One of <paramref name="clips"/> picked by <paramref name="roll"/> 0..1, or null.</summary>
        public static AudioClip Pick(AudioClip[] clips, float roll)
        {
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            return clips[Mathf.Min(clips.Length - 1, (int)(Mathf.Clamp01(roll) * clips.Length))];
        }
    }
}
