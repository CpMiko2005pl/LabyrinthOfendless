using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// One vertex of a foliage mesh as it is stored on the GPU: 32 bytes. Directions are
    /// packed to four signed bytes; see Shaders/Include/LabyrinthFoliageInput.hlsl for what
    /// each channel means.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FoliageVertex
    {
        public Vector3 Position;
        public uint Normal;
        public uint Tangent;
        public Color32 Color;
        public ushort U;
        public ushort V;
        public uint Volume;

        public static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.SNorm8, 4),
        };

        /// <summary>Packs a direction and a fourth value in -1..1 into four signed bytes.</summary>
        public static uint PackSigned(Vector3 direction, float w)
        {
            return ToSignedByte(direction.x) | (ToSignedByte(direction.y) << 8) | (ToSignedByte(direction.z) << 16) | (ToSignedByte(w) << 24);
        }

        public static ushort PackUnit16(float value)
        {
            return (ushort)Mathf.Clamp(Mathf.RoundToInt(value * 65535f), 0, 65535);
        }

        public static byte PackUnit8(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }

        private static uint ToSignedByte(float value)
        {
            int scaled = Mathf.Clamp(Mathf.RoundToInt(value * 127f), -127, 127);
            return (uint)(scaled & 0xFF);
        }
    }
}
