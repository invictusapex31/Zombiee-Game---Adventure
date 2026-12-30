using System;
using System.IO;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class DayTests
    {
        [Test]
        public void AnHourIsFiveRealMinutesAndMidnightWraps()
        {
            var world = new WorldData(1);
            Assert.AreEqual(17f, world.Hour);
            var clock = new DayClock();
            clock.Tick(world, 300f);
            Assert.AreEqual(18f, world.Hour, 1e-4f);
            world.Hour = 23.5f;
            clock.Tick(world, 300f);
            Assert.AreEqual(.5f, world.Hour, 1e-4f);
        }

        [Test]
        public void TheNextPartOfTheDayIsReachedSoftly()
        {
            var world = new WorldData(1) { Stopped = true };
            var clock = new DayClock();
            foreach (float part in new[] { 23f, 6f, 12f, 17f })
            {
                clock.Next(world);
                float before = world.Hour;
                clock.Tick(world, 1f / 60f);
                Assert.Less(DayClock.Wrap(world.Hour - before), .01f);
                for (int i = 0; i < 300; i++) clock.Tick(world, 1f / 60f);
                Assert.AreEqual(part, world.Hour, 1e-3f);
                Assert.IsFalse(clock.Gliding);
            }
        }

        [Test]
        public void AStoppedClockStandsAndSleepWakesAtSeven()
        {
            var world = new WorldData(1) { Stopped = true, Hour = 22f };
            var clock = new DayClock();
            clock.Tick(world, 1000f);
            Assert.AreEqual(22f, world.Hour);
            clock.Sleep(world);
            Assert.AreEqual(7f, world.Hour);
        }

        [Test]
        public void TheTimeIsSavedWithTheWorld()
        {
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-day-" + Guid.NewGuid() + ".wild");
            try
            {
                WorldStore.Save(new WorldData(3) { Hour = 4.25f, Stopped = true }, path);
                WorldData back = WorldStore.Load(path);
                Assert.AreEqual(4.25f, back.Hour);
                Assert.IsTrue(back.Stopped);
                Assert.AreEqual(4.25f, back.Clone().Hour);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void NoColourJumpsBetweenNeighbouringMinutesAllRoundTheClock()
        {
            float[] last = DayPalette.At(-1f / 60f);
            for (int minute = 0; minute <= 24 * 60; minute++)
            {
                float[] now = DayPalette.At(minute / 60f);
                Assert.AreEqual(DayPalette.Length, now.Length);
                for (int i = 0; i < now.Length; i++)
                    Assert.Less(Math.Abs(now[i] - last[i]), .035f, $"value {i} at minute {minute}");
                last = now;
            }
        }

        [Test]
        public void NightCanStillBeSeenByAndIsBlue()
        {
            float[] night = DayPalette.At(1f);
            Assert.Greater(night[DayPalette.LandTint + 2], .6f);
            Assert.Greater(night[DayPalette.LandTint + 2], night[DayPalette.LandTint]);
        }
    }
}
