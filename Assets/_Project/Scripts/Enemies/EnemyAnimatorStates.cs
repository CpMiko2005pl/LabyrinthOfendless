using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Names inside the enemy animator controller. The asset builder creates states and
    /// parameters with these names and the runtime plays them, so both read them from here.
    /// Attack states are named by <see cref="EnemyAttackMove.State"/>.
    /// </summary>
    public static class EnemyAnimatorStates
    {
        /// <summary>Float parameter: planar speed in m/s, which drives the locomotion blend tree.</summary>
        public const string SpeedParameter = "Speed";

        /// <summary>Blend tree from standing through walking and jogging to sprinting.</summary>
        public const string Locomotion = "Locomotion";

        public const string HitBody = "Hit_Body";
        public const string HitHead = "Hit_Head";
        public const string Death = "Death";

        public static readonly int SpeedHash = Animator.StringToHash(SpeedParameter);
        public static readonly int LocomotionHash = Animator.StringToHash(Locomotion);
        public static readonly int HitBodyHash = Animator.StringToHash(HitBody);
        public static readonly int HitHeadHash = Animator.StringToHash(HitHead);
        public static readonly int DeathHash = Animator.StringToHash(Death);
    }
}
