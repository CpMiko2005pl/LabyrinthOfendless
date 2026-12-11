using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// How wet the world is, from 0 (dry) to 1 (soaked). The wall and ground shaders read it as
    /// the global <c>_LabyrinthWetness</c>: damp stone gets darker, soaked stone glossy, and the
    /// puddles on the ground rise with it. The world sets <see cref="DefaultValue"/> when it
    /// starts; the weather drives it afterwards.
    /// </summary>
    public static class WorldWetness
    {
        /// <summary>Damp stone after rain, with shallow puddles in the hollows.</summary>
        public const float DefaultValue = 0.55f;

        /// <summary>Name of the global shader float.</summary>
        public const string ShaderPropertyName = "_LabyrinthWetness";

        private static readonly int s_propertyId = Shader.PropertyToID(ShaderPropertyName);

        private static float s_value;

        /// <summary>Wetness of the world, 0..1. Setting it updates the shaders at once.</summary>
        public static float Value
        {
            get => s_value;
            set
            {
                s_value = Mathf.Clamp01(value);
                Shader.SetGlobalFloat(s_propertyId, s_value);
            }
        }

        /// <summary>Puts the wetness back to <see cref="DefaultValue"/>.</summary>
        public static void ResetToDefault()
        {
            Value = DefaultValue;
        }
    }
}
