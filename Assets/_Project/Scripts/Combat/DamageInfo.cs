using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>One hit: how much, what kind, where, from which direction and from whom.</summary>
    public readonly struct DamageInfo
    {
        public DamageInfo(float amount, DamageKind kind, Vector3 point, Vector3 direction, GameObject source, BodyPart bodyPart = BodyPart.Body)
        {
            Amount = amount;
            Kind = kind;
            Point = point;
            Direction = direction;
            Source = source;
            BodyPart = bodyPart;
        }

        /// <summary>Health points to take away.</summary>
        public float Amount { get; }

        public DamageKind Kind { get; }

        /// <summary>World position of the hit.</summary>
        public Vector3 Point { get; }

        /// <summary>Direction the hit travelled in, from the attacker towards the target.</summary>
        public Vector3 Direction { get; }

        /// <summary>Who dealt it, or null for falls and the world.</summary>
        public GameObject Source { get; }

        public BodyPart BodyPart { get; }

        /// <summary>The same hit with its amount multiplied and the body part replaced.</summary>
        public DamageInfo Scaled(float multiplier, BodyPart bodyPart)
        {
            return new DamageInfo(Amount * multiplier, Kind, Point, Direction, Source, bodyPart);
        }
    }
}
