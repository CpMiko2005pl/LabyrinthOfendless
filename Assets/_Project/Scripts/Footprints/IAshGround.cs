using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// The one place that knows where ash lies on the ground (DESIGN 3.5, Popielisko:
    /// "ślady stóp w popiele zdradzają każdego"). The footprint mechanic reads the ground
    /// only through this interface, so the day the generator grows the ash land it teaches
    /// ash in one line — <see cref="DefaultAshGround.IsAshLand"/> — or puts its own
    /// implementation in <see cref="AshGround.Provider"/>; no footprint code changes.
    /// Implementations must allocate nothing: this is asked for every step of every walker.
    /// </summary>
    public interface IAshGround
    {
        /// <summary>True when the floor at a scene position is ash deep enough to hold a print.</summary>
        bool IsAshAt(Vector3 worldPosition);

        /// <summary>True when a whole land is ash-covered.</summary>
        bool IsAshLand(LandKind land);
    }
}
