using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>The best depth reached in this run, which is the score of the game (DESIGN.md, chapter 6).</summary>
    public sealed class DepthRecord
    {
        /// <summary>Metres towards the Beacon; never below zero, never going back down.</summary>
        public float Best { get; private set; }

        public void Reset()
        {
            Best = 0f;
        }

        /// <summary>Takes the depth at the current position into account and returns the best so far.</summary>
        public float Record(float depth)
        {
            if (depth > Best)
            {
                Best = depth;
            }

            return Best;
        }

        /// <summary>Whole metres, as the HUD shows them: "137 m".</summary>
        public static string Format(float metres)
        {
            return FormatWhole(WholeMetres(metres));
        }

        /// <summary>Returns null when the displayed metre is unchanged, without formatting a string.</summary>
        public static string ChangedText(float metres, ref int displayed)
        {
            int whole = WholeMetres(metres);
            if (whole == displayed) return null;
            displayed = whole;
            return FormatWhole(whole);
        }

        private static string FormatWhole(int whole) => whole + " m";

        public static int WholeMetres(float metres)
        {
            return Mathf.FloorToInt(Mathf.Max(0f, metres));
        }
    }
}
