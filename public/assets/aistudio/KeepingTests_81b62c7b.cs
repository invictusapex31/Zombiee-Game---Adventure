using System;
using System.IO;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class KeepingTests
    {
        private string folder, own;

        [SetUp]
        public void Fresh()
        {
            folder = Path.Combine(Path.GetTempPath(), "wildbrush-keeping-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            own = Path.Combine(folder, "world.wild");
        }

        [TearDown]
        public void Gone() => Directory.Delete(folder, true);

        private static WorldData Painted(int seed, float x)
        {
            var world = new WorldData(seed);
            var brush = new Painting(world);
            brush.Begin(Tool.Forest, 12f, x, 20f);
            brush.End();
            return world;
        }

        [Test]
        public void AnEmptyWorldHasNothingToLose()
        {
            Assert.IsFalse(Keeping.HasOwn(own), "no file");
            WorldStore.Save(new WorldData(5), own);
            Assert.IsFalse(Keeping.HasOwn(own), "untouched");
            var cabin = new WorldData(5);
            cabin.Cabins.Add(new Cabin { X = 3f, Z = 4f });
            Assert.IsTrue(Keeping.HasPainting(cabin));
            Assert.IsTrue(Keeping.HasPainting(Painted(5, 0f)));
            File.WriteAllText(own, "not a world");
            Assert.IsTrue(Keeping.HasOwn(own), "what cannot be read is not thrown away");
        }

        [Test]
        public void AWorldWithOnlyAPlacedThingIsKeptAside()
        {
            var mine = new WorldData(5);
            mine.Things.Add(new Thing { Kind = ThingKind.Lighthouse, X = 3f, Z = 4f });
            Assert.IsTrue(Keeping.HasPainting(mine));
            WorldStore.Save(mine, own);
            Keeping.Adopt(Painted(22, 40f), own);
            Assert.IsTrue(WorldStore.Load(Keeping.Aside(own)).SameAs(mine));
        }

        [Test]
        public void TakingAWorldKeepsTheOwnOneAndBringsItBack()
        {
            WorldData mine = Painted(11, -30f), theirs = Painted(22, 40f);
            WorldStore.Save(mine, own);
            Keeping.Adopt(theirs, own);
            Assert.IsTrue(WorldStore.Load(own).SameAs(theirs));
            Assert.IsTrue(WorldStore.Load(Keeping.Aside(own)).SameAs(mine));

            Assert.IsTrue(Keeping.BringBack(own));
            Assert.IsTrue(WorldStore.Load(own).SameAs(mine));
            Assert.IsTrue(WorldStore.Load(Keeping.Aside(own)).SameAs(theirs));
        }

        [Test]
        public void AnEmptyWorldDoesNotPushOutTheKeptOne()
        {
            WorldData mine = Painted(11, -30f);
            WorldStore.Save(mine, Keeping.Aside(own));
            WorldStore.Save(new WorldData(3), own);
            Keeping.Adopt(Painted(22, 40f), own);
            Assert.IsTrue(WorldStore.Load(Keeping.Aside(own)).SameAs(mine));
        }

        [Test]
        public void NothingKeptNothingBroughtBack()
        {
            WorldStore.Save(Painted(1, 0f), own);
            Assert.IsFalse(Keeping.BringBack(own));
            Assert.IsTrue(File.Exists(own));
        }

        [Test]
        public void ANewerWorldIsKnownForWhatItIs()
        {
            WorldStore.Save(new WorldData(1), own);
            Assert.IsFalse(WorldStore.IsNewer(own));
            using (var file = File.Create(own))
            using (var zip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Compress))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(0x57494c44);
                to.Write(99);
            }
            Assert.IsTrue(WorldStore.IsNewer(own));
        }

        [Test]
        public void AViewFromNearbyIsWhereTheVisitorFlies()
        {
            Departure at = Keeping.FromAbove(10f, 30f, -20f, 15f, 35f, 0f, 0f, 0f, 1.65f, 65f);
            Assert.IsTrue(at.Flying);
            Assert.AreEqual(10f, at.X);
            Assert.AreEqual(30f - 1.65f, at.Y, 1e-4f);
            Assert.AreEqual(15f, at.Yaw);
            Assert.AreEqual(35f, at.Pitch);
        }

        [Test]
        public void AViewFromTooFarIsBroughtInAndStillLooksAtTheSameThing()
        {
            Departure at = Keeping.FromAbove(0f, 200f, -300f, 0f, 35f, 0f, 0f, 0f, 1.65f, 65f);
            Assert.LessOrEqual(Math.Abs(at.Z), WorldData.WalkRadius);
            Assert.LessOrEqual(at.Y, 65f);
            Assert.AreEqual(0f, at.Yaw, 1e-3f);
            Assert.That(at.Pitch, Is.InRange(1f, 80f), "looking down at it");
        }

        /// <summary>
        /// Writes the server tests' world in the game's present format. Run by name after a format change:
        /// server/src/world.ts must then learn it too.
        /// </summary>
        [Test, Explicit]
        public void WriteTheServersSample()
        {
            var world = new WorldData(4242);
            var brush = new Painting(world);
            foreach (Tool tool in new[] { Tool.Hills, Tool.Water, Tool.Forest, Tool.Meadow, Tool.Rocks })
            {
                brush.Begin(tool, 14f, (int)tool.Kind * 20f - 40f, tool == Tool.Water ? 50f : -30f);
                brush.End();
            }
            brush.Begin(Tool.Cabin, 10f, 0f, 0f);
            brush.End();
            world.Left = new Departure { X = 1f, Y = 2f, Z = 3f, Yaw = 90f, Pitch = -2f };
            world.Hour = 19.5f;
            Directory.CreateDirectory("server/test/worlds");
            WorldStore.Save(world, "server/test/worlds/painted.wild");
        }
    }
}
