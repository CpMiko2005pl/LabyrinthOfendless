using UnityEngine;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// What the catwalks are built from: gpt3's Walk and Break decks (Models/Props/HunterQuarter),
    /// the spans, ramps and ladders of Tools/blender/props/catwalks.py, three LODs each, the two
    /// materials they share, and a clip the climbing hunters move to. Written by
    /// Tools/Labyrinth/Catwalks/Build Catwalk Assets.
    /// </summary>
    public sealed class CatwalkResources : ScriptableObject
    {
        public const string ResourcePath = "Catwalks/CatwalkResources";

        public Mesh[] Walk;
        public Mesh[] Break;
        public Mesh[] Span;
        public Mesh[] SpanOpen;
        public Mesh[] Ramp05;
        public Mesh[] Ramp10;
        public Mesh[] Ladder08;
        public Mesh[] Ladder10;
        public Mesh[] Ladder12;

        /// <summary>Rough wood and hessian, in the submesh order of every model.</summary>
        public Material[] Materials;

        /// <summary>Played on a hunter while it goes up or down a ladder; may be null.</summary>
        public AnimationClip ClimbClip;

        [SerializeField] private AudioClip _boardCrack;
        [SerializeField] private AudioClip _shot;
        public AudioClip BoardCrack => _boardCrack;
        public AudioClip Shot => _shot;

#if UNITY_EDITOR
        public void SetAmbushAudio(AudioClip warning, AudioClip shot)
        {
            _boardCrack = warning;
            _shot = shot;
        }
#endif

        private static CatwalkResources s_loaded;

        public bool IsComplete => Full(Walk) && Full(Break) && Full(Span) && Full(SpanOpen) && Full(Ramp05) && Full(Ramp10)
            && Full(Ladder08) && Full(Ladder10) && Full(Ladder12) && Materials != null && Materials.Length == 2
            && Materials[0] != null && Materials[1] != null;

        public static CatwalkResources Load()
        {
            if (s_loaded == null)
            {
                s_loaded = Resources.Load<CatwalkResources>(ResourcePath);
            }

            return s_loaded;
        }

        /// <summary>The ladder nearest a height, and the vertical scale that brings it to that height.</summary>
        public Mesh[] LadderFor(float height, out float scale)
        {
            int metres = height < 9f ? 8 : height < 11f ? 10 : 12;
            scale = height / metres;
            return metres == 8 ? Ladder08 : metres == 10 ? Ladder10 : Ladder12;
        }

        private static bool Full(Mesh[] lods)
        {
            if (lods == null || lods.Length != 3)
            {
                return false;
            }

            for (int i = 0; i < lods.Length; i++)
            {
                if (lods[i] == null)
                {
                    return false;
                }
            }

            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_loaded = null;
        }
    }
}
