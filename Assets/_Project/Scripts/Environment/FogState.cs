namespace LabyrinthOfEndless.Environment
{
    /// <summary>The fog at one moment, as the shaders need it. See Shaders/Include/LabyrinthFog.hlsl.</summary>
    public struct FogState
    {
        /// <summary>Density of the distance fog, 1/m. Transmittance is exp(-(density * distance)^2).</summary>
        public float DistanceDensity;

        /// <summary>Density of the height fog at ground level, 1/m.</summary>
        public float HeightDensity;

        /// <summary>1 / the height in which the height fog falls to 37 %, 1/m.</summary>
        public float HeightFalloff;

        /// <summary>Thickness of the fog layer above the camera, in metres, for rays that leave to the sky.</summary>
        public float SkyLayer;

        /// <summary>How far a person at eye height can be made out, in metres.</summary>
        public float Visibility;
    }
}
