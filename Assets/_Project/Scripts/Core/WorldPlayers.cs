using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Everyone playing in this world: the local player and, in co-op, the remote ones
    /// (<c>docs/multiplayer.md</c>). World systems that used to look at "the player" ask here for
    /// all of them, the nearest, or those within reach. With one player the answers are exactly
    /// the old ones, so single player does not change. Nothing here allocates per call.
    /// </summary>
    public static class WorldPlayers
    {
        /// <summary>Most people in one game.</summary>
        public const int MaxPlayers = 4;

        private static readonly List<IWorldPlayer> Players = new List<IWorldPlayer>(MaxPlayers);

        /// <summary>Raised after a player is added (local or remote).</summary>
        public static event Action<IWorldPlayer> Joined;

        /// <summary>Raised after a player is removed (left the game or the body was destroyed).</summary>
        public static event Action<IWorldPlayer> Left;

        /// <summary>All players, the local one included, in the order they joined.</summary>
        public static IReadOnlyList<IWorldPlayer> All => Players;

        public static int Count => Players.Count;

        /// <summary>The player at this computer, or null (menus, a dedicated test).</summary>
        public static IWorldPlayer Local
        {
            get
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].IsLocal) return Players[i];
                }

                return null;
            }
        }

        /// <summary>True when more than one person is in the game.</summary>
        public static bool IsMultiplayer => Players.Count > 1;

        public static int LivingCount
        {
            get
            {
                int living = 0;
                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].IsAlive) living++;
                }

                return living;
            }
        }

        public static void Register(IWorldPlayer player)
        {
            if (player == null || Players.Contains(player)) return;
            Players.Add(player);
            Joined?.Invoke(player);
        }

        public static void Unregister(IWorldPlayer player)
        {
            if (player == null || !Players.Remove(player)) return;
            Left?.Invoke(player);
        }

        public static IWorldPlayer ById(int playerId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].PlayerId == playerId) return Players[i];
            }

            return null;
        }

        /// <summary>The player whose feet are nearest to <paramref name="position"/>, or null.</summary>
        public static IWorldPlayer Nearest(Vector3 position, bool livingOnly = true)
        {
            return Nearest(position, livingOnly, out _);
        }

        public static IWorldPlayer Nearest(Vector3 position, bool livingOnly, out float distance)
        {
            IWorldPlayer best = null;
            float bestSquared = float.PositiveInfinity;
            for (int i = 0; i < Players.Count; i++)
            {
                IWorldPlayer player = Players[i];
                if (livingOnly && !player.IsAlive) continue;
                float squared = (player.FeetPosition - position).sqrMagnitude;
                if (squared < bestSquared)
                {
                    bestSquared = squared;
                    best = player;
                }
            }

            distance = best != null ? Mathf.Sqrt(bestSquared) : float.PositiveInfinity;
            return best;
        }

        /// <summary>Distance from <paramref name="position"/> to the nearest player's feet; infinity when nobody plays.</summary>
        public static float NearestDistance(Vector3 position, bool livingOnly = true)
        {
            Nearest(position, livingOnly, out float distance);
            return distance;
        }

        /// <summary>Horizontal distance (x, z) to the nearest player, for streaming and spawn rules.</summary>
        public static float NearestPlanarDistance(Vector3 position, bool livingOnly = false)
        {
            float bestSquared = float.PositiveInfinity;
            for (int i = 0; i < Players.Count; i++)
            {
                IWorldPlayer player = Players[i];
                if (livingOnly && !player.IsAlive) continue;
                Vector3 feet = player.FeetPosition;
                float dx = feet.x - position.x;
                float dz = feet.z - position.z;
                float squared = dx * dx + dz * dz;
                if (squared < bestSquared) bestSquared = squared;
            }

            return Mathf.Sqrt(bestSquared);
        }

        /// <summary>Whether any player stands within <paramref name="radius"/> of <paramref name="position"/>.</summary>
        public static bool AnyWithin(Vector3 position, float radius, bool livingOnly = true)
        {
            float squaredRadius = radius * radius;
            for (int i = 0; i < Players.Count; i++)
            {
                IWorldPlayer player = Players[i];
                if (livingOnly && !player.IsAlive) continue;
                if ((player.FeetPosition - position).sqrMagnitude <= squaredRadius) return true;
            }

            return false;
        }

        /// <summary>Adds every player within <paramref name="radius"/> to <paramref name="into"/> (not cleared) and returns how many.</summary>
        public static int CollectWithin(Vector3 position, float radius, List<IWorldPlayer> into, bool livingOnly = true)
        {
            int added = 0;
            float squaredRadius = radius * radius;
            for (int i = 0; i < Players.Count; i++)
            {
                IWorldPlayer player = Players[i];
                if (livingOnly && !player.IsAlive) continue;
                if ((player.FeetPosition - position).sqrMagnitude > squaredRadius) continue;
                into.Add(player);
                added++;
            }

            return added;
        }

        /// <summary>
        /// A limit that grows with the number of players and has a hard ceiling: the single-player
        /// value for one player (or none), plus <paramref name="perExtraPlayer"/> for each extra one.
        /// </summary>
        public static int ScaleLimit(int singlePlayer, int perExtraPlayer, int ceiling)
        {
            return ScaleLimit(singlePlayer, perExtraPlayer, ceiling, Players.Count);
        }

        public static int ScaleLimit(int singlePlayer, int perExtraPlayer, int ceiling, int playerCount)
        {
            int extra = Mathf.Max(0, playerCount - 1);
            return Mathf.Min(Mathf.Max(singlePlayer, ceiling), singlePlayer + perExtraPlayer * extra);
        }

        /// <summary>Removes everyone (tests, scene teardown). Raises <see cref="Left"/> for each.</summary>
        public static void Clear()
        {
            for (int i = Players.Count - 1; i >= 0; i--)
            {
                IWorldPlayer player = Players[i];
                Players.RemoveAt(i);
                Left?.Invoke(player);
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Players.Clear();
            Joined = null;
            Left = null;
        }
    }
}
