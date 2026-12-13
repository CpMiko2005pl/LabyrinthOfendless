using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// The recent poses of one remote player and the smooth movement between them. When the
    /// next pose is late the body goes on a short way by itself; when it turns out to have been
    /// elsewhere, it glides there instead of jumping.
    /// </summary>
    public sealed class PoseTrack
    {
        private const int Capacity = 64;
        private const double MaxGuessSeconds = 0.25d;
        private const float TeleportDistance = 6f;
        private const float GlideRate = 9f;

        private readonly List<PlayerPose> _poses = new List<PlayerPose>(Capacity);
        private Vector3 _glide;
        private bool _shown;
        private NetPosition _last;
        private bool _guessed;
        private double _guessedFrom;

        public int Count => _poses.Count;

        public double NewestTime => _poses.Count > 0 ? _poses[_poses.Count - 1].Time : double.NegativeInfinity;

        /// <summary>False when the pose is older than one already here.</summary>
        public bool Add(in PlayerPose pose)
        {
            if (pose.Time <= NewestTime) return false;
            if (_poses.Count == Capacity) _poses.RemoveAt(0);
            _poses.Add(pose);
            return true;
        }

        /// <summary>The pose at a moment, with its scene position. False before the first pose has come.</summary>
        public bool Sample(double time, float deltaTime, System.Func<NetPosition, Vector3> toScene, System.Func<Vector3, NetPosition> toNet, out PlayerPose pose, out Vector3 scene)
        {
            pose = default;
            scene = default;
            if (_poses.Count == 0) return false;
            while (_poses.Count > 2 && _poses[1].Time <= time) _poses.RemoveAt(0);

            PlayerPose from = _poses[0];
            PlayerPose newest = _poses[_poses.Count - 1];
            bool guessing = time > newest.Time;
            if (guessing)
            {
                float ahead = (float)System.Math.Min(MaxGuessSeconds, time - newest.Time);
                pose = newest;
                scene = toScene(newest.Position) + new Vector3(newest.Velocity.x, 0f, newest.Velocity.z) * ahead;
            }
            else if (_poses.Count == 1 || time <= from.Time)
            {
                pose = from;
                scene = toScene(from.Position);
            }
            else
            {
                PlayerPose to = _poses[1];
                float t = Mathf.Clamp01((float)((time - from.Time) / (to.Time - from.Time)));
                Vector3 a = toScene(from.Position);
                Vector3 b = toScene(to.Position);
                bool leap = (b - a).sqrMagnitude > TeleportDistance * TeleportDistance;
                scene = leap ? (t < 1f ? a : b) : Vector3.Lerp(a, b, t);
                pose = t < 0.5f ? from : to;
                pose.Yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, t);
                pose.Pitch = Mathf.Lerp(from.Pitch, to.Pitch, t);
                pose.Velocity = Vector3.Lerp(from.Velocity, to.Velocity, t);
            }

            // Coming back from a guess: start from where the body was shown and glide off the difference.
            if (_shown && _guessed && newest.Time > _guessedFrom)
            {
                Vector3 off = toScene(_last) - scene;
                _glide = off.magnitude < TeleportDistance ? off : Vector3.zero;
            }

            _guessed = guessing;
            _guessedFrom = newest.Time;
            _glide *= Mathf.Exp(-GlideRate * deltaTime);
            scene += _glide;
            _last = toNet(scene);
            _shown = true;
            pose.Position = _last;
            return true;
        }
    }
}
