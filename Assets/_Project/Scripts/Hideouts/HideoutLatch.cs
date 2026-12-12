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

        /// <summary>The leaf is solid for the player: closed or barred.</summary>
        public static bool BlocksPassage(HideoutDoorState state)
        {
            return state != HideoutDoorState.Open;
        }

        /// <summary>
        /// Only a barred door cuts the NavMesh. Enemies path through a closed one and push it open;
        /// Lost who reach a barred one pound on it.
        /// </summary>
        public static bool CutsNavMesh(HideoutDoorState state)
        {
            return state == HideoutDoorState.Barred;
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
