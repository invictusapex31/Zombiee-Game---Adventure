using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class WildlifeTests
    {
        private static WorldData Painted()
        {
            var world = new WorldData(5);
            var brush = new Painting(world);
            void Stroke(Tool tool, float radius, float x0, float z0, float x1, float z1)
            {
                brush.Begin(tool, radius, x0, z0);
                for (int i = 1; i <= 20; i++) brush.Extend(x0 + (x1 - x0) * i / 20f, z0 + (z1 - z0) * i / 20f);
                brush.End();
            }
            Stroke(Tool.Water, 9, 30, -50, 30, 50);
            Stroke(Tool.Forest, 14, -34, -30, -34, 30);
            Stroke(Tool.Meadow, 16, -8, -20, -8, 20);
            return world;
        }

        private static void Run(Herd herd, Vector3 walker, float seconds)
        {
            for (float t = 0; t < seconds; t += .033f) herd.Tick(walker, .033f);
        }

        [Test]
        public void AnimalsFollowWhatWasPainted()
        {
            var herd = new Herd(Painted(), 3);
            Assert.That(herd.Suits(Kind.Duck, 30, 0), Is.True);
            Assert.That(herd.Suits(Kind.Deer, 30, 0), Is.False);
            Assert.That(herd.Suits(Kind.Rabbit, -8, 0), Is.True);
            Assert.That(herd.Suits(Kind.Duck, -8, 0), Is.False);
            Assert.That(herd.Suits(Kind.Squirrel, -34, 0), Is.True);
            Assert.That(herd.Suits(Kind.Squirrel, -8, 0), Is.False);
        }

        [Test]
        public void ThereAreFewAndOnlyNear()
        {
            var herd = new Herd(Painted(), 3);
            Run(herd, Vector3.zero, 20f);
            Assert.That(herd.Animals.Count(a => a.Kind == Kind.Deer), Is.InRange(1, 3));
            Assert.That(herd.Animals.Count(a => a.Kind == Kind.Duck), Is.InRange(1, 5));
            Assert.That(herd.Animals.Count, Is.LessThanOrEqualTo(60));
            foreach (Animal a in herd.Animals) Assert.That(new Vector2(a.At.x, a.At.z).magnitude, Is.LessThan(85f));
        }

        [Test]
        public void DeerWalkAwayAndNeverComeCloser()
        {
            var herd = new Herd(Painted(), 3);
            Animal deer = herd.Add(Kind.Deer, -8, 0);
            var walker = new Vector3(-2, 0, 0);
            float before = Vector2.Distance(new Vector2(deer.At.x, deer.At.z), new Vector2(-2, 0));
            Run(herd, walker, 4f);
            Assert.That(deer.Mood, Is.EqualTo(Mood.Leaving));
            Assert.That(Vector2.Distance(new Vector2(deer.At.x, deer.At.z), new Vector2(-2, 0)), Is.GreaterThan(before + 2f));
        }

        [Test]
        public void DucksStayOnTheWater()
        {
            WorldData world = Painted();
            var herd = new Herd(world, 3);
            Animal duck = herd.Add(Kind.Duck, 30, 0);
            for (int i = 0; i < 900; i++)
            {
                herd.Tick(new Vector3(24, 0, 0), .033f);
                Assert.That(world.Height(duck.At.x, duck.At.z), Is.LessThan(WorldData.WaterLevel));
                Assert.That(duck.At.y, Is.EqualTo(WorldData.WaterLevel));
            }
        }

        [Test]
        public void BirdsFlyUpWhenOneComes()
        {
            var herd = new Herd(Painted(), 3);
            Animal bird = herd.Add(Kind.Songbird, -8, 0);
            int flushed = 0;
            herd.Flushed += _ => flushed++;
            float ground = bird.At.y;
            Run(herd, new Vector3(-5, 0, 0), 2f);
            Assert.That(flushed, Is.GreaterThanOrEqualTo(1));
            Assert.That(bird.At.y, Is.GreaterThan(ground + 2f));
        }

        [Test]
        public void FeetOnTheGroundDoNotSlide()
        {
            var home = new[] { new Vector3(-.1f, 0, .3f), new Vector3(.1f, 0, .3f), new Vector3(-.1f, 0, -.3f), new Vector3(.1f, 0, -.3f) };
            var gait = new Gait(home, .95f, .11f);
            var body = Vector3.zero;
            var velocity = new Vector3(0, 0, .8f);
            var last = new Vector3[4];
            var wasDown = new bool[4];
            int steps = 0;
            for (int i = 0; i < 400; i++)
            {
                body += velocity / 60f;
                gait.Tick(body, Quaternion.identity, velocity, 1f / 60f, (x, z) => 0f);
                for (int f = 0; f < 4; f++)
                {
                    if (wasDown[f] && gait.Down(f)) Assert.That(gait.Foot(f), Is.EqualTo(last[f]));
                    if (!wasDown[f] && gait.Down(f) && i > 0) steps++;
                    // A foot is never left far behind its body.
                    Assert.That(Mathf.Abs(gait.Foot(f).z - (body + home[f]).z), Is.LessThan(.65f));
                    wasDown[f] = gait.Down(f);
                    last[f] = gait.Foot(f);
                }
            }
            Assert.That(steps, Is.GreaterThan(12));
        }
    }
}
