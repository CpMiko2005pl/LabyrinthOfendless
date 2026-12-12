using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>Runs <see cref="CultistDirector"/> once a frame: at most one Cultist placed per frame.</summary>
    public sealed class CultistPlacement : MonoBehaviour
    {
        private void Update()
        {
            CultistDirector.Step(Time.deltaTime);
        }
    }
}
