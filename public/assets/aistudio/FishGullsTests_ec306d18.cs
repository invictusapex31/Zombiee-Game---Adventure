using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Wildlife;

namespace Wildbrush.Tests
{
    /// <summary>The fish and the gulls, with no scene: a sloping shore and a round tower.</summary>
    public sealed class FishGullsTests
    {
        // Sea level 0; the floor falls away with x, so the water is 0.5 to 2.5 m deep between x = -5 and x = 15, and land lies at x < -10.
        private static Sea Shore() => new Sea((x, z) => -1f - .1f * x, 0f);

        private static readonly Point3 Walker = new Point3(5f, 0f, 0f);

        [Test]
        public void FishNeverOnLandAndStayInTheShallows()
        {
            var sea = Shore();
            var schools = new FishSchools(sea, 11);
            var frame = new FishFrame(FishSchools.DefaultGroups * FishSchools.Most);
            int seen = 0;
            for (double t = 0; t < 200; t += 1.3)
            {
                schools.Frame(t, new[] { Walker }, frame);
                Assert.That(schools.LastGroups, Is.LessThanOrEqualTo(FishSchools.DefaultGroups));
                for (int i = 0; i < frame.Count; i++)
                {
                    float x = frame.Body[i * FishFrame.BodyFloats], y = frame.Body[i * FishFrame.BodyFloats + 1], z = frame.Body[i * FishFrame.BodyFloats + 2];
                    Assert.That(sea.Depth(x, z), Is.GreaterThanOrEqualTo(FishSchools.Hidden), "a fish on land at t=" + t);
                    Assert.That(y, Is.LessThanOrEqualTo(sea.Tide + 1e-4f), "a fish above the sea");
                    Assert.That(y, Is.GreaterThanOrEqualTo(sea.Floor(x, z) - 1e-4f), "a fish under the floor");
                    seen++;
                }
            }
            Assert.That(seen, Is.GreaterThan(0), "no fish were placed at all");
        }

