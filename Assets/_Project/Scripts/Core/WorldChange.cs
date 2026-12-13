using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// One change of the shared world, small enough to send over the network as it is
    /// (<c>docs/multiplayer.md</c>, interface proposed by claude28). The network carries it
    /// without understanding it; each system fills and reads the fields its kind documents.
    /// </summary>
    public readonly struct WorldChange
    {
        public WorldChange(WorldChangeKind kind, long id, int value = 0, Vector2Int region = default, int version = 0,
            Vector3 local = default, string text = null, int player = 0)
        {
            Kind = kind;
            Id = id;
            Value = value;
            Region = region;
            Version = version;
            Local = local;
            Text = text;
            Player = player;
        }

        public WorldChangeKind Kind { get; }

        /// <summary>Stable identity of the object, the same on every computer (most are <c>WorldSpot.Id</c>-style, with the region version inside).</summary>
        public long Id { get; }

        /// <summary>The new state, as the kind documents it.</summary>
        public int Value { get; }

        /// <summary>Region of the object, when it matters.</summary>
        public Vector2Int Region { get; }

        /// <summary>Version of that region (Przesunięcie).</summary>
        public int Version { get; }

        /// <summary>A position or direction in region space (relative to the region's corner), when it matters.</summary>
        public Vector3 Local { get; }

        /// <summary>Free text for kinds that need it (a note id, a list of regions).</summary>
        public string Text { get; }

        /// <summary>Who made the change (<see cref="IWorldPlayer.PlayerId"/>).</summary>
        public int Player { get; }

        public WorldChange WithPlayer(int player) => new WorldChange(Kind, Id, Value, Region, Version, Local, Text, player);

        public override string ToString() => $"{Kind} id={Id} value={Value} region={Region}/{Version} player={Player}";
    }
}
