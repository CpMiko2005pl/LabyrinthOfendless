using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Traps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Audio
{
    /// <summary>Each chamber has its own floor underfoot, and the built config has a sound for everything it promises.</summary>
    public sealed class AudioConfigTests
    {
        private const string ConfigPath = "Assets/_Project/Resources/Audio/AudioConfig.asset";

        [Test]
        public void BlackPool_FollowsPlacementAndLeavesDryRim()
        {
            Vector3 center = new Vector3(24f, 0f, 66f);
            var pool = new PropPlacement(PropKind.GlebiaPool, 0, center, Quaternion.Euler(0f, 90f, 0f),
                new Vector3(.5f, 1f, 1f), Vector3.one, default, false, false, 0);
            Assert.That(GroundSurfaces.InBlackPool(pool, center + Vector3.right), Is.True);
            Assert.That(GroundSurfaces.InBlackPool(pool, center + Vector3.forward), Is.False);
            Assert.That(GroundSurfaces.InBlackPool(pool, center + Vector3.up), Is.False);
            Assert.That(GroundSurfaces.InBlackPool(default, center), Is.False);
        }

        [TestCase("Cues/call")]
        [TestCase("Cues/lock")]
        [TestCase("Cues/drop")]
        [TestCase("Cues/bars")]
        [TestCase("Cues/creak")]
        [TestCase("Cues/chips")]
        [TestCase("Cues/breath")]
        [TestCase("Ambience/embers_loop")]
        [TestCase("Ambience/vein_loop")]
        public void RegionalBanks_HaveFourMonoRecordings(string path)
        {
            for (int i = 1; i <= 4; i++)
            {
                var clip = Resources.Load<AudioClip>($"Regional/{path}_{i:00}");
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.channels, Is.EqualTo(1));
            }
        }

        [Test]
        public void MenuAudio_AllSignalsHaveClipsAndPauseDirectionsDiffer()
        {
            var config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
            foreach (UiSound sound in System.Enum.GetValues(typeof(UiSound)))
                Assert.That(MenuAudio.Cue(config, sound), Is.Not.Null, sound.ToString());
            Assert.That(MenuAudio.Cue(config, UiSound.PauseClose),
                Is.Not.SameAs(MenuAudio.Cue(config, UiSound.PauseOpen)));
        }

        [Test]
        public void LeafBand_FollowsTheWallAcrossOriginShifts()
        {
            var root = new GameObject("Footstep test");
            System.Func<Vector3, GroundCover> litter = _ => GroundCover.LeafLitter;
            WorldGround.SetSource(litter);
            var streamer = new WorldStreamer(root.transform, 1977, null, null, null) { Synchronous = true };
            try
            {
                var coords = new Vector2Int(1, -1);
                RegionData region = streamer.GetBundleNow(coords).Region;
                for (int z = 1; z < region.TilesY; z += 2)
                for (int x = 1; x < region.TilesX; x += 2)
                {
                    if (!region.IsFloorTile(x, z) || !region.IsWallTile(x - 1, z)
                        || region.GetChamberIndexAtTile(x, z) >= 0) continue;

                    Vector3 middle = region.GetTileCenter(x, z);
                    Vector3 edge = new Vector3(MazeMetrics.TileMin(x) + 0.1f, 0, middle.z);
                    Assert.That(region.WorldOrigin, Is.Not.EqualTo(Vector3.zero));
                    Assert.That(GroundSurfaces.InRegion(region, region.RegionToWorld(edge)), Is.EqualTo(GroundSurface.Leaves));
                    Assert.That(GroundSurfaces.InRegion(region, region.RegionToWorld(middle)), Is.EqualTo(GroundSurface.Stone));
                    streamer.Shift(coords);
                    Assert.That(GroundSurfaces.InRegion(region, edge), Is.EqualTo(GroundSurface.Leaves));
                    return;
                }
                Assert.Fail("No corridor alongside a wall found");
            }
            finally
            {
                WorldGround.ClearSource(litter);
                streamer.UnloadAll();
                streamer.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LeafBand_IsStoneWhereTheLandHasNoLeafLitter()
        {
            var root = new GameObject("Footstep test");
            var streamer = new WorldStreamer(root.transform, 1977, null, null, null) { Synchronous = true };
            System.Func<Vector3, GroundCover> paving = _ => GroundCover.Paving;
            WorldGround.SetSource(paving);
            try
            {
                RegionData region = streamer.GetBundleNow(new Vector2Int(1, -1)).Region;
                for (int z = 1; z < region.TilesY; z += 2)
                for (int x = 1; x < region.TilesX; x += 2)
                {
                    if (!region.IsFloorTile(x, z) || !region.IsWallTile(x - 1, z)
                        || region.GetChamberIndexAtTile(x, z) >= 0) continue;
                    var edge = new Vector3(MazeMetrics.TileMin(x) + 0.1f, 0, region.GetTileCenter(x, z).z);
                    Assert.That(GroundSurfaces.InRegion(region, region.RegionToWorld(edge)), Is.EqualTo(GroundSurface.Stone));
                    return;
                }
                Assert.Fail("No corridor alongside a wall found");
            }
            finally
            {
                WorldGround.ClearSource(paving);
                streamer.UnloadAll();
                streamer.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Water_OnlyCoversTheSubmergedPartOfTheFloor()
        {
            float Depth(Vector3 p) => p.x > 0 ? 0.12f : 0f;
            WorldWater.SetSource(Depth, null);
            try
            {
                Assert.That(GroundSurfaces.At(Vector3.right, null), Is.EqualTo(GroundSurface.Water));
                Assert.That(GroundSurfaces.At(Vector3.zero, null), Is.Not.EqualTo(GroundSurface.Water));
            }
            finally
            {
                WorldWater.ClearSource(Depth);
            }
        }

        [Test]
        public void Chambers_MapToTheirFloors()
        {
            Assert.That(GroundSurfaces.ForChamber(ChamberKind.Garden), Is.EqualTo(GroundSurface.Grass));
            Assert.That(GroundSurfaces.ForChamber(ChamberKind.Cistern), Is.EqualTo(GroundSurface.Mud));
            Assert.That(GroundSurfaces.ForChamber(ChamberKind.Rubble), Is.EqualTo(GroundSurface.Gravel));
            Assert.That(GroundSurfaces.ForChamber(ChamberKind.Camp), Is.EqualTo(GroundSurface.Gravel));
            Assert.That(GroundSurfaces.ForChamber(ChamberKind.Courtyard), Is.EqualTo(GroundSurface.Stone));
            Assert.That(GroundSurfaces.ForChamber(ChamberKind.Start), Is.EqualTo(GroundSurface.Stone));
        }

        [Test]
        public void PlayerFootstepNoise_IsQuietWhenCrouchedAndLoudestOnLeavesAndWater()
        {
            foreach (GroundSurface surface in System.Enum.GetValues(typeof(GroundSurface)))
            {
                float walk = PlayerFootsteps.NoiseRadius(surface, false, false);
                Assert.That(walk, Is.GreaterThan(0f), surface + " steps make noise");
                Assert.That(PlayerFootsteps.NoiseRadius(surface, true, false), Is.LessThan(walk), surface + " is quieter when crouched");
                Assert.That(PlayerFootsteps.NoiseRadius(surface, false, true), Is.GreaterThan(walk), surface + " is louder when sprinting");
            }

            Assert.That(PlayerFootsteps.NoiseRadius(GroundSurface.Water, true, false), Is.EqualTo(6f));
            Assert.That(PlayerFootsteps.NoiseRadius(GroundSurface.Water, false, false), Is.EqualTo(14f));
            Assert.That(PlayerFootsteps.NoiseRadius(GroundSurface.Water, false, true), Is.EqualTo(24f));
            Assert.That(PlayerFootsteps.NoiseRadius(GroundSurface.Leaves, false, false), Is.GreaterThan(PlayerFootsteps.NoiseRadius(GroundSurface.Water, false, false)));
            Assert.That(PlayerFootsteps.NoiseRadius(GroundSurface.Leaves, false, true), Is.GreaterThan(PlayerFootsteps.NoiseRadius(GroundSurface.Water, false, true)));
        }

        [Test]
        public void BuiltAsset_HasStepsForEverySurface_AndEveryOtherSound()
        {
            var config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
            Assume.That(config, Is.Not.Null, "Run Tools/Labyrinth/Audio/Build Audio Assets first.");

            foreach (GroundSurface surface in System.Enum.GetValues(typeof(GroundSurface)))
            {
                Assert.That(config.Steps(surface), Has.Length.GreaterThanOrEqualTo(4), surface + " steps");
                foreach (AudioClip step in config.Steps(surface))
                {
                    Assert.That(step.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), step.name + " can be cut into single steps");
                }
            }

            AudioClip[] splashes = config.Steps(GroundSurface.Water);
            Assert.That(splashes, Is.SameAs(config.Steps(GroundSurface.Water)));
            Assert.That(splashes[0], Is.Not.SameAs(config.Steps(GroundSurface.Mud)[0]));
            Assert.That(splashes, Has.Length.EqualTo(8));
            Assert.That(splashes[0], Is.Not.SameAs(config.ThrownStoneImpacts(GroundSurface.Water)[0]));
            Assert.That(config.Steps(GroundSurface.Ash)[0], Is.Not.SameAs(config.Steps(GroundSurface.Stone)[0]));
            Assert.That(config.LandingClips, Is.Not.Empty);
            Assert.That(config.GroundImpacts, Is.Not.Empty);
            Assert.That(config.StoneImpacts, Is.Not.Empty);
            Assert.That(config.Ricochets, Is.Not.Empty);
            Assert.That(config.FleshImpacts, Is.Not.Empty);
            Assert.That(config.CrowCalls, Is.Not.Empty);
            Assert.That(config.CrowFlock, Is.Not.Null);
            Assert.That(config.HunterWhistle, Is.Not.Null);
            Assert.That(config.HunterHorn, Is.Not.Null);
            Assert.That(config.HunterWhistle.frequency, Is.EqualTo(44100));
            Assert.That(config.HunterHorn.frequency, Is.EqualTo(44100));
            Assert.That(config.HunterWhistle.channels, Is.EqualTo(1));
            Assert.That(config.HunterHorn.channels, Is.EqualTo(1));
            Assert.That(config.HunterWhistle.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(config.HunterHorn.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(config.GateSlam, Is.Not.Null);
            Assert.That(config.ShiftScrape, Is.Not.Null);
            Assert.That(config.GateSlam.frequency, Is.EqualTo(44100));
            Assert.That(config.ShiftScrape.frequency, Is.EqualTo(44100));
            Assert.That(config.GateSlam.channels, Is.EqualTo(1));
            Assert.That(config.ShiftScrape.channels, Is.EqualTo(1));
            Assert.That(config.GateSlam.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(config.ShiftScrape.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            Assert.That(config.WindLoop, Is.Not.Null);
            Assert.That(config.WindLoop.loadType, Is.EqualTo(AudioClipLoadType.Streaming), "the long wind loop streams");
            Assert.That(config.NightInsectsLoop, Is.Not.Null);
            Assert.That(config.NightInsectsLoop.frequency, Is.EqualTo(44100));
            Assert.That(config.NightInsectsLoop.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(config.NightBirdCalls, Is.Not.Empty);
            Assert.That(config.NightBirdCalls[0].channels, Is.EqualTo(1), "night calls are spatial mono audio");
            Assert.That(config.MinNightBirdDistance, Is.InRange(12f, 18f));
            Assert.That(config.MaxNightBirdDistance, Is.InRange(24f, 34f));
            Assert.That(config.ChaseDrumLoop, Is.Not.Null);
            Assert.That(config.ChaseDrumAccentLoop, Is.Not.Null);
            Assert.That(config.ChaseDrumLoop.frequency, Is.EqualTo(44100));
            Assert.That(config.ChaseDrumAccentLoop.frequency, Is.EqualTo(44100));
            Assert.That(config.ChaseDrumAccentLoop.loadType, Is.EqualTo(AudioClipLoadType.Streaming), "the longer drum layer streams");

            Assert.That(config.SlideRackClip, Is.Not.Null);
            Assert.That(config.SlideReleaseLength, Is.GreaterThan(0.1f));
            Assert.That(config.SlideReleaseStart + config.SlideReleaseLength, Is.LessThanOrEqualTo(config.SlideRackClip.length));
        }

        [Test]
        public void BuiltAsset_HasInteractionAndCultistSounds()
        {
            var config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
            Assume.That(config, Is.Not.Null, "Run Tools/Labyrinth/Audio/Build Audio Assets first.");

            Assert.That(config.StoneThrowWhooshes, Has.Length.EqualTo(1));
            Assert.That(config.ThrownStoneImpacts(GroundSurface.Stone), Has.Length.EqualTo(6));
            Assert.That(config.ThrownStoneImpacts(GroundSurface.Gravel), Has.Length.EqualTo(1));
            Assert.That(config.ThrownStoneImpacts(GroundSurface.Leaves), Is.SameAs(config.Steps(GroundSurface.Leaves)));
            Assert.That(config.ThrownStoneImpacts(GroundSurface.Water), Has.Length.EqualTo(2));
            Assert.That(config.SketchbookPageFlips, Has.Length.EqualTo(10));
            Assert.That(config.SketchbookPencilWrites, Has.Length.EqualTo(1));
            Assert.That(config.TraderWallKnock, Is.Not.Null);
            Assert.That(config.TraderCoinClink, Is.Not.Null);
            Assert.That(config.TraderShutterSlide, Is.Not.Null);
            Assert.That(config.BloodDrip, Is.Not.Null);
            Assert.That(config.CultistChantLoop, Is.Not.Null);
            Assert.That(config.CultistChantLoop.channels, Is.EqualTo(1));
            Assert.That(config.CultistChantLoop.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
            Assert.That(config.BreathingClips, Has.Length.EqualTo(3));
            Assert.That(config.PainGrunts, Has.Length.EqualTo(2));
            CollectionAssert.DoesNotContain(config.BreathingClips, null);
            CollectionAssert.DoesNotContain(config.PainGrunts, null);
            Assert.That(config.FlashlightClick, Is.Not.Null);
            Assert.That(config.BandageRustle.name, Is.EqualTo("bandage_rustle_01"));
            Assert.That(config.FlashlightClick.name, Is.EqualTo("flashlight_switch_01"));
            Assert.That(MenuAudio.Cue(config, UiSound.Hover).name, Is.EqualTo("ui_hover_01"));
            Assert.That(MenuAudio.Cue(config, UiSound.Click).name, Is.EqualTo("ui_click_01"));
            Assert.That(config.ShiftRumble, Is.Not.Null);

            AssertReady(config.StoneThrowWhooshes);
            AssertReady(config.ThrownStoneImpacts(GroundSurface.Stone));
            AssertReady(config.ThrownStoneImpacts(GroundSurface.Gravel));
            AssertReady(config.ThrownStoneImpacts(GroundSurface.Water));
            AssertReady(config.SketchbookPageFlips);
            AssertReady(config.SketchbookPencilWrites);
            AssertReady(config.TraderWallKnock);
            AssertReady(config.TraderCoinClink);
            AssertReady(config.TraderShutterSlide);
            AssertReady(config.BloodDrip);
        }

        [Test]
        public void ChaseMusic_DucksBackgroundByFourDecibelsAtFullIntensity()
        {
            Assert.That(ChaseMusic.AmbienceGain(0f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(ChaseMusic.AmbienceGain(1f), Is.EqualTo(0.630957f).Within(0.001f));
            Assert.That(ChaseMusic.AmbienceGain(0.5f), Is.EqualTo(0.794328f).Within(0.001f));
        }

        [TestCase("Assets/_Project/Audio/Interactions/trader_wall_knock_01.ogg")]
        [TestCase("Assets/_Project/Audio/Creatures/crow_flock_02.ogg")]
        [TestCase("Assets/_Project/Audio/Cultists/cultist_ritual_chant_loop_01.ogg")]
        [TestCase("Assets/_Project/Resources/Hideouts/door_open.ogg")]
        public void SpatialAudioImports_AreMono(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Assume.That(importer, Is.Not.Null, path + " must be imported as audio.");
            Assert.That(importer.forceToMono, Is.True, path);
        }

        [Test]
        public void TrapBellVariants_AreThreeDistinctClipsAndNotTheDuskBell()
        {
            var look = AssetDatabase.LoadAssetAtPath<TrapLook>("Assets/_Project/Resources/Traps/TrapLook.asset");
            var config = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigPath);
            Assume.That(look, Is.Not.Null);
            Assume.That(config, Is.Not.Null, "Run Tools/Labyrinth/Audio/Build Audio Assets first.");

            Assert.That(look.Ring, Has.Length.EqualTo(3));
            Assert.That(config.DuskBell, Is.Not.Null);
            CollectionAssert.AllItemsAreUnique(look.Ring);
            CollectionAssert.DoesNotContain(look.Ring, config.DuskBell);
            foreach (AudioClip clip in look.Ring)
            {
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.channels, Is.EqualTo(1), clip.name);
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), clip.name);
            }
        }

        [Test]
        public void BuiltItemResources_HaveFlareIgnitionBurnAndChalkSounds()
        {
            var resources = AssetDatabase.LoadAssetAtPath<ItemResources>("Assets/_Project/Resources/Items/ItemResources.asset");
            Assume.That(resources, Is.Not.Null, "Run Tools/Labyrinth/Items/Build Item Assets first.");

            AssertReady(resources.FlareIgnite, AudioClipLoadType.DecompressOnLoad);
            AssertReady(resources.FlareBurn, AudioClipLoadType.CompressedInMemory);
            Assert.That(resources.ChalkStrokes, Has.Length.EqualTo(2));
            AssertReady(resources.ChalkStrokes);
        }

        private static void AssertReady(AudioClip[] clips)
        {
            foreach (AudioClip clip in clips)
            {
                AssertReady(clip);
            }
        }

        private static void AssertReady(AudioClip clip)
        {
            AssertReady(clip, AudioClipLoadType.DecompressOnLoad);
        }

        private static void AssertReady(AudioClip clip, AudioClipLoadType loadType)
        {
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.frequency, Is.EqualTo(44100), clip.name);
            Assert.That(clip.channels, Is.EqualTo(1), clip.name);
            Assert.That(clip.loadType, Is.EqualTo(loadType), clip.name);
        }
    }
}