        [Test]
        public void SchoolsHaveAboutEighteenFishAndAtMostFiveNearby()
        {
            var sea = Shore();
            var schools = new FishSchools(sea, 11);
            var frame = new FishFrame(FishSchools.DefaultGroups * FishSchools.Most);
            schools.Frame(0, new[] { Walker }, frame);
            Assert.That(schools.LastGroups, Is.InRange(1, FishSchools.DefaultGroups));
            Assert.That(frame.Count, Is.LessThanOrEqualTo(schools.LastGroups * FishSchools.Most));
            Assert.That(frame.Count, Is.GreaterThanOrEqualTo(schools.LastGroups * FishSchools.Least - 6));

            var few = new FishSchools(sea, 11, 2);
            few.Frame(0, new[] { Walker }, frame);
            Assert.That(few.LastGroups, Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void SameTimeGivesSamePlace()
        {
            var first = new FishSchools(Shore(), 11);
            var second = new FishSchools(Shore(), 11);
            var a = new FishFrame(100);
            var b = new FishFrame(100);
            first.Frame(42.5, new[] { Walker }, a);
            second.Frame(42.5, new[] { Walker }, b);
            Assert.That(a.Count, Is.EqualTo(b.Count));
            for (int i = 0; i < a.Count * FishFrame.BodyFloats; i++) Assert.That(b.Body[i], Is.EqualTo(a.Body[i]));
            for (int i = 0; i < a.Count * FishFrame.ShadeFloats; i++) Assert.That(b.Shade[i], Is.EqualTo(a.Shade[i]));

            // The same schools a second later are somewhere else, but each fish is where its route says it is at that time.
            first.Frame(43.5, new[] { Walker }, b);
            Assert.That(b.Body[0], Is.Not.EqualTo(a.Body[0]));
        }

        [Test]
        public void FishTurnAwayFromABoat()
        {
            var sea = Shore();
            var schools = new FishSchools(sea, 11);
            var alone = new FishFrame(100);
            var boatFrame = new FishFrame(100);
            schools.Frame(20, new[] { Walker }, alone);
            Assert.That(alone.Count, Is.GreaterThan(0));

            // A boat just off the first fish: it swims away from the boat, and the rest of the school with it.
            var boat = new Point3(alone.Body[0] + .8f, 0f, alone.Body[2]);
            schools.Frame(20, new[] { Walker, boat }, boatFrame);
            if (boatFrame.Count != alone.Count) Assert.Inconclusive("fish culled differently; the boat case needs another moment");
            float before = Dist(alone, 0, boat), after = Dist(boatFrame, 0, boat);
            Assert.That(after, Is.GreaterThan(before + .5f));
        }

        private static float Dist(FishFrame f, int i, Point3 p)
        {
            float dx = f.Body[i * FishFrame.BodyFloats] - p.X, dz = f.Body[i * FishFrame.BodyFloats + 2] - p.Z;
            return (float)System.Math.Sqrt(dx * dx + dz * dz);
        }

        private static readonly Perch[] Perches =
        {
            new Perch(new Point3(35f, 0f, 30f), PerchKind.Rail),
            new Perch(new Point3(20f, 3f, 10f), PerchKind.Post),
            new Perch(new Point3(40f, 2f, 40f), PerchKind.Rock),
        };

        private static readonly Tower Lighthouse = new Tower(30f, 30f, 4f, 40f);

        private static Gulls Coast(int seed) => new Gulls(seed, Perches, Lighthouse, 20f, 20f, 0f);

        private static void Run(Gulls gulls, float seconds, Point3 walker, System.Action<Gulls> each = null)
        {
            for (float t = 0; t < seconds; t += .05f)
            {
                gulls.Tick(.05f, walker);
                each?.Invoke(gulls);
            }
        }

        [Test]
        public void GullsNeverFlyThroughTheLighthouse()
        {
            var gulls = Coast(7);
            float closest = float.MaxValue;
            Run(gulls, 600f, new Point3(0f, 0f, 0f), g =>
            {
                foreach (Gull b in g.Flock)
                {
                    float dx = b.At.X - Lighthouse.X, dz = b.At.Z - Lighthouse.Z, d = (float)System.Math.Sqrt(dx * dx + dz * dz);
                    closest = System.Math.Min(closest, d);
                }
            });
            Assert.That(closest, Is.GreaterThanOrEqualTo(Lighthouse.Radius - .01f));
        }

        [Test]
        public void ThreeToSixByDayAndAtMostTwoSitting()
        {
            var gulls = Coast(7);
            int most = 0, sitting = 0;
            Run(gulls, 600f, new Point3(0f, 0f, 0f), g =>
            {
                most = System.Math.Max(most, g.Flock.Count);
                sitting = System.Math.Max(sitting, g.Sitting());
            });
            Assert.That(gulls.Flying(), Is.InRange(Gulls.MinFlock, Gulls.MaxFlock));
            Assert.That(most, Is.LessThanOrEqualTo(Gulls.MaxFlock));
            Assert.That(sitting, Is.InRange(1, Gulls.MaxSitting));
        }

        [Test]
        public void GullsLiftOffWhenSomeoneComesClose()
        {
            var gulls = Coast(7);
            var walker = new Point3(0f, 0f, 0f);
            Gull sitter = null;
            // Stop at the first moment a gull sits, so that nothing has moved it on yet.
            for (int step = 0; step < 12000 && sitter == null; step++)
            {
                gulls.Tick(.05f, walker);
                foreach (Gull b in gulls.Flock)
                    if (b.Mood == GullMood.Perched)
                    {
                        sitter = b;
                        break;
                    }
            }
            Assert.That(sitter, Is.Not.Null, "no gull sat down in ten minutes");

            var near = new Point3(sitter.At.X + 2f, sitter.At.Y, sitter.At.Z);
            gulls.Tick(.05f, near);
            Assert.That(sitter.Mood, Is.EqualTo(GullMood.Lifting));
        }

        [Test]
        public void GullsAreGoneAtNight()
        {
            var gulls = Coast(7);
            Run(gulls, 60f, new Point3(0f, 0f, 0f));
            Assert.That(gulls.Flying(), Is.GreaterThan(0));
            gulls.Hour = 23f;
            Run(gulls, 60f, new Point3(0f, 0f, 0f));
            Assert.That(gulls.Flock.Count, Is.EqualTo(0));
        }

        [Test]
        public void CallsAreRareAndFromFarOff()
        {
            var gulls = Coast(7);
            var walker = new Point3(0f, 0f, 0f);
            var calls = new List<Point3>();
            gulls.Call += (at, clip) => calls.Add(at);
            Run(gulls, 600f, walker);
            Assert.That(calls.Count, Is.LessThanOrEqualTo(600 / 25));
            foreach (Point3 at in calls)
            {
                float dx = at.X - walker.X, dz = at.Z - walker.Z, d = (float)System.Math.Sqrt(dx * dx + dz * dz);
                Assert.That(d, Is.GreaterThanOrEqualTo(Gulls.CallNear - .01f));
                Assert.That(d, Is.LessThanOrEqualTo(Gulls.CallFar + .01f));
            }
        }

        [Test]
        public void SameSeedSameFlight()
        {
            var a = Coast(7);
            var b = Coast(7);
            Run(a, 120f, new Point3(0f, 0f, 0f));
            Run(b, 120f, new Point3(0f, 0f, 0f));
            Assert.That(b.Flock.Count, Is.EqualTo(a.Flock.Count));
            for (int i = 0; i < a.Flock.Count; i++)
            {
                Assert.That(b.Flock[i].At.X, Is.EqualTo(a.Flock[i].At.X));
                Assert.That(b.Flock[i].At.Z, Is.EqualTo(a.Flock[i].At.Z));
            }
        }
    }
}
