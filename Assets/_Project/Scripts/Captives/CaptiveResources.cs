using UnityEngine;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// The cage's meshes and materials and the prisoner's animator, put together by
    /// Tools/Labyrinth/Captives/Build Captive Assets (CaptiveAssetBuilder) from
    /// Models/Props/captive_cage (Tools/blender/props/cage.py -- captive), the scanned rusty iron
    /// and wet wood of the props, and clips of the Universal Animation Library.
    /// </summary>
    public sealed class CaptiveResources : ScriptableObject
    {
        public const string ResourcePath = "Captives/CaptiveResources";

        [SerializeField] private Mesh _cage;
        [SerializeField] private Material[] _cageMaterials;
        [SerializeField] private Mesh _door;
        [SerializeField] private Mesh _padlock;
        [SerializeField] private Material _iron;
        [SerializeField] private RuntimeAnimatorController _prisonerController;

        private static CaptiveResources s_loaded;

        /// <summary>Bars, frame and deck; local +Z is the front with the door, the deck top at <see cref="CaptiveCageShape.Deck"/>.</summary>
        public Mesh Cage { get => _cage; set => _cage = value; }

        /// <summary>One per sub-mesh of <see cref="Cage"/>: iron, then wood.</summary>
        public Material[] CageMaterials { get => _cageMaterials; set => _cageMaterials = value; }

        /// <summary>The barred door, origin on its hinge axis at the floor.</summary>
        public Mesh Door { get => _door; set => _door = value; }

        /// <summary>The padlock, origin where its shackle hangs in the hasp.</summary>
        public Mesh Padlock { get => _padlock; set => _padlock = value; }

        public Material Iron { get => _iron; set => _iron = value; }

        /// <summary>States named in <see cref="CaptiveAnimator"/>, parameter Speed (m/s) for walking and running.</summary>
        public RuntimeAnimatorController PrisonerController { get => _prisonerController; set => _prisonerController = value; }

        public bool IsComplete => _cage != null && _door != null && _padlock != null && _iron != null
            && _cageMaterials != null && _cageMaterials.Length >= 2;

        public static CaptiveResources Load()
        {
            if (s_loaded == null)
            {
                s_loaded = Resources.Load<CaptiveResources>(ResourcePath);
            }

            return s_loaded;
        }
    }

    /// <summary>Where the parts of the cage model sit, in the cage's local space (metres; +Z the front).</summary>
    public static class CaptiveCageShape
    {
        /// <summary>Top of the plank deck the prisoner sits or stands on.</summary>
        public const float Deck = 0.17f;

        /// <summary>The door's hinge axis at the floor; the door hangs toward -X from it.</summary>
        public static readonly Vector3 Hinge = new Vector3(0.42f, 0f, 0.8f);

        /// <summary>Where the padlock's shackle hangs in the hasp.</summary>
        public static readonly Vector3 Lock = new Vector3(-0.42f, 1.05f, 0.85f);

        /// <summary>The door swings out this far, degrees about +Y.</summary>
        public const float DoorOpenAngle = 105f;

        /// <summary>Outer half sizes for the colliders: across, height, front to back.</summary>
        public static readonly Vector3 HalfSize = new Vector3(0.87f, 1.02f, 0.82f);

        /// <summary>Middle of the doorway, just outside the bars, on the floor.</summary>
        public static readonly Vector3 DoorwayOutside = new Vector3(0f, 0f, 1.45f);
    }

    /// <summary>The states of the prisoner's animator.</summary>
    public static class CaptiveAnimator
    {
        public const string SpeedParameter = "Speed";
        public const string Locomotion = "Locomotion";
        public const string Crouched = "Crouched";
        public const string AtBars = "AtBars";
        public const string Call = "Call";
        public const string Throw = "Throw";
        public const string Grab = "Grab";

        public static readonly int SpeedHash = Animator.StringToHash(SpeedParameter);
        public static readonly int LocomotionHash = Animator.StringToHash(Locomotion);
        public static readonly int CrouchedHash = Animator.StringToHash(Crouched);
        public static readonly int AtBarsHash = Animator.StringToHash(AtBars);
        public static readonly int CallHash = Animator.StringToHash(Call);
        public static readonly int ThrowHash = Animator.StringToHash(Throw);
        public static readonly int GrabHash = Animator.StringToHash(Grab);

        /// <summary>The animation library clip behind each state.</summary>
        public static readonly (string state, string clip)[] Clips =
        {
            (Crouched, "Crouch_Idle_Loop"),
            (AtBars, "Idle_Rail_Loop"),
            (Call, "Idle_Rail_Call"),
            (Throw, "OverhandThrow"),
            (Grab, "PickUp_Table"),
        };
    }
}
