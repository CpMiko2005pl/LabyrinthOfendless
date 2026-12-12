namespace LabyrinthOfEndless.Enemies
{
    /// <summary>What an enemy is doing (DESIGN.md 5: calm, patrol, checking a noise, chase, fight, search, retreat).</summary>
    public enum EnemyState
    {
        /// <summary>Standing near its lair.</summary>
        Idle,

        /// <summary>Walking to a random spot near its lair.</summary>
        Wander,

        /// <summary>Going to see what made a noise.</summary>
        Investigate,

        /// <summary>Running after the player, or to where it last saw them.</summary>
        Chase,

        /// <summary>Swinging at the player; it does not move until the blow is over.</summary>
        Attack,

        /// <summary>Reeling from a hit.</summary>
        Stagger,

        /// <summary>Looking around where the player or a noise was last.</summary>
        Search,

        /// <summary>Walking back to its lair after giving up.</summary>
        Return,

        Dead,
        /// <summary>Following a trail of blood towards the wounded player it lost (DESIGN.md 4.3).</summary>
        Track,
    }
}
