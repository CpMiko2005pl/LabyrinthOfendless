using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    public sealed class GateState
    {
        public const float LiftSeconds = 2.5f;
        public const float PrySeconds = 20f;
        public bool Closed { get; private set; }
        public float Progress { get; private set; }
        private int _side;
        private float _prying;
        private bool _released;

        public bool CanLift(float side) => Closed && side * _side > 0;

        public bool Close(float side)
        {
            if (Closed || Mathf.Abs(side) < 0.65f) return false;
            _side = side > 0 ? 1 : -1;
            Closed = true;
            _released = false;
            Progress = _prying = 0;
            return true;
        }

        public bool Tick(float dt, float side, bool held, bool hunter)
        {
            if (!Closed) return false;
            if (!held) _released = true;
            Progress = _released && held && CanLift(side) ? Progress + dt / LiftSeconds : 0;
            _prying = hunter ? _prying + dt : 0;
            if (Progress < 1 && _prying < PrySeconds) return false;
            Closed = false;
            Progress = _prying = 0;
            return true;
        }
    }
}
