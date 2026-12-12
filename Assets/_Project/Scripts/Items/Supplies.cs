using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    public sealed class Supplies
    {
        public const float HoldDuration = 2f;

        /// <summary>Most stones in the pockets; a find gives <see cref="StonesPerFind"/>.</summary>
        public const int MaxStones = 6;
        public const int StonesPerFind = 2;

        /// <summary>Most flares carried; a find gives one.</summary>
        public const int MaxFlares = 3;

        /// <summary>Marks left in a full stick of chalk, and the most carried (two sticks and a bit).</summary>
        public const int ChalkPerStick = 25;
        public const int MaxChalk = 60;

        public Flashlight Lamp { get; } = new Flashlight();
        public int Bandages { get; private set; }
        public int Stones { get; private set; }
        public int Flares { get; private set; }

        /// <summary>Marks the chalk still makes.</summary>
        public int Chalk { get; private set; }

        public float HoldSeconds { get; private set; }
        private bool _used;

        /// <summary>Takes a stone out of the pocket to throw; false when there is none.</summary>
        public bool UseStone()
        {
            if (Stones == 0) return false;
            Stones--;
            return true;
        }

        /// <summary>Puts a picked-up thrown stone back in the pocket; false when the pockets are full.</summary>
        public bool AddLooseStone()
        {
            if (Stones >= MaxStones) return false;
            Stones++;
            return true;
        }

        /// <summary>Takes a flare to light; false when there is none.</summary>
        public bool UseFlare()
        {
            if (Flares == 0) return false;
            Flares--;
            return true;
        }

        /// <summary>Uses up one mark of chalk; false when it has run out.</summary>
        public bool UseChalk()
        {
            if (Chalk == 0) return false;
            Chalk--;
            return true;
        }

        /// <summary>Puts back what a save remembers (stones, flares, chalk); clamped to what fits.</summary>
        public void RestoreThrowables(int stones, int flares, int chalk)
        {
            Stones = Mathf.Clamp(stones, 0, MaxStones);
            Flares = Mathf.Clamp(flares, 0, MaxFlares);
            Chalk = Mathf.Clamp(chalk, 0, MaxChalk);
        }

        public void Restore(int bandages, double batterySeconds, bool flashlightOn)
        {
            Bandages = bandages < 0 ? 0 : bandages > 3 ? 3 : bandages;
            Lamp.Restore(batterySeconds, flashlightOn);
        }

        public bool Take(SupplyKind kind, PistolAmmo ammo)
        {
            switch (kind)
            {
                case SupplyKind.Ammo when ammo != null && ammo.Reserve <= 14:
                    ammo.AddReserve(2);
                    return true;
                case SupplyKind.Bandage when Bandages < 3:
                    Bandages++;
                    return true;
                case SupplyKind.Battery:
                    return Lamp.AddCell();
                case SupplyKind.Stone when Stones < MaxStones:
                    Stones = Mathf.Min(MaxStones, Stones + StonesPerFind);
                    return true;
                case SupplyKind.Flare when Flares < MaxFlares:
                    Flares++;
                    return true;
                case SupplyKind.Chalk when Chalk <= MaxChalk - 10:
                    Chalk = Mathf.Min(MaxChalk, Chalk + ChalkPerStick);
                    return true;
                default:
                    return false;
            }
        }

        public bool DressWound(Health health, bool held, float seconds)
        {
            if (!held) _used = false;
            if (!held || _used || Bandages == 0 || health.IsDead || health.Current >= health.Max)
            {
                HoldSeconds = 0;
                return false;
            }

            HoldSeconds += seconds;
            if (HoldSeconds < HoldDuration) return false;
            HoldSeconds = 0;
            if (health.Heal(40f) <= 0f) return false;
            _used = true;
            Bandages--;
            return true;
        }
    }
}
