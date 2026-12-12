using LabyrinthOfEndless.Sanity;
using NUnit.Framework;
using UnityEngine;
using CoreSanity = LabyrinthOfEndless.Core.Sanity;

namespace LabyrinthOfEndless.Tests.Editor.SanityTests
{
    public sealed class SanityRulesTests
    {
        private const float DeepNight = 1f;
        private const float Day = 0f;

        private static SanityInputs At(float darkness, float light = 0f, float dread = 0f, float corpse = 0f, float fire = 0f,
            bool inHideout = false, bool barred = false)
        {
            return new SanityInputs(darkness, light, dread, corpse, fire, inHideout, barred);
        }

        [SetUp]
        public void SetUp() => CoreSanity.Reset();

        [TearDown]
        public void TearDown() => CoreSanity.Reset();

        // ---- Losses ----

        [Test]
        public void DeepNightWithoutLight_ReachesEachThresholdInMinutes()
        {
            SanityInputs dark = At(DeepNight);
            Assert.That(SanityRules.Rate(dark), Is.EqualTo(-SanityRules.DarknessLoss).Within(1e-6f));

            float toSteps = SanityRules.SecondsBetween(1f, CoreSanity.PhantomStepsBelow, dark);
            float toFigure = SanityRules.SecondsBetween(1f, CoreSanity.FigureBelow, dark);
            Assert.That(toSteps, Is.EqualTo(160f).Within(0.5f));
            Assert.That(toFigure, Is.EqualTo(280f).Within(0.5f));

            // A whole unlit night (a third of the 30-minute day) empties the mind, step by step.
            float value = 1f;
            for (int frame = 0; frame < 600 * 30; frame++)
            {
                value = SanityRules.Step(value, dark, 1f / 30f);
            }

            Assert.That(value, Is.EqualTo(0f));
        }

        [Test]
        public void AnyLight_LiftsTheDark()
        {
            Assert.That(SanityRules.Loss(At(DeepNight, light: 1f)), Is.EqualTo(0f));
            Assert.That(SanityRules.Loss(At(DeepNight, light: 0.5f)), Is.EqualTo(SanityRules.DarknessLoss * 0.5f).Within(1e-6f));
        }

        [Test]
        public void DawnDuskAndDay_DoNotWeigh()
        {
            Assert.That(SanityRules.Loss(At(0.3f)), Is.EqualTo(0f));
            Assert.That(SanityRules.Loss(At(Day)), Is.EqualTo(0f));
        }

        [Test]
        public void Loss_GrowsWithDarknessDreadAndBodies()
        {
            float previous = -1f;
            for (int i = 0; i <= 20; i++)
            {
                float loss = SanityRules.Loss(At(i / 20f));
                Assert.That(loss, Is.GreaterThanOrEqualTo(previous));
                previous = loss;
            }

            Assert.That(SanityRules.Loss(At(Day, dread: 0.5f)), Is.GreaterThan(0f));
            Assert.That(SanityRules.Loss(At(Day, dread: 1f)), Is.EqualTo(SanityRules.DreadLoss).Within(1e-6f));
            Assert.That(SanityRules.Loss(At(Day, dread: 1f)), Is.GreaterThan(SanityRules.Loss(At(Day, dread: 0.5f))));
            Assert.That(SanityRules.Loss(At(Day, corpse: 1f)), Is.EqualTo(SanityRules.CorpseLoss).Within(1e-6f));
            Assert.That(SanityRules.Loss(At(Day, corpse: 1f)), Is.GreaterThan(SanityRules.Loss(At(Day, corpse: 0.3f))));
        }

        [Test]
        public void Ono_AtArmsLength_IsWorseThanTheNight()
        {
            Assert.That(SanityRules.Loss(At(Day, dread: 1f)), Is.GreaterThan(SanityRules.Loss(At(DeepNight))));
        }

        // ---- Gains ----

        [Test]
        public void ByDay_TheMindComesBackSlowly()
        {
            Assert.That(SanityRules.Rate(At(Day)), Is.EqualTo(SanityRules.DayGain).Within(1e-6f));
            Assert.That(SanityRules.Gain(At(DeepNight)), Is.EqualTo(0f));
        }

