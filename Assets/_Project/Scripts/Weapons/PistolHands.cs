using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// The player's arms on the pistol. Every pose is a clip from Blender in the pistol's own space;
    /// the controller (built by PistolHandsBuilder) holds one layer per thing the pistol does, and
    /// <see cref="PistolViewModel"/> feeds it the same amounts it moves the pistol with.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PistolHands : MonoBehaviour
    {
        /// <summary>Layers of the controller after the base one, in the order the pistol's poses stack up.</summary>
        public static readonly string[] Layers = { "Sprint", "Reload", "Check", "Melee", "Wall", "Trigger" };

        public const string MagazineBone = "Magazine";
        public const string AimParameter = "Aim";
        public const string ReloadTimeParameter = "ReloadTime";
        public const string ReloadEmptyParameter = "ReloadEmpty";

        private static readonly int AimId = Animator.StringToHash(AimParameter);
        private static readonly int ReloadTimeId = Animator.StringToHash(ReloadTimeParameter);
        private static readonly int ReloadEmptyId = Animator.StringToHash(ReloadEmptyParameter);

        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _magazineBone;

        /// <summary>The arms under <paramref name="pistol"/>, now carrying its magazine; null when it has none.</summary>
        internal static PistolHands Find(Transform pistol, Transform magazine)
        {
            var hands = pistol.GetComponentInChildren<PistolHands>(true);
            if (hands == null)
            {
                return null;
            }

            // The bone rests where the magazine sits in the grip, so the part simply hangs under it.
            if (magazine != null)
            {
                magazine.SetParent(hands._magazineBone, true);
            }

            return hands;
        }

        internal void SetPose(float aim, float sprint, float reload, float check, float melee, float wall)
        {
            _animator.SetFloat(AimId, aim);
            _animator.SetLayerWeight(1, sprint);
            _animator.SetLayerWeight(2, reload);
            _animator.SetLayerWeight(3, check);
            _animator.SetLayerWeight(4, melee);
            _animator.SetLayerWeight(5, wall);
        }

        internal void SetReload(float progress, bool fromEmpty)
        {
            _animator.SetFloat(ReloadTimeId, progress);
            _animator.SetFloat(ReloadEmptyId, fromEmpty ? 1f : 0f);
        }

        internal void SetTrigger(float squeeze)
        {
            _animator.SetLayerWeight(6, squeeze);
        }

#if UNITY_EDITOR
        /// <summary>Called by the asset builder.</summary>
        public void Configure(Animator animator, Transform magazineBone)
        {
            _animator = animator;
            _magazineBone = magazineBone;
        }
#endif
    }
}
