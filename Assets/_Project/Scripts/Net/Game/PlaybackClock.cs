using System;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// Decides how far in the past others are shown. Far enough that the next state has nearly
    /// always arrived, no further: the delay grows at once when states come late (a lost packet
    /// on the way) and shrinks slowly when the line is calm. Time never jumps, it only runs a
    /// little slower or quicker, so nobody on the screen freezes or leaps.
    /// </summary>
    public sealed class PlaybackClock
    {
        private const double MinDelay = 0.07d;
        private const double MaxDelay = 0.6d;
        private const double ShrinkPerSecond = 0.02d;
        private const double LeapSeconds = 1.5d;

        private readonly double _interval;
        private double _wanted;
        private double _shown = double.NaN;

        /// <param name="interval">Seconds between two states from the sender.</param>
        public PlaybackClock(double interval)
        {
            _interval = interval;
            _wanted = MinDelay + interval;
        }

        /// <summary>The moment being shown, on the host's clock.</summary>
        public double Time => _shown;

        /// <summary>How far behind the host's clock the picture runs.</summary>
        public double Delay { get; private set; }

        /// <summary>Tells the clock that a state from <paramref name="stamp"/> has come in at <paramref name="hostNow"/>.</summary>
        public void Arrived(double stamp, double hostNow)
        {
            double needed = Math.Min(MaxDelay, hostNow - stamp + _interval * 1.5d);
            if (needed > _wanted) _wanted = Math.Max(_wanted, needed);
        }

        public void Advance(double hostNow, double deltaTime)
        {
            _wanted = Math.Max(MinDelay + _interval, _wanted - ShrinkPerSecond * deltaTime);
            double target = hostNow - _wanted;
            if (double.IsNaN(_shown) || Math.Abs(target - _shown) > LeapSeconds)
            {
                _shown = target;
            }
            else
            {
                double error = target - (_shown + deltaTime);
                double most = deltaTime * 0.25d;
                _shown += deltaTime + Math.Max(-most, Math.Min(most, error * 0.1d));
            }

            Delay = hostNow - _shown;
        }
    }
}
