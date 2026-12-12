using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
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
                Assert.That(config.Steps(surface), Is.Not.Empty, surface + " steps");
                foreach (AudioClip step in config.Steps(surface))
                {
                    Assert.That(step.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), step.name + " can be cut into single steps");
                }
            }

            AudioClip[] splashes = config.Steps(GroundSurface.Water);
            Assert.That(splashes, Is.SameAs(config.Steps(GroundSurface.Water)));
            Assert.That(splashes[0], Is.Not.SameAs(config.Steps(GroundSurface.Mud)[0]));
            Assert.That(splashes[0].length, Is.EqualTo(0.48f).Within(0.001f));
            Object.DestroyImmediate(splashes[0]);
            Assert.That(config.Steps(GroundSurface.Water)[0] != null, Is.True, "Rebuild unloaded splashes");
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
    }
}
