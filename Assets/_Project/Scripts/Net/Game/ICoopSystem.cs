using System;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>One part of what is kept the same on every computer: players, enemies, the sky…</summary>
    internal interface ICoopSystem : IDisposable
    {
        /// <summary>Every frame while connected, before the game moves anything.</summary>
        void Tick(float deltaTime);

        /// <summary>Every frame after everything has moved.</summary>
        void LateTick(float deltaTime);

        /// <summary>Host: a member is here and their world stands; tell them everything they missed.</summary>
        void OnMemberReady(byte id);

        /// <summary>A member is gone for good.</summary>
        void OnMemberGone(byte id);
    }
}
