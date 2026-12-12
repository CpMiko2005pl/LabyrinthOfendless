using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The global shader properties of the sky and the fog. Their meaning is documented in
    /// Shaders/Include/LabyrinthFog.hlsl and LabyrinthSky.hlsl.
    /// </summary>
    internal static class EnvironmentShaderIds
    {
        public static readonly int FogDensity = Shader.PropertyToID("_LabyrinthFogDensity");
        public static readonly int Dryness = Shader.PropertyToID("_LabyrinthDryness");
        public static readonly int FogShape = Shader.PropertyToID("_LabyrinthFogShape");
        public static readonly int FogOffset = Shader.PropertyToID("_LabyrinthFogOffset");
        public static readonly int FogColor = Shader.PropertyToID("_LabyrinthFogColor");
        public static readonly int FogSunColor = Shader.PropertyToID("_LabyrinthFogSunColor");
        public static readonly int FogLightDir = Shader.PropertyToID("_LabyrinthFogLightDir");
        public static readonly int Noise = Shader.PropertyToID("_LabyrinthNoise");

        public static readonly int SkyZenith = Shader.PropertyToID("_LabyrinthSkyZenith");
        public static readonly int SkyHorizon = Shader.PropertyToID("_LabyrinthSkyHorizon");
        public static readonly int SkyUpper = Shader.PropertyToID("_LabyrinthSkyUpper");
        public static readonly int SkyGround = Shader.PropertyToID("_LabyrinthSkyGround");
        public static readonly int SunGlow = Shader.PropertyToID("_LabyrinthSunGlow");
        public static readonly int MoonGlow = Shader.PropertyToID("_LabyrinthMoonGlow");
        public static readonly int SunDir = Shader.PropertyToID("_LabyrinthSunDir");
        public static readonly int MoonDir = Shader.PropertyToID("_LabyrinthMoonDir");
        public static readonly int CloudOffset = Shader.PropertyToID("_LabyrinthCloudOffset");
        public static readonly int CloudParams = Shader.PropertyToID("_LabyrinthCloudParams");
        public static readonly int BeaconDir = Shader.PropertyToID("_LabyrinthBeaconDir");
        public static readonly int BeaconColor = Shader.PropertyToID("_LabyrinthBeaconColor");

        public static readonly int Lightning = Shader.PropertyToID("_LabyrinthLightning");
        public static readonly int LightningColor = Shader.PropertyToID("_LabyrinthLightningColor");

        public static readonly int FaceForward = Shader.PropertyToID("_FaceForward");
        public static readonly int FaceRight = Shader.PropertyToID("_FaceRight");
        public static readonly int FaceDown = Shader.PropertyToID("_FaceDown");
    }
}
