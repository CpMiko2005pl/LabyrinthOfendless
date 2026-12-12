using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LabyrinthOfEndless.Items;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>A chalk mark with the region it was drawn in, as the save keeps it.</summary>
    public struct SavedChalkMark
    {
        public int RegionX;
        public int RegionY;
        public ChalkMark Mark;
    }

    /// <summary>
    /// One checkpoint written in a barred hideout. Death deletes the file; a newer format
    /// version is refused rather than guessed. Version 2 ends with <see cref="Footer"/>, so a file
    /// cut short (a crash while writing) is refused instead of read as a smaller save. Version 3
    /// adds the stones, flares and chalk in the pockets and the chalk marks on the walls; older
    /// files read with empty pockets and no marks. Version 4 adds the daily-maze seed (or none)
    /// so "Kontynuuj" resumes a daily run as a daily run; older files read as normal runs.
    /// Version 5 adds the deals each trader has made, so "Kontynuuj" does not restock them;
    /// older files read with no deals made. Version 6 adds the Shift: how many times the
    /// labyrinth has rebuilt itself, the play left until the next time and the version of every
    /// region the run knows; older files read as a run in which it never has. Version 7 adds the
    /// player's sanity (<see cref="Core.Sanity"/>); older files read with a clear head. Version 8
    /// adds the attempt at the gates (<c>Vignettes.GateLedger</c>) and the vignette ammunition
    /// taken, so "Kontynuuj" neither starts a new attempt nor lays the rounds out again; older files
    /// read with no attempt (a new one begins) and nothing taken. Version 9 adds the hunters' cages
    /// broken open in the run (<c>Captives.CaptiveMemory</c>), so "Kontynuuj" finds them still open
    /// and empty; older files read with no cage broken.
    /// </summary>
    public sealed class GameSave
    {
        public const int CurrentVersion = 9;

        /// <summary>More regions than this in one file is damage, not a save.</summary>
        public const int MaxRegionVersions = 100000;

        /// <summary>More marks than this in one file is damage, not a save (100 per region).</summary>
        public const int MaxChalkMarks = 100000;
        public const string Header = "LOE-SAVE";
        public const string Footer = "END";

        public int Version = CurrentVersion;
        public int Seed;
        public int RegionX;
        public int RegionY;
        public int Depth;
        public float X;
        public float Y;
        public float Z;
        public float Yaw;
        public long HideoutId;
        public float Health = 100f;
        public int AmmoLoaded = 8;
        public int AmmoReserve = 8;
        public int Bandages;
        public double BatterySeconds = 300;
        public bool FlashlightOn;
        public readonly List<long> LootSpots = new List<long>();
        public readonly List<long> Crates = new List<long>();
        public readonly List<long> Killed = new List<long>();
        public int Stones;
        public int Flares;
        public int Chalk;
        /// <summary>The day's seed when this run is a daily labyrinth, otherwise null.</summary>
        public int? DailySeed;
        public readonly List<SavedChalkMark> ChalkMarks = new List<SavedChalkMark>();
        /// <summary>Deals made per trader (<c>TraderSite.Id</c> → count) in this run.</summary>
        public readonly List<KeyValuePair<long, int>> Deals = new List<KeyValuePair<long, int>>();

        /// <summary>More traders than this in one file is damage, not a save.</summary>
        public const int MaxDeals = 100000;

        /// <summary>Shifts so far in the run.</summary>
        public int ShiftCount;

        /// <summary>Seconds of play until the next Shift; negative when the file does not say (older than version 6).</summary>
        public float ShiftSecondsToNext = -1f;

        /// <summary>The version of every region the run knew (region → how many times the Shift rebuilt it).</summary>
        public readonly List<KeyValuePair<Vector2Int, int>> RegionVersions = new List<KeyValuePair<Vector2Int, int>>();

        /// <summary>The player's sanity (<see cref="Core.Sanity.Value"/>, 0..1); older files than version 7 read as a clear head.</summary>
        public float Sanity = 1f;

        /// <summary>The attempt at the gates this run is (<c>GateLedger.Current</c>); 0 when none (older than version 8).</summary>
        public long GateAttempt;

        /// <summary>Vignettes whose ammunition the run has taken.</summary>
        public readonly List<long> VignetteAmmo = new List<long>();

        /// <summary>More vignettes than this in one file is damage, not a save.</summary>
        public const int MaxVignetteAmmo = 100000;

        /// <summary>Hunters' cages broken open in this run (<c>CaptiveSite.Id</c>); empty in files older than version 9.</summary>
        public readonly List<long> OpenedCages = new List<long>();

        /// <summary>More cages than this in one file is damage, not a save.</summary>
        public const int MaxOpenedCages = 100000;

        public void Write(TextWriter writer)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            writer.WriteLine(Header + " " + Version.ToString(culture));
            writer.WriteLine(Seed.ToString(culture));
            writer.WriteLine(RegionX.ToString(culture) + " " + RegionY.ToString(culture) + " " + Depth.ToString(culture));
            writer.WriteLine(string.Format(culture, "{0} {1} {2} {3}", X, Y, Z, Yaw));
            writer.WriteLine(HideoutId.ToString(culture));
            writer.WriteLine(Health.ToString(culture));
            writer.WriteLine(AmmoLoaded.ToString(culture) + " " + AmmoReserve.ToString(culture));
            writer.WriteLine(Bandages.ToString(culture));
            writer.WriteLine(BatterySeconds.ToString(culture) + " " + (FlashlightOn ? "1" : "0"));
            WriteIds(writer, LootSpots, culture);
            WriteIds(writer, Crates, culture);
            WriteIds(writer, Killed, culture);
            writer.WriteLine(Stones.ToString(culture) + " " + Flares.ToString(culture) + " " + Chalk.ToString(culture));
            writer.WriteLine(ChalkMarks.Count.ToString(culture));
            for (int i = 0; i < ChalkMarks.Count; i++)
            {
                SavedChalkMark saved = ChalkMarks[i];
                ChalkMark mark = saved.Mark;
                writer.WriteLine(string.Format(culture, "{0} {1} {2} {3} {4} {5} {6} {7} {8} {9} {10} {11} {12} {13}",
                    saved.RegionX, saved.RegionY,
                    mark.Position.x, mark.Position.y, mark.Position.z,
                    mark.Normal.x, mark.Normal.y, mark.Normal.z,
                    mark.Along.x, mark.Along.y, mark.Along.z,
                    mark.Shape, mark.Size, mark.Seed));
            }

            writer.WriteLine(DailySeed.HasValue ? "1 " + DailySeed.Value.ToString(culture) : "0");
            var deals = new System.Text.StringBuilder(Deals.Count.ToString(culture));
            for (int i = 0; i < Deals.Count; i++)
            {
                deals.Append(' ').Append(Deals[i].Key.ToString(culture)).Append(' ').Append(Deals[i].Value.ToString(culture));
            }

            writer.WriteLine(deals.ToString());
            writer.WriteLine(ShiftCount.ToString(culture) + " " + ShiftSecondsToNext.ToString("R", culture));
            var versions = new System.Text.StringBuilder(RegionVersions.Count.ToString(culture));
            for (int i = 0; i < RegionVersions.Count; i++)
            {
                Vector2Int region = RegionVersions[i].Key;
                versions.Append(' ').Append(region.x.ToString(culture)).Append(' ').Append(region.y.ToString(culture))
                    .Append(' ').Append(RegionVersions[i].Value.ToString(culture));
            }

            writer.WriteLine(versions.ToString());
            writer.WriteLine(Sanity.ToString("R", culture));
            var vignettes = new System.Text.StringBuilder(GateAttempt.ToString(culture));
            vignettes.Append(' ').Append(VignetteAmmo.Count.ToString(culture));
            for (int i = 0; i < VignetteAmmo.Count; i++)
            {
                vignettes.Append(' ').Append(VignetteAmmo[i].ToString(culture));
            }

            writer.WriteLine(vignettes.ToString());
            var cages = new System.Text.StringBuilder(OpenedCages.Count.ToString(culture));
            for (int i = 0; i < OpenedCages.Count; i++)
            {
                cages.Append(' ').Append(OpenedCages[i].ToString(culture));
            }

            writer.WriteLine(cages.ToString());
            writer.WriteLine(Footer);
        }

        public static bool TryRead(TextReader reader, out GameSave save)
        {
            save = null;
            CultureInfo culture = CultureInfo.InvariantCulture;
            if (!TrySplit(reader.ReadLine(), out string[] header) || header.Length != 2 || header[0] != Header)
            {
                return false;
            }

            if (!int.TryParse(header[1], NumberStyles.Integer, culture, out int version) || version < 1 || version > CurrentVersion)
            {
                return false;
            }

            var loaded = new GameSave { Version = version };
            if (!int.TryParse(reader.ReadLine(), NumberStyles.Integer, culture, out loaded.Seed))
            {
                return false;
            }

            if (!TrySplit(reader.ReadLine(), out string[] region) || region.Length != 3
                || !int.TryParse(region[0], NumberStyles.Integer, culture, out loaded.RegionX)
                || !int.TryParse(region[1], NumberStyles.Integer, culture, out loaded.RegionY)
                || !int.TryParse(region[2], NumberStyles.Integer, culture, out loaded.Depth))
            {
                return false;
            }

            if (!TrySplit(reader.ReadLine(), out string[] pose) || pose.Length != 4
                || !float.TryParse(pose[0], NumberStyles.Float, culture, out loaded.X)
                || !float.TryParse(pose[1], NumberStyles.Float, culture, out loaded.Y)
                || !float.TryParse(pose[2], NumberStyles.Float, culture, out loaded.Z)
                || !float.TryParse(pose[3], NumberStyles.Float, culture, out loaded.Yaw))
            {
                return false;
            }

            if (!long.TryParse(reader.ReadLine(), NumberStyles.Integer, culture, out loaded.HideoutId))
            {
                return false;
            }

            if (!float.TryParse(reader.ReadLine(), NumberStyles.Float, culture, out loaded.Health))
            {
                return false;
            }

            if (!TrySplit(reader.ReadLine(), out string[] ammo) || ammo.Length != 2
                || !int.TryParse(ammo[0], NumberStyles.Integer, culture, out loaded.AmmoLoaded)
                || !int.TryParse(ammo[1], NumberStyles.Integer, culture, out loaded.AmmoReserve))
            {
                return false;
            }

            if (!int.TryParse(reader.ReadLine(), NumberStyles.Integer, culture, out loaded.Bandages))
            {
                return false;
            }

            if (!TrySplit(reader.ReadLine(), out string[] lamp) || lamp.Length != 2
                || !double.TryParse(lamp[0], NumberStyles.Float, culture, out loaded.BatterySeconds)
                || (lamp[1] != "0" && lamp[1] != "1"))
            {
                return false;
            }

            loaded.FlashlightOn = lamp[1] == "1";
            if (!ReadIds(reader, loaded.LootSpots, culture)
                || !ReadIds(reader, loaded.Crates, culture)
                || !ReadIds(reader, loaded.Killed, culture))
            {
                return false;
            }

            if (version >= 3 && !ReadThrowables(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 4 && !ReadDaily(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 5 && !ReadDeals(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 6 && !ReadShift(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 7 && !ReadSanity(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 8 && !ReadVignettes(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 9 && !ReadOpenedCages(reader, loaded, culture))
            {
                return false;
            }

            if (version >= 2 && reader.ReadLine() != Footer)
            {
                return false;
            }

            loaded.Version = CurrentVersion;

            save = loaded;
            return true;
        }

        private static bool ReadDeals(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] parts) || parts.Length < 1
                || !int.TryParse(parts[0], NumberStyles.Integer, culture, out int count)
                || count < 0 || count > MaxDeals || parts.Length != 1 + 2 * count)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!long.TryParse(parts[1 + 2 * i], NumberStyles.Integer, culture, out long trader)
                    || !int.TryParse(parts[2 + 2 * i], NumberStyles.Integer, culture, out int made) || made < 0)
                {
                    return false;
                }

                loaded.Deals.Add(new KeyValuePair<long, int>(trader, made));
            }

            return true;
        }

        private static bool ReadShift(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] clock) || clock.Length != 2
                || !int.TryParse(clock[0], NumberStyles.Integer, culture, out loaded.ShiftCount) || loaded.ShiftCount < 0
                || !float.TryParse(clock[1], NumberStyles.Float, culture, out loaded.ShiftSecondsToNext)
                || float.IsNaN(loaded.ShiftSecondsToNext) || float.IsInfinity(loaded.ShiftSecondsToNext))
            {
                return false;
            }

            if (!TrySplit(reader.ReadLine(), out string[] parts) || parts.Length < 1
                || !int.TryParse(parts[0], NumberStyles.Integer, culture, out int count)
                || count < 0 || count > MaxRegionVersions || parts.Length != 1 + 3 * count)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!int.TryParse(parts[1 + 3 * i], NumberStyles.Integer, culture, out int x)
                    || !int.TryParse(parts[2 + 3 * i], NumberStyles.Integer, culture, out int y)
                    || !int.TryParse(parts[3 + 3 * i], NumberStyles.Integer, culture, out int regionVersion) || regionVersion < 0)
                {
                    return false;
                }

                loaded.RegionVersions.Add(new KeyValuePair<Vector2Int, int>(new Vector2Int(x, y), regionVersion));
            }

            return true;
        }

        private static bool ReadSanity(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] parts) || parts.Length != 1
                || !float.TryParse(parts[0], NumberStyles.Float, culture, out float sanity)
                || float.IsNaN(sanity) || sanity < 0f || sanity > 1f)
            {
                return false;
            }

            loaded.Sanity = sanity;
            return true;
        }

        private static bool ReadVignettes(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] parts) || parts.Length < 2
                || !long.TryParse(parts[0], NumberStyles.Integer, culture, out loaded.GateAttempt) || loaded.GateAttempt < 0
                || !int.TryParse(parts[1], NumberStyles.Integer, culture, out int count)
                || count < 0 || count > MaxVignetteAmmo || parts.Length != 2 + count)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!long.TryParse(parts[2 + i], NumberStyles.Integer, culture, out long id))
                {
                    return false;
                }

                loaded.VignetteAmmo.Add(id);
            }

            return true;
        }

        private static bool ReadOpenedCages(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] parts) || parts.Length < 1
                || !int.TryParse(parts[0], NumberStyles.Integer, culture, out int count)
                || count < 0 || count > MaxOpenedCages || parts.Length != 1 + count)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!long.TryParse(parts[1 + i], NumberStyles.Integer, culture, out long id))
                {
                    return false;
                }

                loaded.OpenedCages.Add(id);
            }

            return true;
        }

        private static bool ReadDaily(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] daily))
            {
                return false;
            }

            if (daily.Length == 1 && daily[0] == "0")
            {
                return true;
            }

            if (daily.Length == 2 && daily[0] == "1" && int.TryParse(daily[1], NumberStyles.Integer, culture, out int seed))
            {
                loaded.DailySeed = seed;
                return true;
            }

            return false;
        }

        private static bool ReadThrowables(TextReader reader, GameSave loaded, CultureInfo culture)
        {
            if (!TrySplit(reader.ReadLine(), out string[] pockets) || pockets.Length != 3
                || !int.TryParse(pockets[0], NumberStyles.Integer, culture, out loaded.Stones)
                || !int.TryParse(pockets[1], NumberStyles.Integer, culture, out loaded.Flares)
                || !int.TryParse(pockets[2], NumberStyles.Integer, culture, out loaded.Chalk))
            {
                return false;
            }

            if (!int.TryParse(reader.ReadLine(), NumberStyles.Integer, culture, out int count) || count < 0 || count > MaxChalkMarks)
            {
                return false;
            }

            var numbers = new float[12];
            for (int i = 0; i < count; i++)
            {
                if (!TrySplit(reader.ReadLine(), out string[] parts) || parts.Length != 14
                    || !int.TryParse(parts[0], NumberStyles.Integer, culture, out int regionX)
                    || !int.TryParse(parts[1], NumberStyles.Integer, culture, out int regionY)
                    || !byte.TryParse(parts[11], NumberStyles.Integer, culture, out byte shape))
                {
                    return false;
                }

                for (int n = 0; n < 9; n++)
                {
                    if (!float.TryParse(parts[2 + n], NumberStyles.Float, culture, out numbers[n]))
                    {
                        return false;
                    }
                }

                if (!float.TryParse(parts[12], NumberStyles.Float, culture, out numbers[9])
                    || !float.TryParse(parts[13], NumberStyles.Float, culture, out numbers[10]))
                {
                    return false;
                }

                loaded.ChalkMarks.Add(new SavedChalkMark
                {
                    RegionX = regionX,
                    RegionY = regionY,
                    Mark = new ChalkMark
                    {
                        Position = new Vector3(numbers[0], numbers[1], numbers[2]),
                        Normal = new Vector3(numbers[3], numbers[4], numbers[5]),
                        Along = new Vector3(numbers[6], numbers[7], numbers[8]),
                        Shape = shape,
                        Size = numbers[9],
                        Seed = numbers[10],
                    },
                });
            }

            return true;
        }

        private static void WriteIds(TextWriter writer, List<long> ids, CultureInfo culture)
        {
            writer.WriteLine(ids.Count.ToString(culture));
            for (int i = 0; i < ids.Count; i++)
            {
                writer.WriteLine(ids[i].ToString(culture));
            }
        }

        private static bool ReadIds(TextReader reader, List<long> ids, CultureInfo culture)
        {
            if (!int.TryParse(reader.ReadLine(), NumberStyles.Integer, culture, out int count) || count < 0 || count > 100000)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!long.TryParse(reader.ReadLine(), NumberStyles.Integer, culture, out long id))
                {
                    return false;
                }

                ids.Add(id);
            }

            return true;
        }

        private static bool TrySplit(string line, out string[] parts)
        {
            parts = null;
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }

            parts = line.Split(' ');
            return true;
        }
    }
}
