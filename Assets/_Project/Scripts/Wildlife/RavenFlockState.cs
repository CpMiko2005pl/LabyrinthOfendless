namespace LabyrinthOfEndless.Wildlife
{
    public enum RavenFlockState
    {
        /// <summary>Sitting on its perch.</summary>
        Perched = 0,
        /// <summary>Startled: circling above the place it rose from, then it settles elsewhere.</summary>
        Circling = 1,
        /// <summary>Flying to a perch and landing on it.</summary>
        Landing = 2,
        /// <summary>Flying off out of sight (the omen, heavy rain, a body taken away).</summary>
        Leaving = 3,
        /// <summary>Gone; not simulated or drawn until it comes back.</summary>
        Away = 4,
        /// <summary>Circling, silent and high, over a body.</summary>
        Gathering = 5,
    }
}
