namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>A single opening attack needs one uninterrupted warning in game time.</summary>
    public sealed class AmbushWarning
    {
        public const float Duration = 2.25f;
        private float _deadline;
        private float _retry;
        private bool _spent;

        public bool Pending { get; private set; }

        public bool Available(float now) => !_spent && now >= _retry;

        public void Begin(float now)
        {
            if (Pending || !Available(now)) return;
            Pending = true;
            _deadline = now + Duration;
        }

        public bool TryFinish(float now)
        {
            if (!Pending || now < _deadline) return false;
            Pending = false;
            _spent = true;
            return true;
        }

        public void Cancel(float now)
        {
            if (!Pending) return;
            Pending = false;
            _retry = now + 1f;
        }
    }
}
