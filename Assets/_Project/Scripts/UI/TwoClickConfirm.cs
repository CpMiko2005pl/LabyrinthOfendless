namespace LabyrinthOfEndless.UI
{
    /// <summary>A click that asks again: the first click arms it, a second within the window confirms. No dialog.</summary>
    public sealed class TwoClickConfirm
    {
        public const float WindowSeconds = 5f;

        private readonly float _window;
        private bool _armed;
        private float _armedAt;

        public TwoClickConfirm(float windowSeconds = WindowSeconds)
        {
            _window = windowSeconds;
        }

        public bool IsArmed => _armed;

        /// <summary>True when this click confirms; otherwise it arms the confirmation.</summary>
        public bool Click(float now)
        {
            if (_armed && now - _armedAt <= _window)
            {
                _armed = false;
                return true;
            }

            _armed = true;
            _armedAt = now;
            return false;
        }
    }
}
