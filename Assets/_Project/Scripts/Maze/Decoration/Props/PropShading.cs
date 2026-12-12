using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// What a prop renderer passes to Labyrinth/Prop through Renderer.SetShaderUserValue, so
    /// that every copy of a model shares one material and still knows how much sky it sees.
    /// Layout (Include/LabyrinthPropForwardPass.hlsl): bits 0-7 sky openness, 8-15 brightness
    /// variation, 16-23 moss bias, bit 24 burning (the material's glow shows), bit 31 set.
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

        /// <summary>As <see cref="Pack(float, uint)"/>; a burning prop also lights its glow (lamp glass, a torch's head).</summary>
        public static uint Pack(float openness, uint seed, bool burning)
        {
            return Pack(openness, seed) | (burning ? BurningBit : 0u);
        }

        public const uint BurningBit = 1u << 24;

        private static uint Byte(float value)
        {
            return (uint)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}