        [Test]
        public void BesideAFire_AtNight_TheMindComesBackFastest()
        {
            SanityInputs fire = At(DeepNight, light: 1f, fire: 1f);
            Assert.That(SanityRules.Rate(fire), Is.EqualTo(SanityRules.FireGain).Within(1e-6f));
            Assert.That(SanityRules.SecondsBetween(CoreSanity.FigureBelow, 1f, fire), Is.EqualTo(87.5f).Within(0.5f));
            Assert.That(SanityRules.Rate(fire), Is.GreaterThan(SanityRules.Rate(At(DeepNight, inHideout: true, barred: true))));
        }

        [Test]
        public void Hideout_ShelterFromTheDark_BarredIsBetter()
        {
            SanityInputs open = At(DeepNight, inHideout: true);
            SanityInputs barred = At(DeepNight, inHideout: true, barred: true);
            Assert.That(SanityRules.Gloom(open), Is.EqualTo(0f));
            Assert.That(SanityRules.Rate(open), Is.EqualTo(SanityRules.HideoutGain).Within(1e-6f));
            Assert.That(SanityRules.Rate(barred), Is.EqualTo(SanityRules.BarredGain).Within(1e-6f));
        }

        [Test]
        public void Gains_DoNotAddUp()
        {
            SanityInputs all = At(Day, light: 1f, fire: 1f, inHideout: true, barred: true);
            Assert.That(SanityRules.Gain(all), Is.EqualTo(SanityRules.FireGain).Within(1e-6f));
        }

        [Test]
        public void Dread_DampsRecovery_EvenBehindABarredDoor()
        {
            SanityInputs onoAtTheDoor = At(DeepNight, dread: 1f, inHideout: true, barred: true);
            Assert.That(SanityRules.Gain(onoAtTheDoor), Is.EqualTo(0f));
            Assert.That(SanityRules.Rate(onoAtTheDoor), Is.LessThan(0f));
        }

        // ---- Step ----

        [Test]
        public void Step_StaysInRangeAndIgnoresNegativeTime()
        {
            Assert.That(SanityRules.Step(0.001f, At(DeepNight, dread: 1f), 100f), Is.EqualTo(0f));
            Assert.That(SanityRules.Step(0.999f, At(Day), 100f), Is.EqualTo(1f));
            Assert.That(SanityRules.Step(0.5f, At(DeepNight), -1f), Is.EqualTo(0.5f));
        }

        [Test]
        public void SecondsBetween_IsInfiniteWhenTheExposureLeadsTheOtherWay()
        {
            Assert.That(float.IsPositiveInfinity(SanityRules.SecondsBetween(1f, 0.5f, At(Day))), Is.True);
            Assert.That(float.IsPositiveInfinity(SanityRules.SecondsBetween(0.2f, 0.9f, At(DeepNight))), Is.True);
            Assert.That(SanityRules.SecondsBetween(0.4f, 0.4f, At(DeepNight)), Is.EqualTo(0f));
        }

        // ---- Hallucinations ----

        [Test]
        public void Thresholds_StepsFirstThenSwayThenWhispersThenFigure()
        {
            Assert.That(CoreSanity.PhantomStepsBelow, Is.GreaterThan(CoreSanity.SwayBelow));
            Assert.That(CoreSanity.SwayBelow, Is.GreaterThan(CoreSanity.WhispersBelow));
            Assert.That(CoreSanity.WhispersBelow, Is.GreaterThan(CoreSanity.FigureBelow));

            Assert.That(SanityRules.PhantomSteps(0.61f), Is.EqualTo(0f));
            Assert.That(SanityRules.PhantomSteps(0.59f), Is.GreaterThan(0f));
            Assert.That(SanityRules.Sway(0.5f), Is.EqualTo(0f));
            Assert.That(SanityRules.Whispers(0.4f), Is.EqualTo(0f));
            Assert.That(SanityRules.Figure(0.31f), Is.EqualTo(0f));
            Assert.That(SanityRules.Figure(0.29f), Is.GreaterThan(0f));
        }

