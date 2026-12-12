using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Sanity;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.SanityTests
{
    /// <summary>Where sanity plays a part, and when the phantom figure yields to the real Ono (review 2026-12-12c).</summary>
    public sealed class SanityPlacesTests
    {
        [TearDown]
        public void TearDown()
        {
            Dread.Reset();
        }

        [Test]
        public void SanityRunsInTheLabyrinth_ButNotOnTheWalk()
        {
            Assert.IsTrue(SanityBootstrap.RunsIn(labyrinthActive: true, walk: false));
            Assert.IsFalse(SanityBootstrap.RunsIn(labyrinthActive: true, walk: true));
            Assert.IsFalse(SanityBootstrap.RunsIn(labyrinthActive: false, walk: false));
        }

        [Test]
        public void ThePhantomYields_WhileTheRealOnoIsAbout()
        {
            Dread.Reset();
            Assert.IsFalse(PhantomFigure.RealOnoAbout());

            // An episode counts too; BeginEpisode is not called here because it would wake the
            // listeners a Play session may have left behind (domain reload is off).
            var figure = new GameObject("Ono test");
            try
            {
                Dread.PublishFigure(figure, Vector3.zero);
                Assert.IsTrue(PhantomFigure.RealOnoAbout(), "Ono's figure in the scene");
                Dread.PublishFigure(null, Vector3.zero);
                Assert.IsFalse(PhantomFigure.RealOnoAbout());
            }
            finally
            {
                Object.DestroyImmediate(figure);
            }
        }
    }
}
