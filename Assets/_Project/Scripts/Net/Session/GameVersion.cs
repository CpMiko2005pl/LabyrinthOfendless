using UnityEngine;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>
    /// What two computers must have in common. The version the player sees comes first; the
    /// build mark tells apart two builds that carry the same version. The Editor has no build
    /// mark and plays with any build of its version (the world checksum still guards it).
    /// </summary>
    public readonly struct GameVersion
    {
        /// <summary>Raise when messages change their shape.</summary>
        public const ushort Protocol = 1;

        public GameVersion(ushort protocol, string version, string build)
        {
            ProtocolNumber = protocol;
            Version = version;
            Build = build;
        }

        public ushort ProtocolNumber { get; }

        public string Version { get; }

        public string Build { get; }

        public static GameVersion Local => new GameVersion(Protocol, Application.version, Application.isEditor ? string.Empty : Application.buildGUID);

        public bool Matches(GameVersion other)
        {
            return ProtocolNumber == other.ProtocolNumber && Version == other.Version &&
                (Build.Length == 0 || other.Build.Length == 0 || Build == other.Build);
        }

        /// <summary>Short text for a message, for example "0.3 (a1b2c3)".</summary>
        public override string ToString()
        {
            return Build.Length >= 6 ? $"{Version} ({Build.Substring(0, 6)})" : Version;
        }

        public void Write(NetWriter writer) => writer.UShort(ProtocolNumber).Text(Version).Text(Build);

        public static GameVersion Read(NetReader reader)
        {
            ushort protocol = reader.UShort();
            string version = reader.Text();
            return new GameVersion(protocol, version, reader.Text());
        }
    }
}
