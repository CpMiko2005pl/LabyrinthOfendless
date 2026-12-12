using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Environment;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Environment
{
    /// <summary>
    /// The atmosphere of the lands: how far one sees in the Misty Marshes by day and by night,
    /// that the Overgrown Walls are untouched, that the change fades in over about 20 s, that
    /// an explicit fog request still wins, and that the marsh weather leans to fog and drizzle.
    /// </summary>
    public sealed class LandAtmosphereTests
    {
        private static float Visibility(in LandAtmosphere land, float time, Atmosphere.WeatherPreset weather, float drift = 1f,
            Atmosphere.FogPreset preset = Atmosphere.FogPreset.Normal)
        {
            AtmosphereState state = DayCycle.Evaluate(time);
            float ambient = state.FogScale * drift * WeatherModel.LookOf(weather).Fog;
            return land.Fog(ambient, FogModel.PresetScale(preset)).Visibility;
        }

        [Test]
        public void TheOvergrownWalls_KeepTheFogTheyHad()
        {
            LandAtmosphere land = LandAtmospheres.Of(LandKind.OvergrownWalls);
            foreach (float ambient in new[] { 0.3f, 0.6f, 1f, 1.3f, 3.1f })
            {
                foreach (Atmosphere.FogPreset preset in new[] { Atmosphere.FogPreset.Thin, Atmosphere.FogPreset.Normal, Atmosphere.FogPreset.Thick })
                {
                    float scale = FogModel.PresetScale(preset);
                    Assert.That(land.FogMultiplier(ambient, scale), Is.EqualTo(ambient * scale).Within(1e-4f * ambient * scale));
                }
            }

            Assert.That(LandAtmospheres.Of(LandKind.OvergrownWalls).WindScale, Is.EqualTo(1f));
            Assert.That(LandAtmospheres.Of(LandKind.OvergrownWalls).WetnessScale, Is.EqualTo(1f));
        }

        [Test]
        public void InTheMarshes_TheFogOverTheGroundIsDarker_AndFadesWithTheLand()
        {
            LandAtmosphere walls = LandAtmospheres.Of(LandKind.OvergrownWalls);
            LandAtmosphere marsh = LandAtmospheres.Of(LandKind.MistyMarshes);
            Assert.That(walls.FogGroundShade, Is.Zero, "the walls keep the fog they had");
            Assert.That(marsh.FogGroundShade, Is.InRange(0.2f, 0.7f));
            Assert.That(LandAtmosphere.Lerp(walls, marsh, 0.5f).FogGroundShade, Is.EqualTo(marsh.FogGroundShade * 0.5f).Within(1e-5f));
        }

        [Test]
        public void InTheMarshes_OneSeesFifteenToTwentyFiveMetresByDay()
        {
            LandAtmosphere marsh = LandAtmospheres.Of(LandKind.MistyMarshes);
            float noon = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Overcast);
            float afternoon = Visibility(marsh, 0.65f, Atmosphere.WeatherPreset.Overcast);
            float drizzle = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Drizzle);
            Assert.That(noon, Is.InRange(15f, 25f));
            Assert.That(afternoon, Is.InRange(15f, 25f));
            Assert.That(drizzle, Is.InRange(13f, 25f));

            float overgrown = Visibility(LandAtmospheres.Of(LandKind.OvergrownWalls), 0.5f, Atmosphere.WeatherPreset.Overcast);
            Assert.That(overgrown, Is.GreaterThan(noon * 4f), "the walls see far further");
        }

        [Test]
        public void InTheMarshes_TheNightSeesLess_AndFogWeatherLessStill()
        {
            LandAtmosphere marsh = LandAtmospheres.Of(LandKind.MistyMarshes);
            float noon = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Overcast);
            float night = Visibility(marsh, 0f, Atmosphere.WeatherPreset.Overcast);
            float fog = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Fog);
            float worst = Visibility(marsh, 0.2f, Atmosphere.WeatherPreset.Fog, 1.6f);
            Assert.That(night, Is.LessThan(noon));
            Assert.That(fog, Is.LessThan(noon));
            Assert.That(worst, Is.GreaterThanOrEqualTo(5f), "even the thickest marsh fog leaves a few metres");
        }

        [Test]
        public void AThinFogRequest_WinsOverTheMarsh_AndThickStacks()
        {
            LandAtmosphere marsh = LandAtmospheres.Of(LandKind.MistyMarshes);
            float normal = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Overcast);
            float thin = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Overcast, 1f, Atmosphere.FogPreset.Thin);
            float thick = Visibility(marsh, 0.5f, Atmosphere.WeatherPreset.Overcast, 1f, Atmosphere.FogPreset.Thick);
            float overgrownThin = Visibility(LandAtmospheres.Of(LandKind.OvergrownWalls), 0.5f, Atmosphere.WeatherPreset.Overcast, 1f, Atmosphere.FogPreset.Thin);
            Assert.That(thin, Is.EqualTo(overgrownThin).Within(0.5f), "thin means thin, whatever the land");
            Assert.That(thick, Is.LessThan(normal));
        }

        [Test]
        public void TheChangeOfLand_FadesInOverTwentySeconds()
        {
            var fade = new LandFade(LandKind.OvergrownWalls);
            Assert.That(fade.Current.FogScale, Is.EqualTo(1f));

            fade.MoveTo(LandKind.MistyMarshes);
            fade.Advance(1f);
            float target = LandAtmospheres.Marsh.FogScale;
            Assert.That(fade.Current.FogScale, Is.LessThan(1.1f), "no snap after a second");

            for (int i = 0; i < 9; i++)
            {
                fade.Advance(1f);
            }

            Assert.That(fade.Current.FogScale, Is.InRange(1.5f, target - 1f), "half way after ten seconds");

            for (int i = 0; i < 10; i++)
            {
                fade.Advance(1f);
            }

            Assert.That(fade.Progress, Is.EqualTo(1f));
            Assert.That(fade.Current.FogScale, Is.EqualTo(target).Within(1e-4f));
            Assert.That(fade.Land, Is.EqualTo(LandKind.MistyMarshes));

            // Back out half way through: it turns round from where it is.
            fade.MoveTo(LandKind.OvergrownWalls);
            fade.Advance(LandFade.FadeSeconds * 0.5f);
            float middle = fade.Current.FogScale;
            fade.MoveTo(LandKind.MistyMarshes);
            fade.Advance(0.01f);
            Assert.That(fade.Current.FogScale, Is.EqualTo(middle).Within(0.05f));

            fade.Snap(LandKind.OvergrownWalls);
            Assert.That(fade.Current.FogScale, Is.EqualTo(1f));
            Assert.That(fade.Progress, Is.EqualTo(1f));
        }

        [Test]
        public void TheMarshWeather_LeansToFogAndDrizzle()
        {
            const int rolls = 2000;
            int plain = 0;
            int marsh = 0;
            WeatherBias bias = LandAtmospheres.Marsh.Weather;
            foreach (Atmosphere.WeatherPreset from in System.Enum.GetValues(typeof(Atmosphere.WeatherPreset)))
            {
                for (int i = 0; i < rolls; i++)
                {
                    float roll = (i + 0.5f) / rolls;
                    if (IsFoggy(WeatherModel.Next(from, roll)))
                    {
                        plain++;
                    }

                    Atmosphere.WeatherPreset next = WeatherModel.Next(from, roll, bias);
                    Assert.That(next, Is.Not.EqualTo(from));
                    if (IsFoggy(next))
                    {
                        marsh++;
                    }
                }
            }

            Assert.That(marsh, Is.GreaterThan(plain * 1.5f));
            Assert.That(WeatherModel.Next(Atmosphere.WeatherPreset.Overcast, 0.3f, WeatherBias.None),
                Is.EqualTo(WeatherModel.Next(Atmosphere.WeatherPreset.Overcast, 0.3f)));
            Assert.That(default(WeatherBias).Of(Atmosphere.WeatherPreset.Fog), Is.EqualTo(1f));
        }

        [Test]
        public void TheMarshLight_IsColderAndGreener()
        {
            AtmosphereState state = DayCycle.Evaluate(0.5f);
            AtmosphereState marsh = state;
            LandAtmospheres.Marsh.ApplyTo(ref marsh);
            Assert.That(marsh.FogColor.g / marsh.FogColor.r, Is.GreaterThan(state.FogColor.g / state.FogColor.r));
            Assert.That(marsh.LightIntensity, Is.LessThan(state.LightIntensity));

            AtmosphereState walls = state;
            LandAtmospheres.Overgrown.ApplyTo(ref walls);
            Assert.That(walls.FogColor, Is.EqualTo(state.FogColor));
        }

        [Test]
        public void InTheDeadForest_OneSeesSixtyToNinetyMetresByDay_FurtherThanInTheMarsh()
        {
            LandAtmosphere forest = LandAtmospheres.Of(LandKind.DeadForest);
            float noon = Visibility(forest, 0.5f, Atmosphere.WeatherPreset.Overcast);
            float afternoon = Visibility(forest, 0.65f, Atmosphere.WeatherPreset.Overcast);
            float marsh = Visibility(LandAtmospheres.Marsh, 0.5f, Atmosphere.WeatherPreset.Overcast);
            float walls = Visibility(LandAtmospheres.Overgrown, 0.5f, Atmosphere.WeatherPreset.Overcast);
            Assert.That(noon, Is.InRange(60f, 90f));
            Assert.That(afternoon, Is.InRange(60f, 90f));
            Assert.That(noon, Is.GreaterThan(marsh * 3f), "dry and clearer than the marsh");
            Assert.That(noon, Is.LessThan(walls), "but dimmer than the walls");
            Assert.That(Visibility(forest, 0f, Atmosphere.WeatherPreset.Overcast), Is.LessThan(noon));
        }

        [Test]
        public void TheDeadForest_IsDryWindyAndAmber_AndFadesInLikeTheMarsh()
        {
            LandAtmosphere forest = LandAtmospheres.DeadForest;
            Assert.That(forest.WindScale, Is.GreaterThan(1.2f), "stronger wind");
            Assert.That(forest.WetnessScale, Is.LessThan(0.7f), "a dry land");

            AtmosphereState state = DayCycle.Evaluate(0.5f);
            AtmosphereState lit = state;
            forest.ApplyTo(ref lit);
            Assert.That(lit.LightColor.b / lit.LightColor.r, Is.LessThan(state.LightColor.b / state.LightColor.r), "amber light");
            Assert.That(lit.LightIntensity, Is.LessThan(state.LightIntensity), "dim");

            var fade = new LandFade(LandKind.OvergrownWalls);
            fade.MoveTo(LandKind.DeadForest);
            fade.Advance(1f);
            Assert.That(fade.Current.WindScale, Is.LessThan(1.05f), "no snap after a second");
            fade.Advance(LandFade.FadeSeconds);
            Assert.That(fade.Current.FogScale, Is.EqualTo(forest.FogScale).Within(1e-4f));
            Assert.That(fade.Current.WetnessScale, Is.EqualTo(forest.WetnessScale).Within(1e-4f));
        }

        [Test]
        public void TheForestWeather_LeansToOvercastAndClearing_WithRareRain()
        {
            const int rolls = 2000;
            int plainRain = 0;
            int forestRain = 0;
            int plainDry = 0;
            int forestDry = 0;
            WeatherBias bias = LandAtmospheres.DeadForest.Weather;
            foreach (Atmosphere.WeatherPreset from in System.Enum.GetValues(typeof(Atmosphere.WeatherPreset)))
            {
                for (int i = 0; i < rolls; i++)
                {
                    float roll = (i + 0.5f) / rolls;
                    Atmosphere.WeatherPreset plain = WeatherModel.Next(from, roll);
                    Atmosphere.WeatherPreset forest = WeatherModel.Next(from, roll, bias);
                    plainRain += IsRain(plain) ? 1 : 0;
                    forestRain += IsRain(forest) ? 1 : 0;
                    plainDry += IsDry(plain) ? 1 : 0;
                    forestDry += IsDry(forest) ? 1 : 0;
                }
            }

            Assert.That(forestRain, Is.LessThan(plainRain * 0.6f));
            Assert.That(forestDry, Is.GreaterThan(plainDry * 1.2f));
        }

        private static bool IsRain(Atmosphere.WeatherPreset preset)
        {
            return preset == Atmosphere.WeatherPreset.Rain || preset == Atmosphere.WeatherPreset.Storm || preset == Atmosphere.WeatherPreset.Drizzle;
        }

        private static bool IsDry(Atmosphere.WeatherPreset preset)
        {
            return preset == Atmosphere.WeatherPreset.Overcast || preset == Atmosphere.WeatherPreset.Clearing;
        }

        private static bool IsFoggy(Atmosphere.WeatherPreset preset)
        {
            return preset == Atmosphere.WeatherPreset.Fog || preset == Atmosphere.WeatherPreset.Drizzle;
        }
    }
}
