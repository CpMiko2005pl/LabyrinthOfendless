using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>The display settings of a player profile.</summary>
    public struct DisplayChoices
    {
        public Vector2Int Resolution;
        public WindowModeChoice WindowMode;
        public bool VSync;

        /// <summary>Frames per second cap, 0 for none; one of <see cref="DisplaySettings.FpsCaps"/>.</summary>
        public int FpsCap;

        /// <summary>Share of the screen resolution the game renders at, 50 to 100.</summary>
        public int RenderScalePercent;
    }

    public enum WindowModeChoice
    {
        FullscreenWindow = 0,
        Exclusive = 1,
        Windowed = 2,
    }
}
