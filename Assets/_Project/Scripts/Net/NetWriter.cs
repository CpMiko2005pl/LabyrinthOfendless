using System;
using System.Text;
using UnityEngine;

namespace LabyrinthOfEndless.Net
{
    /// <summary>Builds one network message in a reusable buffer. Little-endian, no alignment.</summary>
    public sealed class NetWriter
    {
        private byte[] _buffer = new byte[256];

        public int Length { get; private set; }

        public NetWriter Clear()
        {
            Length = 0;
            return this;
        }

        public NetWriter Byte(byte value)
        {
            Reserve(1);
            _buffer[Length++] = value;
            return this;
        }

        public NetWriter Bool(bool value) => Byte(value ? (byte)1 : (byte)0);

        public NetWriter UShort(ushort value) => Byte((byte)value).Byte((byte)(value >> 8));

        public NetWriter Short(short value) => UShort((ushort)value);

        public NetWriter UInt(uint value) => UShort((ushort)value).UShort((ushort)(value >> 16));

        public NetWriter Int(int value) => UInt((uint)value);

        public NetWriter Long(long value) => UInt((uint)value).UInt((uint)(value >> 32));

        public NetWriter Float(float value) => Int(BitConverter.SingleToInt32Bits(value));

        public NetWriter Double(double value) => Long(BitConverter.DoubleToInt64Bits(value));

        /// <summary>A value between -1 and 1 in two bytes.</summary>
        public NetWriter Unit(float value) => Short((short)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * short.MaxValue));

        /// <summary>A value between 0 and 1 in one byte.</summary>
        public NetWriter Unit01(float value) => Byte((byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f));

        /// <summary>An angle in degrees in two bytes (steps of 0.0055 degrees).</summary>
        public NetWriter Angle(float degrees) => UShort((ushort)(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 65536f) & 0xFFFF));

        public NetWriter Vector(Vector3 value) => Float(value.x).Float(value.y).Float(value.z);

        public NetWriter Cell(Vector2Int value) => Int(value.x).Int(value.y);

        /// <summary>UTF-8 text, cut to <see cref="NetReader.MaxText"/> characters.</summary>
        public NetWriter Text(string value)
        {
            value ??= string.Empty;
            if (value.Length > NetReader.MaxText) value = value.Substring(0, NetReader.MaxText);
            return Bytes(Encoding.UTF8.GetBytes(value));
        }

        public NetWriter Bytes(byte[] value)
        {
            if (value.Length > ushort.MaxValue) throw new ArgumentException("Too long for one field.", nameof(value));
            UShort((ushort)value.Length);
            return Raw(value, 0, value.Length);
        }

        /// <summary>Bytes without their length in front, for the last field of a message.</summary>
        public NetWriter Raw(byte[] value, int start, int count)
        {
            Reserve(count);
            Buffer.BlockCopy(value, start, _buffer, Length, count);
            Length += count;
            return this;
        }

        public byte[] ToArray()
        {
            var copy = new byte[Length];
            Buffer.BlockCopy(_buffer, 0, copy, 0, Length);
            return copy;
        }

        private void Reserve(int more)
        {
            if (Length + more > _buffer.Length) Array.Resize(ref _buffer, Mathf.Max(_buffer.Length * 2, Length + more));
        }
    }
}
