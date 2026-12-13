using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>What a joining computer needs to build the host's labyrinth and stand in it.</summary>
    public sealed class RunStart
    {
        /// <summary>More regions than anyone walks through in one sitting.</summary>
        public const int MaxVersions = 4000;

        public int Seed;

        /// <summary>The host's world already runs; without it everyone starts where the run starts.</summary>
        public bool UnderWay;

        public NetPosition Place;
        public float Yaw;
        public float TimeOfDay;
        public byte Weather;
        public int ShiftCount;
        public float SecondsToShift;
        public readonly List<KeyValuePair<Vector2Int, int>> Versions = new List<KeyValuePair<Vector2Int, int>>();

        public void Write(NetWriter writer)
        {
            writer.Int(Seed).Bool(UnderWay);
            if (!UnderWay) return;
            Place.Write(writer);
            writer.Angle(Yaw).Float(TimeOfDay).Byte(Weather).Int(ShiftCount).Float(SecondsToShift);
            // Regions the Shift has never touched are at version 0 everywhere and need no mention.
            int changed = 0;
            foreach (KeyValuePair<Vector2Int, int> entry in Versions) changed += entry.Value != 0 ? 1 : 0;
            changed = Mathf.Min(changed, MaxVersions);
            writer.UShort((ushort)changed);
            foreach (KeyValuePair<Vector2Int, int> entry in Versions)
            {
                if (entry.Value == 0 || changed-- <= 0) continue;
                writer.Cell(entry.Key).UShort((ushort)entry.Value);
            }
        }

        public static RunStart Read(NetReader reader)
        {
            var start = new RunStart { Seed = reader.Int(), UnderWay = reader.Bool() };
            if (!start.UnderWay) return start;
            start.Place = NetPosition.Read(reader);
            start.Yaw = reader.Angle();
            start.TimeOfDay = Mathf.Repeat(reader.Float(), 1f);
            start.Weather = reader.Byte();
            start.ShiftCount = reader.Int();
            start.SecondsToShift = Mathf.Max(0f, reader.Float());
            int count = reader.UShort();
            if (count > MaxVersions) throw new NetFormatException("Too many regions.");
            for (int i = 0; i < count; i++)
            {
                Vector2Int region = reader.Cell();
                start.Versions.Add(new KeyValuePair<Vector2Int, int>(region, reader.UShort()));
            }

            return start;
        }

        public ShiftRecord ToShiftRecord()
        {
            var record = new ShiftRecord { Count = ShiftCount, SecondsToNext = SecondsToShift };
            record.Versions.AddRange(Versions);
            return record;
        }
    }
}
