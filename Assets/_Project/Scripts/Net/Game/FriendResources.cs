using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>What a friend's body is made of. Built by Tools/Labyrinth/Co-op/Build Friend Assets.</summary>
    public sealed class FriendResources : ScriptableObject
    {
        public const string ResourcePath = "Coop/FriendResources";

        [SerializeField] private RuntimeAnimatorController _controller;
        [Tooltip("One model per player number.")]
        [SerializeField] private GameObject[] _models = new GameObject[0];
        [Tooltip("Clothes per player number, put in place of any material whose name starts with the prefix.")]
        [SerializeField] private Material[] _clothes = new Material[0];
        [SerializeField] private string _clothesPrefix = "M_Peasant";
        [Tooltip("Names of the hair object to keep, per player number; the other hair is hidden.")]
        [SerializeField] private string[] _hair = new string[0];
        [Tooltip("The pistol in the right hand: position and rotation in the hand bone.")]
        [SerializeField] private Vector3 _pistolPosition;
        [SerializeField] private Vector3 _pistolRotation;

        public RuntimeAnimatorController Controller { get => _controller; set => _controller = value; }

        public GameObject[] Models { get => _models; set => _models = value; }

        public Material[] Clothes { get => _clothes; set => _clothes = value; }

        public string ClothesPrefix { get => _clothesPrefix; set => _clothesPrefix = value; }

        public string[] Hair { get => _hair; set => _hair = value; }

        public Vector3 PistolPosition { get => _pistolPosition; set => _pistolPosition = value; }

        public Vector3 PistolRotation { get => _pistolRotation; set => _pistolRotation = value; }
    }
}
