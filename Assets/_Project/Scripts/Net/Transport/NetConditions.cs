using System;

namespace LabyrinthOfEndless.Net.Transport
{
    /// <summary>
    /// A bad line on request, for tests and the two-process trial. Messages leave late; a "lost"
    /// one leaves later still and holds back those behind it, which is what a lost packet does
    /// to an ordered stream (the game's links are WebSockets over TCP).
    /// </summary>
    public sealed class NetConditions
    {
        private readonly Random _random;

        public NetConditions(double delaySeconds, double lossFraction, double resendSeconds, int seed = 1)
        {
            DelaySeconds = delaySeconds;
            LossFraction = lossFraction;
            ResendSeconds = resendSeconds;
            _random = new Random(seed);
        }

        /// <summary>Applied to links opened from now on; null is the line as it is.</summary>
        public static NetConditions Current { get; set; }

        public double DelaySeconds { get; }

        public double LossFraction { get; }

        public double ResendSeconds { get; }

        /// <summary>When a message written at <paramref name="now"/> may leave.</summary>
        public double DueAt(double now)
        {
            lock (_random)
            {
                double extra = _random.NextDouble() < LossFraction ? ResendSeconds : 0d;
                return now + DelaySeconds + extra;
            }
        }
    }
}
