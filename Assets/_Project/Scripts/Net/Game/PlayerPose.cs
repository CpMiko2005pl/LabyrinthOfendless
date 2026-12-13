using System;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    [Flags]
    public enum PlayerPoseFlags : byte
    {
        None = 0,
        Sprinting = 1,
        Crouching = 2,
        Lamp = 4,
        Aiming = 8,
        Airborne = 16
    }

    /// <summary>How a player stands, moves and looks at one moment of the host's clock.</summary>
    public struct PlayerPose
    {
        private const float MaxSpeed = 60f;

        public double Time;
        public NetPosition Position;
        public float Yaw;
        public float Pitch;
        public Vector3 Velocity;
        public PlayerPoseFlags Flags;

        public bool Has(PlayerPoseFlags flag) => (Flags & flag) != 0;

        public void Write(NetWriter writer)
        {
            writer.Double(Time);
            Position.Write(writer);
            writer.Angle(Yaw).Unit(Pitch / 90f)
                .Unit(Velocity.x / MaxSpeed).Unit(Velocity.y / MaxSpeed).Unit(Velocity.z / MaxSpeed)
                .Byte((byte)Flags);
        }

        public static PlayerPose Read(NetReader reader)
        {
            var pose = new PlayerPose { Time = reader.Double(), Position = NetPosition.Read(reader), Yaw = reader.Angle(), Pitch = reader.Unit() * 90f };
            float x = reader.Unit() * MaxSpeed;
            float y = reader.Unit() * MaxSpeed;
            pose.Velocity = new Vector3(x, y, reader.Unit() * MaxSpeed);
            pose.Flags = (PlayerPoseFlags)reader.Byte();
            return pose;
        }
    }
}
