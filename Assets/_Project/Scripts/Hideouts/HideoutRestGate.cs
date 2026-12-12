namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>
    /// One rest per visit. A rest needs a fresh press of E held for <see cref="HideoutRestRules.HoldSeconds"/>
    /// in the room of a barred hideout; after it, that room gives no more rest until the player has
    /// left it. A room the run was continued in counts as already rested in.
    /// </summary>
    public sealed class HideoutRestGate
    {
        private long _spent;
        private bool _armed;
        private float _held;

        /// <summary>The hideout rested in during the current visit, or 0.</summary>
        public long Spent => _spent;

        public void MarkSpent(long hideoutId)
        {
            _spent = hideoutId;
        }

        /// <param name="room">Hideout whose room the player stands in, or 0.</param>
        /// <param name="canRest">The door is barred, the player is not looking at it and input is allowed.</param>
        /// <returns>True on the frame a rest happens.</returns>
        public bool Tick(long room, bool canRest, bool pressed, bool held, float deltaTime)
        {
            if (room != _spent)
            {
                _spent = 0;
            }

            if (room == 0 || !canRest || room == _spent)
            {
                _armed = false;
                _held = 0f;
                return false;
            }

            if (pressed)
            {
                _armed = true;
                _held = 0f;
            }

            if (!_armed || !held)
            {
                _armed = false;
                _held = 0f;
                return false;
            }

            _held += deltaTime;
            if (_held < HideoutRestRules.HoldSeconds)
            {
                return false;
            }

            _armed = false;
            _held = 0f;
            _spent = room;
            return true;
        }
    }
}
