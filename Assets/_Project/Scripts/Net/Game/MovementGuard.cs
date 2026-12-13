using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// The host's check that a guest walks and does not fly: a budget of distance that fills as
    /// fast as anyone can run or fall, with room for a late bunch of poses.
    /// </summary>
    public sealed class MovementGuard
    {
        private const float MetresPerSecond = 11f;
        private const float MostMetres = 14f;

        private float _budget = MostMetres;
        private bool _known;
        private double _time;
        private NetPosition _place;

        /// <summary>The last place that was believed.</summary>
        public NetPosition Place => _place;

        /// <summary>Forgets where the player was: after the host itself has moved them.</summary>
        public void Reset() => _known = false;

        public bool Accept(in PlayerPose pose, System.Func<NetPosition, Vector3> toScene)
        {
            if (!_known)
            {
                _known = true;
                _time = pose.Time;
                _place = pose.Position;
                _budget = MostMetres;
                return true;
            }

            _budget = Mathf.Min(MostMetres, _budget + Mathf.Clamp((float)(pose.Time - _time), 0f, 2f) * MetresPerSecond);
            _time = pose.Time;
            Vector3 step = toScene(pose.Position) - toScene(_place);
            step.y *= 0.3f;
            float length = step.magnitude;
            if (length > _budget) return false;
            _budget -= length;
            _place = pose.Position;
            return true;
        }
    }
}
