namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>How the host lets others in. Tests turn the outside world off.</summary>
    internal sealed class HostOptions
    {
        public bool UseTunnel = true;

        /// <summary>Also listen on the local network, for a route without the tunnel's detour.</summary>
        public bool UseDirect = true;

        /// <summary>Ask the router for a port (UPnP).</summary>
        public bool UseRouter = true;

        /// <summary>Where the tunnel program and its empty settings live.</summary>
        public string Folder;

        public GameVersion Version;
    }
}
