using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>One flash of lightning, seen from where the player stood when it struck.</summary>
    public struct LightningStrike
    {
        /// <summary>Unit vector from the player toward the flash in the cloud base, above the horizon.</summary>
        public Vector3 Direction;

        /// <summary>How far away it struck, in metres: the thunder needs Distance / 343 seconds.</summary>
        public float Distance;

        /// <summary>Peak brightness of the flash, 0..1: near strikes are brighter.</summary>
        public float Brightness;

        /// <summary>Shapes the flicker: how many strokes, when and how bright.</summary>
        public uint Seed;
    }
}
