using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// Resolution, window mode, VSync, frame-rate cap and render scale: stored with the other
    /// settings (<see cref="PlayerPrefsStore"/>) and applied at start-up and whenever they change.
    /// Nothing is applied until the player has saved a choice, so a fresh profile keeps the project defaults.
    /// </summary>
    public static class DisplaySettings
    {
        public const string WidthKey = "Settings.ResolutionWidth";
        public const string HeightKey = "Settings.ResolutionHeight";
        public const string WindowModeKey = "Settings.WindowMode";
        public const string VSyncKey = "Settings.VSync";
        public const string FpsCapKey = "Settings.FpsCap";
        public const string RenderScaleKey = "Settings.RenderScale";
        public const int MinRenderScale = 50;
        public const int MaxRenderScale = 100;

        public static readonly int[] FpsCaps = { 0, 60, 120, 144, 240 };

        private static float s_originalRenderScale = -1f;

        /// <summary>True once the player has saved any display choice.</summary>
        public static bool HasSaved(ISettingsStore store) => store.Has(WidthKey) || store.Has(WindowModeKey) || store.Has(VSyncKey)
            || store.Has(FpsCapKey) || store.Has(RenderScaleKey);

        /// <summary>The resolutions to offer: one entry per size (the several refresh rates collapse), smallest first.</summary>
        public static List<Vector2Int> UniqueSizes(IEnumerable<Vector2Int> all)
        {
            var sizes = new List<Vector2Int>();
            foreach (Vector2Int size in all)
            {
                if (size.x > 0 && size.y > 0 && !sizes.Contains(size))
                {
                    sizes.Add(size);
                }
            }

            sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return sizes;
        }

        /// <summary>
        /// The saved size when the screen still offers it; else the offered size with the nearest
        /// pixel count (a monitor was changed); with nothing on offer, the wanted size unchanged.
        /// </summary>
        public static Vector2Int ResolveResolution(Vector2Int wanted, IReadOnlyList<Vector2Int> available)
        {
            if (available == null || available.Count == 0)
            {
                return wanted;
            }

            Vector2Int best = available[0];
            long bestDistance = long.MaxValue;
            long target = (long)wanted.x * wanted.y;
            for (int i = 0; i < available.Count; i++)
            {
                if (available[i] == wanted)
                {
                    return wanted;
                }

                long distance = System.Math.Abs((long)available[i].x * available[i].y - target);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = available[i];
                }
            }

            return best;
        }

        public static int NearestFpsCap(int value)
        {
            int best = FpsCaps[0];
            for (int i = 0; i < FpsCaps.Length; i++)
            {
                if (System.Math.Abs(FpsCaps[i] - value) < System.Math.Abs(best - value))
                {
                    best = FpsCaps[i];
                }
            }

            return value <= 0 ? 0 : best;
        }

        public static DisplayChoices Load(ISettingsStore store, DisplayChoices defaults)
        {
            var size = new Vector2Int(store.GetInt(WidthKey, defaults.Resolution.x), store.GetInt(HeightKey, defaults.Resolution.y));
            if (size.x < 320 || size.y < 200)
            {
                size = defaults.Resolution;
            }

            return new DisplayChoices
            {
                Resolution = size,
                WindowMode = (WindowModeChoice)Mathf.Clamp(store.GetInt(WindowModeKey, (int)defaults.WindowMode), 0, 2),
                VSync = store.GetInt(VSyncKey, defaults.VSync ? 1 : 0) != 0,
                FpsCap = NearestFpsCap(store.GetInt(FpsCapKey, defaults.FpsCap)),
                RenderScalePercent = Mathf.Clamp(store.GetInt(RenderScaleKey, defaults.RenderScalePercent), MinRenderScale, MaxRenderScale),
            };
        }

        public static void Save(ISettingsStore store, DisplayChoices choices)
        {
            store.SetInt(WidthKey, choices.Resolution.x);
            store.SetInt(HeightKey, choices.Resolution.y);
            store.SetInt(WindowModeKey, (int)choices.WindowMode);
            store.SetInt(VSyncKey, choices.VSync ? 1 : 0);
            store.SetInt(FpsCapKey, choices.FpsCap);
            store.SetInt(RenderScaleKey, choices.RenderScalePercent);
            store.Save();
        }

        public static FullScreenMode ToEngine(WindowModeChoice mode) => mode switch
        {
            WindowModeChoice.Exclusive => FullScreenMode.ExclusiveFullScreen,
            WindowModeChoice.Windowed => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow,
        };

        public static WindowModeChoice FromEngine(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => WindowModeChoice.Exclusive,
            FullScreenMode.Windowed => WindowModeChoice.Windowed,
            _ => WindowModeChoice.FullscreenWindow,
        };

        /// <summary>What the game runs with right now: the defaults for a profile that has saved nothing.</summary>
        public static DisplayChoices Current()
        {
            float scale = (GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset)?.renderScale ?? 1f;
            return new DisplayChoices
            {
                Resolution = new Vector2Int(Screen.width, Screen.height),
                WindowMode = FromEngine(Screen.fullScreenMode),
                VSync = QualitySettings.vSyncCount > 0,
                FpsCap = NearestFpsCap(Application.targetFrameRate),
                RenderScalePercent = Mathf.Clamp(Mathf.RoundToInt(scale * 100f), MinRenderScale, MaxRenderScale),
            };
        }

        /// <summary>The sizes this screen offers now.</summary>
        public static List<Vector2Int> AvailableSizes()
        {
            Resolution[] all = Screen.resolutions;
            var sizes = new List<Vector2Int>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                sizes.Add(new Vector2Int(all[i].width, all[i].height));
            }

            return UniqueSizes(sizes);
        }

        /// <summary>Applies the saved choices at start-up; does nothing for a profile that has saved none.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySaved()
        {
            s_originalRenderScale = -1f;
            ISettingsStore store = PlayerPrefsStore.Instance;
            if (!HasSaved(store))
            {
                return;
            }

            Apply(Load(store, Current()));
        }

        public static void Apply(DisplayChoices choices)
        {
            QualitySettings.vSyncCount = choices.VSync ? 1 : 0;
            Application.targetFrameRate = choices.FpsCap <= 0 ? -1 : choices.FpsCap;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                RememberRenderScale(asset);
                asset.renderScale = Mathf.Clamp(choices.RenderScalePercent, MinRenderScale, MaxRenderScale) / 100f;
            }

            Vector2Int size = ResolveResolution(choices.Resolution, AvailableSizes());
            FullScreenMode mode = ToEngine(choices.WindowMode);
            if (size.x != Screen.width || size.y != Screen.height || mode != Screen.fullScreenMode)
            {
                Screen.SetResolution(size.x, size.y, mode, BestRefresh(size));
            }
        }

        private static RefreshRate BestRefresh(Vector2Int size)
        {
            RefreshRate best = Screen.currentResolution.refreshRateRatio;
            Resolution[] all = Screen.resolutions;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].width == size.x && all[i].height == size.y && all[i].refreshRateRatio.value > best.value)
                {
                    best = all[i].refreshRateRatio;
                }
            }

            return best;
        }

        // The URP asset is a project file: in the editor the original scale comes back when Play ends,
        // so trying the setting does not leave a changed asset behind.
        private static void RememberRenderScale(UniversalRenderPipelineAsset asset)
        {
#if UNITY_EDITOR
            if (s_originalRenderScale < 0f)
            {
                s_originalRenderScale = asset.renderScale;
                UnityEditor.EditorApplication.playModeStateChanged += RestoreRenderScale;
            }
#endif
        }

#if UNITY_EDITOR
        private static void RestoreRenderScale(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.EnteredEditMode || s_originalRenderScale < 0f)
            {
                return;
            }

            UnityEditor.EditorApplication.playModeStateChanged -= RestoreRenderScale;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                asset.renderScale = s_originalRenderScale;
            }

            s_originalRenderScale = -1f;
        }
#endif
    }
}
