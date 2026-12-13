using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    /// <summary>
    /// The Labyrinth scene is empty and the player camera appears only when the world is
    /// ready, so the bootstrap keeps a black loading camera from scene load until the
    /// player spawns. Without it the player build can present the engine's
    /// "No cameras rendering" text on the menu and during world generation.
    /// </summary>
    public sealed class PlayerBootstrapTests
    {
        // The test runner's scene brings its own "Main Camera", and the loading camera is
        // only raised when no camera renders yet: park the scene's cameras for the test.
        private Camera[] _parked;

        [SetUp]
        public void SetUp()
        {
            PlayerBootstrap.DropLoadingCamera();
            _parked = Camera.allCameras;
            foreach (Camera camera in _parked) camera.enabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBootstrap.DropLoadingCamera();
            var leftover = GameObject.Find(PlayerBootstrap.LoadingCameraName);
            if (leftover != null) Object.DestroyImmediate(leftover);
            foreach (Camera camera in _parked)
                if (camera != null) camera.enabled = true;
            _parked = null;
        }

        [Test]
        public void LoadingCamera_IsCreatedOnDemand_AndOnlyOnce()
        {
            Camera first = PlayerBootstrap.EnsureLoadingCamera();
            Camera second = PlayerBootstrap.EnsureLoadingCamera();

            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.SameAs(first));
            Assert.That(Camera.allCameras, Has.Length.EqualTo(1));
        }

        [Test]
        public void LoadingCamera_RendersNothingButBlack_AndIsNotTheMainCamera()
        {
            Camera camera = PlayerBootstrap.EnsureLoadingCamera();

            Assert.That(camera, Is.Not.Null);
            Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.SolidColor));
            Assert.That(camera.backgroundColor, Is.EqualTo(Color.black));
            Assert.That(camera.cullingMask, Is.EqualTo(0));
            Assert.That(camera.CompareTag("MainCamera"), Is.False);
            Assert.That(Camera.main, Is.Null, "Camera.main must stay null until the player spawns.");
        }

        [Test]
        public void DropLoadingCamera_RemovesIt_SoThePlayerCameraCanTakeOver()
        {
            PlayerBootstrap.EnsureLoadingCamera();
            PlayerBootstrap.DropLoadingCamera();

            Assert.That(GameObject.Find(PlayerBootstrap.LoadingCameraName), Is.Null);
            Assert.That(Camera.allCameras, Is.Empty);

            Camera next = PlayerBootstrap.EnsureLoadingCamera();
            Assert.That(next, Is.Not.Null, "A later menu or load must be able to raise it again.");
        }
    }
}
