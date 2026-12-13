using System.Collections.Generic;

namespace LabyrinthOfEndless.Core
{
    /// <summary>What the menu may ask of the network. <c>Scripts/Net</c> implements it.</summary>
    public interface ICoopService
    {
        CoopPhase Phase { get; }

        bool IsHost { get; }

        /// <summary>This computer's number in the game: 0 for the host and outside a shared game.</summary>
        byte LocalId { get; }

        /// <summary>The code a friend pastes, once there is one.</summary>
        string Code { get; }

        /// <summary>What is happening or what went wrong, in Polish, ready to show. Empty when there is nothing to say.</summary>
        string Notice { get; }

        IReadOnlyList<CoopMember> Members { get; }

        /// <summary>Opens a game on this computer. Progress comes through <see cref="Coop.Changed"/>.</summary>
        void Host(string playerName);

        /// <summary>Looks for the game behind a code.</summary>
        void Join(string playerName, string code);

        /// <summary>The host starts the labyrinth for everyone in the lobby and for those who come later.</summary>
        void StartRun(int seed);

        /// <summary>Leaves the shared game, or gives up opening or joining one.</summary>
        void Leave();
    }
}
