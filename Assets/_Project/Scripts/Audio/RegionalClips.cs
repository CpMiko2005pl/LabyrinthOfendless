using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    internal static class RegionalClips
    {
        private static readonly Dictionary<string, AudioClip[]> Banks = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, int> Last = new Dictionary<string, int>();

        public static AudioClip[] Get(string key)
        {
            if (Banks.TryGetValue(key, out AudioClip[] bank)) return bank;
            string folder = key.EndsWith("_loop") ? "Ambience" :
                key == "ash" || key == "water" || key == "deck" || key == "leaves" ? "Footsteps" : "Cues";
            int count = key == "water" ? 8 : key == "ash" || key == "deck" ? 6 : key == "leaves" ? 2 : 4;
            bank = new AudioClip[count];
            for (int i = 0; i < count; i++)
                bank[i] = Resources.Load<AudioClip>($"Regional/{folder}/{key}_{i + 1:00}");
            return Banks[key] = bank;
        }

        public static AudioClip Pick(string key)
        {
            AudioClip[] clips = Get(key);
            int i = Random.Range(0, clips.Length);
            if (Last.TryGetValue(key, out int previous) && i == previous)
                i = (i + Random.Range(1, clips.Length)) % clips.Length;
            Last[key] = i;
            return clips[i];
        }

        public static LandKind LandAt(Vector3 at)
        {
            MazeWorld world = MazeWorld.Instance;
            return world != null ? world.Streamer?.GetBundle(world.RegionAt(at))?.Region.Land ?? world.Land
                : LandKind.OvergrownWalls;
        }

        public static void Spatial(AudioSource source, float reach)
        {
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = reach;
        }

        public static float WallGain(Vector3 at)
        {
            Camera listener = Camera.main;
            return listener != null && Physics.Linecast(listener.transform.position, at + Vector3.up * .12f,
                GameLayers.WallMask, QueryTriggerInteraction.Ignore) ? .25f : 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Banks.Clear();
            Last.Clear();
        }
    }
}
