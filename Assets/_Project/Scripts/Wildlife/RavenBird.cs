using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>One raven of a flock: where it sits or flies and how its wings, head and tail stand. Scene space.</summary>
    public struct RavenBird
    {
        /// <summary>Where it sits (or is about to land), feet.</summary>
        public Vector3 Seat;
        public float SeatYaw;

        /// <summary>Feet while seated, body centre while flying.</summary>
        public Vector3 Position;
        public Vector3 Velocity;
        public bool Seated;

        /// <summary>Seconds left before it leaves the seat after the flock was startled.</summary>
        public float Delay;

        // Flight.
        public float Yaw;
        public float YawRate;
        public float Pitch;
        public float Roll;
        public float FlapPhase;
        public float FlapRate;
        public float FlapAmplitude;
        public float WingRest;
        public float Fold;
        public float GlideTimer;
        public bool Gliding;
        public float CirclePhase;
        public float CircleRadius;
        public float CircleSpeed;
        public float CircleHeight;

        // Sitting.
        public float HeadYaw;
        public float HeadYawTarget;
        public float HeadPitch;
        public float HeadPitchTarget;
        public float NextLook;
        public float NextHop;
        public float HopTime;
        public Vector3 HopFrom;
        public float Tail;
        public float TailKick;
        public float Shrug;

        /// <summary>When the bird next shakes its wings on the seat, and how far into that shake it is (1 and over: not shaking).</summary>
        public float NextRuffle;
        public float Ruffle;

        public float Brightness;
        public uint Seed;
    }
}