        [Test]
        public void Hallucinations_GrowAsSanityFalls_FullAtZero()
        {
            float steps = -1f, sway = -1f, whispers = -1f, figure = -1f;
            for (int i = 100; i >= 0; i--)
            {
                float sanity = i / 100f;
                Assert.That(SanityRules.PhantomSteps(sanity), Is.GreaterThanOrEqualTo(steps));
                Assert.That(SanityRules.Sway(sanity), Is.GreaterThanOrEqualTo(sway));
                Assert.That(SanityRules.Whispers(sanity), Is.GreaterThanOrEqualTo(whispers));
                Assert.That(SanityRules.Figure(sanity), Is.GreaterThanOrEqualTo(figure));
                steps = SanityRules.PhantomSteps(sanity);
                sway = SanityRules.Sway(sanity);
                whispers = SanityRules.Whispers(sanity);
                figure = SanityRules.Figure(sanity);
            }

            Assert.That(steps, Is.EqualTo(1f));
            Assert.That(sway, Is.EqualTo(1f));
            Assert.That(whispers, Is.EqualTo(1f));
            Assert.That(figure, Is.EqualTo(1f));
        }

        [Test]
        public void Sway_StartsBarelyNoticeable()
        {
            // Eased in: a tenth below the threshold gives a few percent, not a tenth.
            float justBelow = SanityRules.Sway(CoreSanity.SwayBelow * 0.9f);
            Assert.That(justBelow, Is.GreaterThan(0f).And.LessThan(0.05f));
        }

        [Test]
        public void SwayWave_StaysWithinTheAmplitude()
        {
            float peak = 0f;
            for (int i = 0; i < 4000; i++)
            {
                float wave = SanityRules.SwayWave(1f, i * 0.05f, 0.12f);
                peak = Mathf.Max(peak, Mathf.Abs(wave));
            }

            Assert.That(peak, Is.LessThanOrEqualTo(0.12f + 1e-5f));
            Assert.That(peak, Is.GreaterThan(0.08f));
            Assert.That(SanityRules.SwayWave(0f, 3.3f, 0.12f), Is.EqualTo(0f));
        }

        [Test]
        public void Interval_ShortensWithStrength_NeverWhileSane()
        {
            Assert.That(float.IsPositiveInfinity(SanityRules.Interval(0f, 20f, 80f, 0.5f)), Is.True);
            Assert.That(SanityRules.Interval(0.01f, 20f, 80f, 0.5f), Is.GreaterThan(SanityRules.Interval(1f, 20f, 80f, 0.5f)));
            Assert.That(SanityRules.Interval(1f, 20f, 80f, 0.5f), Is.EqualTo(20f).Within(1e-4f));
            Assert.That(SanityRules.Interval(1f, 20f, 80f, 0f), Is.EqualTo(14f).Within(1e-4f));
            Assert.That(SanityRules.Interval(1f, 20f, 80f, 1f), Is.EqualTo(26f).Within(1e-4f));
        }

        // ---- Core value ----

        [Test]
        public void CoreValue_StartsClearAndClamps()
        {
            Assert.That(CoreSanity.Value, Is.EqualTo(1f));
            CoreSanity.Publish(-0.3f);
            Assert.That(CoreSanity.Value, Is.EqualTo(0f));
            CoreSanity.Publish(1.4f);
            Assert.That(CoreSanity.Value, Is.EqualTo(1f));
        }

        [Test]
        public void Below_IsZeroAboveTheThresholdAndOneAtZero()
        {
            Assert.That(CoreSanity.Below(0.8f, 0.5f), Is.EqualTo(0f));
            Assert.That(CoreSanity.Below(0.25f, 0.5f), Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(CoreSanity.Below(0f, 0.5f), Is.EqualTo(1f));
            Assert.That(CoreSanity.Below(0.2f, 0f), Is.EqualTo(0f));
        }
    }
}
