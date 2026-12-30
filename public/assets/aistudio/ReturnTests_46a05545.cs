using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class ReturnTests
    {
        private static Departure At(WorldData world, float x, float z) =>
            new Departure { X = x, Y = world.Height(x, z), Z = z, Yaw = 123f, Pitch = -17f };

        [Test]
        public void ComesBackToTheSameSpotAndView()
        {
            var world = new WorldData(5);
            Departure left = At(world, 12.3f, -7.7f);
            var walker = new Explorer(world, left);
            Assert.That(walker.Position, Is.EqualTo(new Vector3(left.X, left.Y, left.Z)));
            Assert.That(walker.Yaw, Is.EqualTo(123f));
            Assert.That(walker.Pitch, Is.EqualTo(-17f));
            Assert.That(walker.Flying, Is.False);
        }

        [Test]
        public void ComesBackInFlight()
        {
            var world = new WorldData(5);
            var left = new Departure { X = 3, Y = 24, Z = 4, Yaw = 10, Pitch = 30, Flying = true };
            var walker = new Explorer(world, left);
            walker.Step(default, .02f);
            Assert.That(walker.Flying, Is.True);
            Assert.That(Vector3.Distance(walker.Position, new Vector3(3, 24, 4)), Is.LessThan(.05f));
        }

        [Test]
        public void PaintedOverGivesTheNearestFreePlaceOnTheNewGround()
        {
            var world = new WorldData(5);
            Departure left = At(world, 0, 0);
            var brush = new Painting(world);
            brush.Begin(Tool.Cabin, 8, 0, 0);
            brush.End();
            var walker = new Explorer(world, left);
            var moved = new Vector2(walker.Position.x, walker.Position.z);
            Assert.That(moved.magnitude, Is.LessThan(8f));
            Assert.That(walker.Yaw, Is.EqualTo(123f));
        }

        [Test]
        public void RaisedGroundLiftsTheWalker()
        {
            var world = new WorldData(5);
            Departure left = At(world, 0, 0);
            var brush = new Painting(world);
            brush.Begin(Tool.Hills, 12, 0, 0);
            for (int i = 0; i < 20; i++) brush.Extend(i % 2, 0);
            brush.End();
            var walker = new Explorer(world, left);
            Assert.That(walker.Position.x, Is.EqualTo(0f));
            Assert.That(walker.Position.y, Is.EqualTo(world.Height(0, 0)).Within(1e-4f));
            Assert.That(walker.Position.y, Is.GreaterThan(left.Y + .5f));
        }

        [Test]
        public void TheSpotIsSavedWithTheWorld()
        {
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-return.world");
            var world = new WorldData(9) { Left = new Departure { X = 1, Y = 2, Z = 3, Yaw = 4, Pitch = 5, Flying = true } };
            WorldStore.Save(world, path);
            Departure back = WorldStore.Load(path).Left.Value;
            Assert.That(back, Is.EqualTo(world.Left.Value));
            File.Delete(path);
        }

        [Test]
        public void AnOldWorldFileStillLoads()
        {
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-old.world");
            using (var file = File.Create(path))
            using (var zip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(0x57494c44);
                to.Write(1);
                to.Write(WorldData.Size);
                to.Write(42);
                var map = new byte[WorldData.Size * WorldData.Size];
                for (int i = 0; i < 5; i++) to.Write(map); // before recipes: raise, water and three brushes
                to.Write(1);
                to.Write(1f);
                to.Write(2f);
                to.Write(3f);
            }
            WorldData old = WorldStore.Load(path);
            Assert.That(old.Seed, Is.EqualTo(42));
            Assert.That(old.Cabins.Count, Is.EqualTo(1));
            Assert.That(old.Left, Is.Null);
            File.Delete(path);
        }
    }
}
