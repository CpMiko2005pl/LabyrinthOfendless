namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>How a hideout door stands. A short press opens and closes; a hold sets or lifts the bar.</summary>
    public enum HideoutDoorState
    {
        Closed,
        Open,
        Barred,
    }

    public static class HideoutLatch
    {
        public const float HoldSeconds = 0.55f;

        public static bool BlocksPassage(HideoutDoorState state)
        {
            return state != HideoutDoorState.Open;
        }

        /// <summary>A short press. A barred door stays barred.</summary>
        public static HideoutDoorState Tap(HideoutDoorState state)
        {
            switch (state)
            {
                case HideoutDoorState.Open:
                    return HideoutDoorState.Closed;
                case HideoutDoorState.Closed:
                    return HideoutDoorState.Open;
                default:
                    return HideoutDoorState.Barred;
            }
        }

        /// <summary>A held press. An open door closes and bars; a barred door unbars.</summary>
        public static HideoutDoorState Hold(HideoutDoorState state)
        {
            return state == HideoutDoorState.Barred ? HideoutDoorState.Closed : HideoutDoorState.Barred;
        }
    }
}
