using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Keeps <see cref="WorldWind"/> moving while the world exists: one instance, added to the
    /// world object by the vegetation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldWindDriver : MonoBehaviour
    {
        private void OnEnable()
        {
            WorldWind.ResetToDefault();
        }

        private void Update()
        {
            WorldWind.Advance(Time.deltaTime);
        }
    }
}
