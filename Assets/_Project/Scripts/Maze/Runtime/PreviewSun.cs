using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// A plain directional light with a soft three-colour ambient, so the generated world can
    /// be seen before the real sky and lighting exist. It removes itself, and puts the
    /// ambient settings back, as soon as another directional light appears.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PreviewSun : MonoBehaviour
    {
        public const string ObjectName = "PreviewSun";

        private const float CheckInterval = 0.5f;

        private static readonly Color s_sky = new Color(0.56f, 0.63f, 0.72f);
        private static readonly Color s_equator = new Color(0.42f, 0.44f, 0.46f);
        private static readonly Color s_ground = new Color(0.23f, 0.22f, 0.21f);

        private Light _light;
        private float _nextCheck;
        private AmbientMode _previousMode;
        private Color _previousSky;
        private Color _previousEquator;
        private Color _previousGround;

        /// <summary>True when the scene has an enabled directional light other than <paramref name="ignore"/>.</summary>
        public static bool DirectionalLightExists(Light ignore = null)
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light != ignore && light.type == LightType.Directional && light.isActiveAndEnabled)
                {
                    return true;
                }
            }

            return false;
        }

        public static PreviewSun Create()
        {
            var sunObject = new GameObject(ObjectName);
            sunObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var light = sunObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;

            var sun = sunObject.AddComponent<PreviewSun>();
            sun._light = light;
            sun.ApplyAmbient();
            return sun;
        }

        private void ApplyAmbient()
        {
            _previousMode = RenderSettings.ambientMode;
            _previousSky = RenderSettings.ambientSkyColor;
            _previousEquator = RenderSettings.ambientEquatorColor;
            _previousGround = RenderSettings.ambientGroundColor;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s_sky;
            RenderSettings.ambientEquatorColor = s_equator;
            RenderSettings.ambientGroundColor = s_ground;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck)
            {
                return;
            }

            _nextCheck = Time.unscaledTime + CheckInterval;
            if (!DirectionalLightExists(_light))
            {
                return;
            }

            // Hand the ambient back only if nobody has changed it since.
            bool untouched = RenderSettings.ambientMode == AmbientMode.Trilight
                && RenderSettings.ambientSkyColor == s_sky
                && RenderSettings.ambientEquatorColor == s_equator
                && RenderSettings.ambientGroundColor == s_ground;
            if (untouched)
            {
                RenderSettings.ambientMode = _previousMode;
                RenderSettings.ambientSkyColor = _previousSky;
                RenderSettings.ambientEquatorColor = _previousEquator;
                RenderSettings.ambientGroundColor = _previousGround;
            }

            Destroy(gameObject);
        }
    }
}
