using System.Collections.Generic;
using LabyrinthOfEndless.Captives;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Trade;
using LabyrinthOfEndless.Vignettes;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>Reads and writes the live player into a <see cref="GameSave"/>.</summary>
    public static class HideoutCheckpoint
    {
        // Taken loot from a restored save, kept until a LootField takes it. "Kontynuuj" applies the
        // save as soon as the player exists, which can be before PlayerSupplies.Start creates the field.
        private static readonly List<long> s_pendingSpots = new List<long>();
        private static readonly List<long> s_pendingCrates = new List<long>();

        /// <summary>Restored loot ids no LootField has taken yet.</summary>
        public static int PendingLoot => s_pendingSpots.Count + s_pendingCrates.Count;

        /// <summary>Hands restored loot ids to a field that has just been created.</summary>
        public static void OnLootFieldCreated(LootField field)
        {
            if (field == null || PendingLoot == 0)
            {
                return;
            }

            field.Remember(s_pendingSpots, s_pendingCrates);
            ForgetPendingLoot();
        }

        /// <summary>A new run or a death: restored loot ids no longer apply.</summary>
        public static void ForgetPendingLoot()
        {
            s_pendingSpots.Clear();
            s_pendingCrates.Clear();
        }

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
            save.DailySeed = RunMode.DailySeed;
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
                save.Stones = supplies.Bag.Stones;
                save.Flares = supplies.Bag.Flares;
                save.Chalk = supplies.Bag.Chalk;
            }

            CopyChalkMarks(ChalkMarks.World, save.ChalkMarks);

            LootField field = Object.FindFirstObjectByType<LootField>();
            OnLootFieldCreated(field);
            if (field != null)
            {
                field.CopyTaken(save.LootSpots, save.Crates);
            }

            // Never write a save that forgets what an earlier one remembered.
            AddMissing(save.LootSpots, s_pendingSpots);
            AddMissing(save.Crates, s_pendingCrates);
            EnemyBootstrap.CopyKilled(save.Killed);
            TradeLedger.CopyTo(save.Deals);
            CopyShift(MazeWorld.Instance != null ? MazeWorld.Instance.Shifts : null, save);
            save.Sanity = Core.Sanity.Value;
            save.GateAttempt = VignetteField.CurrentAttempt;
            VignetteField.CopyTaken(save.VignetteAmmo);
            CaptiveMemory.CopyTo(save.OpenedCages);
            return save;
        }

        /// <summary>Puts the Shift of the run (region versions, count, play until the next) into a save.</summary>
        public static void CopyShift(WorldShifts shifts, GameSave into)
        {
            into.RegionVersions.Clear();
            if (shifts == null)
            {
                into.ShiftCount = 0;
                into.ShiftSecondsToNext = -1f;
                return;
            }

            ShiftRecord record = shifts.Capture();
            into.ShiftCount = record.Count;
            into.ShiftSecondsToNext = record.SecondsToNext;
            into.RegionVersions.AddRange(record.Versions);
        }

        /// <summary>
        /// The Shift a continued run starts from. The region the save was written in (its
        /// hideout) never changes; a file older than version 6 starts the Shift clock afresh.
        /// </summary>
        public static ShiftRecord ShiftOf(GameSave save)
        {
            var record = new ShiftRecord
            {
                Count = save.ShiftCount,
                SecondsToNext = save.ShiftSecondsToNext >= 0f ? save.ShiftSecondsToNext : ShiftSchedule.FirstAt(save.Seed),
                SafeRegion = new Vector2Int(save.RegionX, save.RegionY),
            };

            record.Versions.AddRange(save.RegionVersions);
            return record;
        }

        /// <summary>The save is on disk: from now on the Shift leaves its hideout's region alone.</summary>
        public static void OnCheckpointWritten(GameSave save)
        {
            WorldShifts shifts = MazeWorld.Instance != null ? MazeWorld.Instance.Shifts : null;
            if (shifts != null && save != null)
            {
                shifts.SafeRegion = new Vector2Int(save.RegionX, save.RegionY);
            }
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
                supplies.Bag.RestoreThrowables(save.Stones, save.Flares, save.Chalk);
            }

            RestoreChalkMarks(save.Seed, save.ChalkMarks, ChalkMarks.World);

            LootField field = Object.FindFirstObjectByType<LootField>();
            if (field != null)
            {
                field.Remember(save.LootSpots, save.Crates);
            }
            else
            {
                ForgetPendingLoot();
                s_pendingSpots.AddRange(save.LootSpots);
                s_pendingCrates.AddRange(save.Crates);
            }

            EnemyBootstrap.RememberKilled(save.Killed);
            TradeLedger.Restore(save.Deals);
        }

        /// <summary>Copies every mark of <paramref name="marks"/>, region by region, oldest first.</summary>
        public static void CopyChalkMarks(ChalkMarks marks, List<SavedChalkMark> into)
        {
            into.Clear();
            foreach (Vector2Int region in marks.Regions)
            {
                IReadOnlyList<ChalkMark> list = marks.In(region);
                for (int i = 0; i < list.Count; i++)
                {
                    into.Add(new SavedChalkMark { RegionX = region.x, RegionY = region.y, Mark = list[i] });
                }
            }
        }

        /// <summary>Puts the saved marks back on the walls of the world of <paramref name="seed"/>; nothing else stays.</summary>
        public static void RestoreChalkMarks(int seed, List<SavedChalkMark> saved, ChalkMarks into)
        {
            into.UseWorld(seed);
            into.Clear();
            for (int i = 0; i < saved.Count; i++)
            {
                into.Add(new Vector2Int(saved[i].RegionX, saved[i].RegionY), saved[i].Mark);
            }
        }

        private static void AddMissing(List<long> into, List<long> ids)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                if (!into.Contains(ids[i]))
                {
                    into.Add(ids[i]);
                }
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ForgetPendingLoot();
        }
    }
}
