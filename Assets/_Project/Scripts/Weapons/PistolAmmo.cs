using System;
using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>Rounds in the magazine and loose rounds in reserve. Reloading tops the magazine up from the reserve.</summary>
    public sealed class PistolAmmo
    {
        public PistolAmmo(int magazineSize, int loaded, int reserve)
        {
            MagazineSize = Mathf.Max(1, magazineSize);
            Loaded = Mathf.Clamp(loaded, 0, MagazineSize);
            Reserve = Mathf.Max(0, reserve);
        }

        /// <summary>Raised whenever <see cref="Loaded"/> or <see cref="Reserve"/> changes.</summary>
        public event Action Changed;

        public int MagazineSize { get; }

        public int Loaded { get; private set; }

        public int Reserve { get; private set; }

        public bool HasAnyAmmo => Loaded + Reserve > 0;

        public bool CanReload => Loaded < MagazineSize && Reserve > 0;

        /// <summary>Takes one round from the magazine. False when it is empty.</summary>
        public bool TryUseRound()
        {
            if (Loaded == 0)
            {
                return false;
            }

            Loaded--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Moves rounds from the reserve into the magazine. Returns how many moved.</summary>
        public int Reload()
        {
            int moved = Mathf.Min(MagazineSize - Loaded, Reserve);
            if (moved > 0)
            {
                Loaded += moved;
                Reserve -= moved;
                Changed?.Invoke();
            }

            return moved;
        }

        /// <summary>Replaces both counts from a checkpoint.</summary>
        public void Restore(int loaded, int reserve)
        {
            Loaded = Mathf.Clamp(loaded, 0, MagazineSize);
            Reserve = Mathf.Max(0, reserve);
            Changed?.Invoke();
        }

        /// <summary>Adds loose rounds, for example from loot.</summary>
        public void AddReserve(int rounds)
        {
            if (rounds > 0)
            {
                Reserve += rounds;
                Changed?.Invoke();
            }
        }
    }
}
