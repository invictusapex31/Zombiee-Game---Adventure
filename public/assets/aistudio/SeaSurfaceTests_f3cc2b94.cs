using System;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The height of the sea's surface, as C# gives it to whatever floats.</summary>
    public sealed class SeaSurfaceTests
    {
        private static WorldData Coasted()
        {
            var world = new WorldData(7);
            var brush = new Painting(world);
            foreach (float x in new[] { 45f, 90f, 135f })
            {
                brush.Begin(Tool.Sea, 30f, x, -90f);
                brush.Extend(x, 90f);
                brush.End();
            }
            return world;
        }

        private static float WaterEdge(WorldData world)
        {
            float x = 40f;
            while (world.Coast.At(x, 0f) > 0f) x -= .25f;
            return x;
        }

        [Test]
        public void WithoutASeaTheSurfaceIsFlat()
        {
            var world = new WorldData(7);
            for (float t = 0f; t < 20f; t += 1.3f)
                Assert.That(SeaSurface.Height(world.Coast, 12f, 5f, t), Is.EqualTo(0f));
        }

        [Test]
        public void OutAtSeaItSwellsGentlyAndOnLandItDoesNot()
        {
            WorldData world = Coasted();
            float low = 0f, high = 0f, edge = WaterEdge(world);
            for (float t = 0f; t < 60f; t += .1f)
            {
                float h = SeaSurface.Height(world.Coast, 80f, 0f, t);
                low = Math.Min(low, h);
                high = Math.Max(high, h);
                Assert.That(SeaSurface.Height(world.Coast, edge - 5f, 0f, t), Is.EqualTo(0f), "on land");
            }
            Assert.That(high, Is.InRange(.05f, .25f));
            Assert.That(low, Is.InRange(-.25f, -.05f));
        }

        [Test]
        public void BreakersRiseNearTheBeachAndEachIsDifferent()
        {
            WorldData world = Coasted();
            float spot = WaterEdge(world) + 3f;
            var tops = new float[12];
            for (int wave = 0; wave < tops.Length; wave++)
            for (float t = 0f; t < 5.4f; t += .05f)
                tops[wave] = Math.Max(tops[wave], SeaSurface.Height(world.Coast, spot, 0f, wave * 5.4f + t));
            float least = float.MaxValue, most = 0f;
            foreach (float top in tops)
            {
                least = Math.Min(least, top);
                most = Math.Max(most, top);
            }
            Assert.That(most, Is.InRange(.08f, .5f));
            Assert.That(most - least, Is.GreaterThan(.03f));
        }

        [Test]
        public void EveryWaveStrikesAStandingThingOnceAWave()
        {
            const float off = 4f;
            int last = int.MinValue, strikes = 0;
            float start = 100f;
            for (float t = start; t < start + 10f * SeaSurface.WaveSeconds; t += 1f / 30f)
            {
                SeaSurface.Strike(3f, 8f, off, 1f, t, out int wave, out float age, out float power);
                Assert.That(age, Is.InRange(0f, SeaSurface.WaveSeconds * 1.2f), "since the last blow");
                Assert.That(power, Is.InRange(0f, 1.15f));
                if (last != int.MinValue && wave != last)
                {
                    Assert.That(wave, Is.EqualTo(last + 1));
                    Assert.That(age, Is.LessThan(.6f), "it is counted from the blow");
                    strikes++;
                }
                last = wave;
            }
            Assert.That(strikes, Is.InRange(8, 12), "about one in " + SeaSurface.WaveSeconds + " s");
        }

        [Test]
        public void ASpotOpenToTheSeaGetsMoreThanALandlockedOne()
        {
            float open = 0f, shut = 0f;
            for (float t = 0f; t < 120f; t += SeaSurface.WaveSeconds)
            {
                SeaSurface.Strike(3f, 8f, 1f, 1f, t, out _, out _, out float a);
                SeaSurface.Strike(3f, 8f, 1f, .2f, t, out _, out _, out float b);
                open += a;
                shut += b;
            }
            Assert.That(open, Is.GreaterThan(shut * 4f));
        }

        [Test]
        public void AtLighthouseBaysHighWaterLineNoWaterStandsAboveTheSwash()
        {
            // The most a strong wave climbs above the still sea (SEA_RUNUP in Swash.hlsl, times its strength).
            const float reach = .22f * 1.15f;
            WorldData bay = Bay.Make();
            for (float z = -30f; z <= 20f; z += 1f)
            {
                float line = -20f;
                while (line < 60f && bay.Shore(line, z) < -2.5f) line += .25f;
                Assert.That(line, Is.LessThan(60f), "the bay has a shore at z " + z);
                for (float x = line - 14f; x <= line + 2f; x += .5f)
                {
                    float ground = bay.Height(x, z) - WorldData.WaterLevel;
                    for (float t = 0f; t < 2f * SeaSurface.WaveSeconds; t += .45f)
                    {
                        float surface = SeaSurface.Height(bay.Coast, x, z, t);
                        if (surface <= ground) continue; // the ground hides the water here
                        Assert.That(surface, Is.LessThanOrEqualTo(reach), "water at " + x + ", " + z);
                        Assert.That(bay.Shore(x, z), Is.GreaterThan(-3.5f), "water inland at " + x + ", " + z);
                    }
                }
            }
        }

        [Test]
        public void TheSameWorldAndTimeGiveTheSameSurfaceWithoutJumps()
        {
            WorldData one = Coasted(), two = Coasted();
            float spot = WaterEdge(one) + 2f, last = SeaSurface.Height(one.Coast, spot, 3f, 0f);
            for (float t = 1f / 60f; t < 30f; t += 1f / 60f)
            {
                float h = SeaSurface.Height(one.Coast, spot, 3f, t);
                Assert.That(h, Is.EqualTo(SeaSurface.Height(two.Coast, spot, 3f, t)));
                Assert.That(Math.Abs(h - last), Is.LessThan(.06f), "at " + t);
                last = h;
            }
        }
    }
}
