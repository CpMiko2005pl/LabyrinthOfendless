using System;
using System.Diagnostics;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// What the catwalks cost, for the March Test and the log: planning a region (on a worker
    /// thread, so not part of any frame), and on the main thread standing a run up, starting a
    /// NavMesh build (the build itself runs on worker threads) and the whole of a frame's work.
    /// </summary>
    public sealed class CatwalkCost
    {
        /// <summary>A frame whose catwalk work takes longer than this counts as heavy.</summary>
        public const double HeavyFrameMilliseconds = 2.0;

        private readonly Stopwatch _watch = new Stopwatch();

        public int Plans { get; private set; }
        public double PlanMilliseconds { get; private set; }
        public double LongestPlanMilliseconds { get; private set; }
        public int StandsBuilt { get; private set; }
        public double StandMilliseconds { get; private set; }
        public double LongestStandMilliseconds { get; private set; }
        public int NavBuilds { get; private set; }
        public double NavStartMilliseconds { get; private set; }
        public double LongestNavStartMilliseconds { get; private set; }
        public int Frames { get; private set; }
        public int HeavyFrames { get; private set; }
        public double LongestFrameMilliseconds { get; private set; }

        internal long Start() => Stopwatch.GetTimestamp();

        internal static long Now() => Stopwatch.GetTimestamp();

        internal static double Since(long start) => (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;

        /// <summary>A region planned in <paramref name="ms"/> on a worker thread (off the frame).</summary>
        internal void Plan(double ms)
        {
            Plans++;
            PlanMilliseconds += ms;
            LongestPlanMilliseconds = Math.Max(LongestPlanMilliseconds, ms);
        }

        internal void Stand(long start)
        {
            double ms = Since(start);
            StandsBuilt++;
            StandMilliseconds += ms;
            LongestStandMilliseconds = Math.Max(LongestStandMilliseconds, ms);
        }

        internal void NavStart(long start)
        {
            double ms = Since(start);
            NavBuilds++;
            NavStartMilliseconds += ms;
            LongestNavStartMilliseconds = Math.Max(LongestNavStartMilliseconds, ms);
        }

        internal void Frame(long start)
        {
            double ms = Since(start);
            Frames++;
            HeavyFrames += ms > HeavyFrameMilliseconds ? 1 : 0;
            LongestFrameMilliseconds = Math.Max(LongestFrameMilliseconds, ms);
        }

        public override string ToString()
        {
            return $"plans {Plans} on workers (mean {Mean(PlanMilliseconds, Plans):F2} ms, longest {LongestPlanMilliseconds:F2}), "
                + $"stands {StandsBuilt} (mean {Mean(StandMilliseconds, StandsBuilt):F2} ms, longest {LongestStandMilliseconds:F2}), "
                + $"nav builds {NavBuilds} (start mean {Mean(NavStartMilliseconds, NavBuilds):F2} ms, longest {LongestNavStartMilliseconds:F2}), "
                + $"frames {Frames}, over {HeavyFrameMilliseconds:F0} ms {HeavyFrames}, longest {LongestFrameMilliseconds:F2} ms";
        }

        private static double Mean(double total, int count) => count > 0 ? total / count : 0.0;
    }
}
