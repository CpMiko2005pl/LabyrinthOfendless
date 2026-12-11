using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>One shot: where it started, which way it flew and what, if anything, it hit.</summary>
    public readonly struct ShotResult
    {
        public ShotResult(Vector3 origin, Vector3 direction, bool hitSomething, RaycastHit hit, bool hitDamageable)
        {
            Origin = origin;
            Direction = direction;
            HitSomething = hitSomething;
            Point = hitSomething ? hit.point : origin + direction * 1000f;
            Normal = hitSomething ? hit.normal : -direction;
            Collider = hitSomething ? hit.collider : null;
            HitDamageable = hitDamageable;
        }

        public Vector3 Origin { get; }

        public Vector3 Direction { get; }

        public bool HitSomething { get; }

        public Vector3 Point { get; }

        public Vector3 Normal { get; }

        public Collider Collider { get; }

        /// <summary>True when the shot hurt something alive.</summary>
        public bool HitDamageable { get; }
    }
}
