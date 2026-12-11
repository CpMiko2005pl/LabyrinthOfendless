namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Physics layers used by the game. The indices match ProjectSettings/TagManager.asset,
    /// so they are safe to use in field initializers and constants.
    /// </summary>
    public static class GameLayers
    {
        /// <summary>Walkable surfaces: maze floor, ramps, stairs.</summary>
        public const int Ground = 8;

        /// <summary>Maze walls and anything else that is part of the static world shell.</summary>
        public const int Wall = 9;

        public const int Player = 10;

        public const int Enemy = 11;

        /// <summary>Rocks, rubble, crates and other solid decoration.</summary>
        public const int Prop = 12;

        /// <summary>Things the player can use with the interact key.</summary>
        public const int Interactable = 13;

        public const int GroundMask = 1 << Ground;
        public const int WallMask = 1 << Wall;
        public const int PlayerMask = 1 << Player;
        public const int EnemyMask = 1 << Enemy;
        public const int PropMask = 1 << Prop;
        public const int InteractableMask = 1 << Interactable;

        /// <summary>The static world: everything a character stands on or bumps into.</summary>
        public const int WorldMask = GroundMask | WallMask | PropMask;

        /// <summary>What stops a bullet: the static world and both kinds of characters.</summary>
        public const int BulletMask = WorldMask | PlayerMask | EnemyMask;

        /// <summary>What blocks a line of sight between two characters.</summary>
        public const int SightBlockingMask = WorldMask;
    }
}
