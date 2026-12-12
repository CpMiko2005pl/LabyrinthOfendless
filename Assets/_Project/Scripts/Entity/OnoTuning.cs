namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// The numbers behind Ono, in one place: when it comes, how it is announced, where it
    /// appears, how fast it closes in while unobserved, how it is seen and how it is escaped.
    /// The defaults are the tuned values; tests build their own copies.
    /// </summary>
    public sealed class OnoTuning
    {
        // ---- When it comes ----

        /// <summary>No episode in the first minutes of a run (seconds since the scene started).</summary>
        public float MinRunSeconds { get; set; } = 240f;

        /// <summary>How often the dice are rolled while an episode may start, seconds.</summary>
        public float CheckInterval { get; set; } = 15f;

        /// <summary><c>Atmosphere.Darkness</c> from which it is night for Ono.</summary>
        public float NightDarkness { get; set; } = 0.6f;

        /// <summary>A night episode ends when the darkness falls below this (dawn).</summary>
        public float DawnDarkness { get; set; } = 0.3f;

        /// <summary>Chance per roll at night in the first regions.</summary>
        public float NightChance { get; set; } = 0.1f;

        /// <summary>Added to the night chance for every region of depth.</summary>
        public float NightChancePerDepth { get; set; } = 0.05f;

        public float MaxNightChance { get; set; } = 0.45f;

        /// <summary>Chance per roll at night before the first episode of the run: the first night is rarely spared.</summary>
        public float FirstNightChance { get; set; } = 0.3f;

        /// <summary>By day it comes only this deep, and only in thick fog.</summary>
        public int DayMinDepth { get; set; } = 2;

        /// <summary>By day it comes only while the fog shortens sight to this, metres.</summary>
        public float DayFogVisibility { get; set; } = 35f;

        public float DayChancePerDepth { get; set; } = 0.02f;

        public float MaxDayChance { get; set; } = 0.12f;

        /// <summary>Least time between the end of one episode and the start of the next, seconds.</summary>
        public float MinPause { get; set; } = 150f;

        // ---- The announcement ----

        /// <summary>Announcement of an ordinary episode: birds fall silent, fog thickens, fires dim; seconds before it can be seen.</summary>
        public float AnnounceSeconds { get; set; } = 12f;

        /// <summary>Random extra on top of <see cref="AnnounceSeconds"/>, seconds.</summary>
        public float AnnounceJitter { get; set; } = 6f;

        /// <summary>The first episode of a run is announced longer.</summary>
        public float FirstAnnounceSeconds { get; set; } = 25f;

        /// <summary>Dread reached by the end of the announcement.</summary>
        public float AnnounceDread { get; set; } = 0.5f;

        // ---- Where it appears ----

        /// <summary>Walk along the corridors from the player to where it appears, metres.</summary>
        public float SpawnMin { get; set; } = 30f;

        public float SpawnMax { get; set; } = 60f;

        public float FirstSpawnMin { get; set; } = 45f;

        public float FirstSpawnMax { get; set; } = 72f;

        /// <summary>Never closer than this in a straight line when it appears, metres.</summary>
        public float SpawnMinStraight { get; set; } = 20f;

        // ---- How it moves ----

        /// <summary>It moves only after being unobserved this long, seconds: no jitter at the edge of the view.</summary>
        public float UnwatchedGrace { get; set; } = 0.15f;

        /// <summary>Speed within <see cref="NearDistance"/>, m/s: more than a walk, less than a sprint.</summary>
        public float NearSpeed { get; set; } = 4.2f;

        /// <summary>Speed between near and far, m/s: about a sprint.</summary>
        public float MidSpeed { get; set; } = 5.8f;

        /// <summary>Speed beyond <see cref="FarDistance"/>, m/s: a turned back costs many metres.</summary>
        public float FarSpeed { get; set; } = 9f;

        public float NearDistance { get; set; } = 10f;

        public float FarDistance { get; set; } = 25f;

        /// <summary>Speeds of the first episode of a run are scaled by this.</summary>
        public float FirstEpisodeSpeedScale { get; set; } = 0.75f;

        /// <summary>Extra speed per region of depth, as a fraction; capped at five regions.</summary>
        public float SpeedPerDepth { get; set; } = 0.04f;

        /// <summary>Within this, horizontally, the player dies, metres.</summary>
        public float KillDistance { get; set; } = 1.2f;

        /// <summary>Path farther than this and out of sight: it reappears nearer instead of walking, metres.</summary>
        public float RelocateDistance { get; set; } = 95f;

        /// <summary>No way to the player for this long and out of sight: it reappears elsewhere, seconds.</summary>
        public float RelocateAfterNoPath { get; set; } = 6f;

        // ---- How it is seen ----

        /// <summary>At deep night, without a light on it, it is made out only this close, metres.</summary>
        public float UnlitSight { get; set; } = 10f;

        /// <summary>The flashlight shows it this far (its range), metres.</summary>
        public float BeamReach { get; set; } = 26f;

        /// <summary>A lightning flash brighter than this shows it as far as the fog allows.</summary>
        public float LightningReveal { get; set; } = 0.35f;

        // ---- Dread ----

        public float DreadRise { get; set; } = 0.3f;

        /// <summary>Dread falls this much per second once it has gone: about 40 s from full.</summary>
        public float DreadFall { get; set; } = 0.025f;

        /// <summary>Dread is full at this distance, metres.</summary>
        public float FullDreadDistance { get; set; } = 4f;

        /// <summary>Dread is at the announcement level at this distance and farther, metres.</summary>
        public float FarDreadDistance { get; set; } = 45f;

        /// <summary>Dread held while it stands outside the player's barred hideout.</summary>
        public float HideoutDread { get; set; } = 0.85f;

        /// <summary>Dread held while it stands withdrawing in view.</summary>
        public float LingerDread { get; set; } = 0.35f;

        // ---- Escape ----

        /// <summary>Hiding counts only while it is farther than this, metres.</summary>
        public float HideMinDistance { get; set; } = 5f;

        /// <summary>Water at least this deep at the player's feet makes it lose the trail, metres.</summary>
        public float WaterDepth { get; set; } = 0.2f;

        public float WaterLoseSeconds { get; set; } = 6f;

        /// <summary>Crouched in tall grass and still (slower than <see cref="StillSpeed"/>) this long.</summary>
        public float GrassLoseSeconds { get; set; } = 10f;

        public float StillSpeed { get; set; } = 0.4f;

        /// <summary>Grass counts as tall from this height, metres (a crouched player is hidden in it).</summary>
        public float TallGrassHeight { get; set; } = 0.7f;

        /// <summary>...and where the planting rules put grass with at least this chance.</summary>
        public float TallGrassChance { get; set; } = 0.45f;

        /// <summary>Standing at the door of a barred hideout, it waits this long, seconds, then leaves.</summary>
        public float HideoutWaitSeconds { get; set; } = 75f;

        /// <summary>It stands this far out in front of the doorway's middle, metres.</summary>
        public float DoorStandOff { get; set; } = 2.4f;

        /// <summary>Hidden time is cleared by a noise this loud at the player (its radius reaches it).</summary>
        public float NoiseBreaksHiding { get; set; } = 1f;

        /// <summary>An episode by night ends at dawn; one by day after this long, seconds.</summary>
        public float DayEpisodeSeconds { get; set; } = 150f;

        /// <summary>No episode lasts longer than this, seconds.</summary>
        public float MaxEpisodeSeconds { get; set; } = 420f;
    }
}
