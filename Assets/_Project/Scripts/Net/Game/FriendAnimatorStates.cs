using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>Names inside the friend's animator controller, shared by its builder and the game.</summary>
    public static class FriendAnimatorStates
    {
        public const string Speed = "Speed";
        public const string Stand = "Stand";
        public const string Crouch = "Crouch";
        public const string Fall = "Fall";
        public const string Down = "Down";
        public const string Help = "Help";
        public const string ArmsLayer = "Arms";
        public const string ArmsLow = "ArmsLow";
        public const string ArmsAim = "ArmsAim";
        public const string ArmsShoot = "ArmsShoot";
        public const string ArmsReload = "ArmsReload";
        public const string ArmsBlow = "ArmsBlow";

        public static readonly int SpeedHash = Animator.StringToHash(Speed);
        public static readonly int StandHash = Animator.StringToHash(Stand);
        public static readonly int CrouchHash = Animator.StringToHash(Crouch);
        public static readonly int DownHash = Animator.StringToHash(Down);
        public static readonly int HelpHash = Animator.StringToHash(Help);
        public static readonly int ArmsLowHash = Animator.StringToHash(ArmsLow);
        public static readonly int ArmsAimHash = Animator.StringToHash(ArmsAim);
        public static readonly int ArmsShootHash = Animator.StringToHash(ArmsShoot);
        public static readonly int ArmsReloadHash = Animator.StringToHash(ArmsReload);
        public static readonly int ArmsBlowHash = Animator.StringToHash(ArmsBlow);
    }
}
