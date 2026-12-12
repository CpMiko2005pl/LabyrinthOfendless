using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Places the hunting pairs <see cref="HunterBootstrap"/> was asked for, one hunter a frame,
    /// and switches itself off when there is nothing left to place.
    /// </summary>
    public sealed class HunterPlacement : MonoBehaviour
    {
        private void Update()
        {
            if (!HunterBootstrap.Step())
            {
                enabled = false;
            }
        }
    }
}
