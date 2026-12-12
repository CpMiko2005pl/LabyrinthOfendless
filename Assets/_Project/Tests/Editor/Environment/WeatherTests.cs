using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Environment;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Environment
{
    /// <summary>The weather as numbers: presets, schedule, wetness, lightning and what it does to the sky.</summary>
    public sealed class WeatherTests
    {
        private static readonly Atmosphere.WeatherPreset[] s_all =
        {
            Atmosphere.WeatherPreset.Overcast,
            Atmosphere.WeatherPreset.Clearing,
            Atmosphere.WeatherPreset.Fog,
            Atmosphere.WeatherPreset.Drizzle,
            Atmosphere.WeatherPreset.Rain,
            Atmosphere.WeatherPreset.Storm,
        };

        [Test]
        public void Presets_RainGrowsFromDrizzleToStorm()
        {
            float drizzle = WeatherModel.LookOf(Atmosphere.WeatherPreset.Drizzle).Rain;
            float rain = WeatherModel.LookOf(Atmosphere.WeatherPreset.Rain).Rain;
            float storm = WeatherModel.LookOf(Atmosphere.WeatherPreset.Storm).Rain;

            Assert.That(WeatherModel.LookOf(Atmosphere.WeatherPreset.Overcast).Rain, Is.EqualTo(0f));
            Assert.That(drizzle, Is.GreaterThan(0f));
            Assert.That(rain, Is.GreaterThan(drizzle));
            Assert.That(storm, Is.GreaterThan(rain));
            Assert.That(WeatherModel.LookOf(Atmosphere.WeatherPreset.Storm).Storm, Is.EqualTo(1f));
            Assert.That(WeatherModel.LookOf(Atmosphere.WeatherPreset.Fog).Fog, Is.GreaterThan(2f));
            Assert.That(WeatherModel.LookOf(Atmosphere.WeatherPreset.Clearing).Heaviness, Is.LessThan(0f));
        }

        [Test]
        public void Next_IsNeverTheSameWeather_AndStormsNeverFollowAClearSky()
        {
            foreach (Atmosphere.WeatherPreset from in s_all)
            {
                for (int i = 0; i <= 100; i++)
                {
                    Atmosphere.WeatherPreset next = WeatherModel.Next(from, i / 100f);
                    Assert.That(next, Is.Not.EqualTo(from), from + " at roll " + (i / 100f));
                    if (from == Atmosphere.WeatherPreset.Clearing || from == Atmosphere.WeatherPreset.Fog)
                    {
                        Assert.That(next, Is.Not.EqualTo(Atmosphere.WeatherPreset.Storm));
                    }
                }
            }
        }

        [Test]
        public void HoldAndBlend_TakeMinutesAndAboutAMinute()
        {
            foreach (Atmosphere.WeatherPreset preset in s_all)
            {
                Assert.That(WeatherModel.HoldSeconds(preset, 0f), Is.InRange(100f, 400f));
                Assert.That(WeatherModel.HoldSeconds(preset, 1f), Is.InRange(100f, 400f));
                Assert.That(WeatherModel.BlendSeconds(Atmosphere.WeatherPreset.Overcast, preset), Is.InRange(40f, 90f));
            }
        }

        [Test]
        public void Lerp_HitsBothEnds()
        {
            WeatherLook a = WeatherModel.LookOf(Atmosphere.WeatherPreset.Clearing);
            WeatherLook b = WeatherModel.LookOf(Atmosphere.WeatherPreset.Storm);

            Assert.That(WeatherLook.Lerp(a, b, 0f).Rain, Is.EqualTo(a.Rain));
            Assert.That(WeatherLook.Lerp(a, b, 1f).Fog, Is.EqualTo(b.Fog).Within(1e-4f));
            Assert.That(WeatherLook.Lerp(a, b, 0.5f).Heaviness, Is.EqualTo((a.Heaviness + b.Heaviness) * 0.5f).Within(1e-5f));
        }

        [Test]
        public void Wetness_SoaksUnderADownpour_AndDriesSlowlyAfterwards()
        {
            float wetness = 0.4f;
            for (int i = 0; i < 120; i++)
            {
                wetness = WeatherModel.StepWetness(wetness, 1f, 0.9f, 1f);
            }

            Assert.That(wetness, Is.GreaterThan(0.95f), "two minutes of downpour soak the stone");

            float afterOneMinute = wetness;
            for (int i = 0; i < 60; i++)
            {
                afterOneMinute = WeatherModel.StepWetness(afterOneMinute, 0f, 0.25f, 1f);
            }

            Assert.That(afterOneMinute, Is.LessThan(wetness));
            Assert.That(afterOneMinute, Is.GreaterThan(0.8f), "puddles do not vanish in a minute");

            float later = afterOneMinute;
            for (int i = 0; i < 3600; i++)
            {
                later = WeatherModel.StepWetness(later, 0f, 0.25f, 1f);
            }

            Assert.That(later, Is.EqualTo(0.25f).Within(0.02f), "an hour later it is as dry as the weather allows");
        }

        [Test]
        public void Wetness_DrizzleStopsShortOfFullPuddles()
        {
            float wetness = 0.3f;
            for (int i = 0; i < 3600; i++)
            {
                wetness = WeatherModel.StepWetness(wetness, 0.3f, 0.65f, 1f);
            }

            Assert.That(wetness, Is.InRange(0.72f, 0.9f));
        }

        [Test]
        public void Schedule_IsTheSameForTheSameSeed()
        {
            var a = new WeatherSchedule(42u, Atmosphere.WeatherPreset.Overcast);
            var b = new WeatherSchedule(42u, Atmosphere.WeatherPreset.Overcast);
            for (int i = 0; i < 4000; i++)
            {
                a.Advance(0.5f);
                b.Advance(0.5f);
                Assert.That(a.Target, Is.EqualTo(b.Target));
            }

            Assert.That(a.Look.Rain, Is.EqualTo(b.Look.Rain));
        }

        [Test]
        public void Schedule_ChangesEveryFewMinutes()
        {
            var schedule = new WeatherSchedule(7u, Atmosphere.WeatherPreset.Overcast);
            var seen = new HashSet<Atmosphere.WeatherPreset>();
            int changes = 0;
            Atmosphere.WeatherPreset last = schedule.Target;
            // Two hours of game time.
            for (int i = 0; i < 7200; i++)
            {
                schedule.Advance(1f);
                if (schedule.Target != last)
                {
                    changes++;
                    last = schedule.Target;
                }

                seen.Add(schedule.Target);
            }

            Assert.That(changes, Is.InRange(14, 60), "a change every two to eight minutes");
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(5), "most kinds of weather come up");
        }

        [Test]
        public void Schedule_RequestStartsAtOnce_AndArrivesAfterTheBlend()
        {
            var schedule = new WeatherSchedule(3u, Atmosphere.WeatherPreset.Overcast);
            schedule.Request(Atmosphere.WeatherPreset.Storm);

            Assert.That(schedule.Target, Is.EqualTo(Atmosphere.WeatherPreset.Storm));
            Assert.That(schedule.IsChanging, Is.True);

            float blend = WeatherModel.BlendSeconds(Atmosphere.WeatherPreset.Overcast, Atmosphere.WeatherPreset.Storm);
            schedule.Advance(blend * 0.5f);
            Assert.That(schedule.Look.Rain, Is.InRange(0.3f, 0.7f), "half way the rain is half way");

            schedule.Advance(blend * 0.5f + 0.01f);
            Assert.That(schedule.IsChanging, Is.False);
            Assert.That(schedule.Look.Rain, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(schedule.HoldLeft, Is.GreaterThan(100f), "a requested weather holds its full time");
        }

        [Test]
        public void Lightning_ThunderComesLaterTheFurtherItStruck()
        {
            Assert.That(LightningModel.ThunderDelay(343f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(LightningModel.ThunderDelay(3430f), Is.EqualTo(10f).Within(1e-4f));
            Assert.That(LightningModel.ThunderVolume(200f), Is.GreaterThan(LightningModel.ThunderVolume(3000f)));
            Assert.That(LightningModel.ThunderCutoff(200f), Is.GreaterThan(LightningModel.ThunderCutoff(3000f)));
            Assert.That(LightningModel.ThunderCutoff(10000f), Is.GreaterThanOrEqualTo(450f));
        }

        [Test]
        public void Lightning_StrikesOnlyInAStorm_AndMoreOftenInAStrongOne()
        {
            Assert.That(float.IsPositiveInfinity(LightningModel.MeanInterval(0f)), Is.True);
            Assert.That(float.IsPositiveInfinity(LightningModel.MeanInterval(LightningModel.MinStorm * 0.5f)), Is.True);
            Assert.That(LightningModel.MeanInterval(1f), Is.LessThan(LightningModel.MeanInterval(0.5f)));
            Assert.That(LightningModel.NextInterval(1f, 0f), Is.GreaterThanOrEqualTo(3f));
        }

        [Test]
        public void Lightning_FlashFlickersAndDies()
        {
            var random = new WeatherRandom(99u);
            for (int s = 0; s < 50; s++)
            {
                LightningStrike strike = LightningModel.Create(ref random, 1f);
                Assert.That(strike.Direction.y, Is.GreaterThan(0f), "the flash is in the sky");
                Assert.That(strike.Direction.magnitude, Is.EqualTo(1f).Within(1e-4f));
                Assert.That(strike.Distance, Is.InRange(150f, 6000f));

                float peak = 0f;
                for (float t = 0f; t <= LightningModel.FlashSeconds; t += 0.004f)
                {
                    float flash = LightningModel.Flash(strike, t);
                    Assert.That(flash, Is.InRange(0f, strike.Brightness + 1e-5f));
                    peak = Mathf.Max(peak, flash);
                }

                Assert.That(peak, Is.GreaterThan(strike.Brightness * 0.8f));
                Assert.That(LightningModel.Flash(strike, LightningModel.FlashSeconds + 0.01f), Is.EqualTo(0f));
                Assert.That(LightningModel.Flash(strike, -0.01f), Is.EqualTo(0f));
            }
        }

        [Test]
        public void Sky_StormDimsTheDay_ClearingOpensIt()
        {
            AtmosphereState noon = DayCycle.Evaluate(0.5f);

            AtmosphereState storm = noon;
            WeatherSky.Apply(ref storm, WeatherModel.LookOf(Atmosphere.WeatherPreset.Storm));
            Assert.That(storm.LightIntensity, Is.LessThan(noon.LightIntensity * 0.5f));
            Assert.That(storm.SkyHorizon.maxColorComponent, Is.LessThan(noon.SkyHorizon.maxColorComponent));
            Assert.That(storm.CloudGaps, Is.LessThan(noon.CloudGaps));
            Assert.That(storm.Darkness, Is.GreaterThan(noon.Darkness));

            AtmosphereState clearing = noon;
            WeatherSky.Apply(ref clearing, WeatherModel.LookOf(Atmosphere.WeatherPreset.Clearing));
            Assert.That(clearing.LightIntensity, Is.GreaterThan(noon.LightIntensity));
            Assert.That(clearing.CloudGaps, Is.GreaterThan(0f), "gaps open by day");

            AtmosphereState overcast = noon;
            WeatherSky.Apply(ref overcast, WeatherModel.LookOf(Atmosphere.WeatherPreset.Overcast));
            Assert.That(overcast.LightIntensity, Is.EqualTo(noon.LightIntensity).Within(1e-5f), "the usual weather is the day as it is");
            Assert.That(overcast.CloudGaps, Is.EqualTo(noon.CloudGaps).Within(1e-5f));
        }

        [Test]
        public void Rain_MoreDropsInHarderRain()
        {
            Assert.That(RainRenderer.AmountFor(0f), Is.EqualTo(0f));
            Assert.That(RainRenderer.AmountFor(0.3f), Is.InRange(0.2f, 0.5f));
            Assert.That(RainRenderer.AmountFor(1f), Is.EqualTo(1f));
            Assert.That(RainRenderer.AmountFor(0.7f), Is.GreaterThan(RainRenderer.AmountFor(0.3f)));
            Assert.That(RainRenderer.WindVelocity(Vector3.right, 1f).x, Is.EqualTo(RainRenderer.WindSlant).Within(1e-4f));
        }

        [Test]
        public void Rain_MeshHoldsEveryDropOnce()
        {
            Mesh mesh = RainRenderer.BuildMesh(500, 1u);
            try
            {
                Assert.That(mesh.vertexCount, Is.EqualTo(2000));
                Assert.That(mesh.GetIndexCount(0), Is.EqualTo(3000u));
                var ranks = new List<Vector2>();
                mesh.GetUVs(1, ranks);
                Assert.That(ranks[0].x, Is.LessThan(ranks[ranks.Count - 1].x));
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Smoke_FarFiresAreFixedInTheWorldAndInRange()
        {
            var first = new List<Vector4>();
            var again = new List<Vector4>();
            var eye = new Vector3(1234f, 1.7f, -5678f);
            SmokeSystem.FindPlumes(eye, 1977, first);
            SmokeSystem.FindPlumes(eye, 1977, again);

            Assert.That(again, Is.EqualTo(first));
            foreach (Vector4 plume in first)
            {
                float distance = new Vector2(plume.x - eye.x, plume.z - eye.z).magnitude;
                Assert.That(distance, Is.InRange(SmokeSystem.PlumeNear, SmokeSystem.PlumeFar));
            }

            int total = 0;
            for (int i = 0; i < 40; i++)
            {
                SmokeSystem.FindPlumes(new Vector3(i * 997f, 0f, i * -613f), 5, first);
                total += first.Count;
            }

            Assert.That(total / 40f, Is.InRange(0.8f, 4.5f), "a few far fires on the horizon, not a burning world");
        }

        [Test]
        public void Random_IsRepeatableAndInRange()
        {
            var a = new WeatherRandom(5u);
            var b = new WeatherRandom(5u);
            for (int i = 0; i < 1000; i++)
            {
                float x = a.NextFloat();
                Assert.That(x, Is.EqualTo(b.NextFloat()));
                Assert.That(x, Is.InRange(0f, 0.9999999f));
            }
        }

        [Test]
        public void Contract_WeatherIsPublishedClampedAndRequestsAreTakenOnce()
        {
            Atmosphere.Reset();
            try
            {
                Assert.That(Atmosphere.Weather, Is.EqualTo(Atmosphere.WeatherPreset.Overcast));
                Assert.That(Atmosphere.Rain, Is.EqualTo(0f));

                Atmosphere.PublishWeather(Atmosphere.WeatherPreset.Storm, 2f, -1f, 0.5f, 3f);
                Assert.That(Atmosphere.Weather, Is.EqualTo(Atmosphere.WeatherPreset.Storm));
                Assert.That(Atmosphere.Rain, Is.EqualTo(1f));
                Assert.That(Atmosphere.Storm, Is.EqualTo(0f));
                Assert.That(Atmosphere.Lightning, Is.EqualTo(0.5f));
                Assert.That(Atmosphere.Thunder, Is.EqualTo(1f));

                Atmosphere.RequestWeather(Atmosphere.WeatherPreset.Fog);
                Assert.That(Atmosphere.TryTakeWeatherRequest(out Atmosphere.WeatherPreset preset), Is.True);
                Assert.That(preset, Is.EqualTo(Atmosphere.WeatherPreset.Fog));
                Assert.That(Atmosphere.TryTakeWeatherRequest(out _), Is.False);

                Atmosphere.Reset();
                Assert.That(Atmosphere.Weather, Is.EqualTo(Atmosphere.WeatherPreset.Overcast));
                Assert.That(Atmosphere.Thunder, Is.EqualTo(0f));
            }
            finally
            {
                Atmosphere.Reset();
            }
        }

        [Test]
        public void SteadyFrames_AllocateNothing()
        {
            var host = new GameObject("WeatherAllocTest");
            var eye = new GameObject("WeatherAllocCamera");
            Camera camera = eye.AddComponent<Camera>();
            eye.transform.position = new Vector3(-6000f, 1.7f, 6000f);
            WeatherResources resources = WeatherResources.Load();
            var schedule = new WeatherSchedule(5u, Atmosphere.WeatherPreset.Storm);
            var occlusion = new RainOcclusion();
            var rain = new RainRenderer(host.transform, resources, occlusion);
            var smoke = new SmokeSystem(host.transform, resources);
            var audio = new WeatherAudio(host.transform, resources);
            var random = new WeatherRandom(9u);
            var strike = LightningModel.Create(ref random, 1f);
            float wetness = 0.5f;
            try
            {
                smoke.SetSeed(1977);
                void Frame(int i)
                {
                    schedule.Advance(0.016f);
                    WeatherLook look = schedule.Look;
                    wetness = WeatherModel.StepWetness(wetness, look.Rain, look.DryWetness, 0.016f);
                    LightningModel.Flash(strike, i * 0.01f);
                    occlusion.Update(eye.transform.position);
                    rain.Draw(camera, look.Rain, RainRenderer.WindVelocity(Vector3.right, look.Wind), 0.016f);
                    smoke.Draw(camera, Vector3.right * look.Wind, 0.5f, look.Rain);
                    audio.Tick(0.016f, look.Rain, 0f);
                }

                for (int i = 0; i < 200; i++)
                {
                    Frame(i);
                }

                long before = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 300; i++)
                {
                    Frame(i);
                }

                long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.That(rain.VisibleDrops, Is.GreaterThan(0), "it rains");
                Assert.That(smoke.PlumesDrawn, Is.GreaterThan(0), "far fires smoke");
                Assert.That(allocated, Is.EqualTo(0), "bytes allocated in 300 steady frames");
            }
            finally
            {
                audio.Dispose();
                smoke.Dispose();
                rain.Dispose();
                occlusion.Dispose();
                Object.DestroyImmediate(eye);
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void RainOcclusion_SlotsWrapAroundTheMap()
        {
            Assert.That(RainOcclusion.SlotOf(0, 0), Is.EqualTo(0));
            Assert.That(RainOcclusion.SlotOf(-1, 0), Is.EqualTo(RainOcclusion.Size - 1));
            Assert.That(RainOcclusion.SlotOf(RainOcclusion.Size, -RainOcclusion.Size), Is.EqualTo(0));
            Assert.That(RainOcclusion.SlotOf(3, -2), Is.EqualTo((RainOcclusion.Size - 2) * RainOcclusion.Size + 3));
        }

        [Test]
        public void RainOcclusion_StopsUnderARoof_AndFallsBesideIt()
        {
            // A hideout far from anything else in the scene: a floor and a roof slab 3.1 m up over 4 x 4 m.
            var origin = new Vector3(7000.5f, 0f, -7000.5f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var occlusion = new RainOcclusion();
            try
            {
                floor.layer = GameLayers.Ground;
                floor.transform.position = origin + new Vector3(0f, -0.5f, 0f);
                floor.transform.localScale = new Vector3(40f, 1f, 40f);
                roof.layer = GameLayers.Wall;
                roof.transform.position = origin + new Vector3(0f, 3.25f, 0f);
                roof.transform.localScale = new Vector3(4f, 0.3f, 4f);
                Physics.SyncTransforms();

                Vector3 eye = origin + new Vector3(6f, 1.7f, 0f);
                occlusion.Update(eye);
                Assert.That(occlusion.Pending, Is.GreaterThan(0), "one frame does not measure everything");
                for (int i = 0; i < 400 && occlusion.Pending > 0; i++)
                {
                    occlusion.Update(eye);
                }

                Assert.That(occlusion.Pending, Is.EqualTo(0), "every cell in reach is measured");
                Assert.That(occlusion.HeightAt(origin + new Vector3(0.5f, 0f, 0.5f)), Is.EqualTo(3.4f).Within(0.01f), "under the roof the rain stops on it");
                Assert.That(occlusion.HeightAt(origin + new Vector3(-1.5f, 0f, -1.5f)), Is.EqualTo(3.4f).Within(0.01f));
                Assert.That(occlusion.HeightAt(origin + new Vector3(3.5f, 0f, 0.5f)), Is.EqualTo(0f).Within(0.01f), "beside it the rain reaches the floor");
                Assert.That(occlusion.HeightAt(origin + new Vector3(40f, 0f, 0f)), Is.EqualTo(RainOcclusion.Open), "out of reach nothing is known");
            }
            finally
            {
                occlusion.Dispose();
                Object.DestroyImmediate(floor);
                Object.DestroyImmediate(roof);
            }
        }
    }
}
