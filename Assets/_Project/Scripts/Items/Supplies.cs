using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Weapons;

namespace LabyrinthOfEndless.Items
{
    public sealed class Supplies
    {
        public const float HoldDuration = 2f;
        public Flashlight Lamp { get; } = new Flashlight();
        public int Bandages { get; private set; }
        public float HoldSeconds { get; private set; }
        private bool _used;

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
