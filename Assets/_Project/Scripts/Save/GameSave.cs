using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace LabyrinthOfEndless.Save
{
    /// <summary>
    /// One checkpoint written in a barred hideout. Death deletes the file; a newer format
    /// version is refused rather than guessed. Version 2 ends with <see cref="Footer"/>, so a file
    /// cut short (a crash while writing) is refused instead of read as a smaller save.
    /// </summary>
    public sealed class GameSave
    {
        public const int CurrentVersion = 2;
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

            if (version >= 2 && reader.ReadLine() != Footer)
            {
                return false;
            }

            loaded.Version = CurrentVersion;

            save = loaded;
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
