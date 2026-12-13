namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>First byte of every message between two games that already know each other.</summary>
    public enum MessageKind : byte
    {
        /// <summary>Host to all: who is in the game.</summary>
        Members = 1,

        /// <summary>Host to one: addresses that may be quicker than the tunnel.</summary>
        Routes,

        /// <summary>Either way: leaving on purpose.</summary>
        Goodbye,

        /// <summary>Host to one: the labyrinth starts; seed, region versions, time, weather, place.</summary>
        Start,

        /// <summary>Client to host: the world stands here and this is its checksum.</summary>
        WorldReady,

        /// <summary>Host to all: time of day, weather, the Shift's clock.</summary>
        Sky,

        /// <summary>Client to host: how this player stands, moves and looks.</summary>
        PlayerState,

        /// <summary>Host to all: how everyone stands, moves and looks.</summary>
        Players,

        /// <summary>Either way: a player fired, reloaded, struck.</summary>
        PlayerAct,

        /// <summary>Host to all: enemies around the players.</summary>
        Enemies,

        /// <summary>Host to all: an enemy appeared, struck, was hurt, died or went away.</summary>
        EnemyAct,

        /// <summary>Client to host: my shot or blow met this enemy.</summary>
        HitRequest,

        /// <summary>Host to one: you were hurt.</summary>
        Hurt,

        /// <summary>Host to all: a player went down, was helped up or died.</summary>
        Life,

        /// <summary>Client to host: I am helping this player up, or stopped.</summary>
        HelpRequest,

        /// <summary>Client to host: a noise enemies may hear.</summary>
        Noise,

        /// <summary>Host to all, or a client's request: something in the world changed.</summary>
        World,

        /// <summary>Host to one: the checksum of a region, or a client's question about it.</summary>
        RegionSum
    }
}
