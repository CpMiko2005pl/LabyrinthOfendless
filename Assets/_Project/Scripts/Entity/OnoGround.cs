using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>
    /// Tall grass under the player, from the same planting rules the vegetation uses
    /// (<see cref="GroundCoverEstimate"/>): the gardens and the grassy patches of the chambers.
    /// The estimate is rebuilt only when the player's region changes.
    /// </summary>
    public sealed class OnoGround
    {
        private RegionData _region;
        private GroundCoverEstimate _cover;

        /// <summary>
        /// True where grass at least <see cref="OnoTuning.TallGrassHeight"/> tall grows with at
        /// least <see cref="OnoTuning.TallGrassChance"/>, at a scene position in <paramref name="region"/>.
        /// </summary>
        public bool IsTallGrass(RegionData region, Vector3 worldPosition, OnoTuning tuning)
        {
            if (region == null)
            {
                return false;
            }

            if (!ReferenceEquals(region, _region))
            {
                _region = region;
                _cover = new GroundCoverEstimate(region);
            }

            Vector3 local = region.WorldToRegion(worldPosition);
            float chance = _cover.Sample(local.x, local.z, out float height);
            return chance >= tuning.TallGrassChance && height >= tuning.TallGrassHeight;
        }
    }
}
