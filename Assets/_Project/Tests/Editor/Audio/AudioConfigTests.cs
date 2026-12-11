using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Maze.Generation;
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

            Assert.That(config.LandingClips, Is.Not.Empty);
            Assert.That(config.GroundImpacts, Is.Not.Empty);
            Assert.That(config.StoneImpacts, Is.Not.Empty);
            Assert.That(config.Ricochets, Is.Not.Empty);
            Assert.That(config.FleshImpacts, Is.Not.Empty);
            Assert.That(config.CrowCalls, Is.Not.Empty);
            Assert.That(config.CrowFlock, Is.Not.Null);
            Assert.That(config.WindLoop, Is.Not.Null);
            Assert.That(config.WindLoop.loadType, Is.EqualTo(AudioClipLoadType.Streaming), "the long wind loop streams");

            Assert.That(config.SlideRackClip, Is.Not.Null);
            Assert.That(config.SlideReleaseLength, Is.GreaterThan(0.1f));
            Assert.That(config.SlideReleaseStart + config.SlideReleaseLength, Is.LessThanOrEqualTo(config.SlideRackClip.length));
        }
    }
}
