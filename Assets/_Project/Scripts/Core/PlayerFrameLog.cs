using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Frame times of one window of <see cref="Capacity"/> frames and the summary numbers
    /// the player build writes to its frame log: mean and p99 frame time in milliseconds.
    /// </summary>
    public sealed class FrameTimeWindow
    {
        public const int Capacity = 60;

        private readonly float[] _seconds = new float[Capacity];

        public int Count { get; private set; }

        public bool IsFull => Count == Capacity;

        public void Add(float seconds)
        {
            if (Count < Capacity) _seconds[Count++] = seconds;
        }

        public void Reset() => Count = 0;

        public double MeanMilliseconds
        {
            get
            {
                if (Count == 0) return 0d;
                double sum = 0d;
                for (int i = 0; i < Count; i++) sum += _seconds[i];
                return sum / Count * 1000d;
            }
        }

        /// <summary>Nearest-rank p99: the frame time that 99% of the window stayed at or below.</summary>
        public double P99Milliseconds
        {
            get
            {
                if (Count == 0) return 0d;
                var sorted = new float[Count];
                Array.Copy(_seconds, sorted, Count);
                Array.Sort(sorted);
                int rank = Math.Max(1, (int)Math.Ceiling(0.99d * Count));
                return sorted[rank - 1] * 1000d;
            }
        }
    }

#if !UNITY_EDITOR
    /// <summary>
    /// Player-only frame log: every full window of frames appends one line to
    /// <c>fps.csv</c> in the persistent data path (UTC time, mean and p99 frame time,
    /// managed memory), so a build run can be measured after the fact. No UI, and the
    /// Editor never compiles this class.
    /// </summary>
    public sealed class PlayerFrameLog : MonoBehaviour
    {
        private static PlayerFrameLog s_instance;

        private readonly FrameTimeWindow _window = new FrameTimeWindow();
        private string _path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (s_instance != null) return;
            var host = new GameObject("Player frame log");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<PlayerFrameLog>();
        }

        private void Awake()
        {
            _path = Path.Combine(Application.persistentDataPath, "fps.csv");
            try
            {
                if (!File.Exists(_path)) File.WriteAllText(_path, "utc,mean_ms,p99_ms,gc_bytes\n");
            }
            catch (Exception)
            {
                enabled = false;
            }
        }

        private void Update()
        {
            _window.Add(Time.unscaledDeltaTime);
            if (!_window.IsFull) return;

            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1:F2},{2:F2},{3}\n",
                DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                _window.MeanMilliseconds,
                _window.P99Milliseconds,
                GC.GetTotalMemory(false));
            _window.Reset();
            try
            {
                File.AppendAllText(_path, line);
            }
            catch (Exception)
            {
                enabled = false;
            }
        }
    }
#endif
}
