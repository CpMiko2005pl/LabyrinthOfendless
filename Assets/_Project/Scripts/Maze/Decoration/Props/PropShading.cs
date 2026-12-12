using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// What a prop renderer passes to Labyrinth/Prop through Renderer.SetShaderUserValue, so
    /// that every copy of a model shares one material and still knows how much sky it sees.
    /// Layout (Include/LabyrinthPropForwardPass.hlsl): bits 0-7 sky openness, 8-15 brightness
    /// variation, 16-23 moss bias, bit 31 set.
    /// </summary>
    public static class PropShading
    {
        public static uint Pack(float openness, float variation, float moss)
        {
            return 0x80000000u | Byte(openness) | (Byte(variation) << 8) | (Byte(moss) << 16);
        }

        public static uint Pack(float openness, uint seed)
        {
            return Pack(openness, (seed & 0xFF) / 255f, ((seed >> 8) & 0xFF) / 255f);
        }

        private static uint Byte(float value)
        {
            return (uint)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}
