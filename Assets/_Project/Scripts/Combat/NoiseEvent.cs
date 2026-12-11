using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>A sound others may hear: where it was made, how far it carries and who made it.</summary>
    public readonly struct NoiseEvent
    {
        public NoiseEvent(Vector3 position, float radius, GameObject source)
        {
            Position = position;
            Radius = radius;
            Source = source;
        }

        public Vector3 Position { get; }

        /// <summary>Distance in metres at which the sound can still be heard.</summary>
        public float Radius { get; }

        public GameObject Source { get; }
    }
}
