using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>Land up and down, painted ground, and things with a size and a seed.</summary>
    public sealed class VersionSixTests
    {
        private static WorldData Sample()
        {
            var world = new WorldData(606);
            var brush = new Painting(world);
            brush.Begin(Tool.Hills, 14f, -40f, -30f);
            brush.End();
            for (int i = 0; i < 40; i++)
            {
                world.Land[WorldData.Cell(200 + i, 190)] = (short)(-50 - i);
                world.Maps[(int)Layer.Ground][WorldData.Cell(200 + i, 200)] = GroundPaint.Pack((GroundKind)(1 + i % 3), 1 + i);
            }
            for (int kind = (int)ThingKind.Rock; kind < Things.Kinds; kind++)
                world.Things.Add(new Thing { Kind = (ThingKind)kind, X = kind * 3f, Z = -8f, Yaw = kind * 20f, Size = .5f + kind * .25f, Seed = kind * 7919 });
            return world;
        }

        private static WorldData ThereAndBack(WorldData world)
        {
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-six-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                WorldStore.Save(world, path);
                return WorldStore.Load(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void LandGoesDownAndGroundAndThingsComeBack()
        {
            WorldData world = Sample(), read = ThereAndBack(world);
            Assert.IsTrue(world.SameAs(read));
            Assert.AreEqual(-3.125f, read.LandAt(200.5f - WorldData.Half, 190.5f - WorldData.Half), 1e-5f);
            Assert.Less(read.Height(8.5f, -1.5f), read.Base(8.5f, -1.5f));
            Assert.AreEqual(GroundKind.Grass, GroundPaint.Kind(read.GroundCell(201f - WorldData.Half, 200f - WorldData.Half)));
            Assert.AreEqual(2f, read.Things[read.Things.Count - 1].Size - read.Things[0].Size + .25f, .3f);
        }

        /// <summary>The raise map of an older file becomes the same land, quarter metre for quarter metre.</summary>
        [Test]
        public void AnOlderRaiseMapLoadsAsTheSameHeights()
        {
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-five-" + System.Guid.NewGuid().ToString("N"));
            const int cells = WorldData.Size * WorldData.Size;
            var raise = new byte[cells];
            for (int i = 0; i < cells; i++) raise[i] = (byte)(i % 251);
            try
            {
                using (var zip = new GZipStream(File.Create(path), CompressionLevel.Fastest))
                using (var to = new BinaryWriter(zip))
                {
                    to.Write(0x57494c44);
                    to.Write(3); // height and rivers, three brush maps, cabins, standing place, hour
                    to.Write(WorldData.Size);
                    to.Write(11);
                    to.Write(raise);
                    to.Write(new byte[cells * 4]);
                    to.Write(0);
                    to.Write(false);
                    to.Write(17f);
                    to.Write(false);
                }
                WorldData world = WorldStore.Load(path);
                for (int i = 0; i < cells; i += 97) Assert.AreEqual(raise[i] * 4, world.Land[i]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void EraseAndUndoWorkOnLoweredLand()
        {
            var world = new WorldData(3);
            int cell = WorldData.Cell(192, 192);
            world.Land[cell] = -160;
            world.Maps[(int)Layer.Ground][cell] = GroundPaint.Pack(GroundKind.Rock, 20);
            var brush = new Painting(world);
            brush.Begin(Tool.Erase, 8f, .5f, .5f);
            brush.End();
            Assert.That(world.Land[cell], Is.InRange(-159, 0));
            Assert.AreEqual(0, world.Maps[(int)Layer.Ground][cell]);
            brush.Undo();
            Assert.AreEqual(-160, world.Land[cell]);
            Assert.AreEqual(GroundKind.Rock, GroundPaint.Kind(world.Maps[(int)Layer.Ground][cell]));
        }

        /// <summary>Run by name after a format change: tools/check.sh --only WriteTheServersSixSample</summary>
        [Test, Explicit]
        public void WriteTheServersSixSample()
        {
            Directory.CreateDirectory("server/test/worlds");
            WorldStore.Save(Sample(), "server/test/worlds/six.wild");
        }
    }
}
