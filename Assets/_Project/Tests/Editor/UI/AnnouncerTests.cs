using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.UI;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class AnnouncerTests
    {
        [TestCase("Kraina", "K R A I N A")]
        [TestCase("Martwy Las", "M A R T W Y   L A S")]
        [TestCase("Mgliste Mokradła", "M G L I S T E   M O K R A D Ł A")]
        public void Spaced_IsUpperCaseWithWordsThreeSpacesApart(string text, string expected)
        {
            Assert.That(Announcer.Spaced(text), Is.EqualTo(expected));
        }

        [TestCase(0.70f, 0.79f, false)]
        [TestCase(0.79f, 0.81f, true)]
        [TestCase(0.80f, 0.85f, false)]
        [TestCase(0.95f, 0.05f, false)]
        [TestCase(0.75f, 0.10f, true)]
        [TestCase(0.85f, 0.81f, true)]
        public void CrossedDusk_SeesTheClockPassEightTenthsAlsoOverMidnight(float previous, float now, bool crossed)
        {
            Assert.That(Announcer.CrossedDusk(previous, now, 0.8f), Is.EqualTo(crossed));
        }

        [Test]
        public void Opacity_FadesInHoldsAndFadesOut()
        {
            Assert.That(Announcer.Opacity(-1f), Is.Zero);
            Assert.That(Announcer.Opacity(0f), Is.Zero);
            Assert.That(Announcer.Opacity(Announcer.FadeInSeconds + Announcer.HoldSeconds * 0.5f), Is.EqualTo(1f));
            Assert.That(Announcer.Opacity(Announcer.TotalSeconds), Is.EqualTo(0f).Within(1e-4f));

            float last = 0f;
            for (float age = 0f; age <= Announcer.FadeInSeconds; age += 0.05f)
            {
                float opacity = Announcer.Opacity(age);
                Assert.That(opacity, Is.GreaterThanOrEqualTo(last));
                last = opacity;
            }
        }

        [Test]
        public void Enqueue_KeepsOnlyTheNewestFew()
        {
            var host = new GameObject("Announcer test");
            try
            {
                Announcer announcer = host.AddComponent<Announcer>();
                for (int i = 0; i < Announcer.MaxQueued + 2; i++)
                {
                    announcer.Enqueue(new Announcement(null, "Wiadomość " + i, null));
                }

                Assert.That(announcer.QueuedCount, Is.EqualTo(Announcer.MaxQueued));
                Assert.That(announcer.IsShowing, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Post_ReachesListenersAndIgnoresAnEmptyTitle()
        {
            int heard = 0;
            Announcement last = default;
            void Listen(Announcement announcement)
            {
                heard++;
                last = announcement;
            }

            Announcements.Posted += Listen;
            try
            {
                Announcements.Post("   ");
                Announcements.Post("Brama się zatrzasnęła", "Nie ma powrotu.");
            }
            finally
            {
                Announcements.Posted -= Listen;
            }

            Assert.That(heard, Is.EqualTo(1));
            Assert.That(last.Title, Is.EqualTo("Brama się zatrzasnęła"));
            Assert.That(last.Subtitle, Is.EqualTo("Nie ma powrotu."));
            Assert.That(last.Kicker, Is.Null);
        }
    }
}
