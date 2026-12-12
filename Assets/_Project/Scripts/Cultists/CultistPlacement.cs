using Unity.Profiling;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>Runs <see cref="CultistDirector"/> once a frame: at most one Cultist placed per frame.</summary>
    public sealed class CultistPlacement : MonoBehaviour
    {
        private static readonly ProfilerMarker s_marker = new ProfilerMarker("Cultists.Director");

        private void Update()
        {
            using (s_marker.Auto())
            {
                CultistDirector.Step(Time.deltaTime);
            }
        }
    }
}
