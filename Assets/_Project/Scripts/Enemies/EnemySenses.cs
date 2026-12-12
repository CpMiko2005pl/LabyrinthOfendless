using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>What an enemy knows this frame. <see cref="EnemyBrain"/> gathers it; <see cref="EnemyStateMachine"/> decides on it.</summary>
    public struct EnemySenses
    {
        /// <summary>The player is alive and in sight.</summary>
        public bool TargetVisible;

        public bool TargetAlive;

        /// <summary>The player's feet. Meaningful only while <see cref="TargetVisible"/> is true.</summary>
        public Vector3 TargetPosition;

        public float TargetDistance;

        /// <summary>A noise worth checking was heard since the last frame.</summary>
        public bool HeardNoise;

        public Vector3 NoisePosition;

        /// <summary>The enemy was hurt since the last frame.</summary>
        public bool Damaged;

        /// <summary>Where the hurt came from: the attacker, or a point back along the hit.</summary>
        public Vector3 DamageOrigin;

        /// <summary>The enemy stands at its current destination, or cannot get any closer to it.</summary>
        public bool ReachedDestination;

        /// <summary>
        /// A trail of blood to follow: while searching, fresh drops nearby; while tracking, the next
        /// stretch of the trail. Only trackers (the hunters) ever get one.
        /// </summary>
        public bool ScentAvailable;

        /// <summary>Where the trail leads next. Meaningful only while <see cref="ScentAvailable"/> is true.</summary>
        public Vector3 ScentPosition;

        /// <summary>The enemy's own feet.</summary>
        public Vector3 Position;
    }
}
