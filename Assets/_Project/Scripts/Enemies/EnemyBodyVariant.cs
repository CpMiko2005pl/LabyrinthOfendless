using System;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// One human model and the ways it may be dressed: clothes and skin materials, hair styles
    /// shown by name, an optional beard and the voice. Each enemy picks one of each.
    /// </summary>
    [Serializable]
    public sealed class EnemyBodyVariant
    {
        [SerializeField] private GameObject _model;
        [SerializeField] private Material[] _clothes = new Material[0];
        [SerializeField] private Material[] _skins = new Material[0];
        [Tooltip("Names of the hair objects under the model. An empty entry leaves the head bare.")]
        [SerializeField] private string[] _hairStyles = new string[0];
        [SerializeField] private string _beard = string.Empty;
        [SerializeField, Range(0f, 1f)] private float _beardChance;
        [SerializeField] private AudioClip[] _painClips = new AudioClip[0];
        [SerializeField, Range(0.5f, 2f)] private float _voicePitch = 1f;

        public EnemyBodyVariant()
        {
        }

        public EnemyBodyVariant(GameObject model, Material[] clothes, Material[] skins, string[] hairStyles, string beard, float beardChance, AudioClip[] painClips, float voicePitch)
        {
            _model = model;
            _clothes = clothes ?? new Material[0];
            _skins = skins ?? new Material[0];
            _hairStyles = hairStyles ?? new string[0];
            _beard = beard ?? string.Empty;
            _beardChance = Mathf.Clamp01(beardChance);
            _painClips = painClips ?? new AudioClip[0];
            _voicePitch = voicePitch;
        }

        /// <summary>Humanoid model with an Animator and avatar, as imported.</summary>
        public GameObject Model => _model;

        /// <summary>Materials that may stand in any slot holding one of them.</summary>
        public Material[] Clothes => _clothes;

        public Material[] Skins => _skins;
        public string[] HairStyles => _hairStyles;
        public string Beard => _beard;
        public float BeardChance => _beardChance;
        public AudioClip[] PainClips => _painClips;
        public float VoicePitch => _voicePitch;
    }
}
