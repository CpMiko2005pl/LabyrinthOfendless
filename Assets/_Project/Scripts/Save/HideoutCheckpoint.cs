using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>Reads and writes the live player into a <see cref="GameSave"/>.</summary>
    public static class HideoutCheckpoint
    {
        public static GameSave Capture(PlayerCharacter player, long hideoutId)
        {
            var save = new GameSave();
            IWorld world = WorldEvents.Current;
            if (world != null)
            {
                save.Seed = world.Seed;
                save.RegionX = world.PlayerRegion.x;
                save.RegionY = world.PlayerRegion.y;
                save.Depth = world.RegionDepth;
            }

            Vector3 absolute = WorldOrigin.ToAbsolute(player.transform.position);
            save.X = absolute.x;
            save.Y = absolute.y;
            save.Z = absolute.z;
            save.Yaw = player.transform.eulerAngles.y;
            save.HideoutId = hideoutId;
            save.Health = player.Health.Current;

            PistolAmmo ammo = PistolController.Instance != null ? PistolController.Instance.Ammo : null;
            if (ammo != null)
            {
                save.AmmoLoaded = ammo.Loaded;
                save.AmmoReserve = ammo.Reserve;
            }

            PlayerSupplies supplies = Object.FindFirstObjectByType<PlayerSupplies>();
            if (supplies != null)
            {
                save.Bandages = supplies.Bag.Bandages;
                save.BatterySeconds = supplies.Bag.Lamp.Remaining;
                save.FlashlightOn = supplies.Bag.Lamp.IsOn;
            }

            LootField field = Object.FindFirstObjectByType<LootField>();
            if (field != null)
            {
                field.CopyTaken(save.LootSpots, save.Crates);
            }

            EnemyBootstrap.CopyKilled(save.Killed);
            return save;
        }

        public static void ApplyBody(GameSave save, PlayerCharacter player)
        {
            if (player != null && player.Health != null && !player.Health.IsDead)
            {
                player.Health.Restore(save.Health);
            }

            PistolAmmo ammo = PistolController.Instance != null ? PistolController.Instance.Ammo : null;
            if (ammo != null)
            {
                ammo.Restore(save.AmmoLoaded, save.AmmoReserve);
            }

            PlayerSupplies supplies = Object.FindFirstObjectByType<PlayerSupplies>();
            if (supplies != null)
            {
                supplies.Bag.Restore(save.Bandages, save.BatterySeconds, save.FlashlightOn);
            }

            LootField field = Object.FindFirstObjectByType<LootField>();
            if (field != null)
            {
                field.Remember(save.LootSpots, save.Crates);
            }

            EnemyBootstrap.RememberKilled(save.Killed);
        }
    }
}
