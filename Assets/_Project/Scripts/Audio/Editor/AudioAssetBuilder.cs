using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Audio.Editor
{
    /// <summary>
    /// Sets the import of the CC0 sound set by how each file is played and writes the audio config.
    /// Short sounds heard in the world become mono and stay decompressed, so the game can cut them
    /// into single sounds; long files stream. The pistol's own files are left to its builder.
    /// Safe to run again; it reimports only what changed.
    /// </summary>
    public static class AudioAssetBuilder
    {
        private const string AudioFolder = "Assets/_Project/Audio";
        private const string WeaponsFolder = AudioFolder + "/Weapons/";
        private const string AmbienceFolder = AudioFolder + "/Ambience/";
        private const string ResourcesFolder = "Assets/_Project/Resources/Audio";
        private const string ResourcesAssetRoot = "Assets/_Project/Resources";
        private const string ConfigPath = ResourcesFolder + "/AudioConfig.asset";
        private const float LongSeconds = 10f;
        private const float SlideBurstSeconds = 0.08f;
        private const float SlideTailSeconds = 0.3f;

        [MenuItem("Tools/Labyrinth/Audio/Build Audio Assets")]
        public static string Build()
        {
            var log = new StringBuilder();
            EnsureFolder(ResourcesFolder);
            ConfigureImports(log);

            AudioClip slideRack = Find("pistol_slide_rack_01", log);
            (float slideStart, float slideLength) = FindSlideRelease(slideRack, log);

            var config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<AudioConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            config.SetGeneratedContent(
                Numbered("footstep_stone_", 1, 11, log),
                Numbered("footstep_gravel_", 1, 1, log).Concat(Numbered("footstep_stone_", 6, 11, log)).ToArray(),
                Numbered("footstep_grass_", 1, 5, log),
                Numbered("footstep_leaves_", 1, 2, log),
                Numbered("footstep_mud_", 1, 6, log),
                Numbered("body_fall_", 2, 3, log),
                Numbered("bullet_ground_", 1, 1, log),
                Numbered("bullet_stone_", 1, 3, log),
                Numbered("ricochet_", 1, 3, log),
                Numbered("melee_punch_", 1, 5, log),
                slideRack,
                slideStart,
                slideLength,
                Find("wind_gusty_loop_01", log),
                Find("night_insects_loop_01", log),
                Numbered("owl_hoot_", 1, 1, log),
                Numbered("crow_caw_", 1, 6, log),
                Find("crow_flock_02", log),
                Find("war_drum_loop_01", log),
                Find("horde_war_drums_loop_01", log));
            config.SetLandAmbienceContent(
                Find("marsh_frogs_insects_01", log),
                Find("water_drip_stone_loop_01", log),
                Find("wind_strong_loop_01", log),
                Find("forest_branch_creak_01", log),
                Find("forest_leaves_rustle_01", log));
            config.SetDreadAudioContent(
                Find("drone_dark_01", log),
                Find("heartbeat_dread_loop_01", log));
            config.SetWorldEventContent(
                Find("dusk_bell_01", log),
                Find("gate_slam_01", log),
                Find("shift_scrape_01", log),
                Find("thunder_far_01", log));
            config.SetHunterSignalContent(
                Find("hunter_whistle_01", log),
                Find("hunter_horn_01", log));
            config.SetInteractionAudioContent(
                Numbered("stone_throw_whoosh_", 1, 1, log),
                Numbered("stone_impact_", 1, 6, log),
                Numbered("stone_gravel_impact_", 1, 1, log),
                Numbered("stone_water_impact_", 1, 2, log),
                Numbered("sketchbook_page_flip_", 1, 10, log),
                Numbered("sketchbook_pencil_write_", 1, 1, log),
                Find("trader_wall_knock_01", log),
                Find("trader_coin_clink_01", log),
                Find("trader_shutter_slide_01", log),
                Find("blood_drip_01", log));
            config.SetPlayerAudioContent(
                new[] { Find("breathing_heavy_01", log), Find("breathing_heavy_02", log), Find("breathing_tired_01", log) },
                new[] { Find("grunt_pain_male_01", log), Find("grunt_pain_male_02", log) },
                Find("flashlight_switch_01", log),
                Find("bandage_rustle_01", log));
            config.SetMenuAudioContent(Find("ui_hover_01", log), Find("ui_click_01", log));
            config.SetCultistAudioContent(Find("cultist_ritual_chant_loop_01", log));
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);

            Debug.Log("[Audio] Assets built.\n" + log);
            return log.ToString();
        }

        private static void ConfigureImports(StringBuilder log)
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder, ResourcesAssetRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                // Item and trap builders own the load modes (notably the compressed flare loop).
                if (path.StartsWith(WeaponsFolder) || path.StartsWith(AudioFolder + "/Items/")
                    || path.StartsWith(AudioFolder + "/Traps/") || path.StartsWith(AudioFolder + "/Weather/"))
                {
                    continue;
                }

                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                bool isLong = clip.length > LongSeconds;
                bool isBackground = path.StartsWith(AmbienceFolder)
                    || path.Contains("/Ambience/") || path.Contains("/Weather/");
                bool inWorld = !isBackground;
                AudioClipLoadType loadType = isLong ? AudioClipLoadType.Streaming
                    : inWorld ? AudioClipLoadType.DecompressOnLoad
                    : AudioClipLoadType.CompressedInMemory;
                changed += Configure(path, loadType, inWorld) ? 1 : 0;
            }

            log.AppendLine($"import settings changed on {changed} files");
        }

        private static bool Configure(string path, AudioClipLoadType loadType, bool mono)
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool preload = loadType != AudioClipLoadType.Streaming;
            if (settings.loadType == loadType && importer.forceToMono == mono && settings.preloadAudioData == preload)
            {
                return false;
            }

            settings.loadType = loadType;
            settings.preloadAudioData = preload;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = mono;
            importer.SaveAndReimport();
            return true;
        }

        // The file racks the slide back, then lets it go; the release is the second long burst.
        private static (float start, float length) FindSlideRelease(AudioClip clip, StringBuilder log)
        {
            var data = clip != null ? new float[clip.samples * clip.channels] : null;
            if (data == null || !clip.GetData(data, 0))
            {
                log.AppendLine("slide release: the rack sound cannot be read");
                return (0f, 0f);
            }

            float[] mono = AudioSlicer.ToMono(data, clip.channels);
            List<Vector2Int> bursts = AudioSlicer.FindBursts(mono, clip.frequency);
            List<Vector2Int> longBursts = bursts.FindAll(b => b.y - b.x >= SlideBurstSeconds * clip.frequency);
            if (longBursts.Count < 2)
            {
                // Re-encoding can move a transient below the slicer's relative threshold.
                // This master keeps the original timeline and its authored cue points.
                if (clip.name == "pistol_slide_rack_01" && Mathf.Abs(clip.length - 4.063f) < 0.1f)
                {
                    log.AppendLine("Using the original 1.255–1.690 s cue for the mastered recording.");
                    return (1.255f, 0.435f);
                }
                log.AppendLine($"slide release: expected two long bursts, found {longBursts.Count}");
                return (0f, 0f);
            }

            Vector2Int release = longBursts[1];
            int next = bursts.FindIndex(b => b.x > release.x);
            int end = Mathf.Min(release.y + Mathf.RoundToInt(SlideTailSeconds * clip.frequency), next > 0 ? bursts[next].x : mono.Length);
            float start = Mathf.Max(0f, (float)release.x / clip.frequency - AudioSlicer.LeadSeconds);
            float length = (float)end / clip.frequency - start;
            log.AppendLine($"slide release: {start:F2} s for {length:F2} s of {clip.name}");
            return (start, length);
        }

        private static AudioClip[] Numbered(string prefix, int from, int to, StringBuilder log)
        {
            var clips = new List<AudioClip>();
            for (int i = from; i <= to; i++)
            {
                AudioClip clip = Find(prefix + i.ToString("00"), log);
                if (clip != null)
                {
                    clips.Add(clip);
                }
            }

            return clips.ToArray();
        }

        private static AudioClip Find(string name, StringBuilder log)
        {
            AudioClip clip = AssetDatabase.FindAssets(name + " t:AudioClip", new[] { AudioFolder })
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Where(path => Path.GetFileNameWithoutExtension(path) == name)
                .Select(path => AssetDatabase.LoadAssetAtPath<AudioClip>(path))
                .FirstOrDefault();
            if (clip == null)
            {
                log.AppendLine("missing sound " + name);
            }

            return clip;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
