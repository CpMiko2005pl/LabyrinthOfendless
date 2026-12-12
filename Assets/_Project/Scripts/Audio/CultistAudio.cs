using System.Collections.Generic;
using LabyrinthOfEndless.Cultists;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    [DisallowMultipleComponent]
    public sealed class CultistAudio : MonoBehaviour
    {
        private sealed class ProcessionTrack
        {
            public CultistProcession Procession;
            public Transform Leader;
            public CrossfadeLoop Loop;
            public bool InRitual;
        }

        private readonly List<ProcessionTrack> _tracks = new List<ProcessionTrack>();
        private readonly System.Random _random = new System.Random();
        private AudioConfig _config;

        public static CultistAudio Create(AudioConfig config)
        {
            var root = new GameObject("CultistAudio");
            var audio = root.AddComponent<CultistAudio>();
            audio.Initialize(config);
            return audio;
        }

        private void Initialize(AudioConfig config)
        {
            _config = config;
            CultistEvents.ProcessionStarted += OnProcessionStarted;
            CultistEvents.RitualStarted += OnRitualStarted;
            CultistEvents.RitualEnded += OnRitualEnded;
            CultistEvents.PlayerTaken += OnPlayerTaken;
            CultistEvents.PlayerWoke += OnPlayerWoke;
            foreach (var procession in CultistProcession.All)
                OnProcessionStarted(procession);
        }

        private void OnProcessionStarted(CultistProcession procession)
        {
            if (procession == null || procession.Leader == null || _config.CultistChantLoop == null
                || FindTrack(procession) != null)
            {
                return;
            }

            var source = new GameObject("CultistChant");
            // A leader can die while the procession continues. Keep the loop alive across handovers.
            source.transform.SetParent(transform, false);
            source.transform.position = procession.Leader.position;
            var loop = source.AddComponent<CrossfadeLoop>();
            loop.Volume = _config.CultistChantVolume;
            loop.Play(_config.CultistChantLoop, 0.8f,
                (float)_random.NextDouble() * _config.CultistChantLoop.length, procession.ChantReach);
            _tracks.Add(new ProcessionTrack
            {
                Procession = procession,
                Leader = procession.Leader,
                Loop = loop,
                InRitual = procession.InRitual
            });
        }

        private void OnRitualStarted(CultistProcession procession, Vector3 centre)
        {
            SetRitual(procession, true);
        }

        private void OnRitualEnded(CultistProcession procession, Vector3 centre)
        {
            SetRitual(procession, false);
        }

        private void SetRitual(CultistProcession procession, bool inRitual)
        {
            ProcessionTrack track = FindTrack(procession);
            if (track != null)
            {
                track.InRitual = inRitual;
                ApplyVolume(track);
            }
        }

        private void OnPlayerTaken(Vector3 takenAt, Vector3 wakeAt)
        {
            if (_config.GateSlam != null)
            {
                OneShotAudio.PlayAt(_config.GateSlam, takenAt, _config.GateSlamVolume * 0.65f,
                    1f, _config.WorldEventDistance);
            }
        }

        private void OnPlayerWoke(Vector3 wakeAt)
        {
            AudioClip[] clips = _config.BreathingClips;
            if (clips == null || clips.Length == 0)
            {
                return;
            }

            AudioClip clip = clips[_random.Next(clips.Length)];
            if (clip == null)
            {
                return;
            }

            OneShotAudio.PlayAt(clip, wakeAt, _config.BreathingVolume * 0.6f,
                1f, _config.CultistChantDistance);
        }

        private void Update()
        {
            for (int i = _tracks.Count - 1; i >= 0; i--)
            {
                ProcessionTrack track = _tracks[i];
                if (track.Procession == null || track.Loop == null)
                {
                    if (track.Loop != null)
                    {
                        Destroy(track.Loop.gameObject);
                    }

                    _tracks.RemoveAt(i);
                    continue;
                }

                Transform leader = track.Procession.Leader;
                track.Leader = leader;
                if (leader != null) track.Loop.transform.position = leader.position;
                track.Loop.SetReach(track.Procession.ChantReach);

                ApplyVolume(track);
            }
        }

        private void ApplyVolume(ProcessionTrack track)
        {
            track.Loop.Volume = _config.CultistChantVolume * (track.InRitual ? 1.35f : 1f);
            if (track.Leader == null)
            {
                track.Loop.Volume = 0f;
            }
        }

        private ProcessionTrack FindTrack(CultistProcession procession)
        {
            for (int i = 0; i < _tracks.Count; i++)
            {
                if (ReferenceEquals(_tracks[i].Procession, procession))
                {
                    return _tracks[i];
                }
            }

            return null;
        }

        private void OnDestroy()
        {
            CultistEvents.ProcessionStarted -= OnProcessionStarted;
            CultistEvents.RitualStarted -= OnRitualStarted;
            CultistEvents.RitualEnded -= OnRitualEnded;
            CultistEvents.PlayerTaken -= OnPlayerTaken;
            CultistEvents.PlayerWoke -= OnPlayerWoke;

            for (int i = 0; i < _tracks.Count; i++)
            {
                if (_tracks[i].Loop != null)
                {
                    Destroy(_tracks[i].Loop.gameObject);
                }
            }

            _tracks.Clear();
        }
    }
}
