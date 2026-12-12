using LabyrinthOfEndless.Entity;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Entity
{
    public sealed class OnoScheduleTests
    {
        private const float Night = 1f;
        private const float Day = 0f;

        private static OnoConditions At(float seconds, float darkness, int depth, bool startRegion, float visibility = 80f)
        {
            return new OnoConditions(seconds, darkness, visibility, depth, startRegion);
        }

        [Test]
        public void NeverInTheFirstMinutes()
        {
            var tuning = new OnoTuning();
            var schedule = new OnoSchedule(tuning, 1);
            Assert.That(schedule.Allowed(At(tuning.MinRunSeconds - 1f, Night, 3, false)), Is.False);
            Assert.That(schedule.Allowed(At(tuning.MinRunSeconds + 1f, Night, 3, false)), Is.True);
        }

        [Test]
        public void NeverInTheStartRegionBeforeTheFirstNight()
        {
            var tuning = new OnoTuning();
            var schedule = new OnoSchedule(tuning, 1);
            Assert.That(schedule.Allowed(At(1000f, Day, 0, true, 10f)), Is.False, "day fog in the start region before any night");
            schedule.Tick(0.1f, At(1000f, Night, 0, true));
            Assert.That(schedule.NightSeen, Is.True);
            Assert.That(schedule.Allowed(At(1000f, Night, 0, true)), Is.True, "the first night itself is allowed");
        }

        [Test]
        public void ByDayOnlyDeepAndInThickFog()
        {
            var tuning = new OnoTuning();
            var schedule = new OnoSchedule(tuning, 1);
            schedule.Tick(0.1f, At(1000f, Night, 0, false));
            Assert.That(schedule.Allowed(At(1000f, Day, tuning.DayMinDepth, false, 80f)), Is.False, "clear day");
            Assert.That(schedule.Allowed(At(1000f, Day, tuning.DayMinDepth - 1, false, 10f)), Is.False, "too shallow");
            Assert.That(schedule.Allowed(At(1000f, Day, tuning.DayMinDepth, false, 10f)), Is.True);
            Assert.That(schedule.Chance(At(1000f, Day, tuning.DayMinDepth, false, 10f)),
                Is.LessThan(schedule.Chance(At(1000f, Night, tuning.DayMinDepth, false))), "mainly at night");
        }

        [Test]
        public void ChanceGrowsWithDepthAndTheFirstNightIsRarelySpared()
        {
            var tuning = new OnoTuning();
            var schedule = new OnoSchedule(tuning, 1);
            Assert.That(schedule.Chance(At(1000f, Night, 0, false)), Is.EqualTo(tuning.FirstNightChance).Within(1e-4f));
            schedule.Began();
            schedule.Ended();
            Assert.That(schedule.Chance(At(1000f, Night, 0, false)), Is.EqualTo(0f), "pause after an episode");
            AdvanceQuietly(schedule, tuning.MinPause + 1f);
            float shallow = schedule.Chance(At(1000f, Night, 0, false));
            float deep = schedule.Chance(At(1000f, Night, 4, false));
            Assert.That(shallow, Is.EqualTo(tuning.NightChance).Within(1e-4f));
            Assert.That(deep, Is.GreaterThan(shallow));
            Assert.That(schedule.Chance(At(1000f, Night, 100, false)), Is.EqualTo(tuning.MaxNightChance).Within(1e-4f));
        }

        [Test]
        public void TickRollsOnlyEveryInterval_AndAlwaysFiresWithCertainty()
        {
            var tuning = new OnoTuning { FirstNightChance = 1f };
            var schedule = new OnoSchedule(tuning, 7);
            OnoConditions night = At(1000f, Night, 0, false);
            Assert.That(schedule.Tick(tuning.CheckInterval - 1f, night), Is.False, "no roll before the interval");
            Assert.That(schedule.Tick(1.5f, night), Is.True);
        }

        [Test]
        public void SameSeedSameNights()
        {
            var tuning = new OnoTuning();
            var a = new OnoSchedule(tuning, 42);
            var b = new OnoSchedule(tuning, 42);
            OnoConditions night = At(1000f, Night, 2, false);
            for (int i = 0; i < 200; i++)
            {
                Assert.That(a.Tick(1f, night), Is.EqualTo(b.Tick(1f, night)));
            }
        }

        [Test]
        public void ANightUsuallyBringsAnEpisode()
        {
            // Ten minutes of night at depth 0, first of the run: the episode should come early.
            var tuning = new OnoTuning();
            int nights = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var schedule = new OnoSchedule(tuning, seed);
                for (float t = 0f; t < 600f; t += 1f)
                {
                    if (schedule.Tick(1f, At(1000f + t, Night, 0, false)))
                    {
                        nights++;
                        break;
                    }
                }
            }

            Assert.That(nights, Is.GreaterThan(190), "out of 200 first nights");
        }

        private static void AdvanceQuietly(OnoSchedule schedule, float seconds)
        {
            // Before the run's first minutes nothing can start, but the clock still runs.
            for (float t = 0f; t < seconds; t += 1f)
            {
                schedule.Tick(1f, At(0f, Day, 0, false));
            }
        }
    }
}
