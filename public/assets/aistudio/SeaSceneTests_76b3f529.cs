using System;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The gulls and fish where the player is: Lighthouse Bay, from the pier and from the picture's camera.</summary>
    public sealed class SeaSceneTests
    {
        private const float Step = 1f / 30f;

        private static void Run(SeaScene scene, Point3 walker, float seconds, bool walking = true)
        {
            for (float t = 0f; t < seconds; t += Step) scene.Tick(walker, walking, Bay.Hour, Step, 2);
        }

        /// <summary>Within a level view of this yaw and pitch, 60 degrees tall and 16 to 9.</summary>
        private static bool Seen(Point3 eye, float yaw, float pitch, Point3 at)
        {
            double turn = yaw * Math.PI / 180, dx = at.X - eye.X, dz = at.Z - eye.Z;
            double ahead = dx * Math.Sin(turn) + dz * Math.Cos(turn), aside = dx * Math.Cos(turn) - dz * Math.Sin(turn);
            if (ahead <= 1) return false;
            double up = Math.Atan2(at.Y - eye.Y, ahead) * 180 / Math.PI + pitch;
            double wide = Math.Tan(30 * Math.PI / 180) * 16 / 9;
            return Math.Abs(aside / ahead) < wide && Math.Abs(up) < 30;
        }

        private static float Far(Point3 a, Point3 b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        [Test]
        public void TheBayHasGullsInViewAndASchoolByThePier()
        {
            WorldData world = Bay.Make();
            Point3 end = SeaScene.PierEnds(world).Single();
            var camera = new Point3(Bay.StandX, world.Height(Bay.StandX, Bay.StandZ) + 1.65f, Bay.StandZ);
            var onPier = new Point3(end.X - 2f * (float)Math.Sin(64 * Math.PI / 180), Things.DeckHeight + 1.65f, end.Z - 2f * (float)Math.Cos(64 * Math.PI / 180));
            foreach (Point3 eye in new[] { camera, onPier })
            {
                var scene = new SeaScene(world);
                var frame = new FishFrame(200);
                // At once, after half a minute, and after three minutes.
                foreach (float more in new[] { Step, 30f, 150f })
                {
                    Run(scene, eye, more);
                    Gulls gulls = scene.Gulls;
                    Assert.That(gulls.Flying(), Is.InRange(Gulls.MinFlock, Gulls.MaxFlock));
                    Assert.That(gulls.Flock.Count(g => Far(g.At, eye) <= 80f), Is.GreaterThanOrEqualTo(5), "gulls within 80 m after " + more);
                    // The picture looks up the coast; from the pier one looks back out past the lighthouse.
                    float yaw = eye.Y == camera.Y ? Bay.StandYaw : (float)(Math.Atan2(12 - eye.X, 56 - eye.Z) * 180 / Math.PI);
                    Assert.That(gulls.Flock.Count(g => Seen(eye, yaw, Bay.StandPitch, g.At)), Is.GreaterThanOrEqualTo(2), "gulls in view after " + more);
                }
                scene.Schools.Frame(1, new[] { eye }, frame);
                int close = 0;
                for (int i = 0; i < frame.Count; i++)
                    if (Far(new Point3(frame.Body[i * FishFrame.BodyFloats], 0, frame.Body[i * FishFrame.BodyFloats + 2]), end) <= 15f)
                        close++;
                Assert.That(close, Is.GreaterThanOrEqualTo(FishSchools.Least - 4), "fish by the pier end");
            }
        }

        [Test]
        public void FromThePierEndTheFishAreInThePicture()
        {
            // The camera of the game's picture: at the end of the pier, along it, looking 32 degrees down.
            WorldData world = Bay.Make();
            Thing pier = world.Things.Single(t => t.Kind == ThingKind.Pier);
            Things.Way(pier.Yaw, out float wx, out float wz);
            var feet = new Point3(pier.X + wx * (pier.Length - .6f), Things.DeckHeight, pier.Z + wz * (pier.Length - .6f));
            var scene = new SeaScene(world);
            var frame = new FishFrame(200);
            double down = 32 * Math.PI / 180, tall = Math.Tan(30 * Math.PI / 180);
            for (int second = 0; second < 40; second++)
            {
                Run(scene, feet, 1f);
                scene.Schools.Frame(second, new[] { feet }, frame);
                int seen = 0;
                for (int i = 0; i < frame.Count; i++)
                {
                    int o = i * FishFrame.BodyFloats;
                    double dx = frame.Body[o] - feet.X, dy = frame.Body[o + 1] - (feet.Y + 1.65f), dz = frame.Body[o + 2] - feet.Z;
                    double ahead = dx * wx + dz * wz, aside = dx * wz - dz * wx;
                    double depth = ahead * Math.Cos(down) - dy * Math.Sin(down), up = ahead * Math.Sin(down) + dy * Math.Cos(down);
                    if (depth <= 0 || Math.Abs(up / depth) > tall || Math.Abs(aside / depth) > tall * 16 / 9) continue;
                    Assert.That(WorldData.WaterLevel - frame.Body[o + 1], Is.InRange(0f, .6f), "depth under the surface");
                    Assert.That(frame.Body[o + 4], Is.InRange(.25f, .4f), "length");
                    // In a picture 900 pixels high.
                    Assert.Greater(frame.Body[o + 4] * 450 / tall / depth, 20.0, "pixels long");
                    seen++;
                }
                Assert.GreaterOrEqual(seen, 12, "fish in view at " + second);
            }
        }

        [Test]
        public void GullsSitOnThePierAndGetUpWhenOneComesNear()
        {
            WorldData world = Bay.Make();
            var scene = new SeaScene(world);
            var walker = new Point3(Bay.StandX, 0f, Bay.StandZ);
            Run(scene, walker, 1f);
            Gull sitter = scene.Gulls.Flock.First(g => g.Mood == GullMood.Perched);
            Assert.That(sitter.At.Y, Is.InRange(Things.DeckHeight + .6f, Things.DeckHeight + 1.2f), "on a pier post");
            Run(scene, new Point3(sitter.At.X + 1f, 0f, sitter.At.Z), 1f);
            Assert.AreNotEqual(GullMood.Perched, sitter.Mood);
        }

        [Test]
        public void NoSeaNoGullsAndAPaintedSeaBringsThem()
        {
            var world = new WorldData(3);
            var scene = new SeaScene(world);
            var walker = new Point3(0f, 0f, 0f);
            Run(scene, walker, 5f, false);
            Assert.IsNull(scene.Gulls);
            var brush = new Painting(world);
            brush.Begin(Tool.Sea, 30f, 90f, 0f);
            brush.End();
            Run(scene, walker, 5f, false);
            Assert.GreaterOrEqual(scene.Gulls.Flying(), Gulls.MinFlock);
        }
    }
}
