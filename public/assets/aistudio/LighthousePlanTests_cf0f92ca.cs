using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.World;
using Plan = Wildbrush.World.LighthousePlan;

namespace Wildbrush.Tests
{
    /// <summary>
    /// Every place a walker can get to on foot, found from the plain rules alone: a small step in four
    /// directions from everywhere reached so far, held and stopped as the walker is.
    /// </summary>
    public sealed class LighthousePlanTests
    {
        private const float Girth = .23f, Stride = .1f;

        private struct Stand
        {
            public float X, Y, Z;
        }

        private static readonly List<string> falls = new List<string>();
        private static List<Stand> open, shut;

        private static float Held(float x, float z, float y) => Math.Max(.3f, Plan.Support(x, z, y));

        private static List<Stand> Reached(bool doorsOpen)
        {
            var from = new Stand { X = 0f, Y = Plan.JettyY, Z = -7.5f };
            var seen = new HashSet<(int, int, int)>();
            var all = new List<Stand>();
            var queue = new Queue<Stand>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                Stand s = queue.Dequeue();
                for (int i = 0; i < 4; i++)
                {
                    float x = s.X + (float)Math.Cos(i * Math.PI / 2) * Stride, z = s.Z + (float)Math.Sin(i * Math.PI / 2) * Stride;
                    if (x * x + z * z > 36f && !(Math.Abs(x) < 1f && z < 0f && z > -8f)) continue;
                    float held = Held(x, z, s.Y);
                    if (Plan.Blocked(x, Math.Max(s.Y, held), z, Girth, doorsOpen, doorsOpen)) continue;
                    // Falling off anything inside the tower or off the balcony is a hole in the rules.
                    if (s.Y - held > .45f && doorsOpen && s.X * s.X + s.Z * s.Z < 3.4f * 3.4f && s.Y > Plan.Ground + .5f)
                    {
                        falls.Add($"from {s.X:0.00},{s.Y:0.00},{s.Z:0.00} (angle {Plan.AngleOf(s.X, s.Z):0}) down to {held:0.00}");
                        continue;
                    }
                    var next = new Stand { X = x, Y = held, Z = z };
                    if (seen.Add(((int)Math.Round(x / .1f), (int)Math.Round(z / .1f), (int)Math.Round(held / .2f))))
                    {
                        all.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
            return all;
        }

        [OneTimeSetUp]
        public void Walk()
        {
            falls.Clear();
            open = Reached(true);
            shut = Reached(false);
        }

        private static float Out(Stand s) => (float)Math.Sqrt(s.X * s.X + s.Z * s.Z);

        private static bool Gets(float angle, float out_, float y, float near = .25f)
        {
            var at = Plan.At(angle, out_);
            foreach (Stand s in open)
                if (Math.Abs(s.Y - y) < .25f && Math.Abs(s.X - at.x) < near && Math.Abs(s.Z - at.z) < near)
                    return true;
            return false;
        }

        [Test]
        public void EveryStepOfBothStairsIsReached()
        {
            for (float t = 6f; t <= Plan.Stair1Turn - 6f; t += 6f)
                Assert.That(Gets(Plan.Stair1From + t, Plan.Walkline, Plan.Stair1Y(t)), Is.True, $"first stair at {t}");
            for (float t = 6f; t <= Plan.Stair2Turn - 6f; t += 6f)
                Assert.That(Gets(Plan.Stair2From + t, Plan.Walkline, Plan.Stair2Y(t)), Is.True, $"lamp stair at {t}");
        }

        [Test]
        public void TheRoomsAndAllRoundTheBalconyAreReached()
        {
            Assert.That(Gets(0f, .5f, Plan.Ground), Is.True, "ground room");
            Assert.That(Gets(100f, .6f, Plan.Room), Is.True, "round room");
            Assert.That(Gets(120f, 1.5f, Plan.Top), Is.True, "lamp room");
            for (float a = 0f; a < 360f; a += 10f)
                Assert.That(Gets(a, 2.9f, Plan.Top), Is.True, $"balcony at {a}");
        }

        [Test]
        public void EverythingToDoCanBeStoodBy()
        {
            foreach (LightSpot spot in Plan.Spots)
            {
                bool near = open.Exists(s => Math.Abs(spot.Y - s.Y - 1f) <= 1.3f
                                             && (s.X - spot.X) * (s.X - spot.X) + (s.Z - spot.Z) * (s.Z - spot.Z) < spot.Reach * spot.Reach * .8f
                                             && (spot.Y < Plan.Room || s.Y > Plan.Room - .1f));
                Assert.That(near, Is.True, spot.Deed.ToString());
            }
        }

        [Test]
        public void NobodyFallsThroughOrOff() => Assert.That(falls, Is.Empty, string.Join("\n", falls.GetRange(0, Math.Min(12, falls.Count))));

        [Test]
        public void TheWallIsSolidFromBothSides()
        {
            // Shut doors: from the jetty nobody gets inside.
            Assert.That(shut.Exists(s => Out(s) < Plan.OutTop && s.Y > .5f && s.Y < Plan.Ground + 3f), Is.False, "in through a shut door");
            // Open ones: the wall between the rooms and the air is only passed by the two doorways.
            foreach (Stand s in open)
            {
                float out_ = Out(s);
                if (s.Y > Plan.Ground + .1f && s.Y < Plan.Top - .5f)
                    Assert.That(out_, Is.LessThan(Plan.In), $"in the wall at {Plan.AngleOf(s.X, s.Z)}, {s.Y}");
                if (Math.Abs(s.Y - Plan.Top) < .1f && out_ > Plan.In && out_ < Plan.Glass)
                    Assert.That(Math.Abs(Plan.AngleOf(s.X, s.Z) - Plan.TopDoorAngle), Is.LessThan(16f), "through the glass");
                Assert.That(s.Y < Plan.Top + .1f, Is.True, $"above the lamp room's floor: {s.Y} at {out_}");
            }
        }

        [Test]
        public void TheEyeHasRoomOnTheStairs()
        {
            foreach (Stand s in open)
                if (s.Y > Plan.Ground + .5f)
                    Assert.That(Plan.CeilingAt(s.X, s.Y, s.Z) - s.Y, Is.GreaterThan(1.25f), $"at {Plan.AngleOf(s.X, s.Z)}, {s.Y}, {Out(s)}");
        }

        [Test]
        public void ABoatStopsBesideTheJettyAndNotInIt()
        {
            var world = new WorldData(7);
            var brush = new Painting(world);
            foreach (float x in new[] { 45f, 90f, 135f })
            {
                brush.Begin(Tool.Sea, 30f, x, -90f);
                brush.Extend(x, 90f);
                brush.End();
            }
            // The door and the jetty face west, to the shore.
            var tower = new Thing { Kind = ThingKind.Lighthouse, X = 60f, Z = 0f, Yaw = 90f };
            world.Things.Add(tower);
            var beside = Plan.ToWorld(tower, 1.7f, -7f);
            var across = Plan.ToWorld(tower, 0f, -7f);
            Assert.That(Things.Floats(world, beside.x, beside.z, tower.Yaw), Is.True, "beside it");
            Assert.That(Things.Floats(world, across.x, across.z, tower.Yaw), Is.False, "in it");
        }
    }
}
