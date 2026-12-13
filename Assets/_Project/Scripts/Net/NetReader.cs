using System;
using System.Text;
using UnityEngine;

namespace LabyrinthOfEndless.Net
{
    /// <summary>
    /// Reads one network message. Everything read here comes from another computer, so every
    /// read is checked, and broken numbers (NaN, infinity) never get through.
    /// </summary>
    public sealed class NetReader
    {
        public const int MaxText = 340;

        private readonly byte[] _data;
        private int _at;

        public NetReader(byte[] data, int start = 0)
        {
            _data = data;
            _at = start;
        }

        public int Left => _data.Length - _at;

        public byte Byte()
        {
            if (_at >= _data.Length) throw new NetFormatException("Message too short.");
            return _data[_at++];
        }

        public bool Bool() => Byte() != 0;

        public ushort UShort()
        {
            int low = Byte();
            return (ushort)(low | Byte() << 8);
        }

        public short Short() => (short)UShort();

        public uint UInt()
        {
            uint low = UShort();
            return low | (uint)UShort() << 16;
        }

        public int Int() => (int)UInt();

        public long Long()
        {
            long low = UInt();
            return low | (long)UInt() << 32;
        }

        public float Float()
        {
            float value = BitConverter.Int32BitsToSingle(Int());
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new NetFormatException("Not a number.");
            return value;
        }

        public double Double()
        {
            double value = BitConverter.Int64BitsToDouble(Long());
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new NetFormatException("Not a number.");
            return value;
        }

        public float Unit() => Mathf.Max(-1f, Short() / (float)short.MaxValue);

        public float Unit01() => Byte() / 255f;

        public float Angle() => UShort() / 65536f * 360f;

        public Vector3 Vector()
        {
            float x = Float();
            float y = Float();
            return new Vector3(x, y, Float());
        }

        public Vector2Int Cell()
        {
            int x = Int();
            return new Vector2Int(x, Int());
        }

        public string Text()
        {
            string text = Encoding.UTF8.GetString(Bytes(MaxText * 4));
            if (text.Length > MaxText) throw new NetFormatException("Text too long.");
            return text;
        }

        public byte[] Bytes(int max)
        {
            int length = UShort();
            if (length > max || length > Left) throw new NetFormatException("Field too long.");
            return Raw(length);
        }

        /// <summary>The given number of bytes, or everything that is left.</summary>
        public byte[] Raw(int count = -1)
        {
            if (count < 0) count = Left;
            if (count > Left) throw new NetFormatException("Message too short.");
            var value = new byte[count];
            Buffer.BlockCopy(_data, _at, value, 0, count);
            _at += count;
            return value;
        }
    }
}
