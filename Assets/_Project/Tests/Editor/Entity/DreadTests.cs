using LabyrinthOfEndless.Core;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Entity
{
    public sealed class DreadTests
    {
        [SetUp]
        public void SetUp() => Dread.Reset();

        [TearDown]
        public void TearDown() => Dread.Reset();

        [Test]
        public void Step_RisesFastAndFallsSlowly()
        {
            float up = Dread.Step(0f, 1f, 1f, 0.3f, 0.025f);
            Assert.That(up, Is.EqualTo(0.3f).Within(1e-5f));

            float down = Dread.Step(1f, 0f, 1f, 0.3f, 0.025f);
            Assert.That(down, Is.EqualTo(0.975f).Within(1e-5f));
        }

        [Test]
        public void Step_StopsAtTargetAndStaysInRange()
        {
            Assert.That(Dread.Step(0.5f, 0.6f, 10f, 0.3f, 0.025f), Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(Dread.Step(0.9f, 3f, 10f, 0.3f, 0.025f), Is.EqualTo(1f));
            Assert.That(Dread.Step(0.1f, -1f, 10f, 0.3f, 0.025f), Is.EqualTo(0f));
            Assert.That(Dread.Step(0.4f, 1f, -1f, 0.3f, 0.025f), Is.EqualTo(0.4f));
        }

        [Test]
        public void Publish_ClampsTheValue()
        {
            Dread.Publish(1.7f);
            Assert.That(Dread.Value, Is.EqualTo(1f));
            Dread.Publish(-0.2f);
            Assert.That(Dread.Value, Is.EqualTo(0f));
        }

        [Test]
        public void Episode_RaisesEachEventOnce()
        {
            int began = 0;
            int ended = 0;
            System.Action onBegan = () => began++;
            System.Action onEnded = () => ended++;
            Dread.EpisodeBegan += onBegan;
            Dread.EpisodeEnded += onEnded;
            try
            {
                Dread.EndEpisode();
                Dread.BeginEpisode();
                Dread.BeginEpisode();
                Assert.That(Dread.EpisodeActive, Is.True);
                Dread.EndEpisode();
                Dread.EndEpisode();
                Assert.That(Dread.EpisodeActive, Is.False);
                Assert.That(began, Is.EqualTo(1));
                Assert.That(ended, Is.EqualTo(1));
                Assert.That(Dread.EpisodeCount, Is.EqualTo(1));
            }
            finally
            {
                Dread.EpisodeBegan -= onBegan;
                Dread.EpisodeEnded -= onEnded;
            }
        }

        [Test]
        public void FireAndWildlife_FollowTheDread()
        {
            Assert.That(Dread.FireLight(0f), Is.EqualTo(1f));
            Assert.That(Dread.FireLight(1f), Is.EqualTo(0.32f).Within(1e-5f));
            Assert.That(Dread.FireLight(0.5f), Is.LessThan(1f).And.GreaterThan(0.32f));
            Assert.That(Dread.WildlifeVolume(0f), Is.EqualTo(1f));
            Assert.That(Dread.WildlifeVolume(1f), Is.EqualTo(0f));
        }

        [Test]
        public void IsFigure_KnowsTheFigureAfterItIsGone()
        {
            var figure = new GameObject("Ono test figure");
            var other = new GameObject("Not Ono");
            try
            {
                Assert.That(Dread.IsFigure(figure), Is.False);
                Dread.PublishFigure(figure, Vector3.one);
                Assert.That(Dread.FigurePresent, Is.True);
                Assert.That(Dread.FigurePosition, Is.EqualTo(Vector3.one));
                Dread.PublishFigure(null, Vector3.zero);
                Assert.That(Dread.FigurePresent, Is.False);
                Assert.That(Dread.IsFigure(figure), Is.True);
                Assert.That(Dread.IsFigure(other), Is.False);
                Assert.That(Dread.IsFigure(null), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(figure);
                Object.DestroyImmediate(other);
            }
        }
    }
}
