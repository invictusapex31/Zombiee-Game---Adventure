using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>
    /// Sample worlds as they were before the brushes became recipes: their save files and a
    /// fingerprint of every height, plant and rock. Both loading those files and making the same
    /// strokes again must give exactly that.
    /// </summary>
    public sealed class FrozenWorldTests
    {
        private const string Folder = "Assets/Wildbrush/Tests/EditMode/Frozen";

        private static readonly (string name, int seed, int version, Action<Painting> paint)[] Worlds =
        {
            ("every-brush", 5, 3, EveryBrush),
            ("overlapping", 4242, 2, Overlapping),
            ("wide", 90001, 1, Wide)
        };

        private static void Stroke(Painting brush, Tool tool, float radius, float x0, float z0, float x1, float z1)
        {
            brush.Begin(tool, radius, x0, z0);
            for (int i = 1; i <= 10; i++) brush.Extend(x0 + (x1 - x0) * i / 10f, z0 + (z1 - z0) * i / 10f);
            brush.End();
        }

        private static void Cabin(Painting brush, float x, float z)
        {
            brush.Begin(Tool.Cabin, 8, x, z);
            brush.End();
        }

        private static void EveryBrush(Painting brush)
        {
            Stroke(brush, Tool.Hills, 14, -40, 30, 10, 40);
            Stroke(brush, Tool.Forest, 16, -50, 0, -10, 45);
            Stroke(brush, Tool.Meadow, 12, -30, -10, 30, 20);
            Stroke(brush, Tool.Rocks, 6, -20, 15, 25, 20);
            Stroke(brush, Tool.Water, 7, 20, -40, 25, 40);
            Cabin(brush, -5, -25);
            Cabin(brush, -32, 14);
            Stroke(brush, Tool.Erase, 8, -30, 25, -15, 30);
        }

        private static void Overlapping(Painting brush)
        {
            Stroke(brush, Tool.Forest, 30, -60, -20, 60, 20);
            Stroke(brush, Tool.Meadow, 28, -60, 20, 60, -20);
            Stroke(brush, Tool.Rocks, 20, -10, -50, 10, 50);
            Stroke(brush, Tool.Water, 10, -70, 40, 70, -40);
            Stroke(brush, Tool.Hills, 24, -20, -60, 40, -40);
            Stroke(brush, Tool.Forest, 12, -20, -60, 40, -40);
            Cabin(brush, 45, 45);
            Cabin(brush, -45, -45);
            Cabin(brush, 0, 70);
            Stroke(brush, Tool.Erase, 14, 0, 0, 20, 10);
            Stroke(brush, Tool.Meadow, 9, 5, 0, 15, 10);
        }

        private static void Wide(Painting brush)
        {
            Stroke(brush, Tool.Hills, 30, -150, 0, -90, 90);
            Stroke(brush, Tool.Forest, 30, -140, -40, 140, 60);
            Stroke(brush, Tool.Forest, 30, 0, -150, 10, 150);
            Stroke(brush, Tool.Meadow, 30, -100, 100, 100, -100);
            Stroke(brush, Tool.Rocks, 30, -120, -100, 120, -90);
            Stroke(brush, Tool.Water, 24, -130, 60, 130, 110);
            Cabin(brush, 90, 30);
            Cabin(brush, -96, -20);
            Stroke(brush, Tool.Rocks, 3, 90, 40, 92, 42);
        }

        private static WorldData Painted(int seed, Action<Painting> paint)
        {
            var world = new WorldData(seed);
            paint(new Painting(world));
            return world;
        }

        private sealed class Print
        {
            private readonly MemoryStream bytes = new MemoryStream();
            private readonly BinaryWriter to;
            public int Count;

            public Print() => to = new BinaryWriter(bytes);

            public void Add(float v) => to.Write(v);
            public void Add(long v) => to.Write(v);

            public string Line(string name)
            {
                using (var sha = SHA256.Create())
                    return $"{name} {Count} {BitConverter.ToString(sha.ComputeHash(bytes.ToArray())).Replace("-", "")}\n";
            }
        }

        private static string Plants(string name, List<Plant> plants)
        {
            var print = new Print { Count = plants.Count };
            foreach (Plant p in plants)
            {
                print.Add(p.Id);
                print.Add((long)p.Kind);
                print.Add((long)p.Look);
                foreach (float v in new[] { p.X, p.Y, p.Z, p.Width, p.Height, p.Yaw, p.R, p.G, p.B }) print.Add(v);
            }
            return print.Line(name);
        }

        private static string Fingerprint(WorldData world)
        {
            var text = new StringBuilder();
            var height = new Print();
            for (float x = -192f; x < 192f; x += 1.5f)
            for (float z = -192f; z < 192f; z += 1.5f, height.Count++)
                height.Add(world.Height(x, z));
            text.Append(height.Line("heights"));

            var plants = new List<Plant>();
            Scatter.Trees(world, -192, -192, 384, plants);
            text.Append(Plants("trees", plants));
            plants.Clear();
            Scatter.FarTrees(world, -288, -288, 576, plants);
            text.Append(Plants("far-trees", plants));
            plants.Clear();
            Scatter.Plants(world, -192, -192, 384, plants);
            text.Append(Plants("plants", plants));
            plants.Clear();
            Scatter.Grass(world, -192, -192, 384, plants);
            text.Append(Plants("grass", plants));

            var rocks = new List<Rock>();
            Scatter.Rocks(world, -192, -192, 384, rocks);
            var stones = new Print { Count = rocks.Count };
            foreach (Rock r in rocks)
                foreach (float v in new[] { r.X, r.Y, r.Z, r.Sx, r.Sy, r.Sz, r.R, r.G, r.B, r.Turn })
                    stones.Add(v);
            text.Append(stones.Line("rocks"));

            var cabins = new Print { Count = world.Cabins.Count };
            foreach (Cabin c in world.Cabins)
            {
                cabins.Add(c.X);
                cabins.Add(c.Z);
                cabins.Add(c.Yaw);
            }
            text.Append(cabins.Line("cabins"));
            return text.ToString();
        }

        private static string File_(string name, string ending) => Path.Combine(Folder, name + ending);

        /// <summary>
        /// Writes the test data. Run by name, and only on the code from before the change: versions 1
        /// and 2 are version 3 without its last parts.
        /// </summary>
        [Test, Explicit]
        public void Record()
        {
            // A run filtered by this class would start an explicit test too, and record the new code.
            if (File.Exists(File_(Worlds[0].name, ".txt"))) Assert.Ignore("Already recorded; delete the Frozen folder first.");
            Directory.CreateDirectory(Folder);
            foreach (var w in Worlds)
            {
                WorldData world = Painted(w.seed, w.paint);
                string path = File_(w.name, ".wild");
                WorldStore.Save(world, path);
                if (w.version < 3) Older(path, w.version);
                File.WriteAllText(File_(w.name, ".txt"), Fingerprint(world));
            }
        }

        private static void Older(string path, int version)
        {
            var whole = new MemoryStream();
            using (var zip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) zip.CopyTo(whole);
            byte[] bytes = whole.ToArray();
            bytes[4] = (byte)version;
            // Version 3 added the hour and the stopped clock, version 2 the "left" flag (false here).
            int length = bytes.Length - 5 - (version < 2 ? 1 : 0);
            using (var zip = new GZipStream(File.Create(path), System.IO.Compression.CompressionLevel.Optimal))
                zip.Write(bytes, 0, length);
        }

        [Test]
        public void SavedWorldsOfEarlierVersionsAreUnchanged()
        {
            foreach (var w in Worlds)
                Assert.That(Fingerprint(WorldStore.Load(File_(w.name, ".wild"))), Is.EqualTo(File.ReadAllText(File_(w.name, ".txt"))), w.name);
        }

        [Test]
        public void TheSameStrokesStillGiveTheSameWorlds()
        {
            foreach (var w in Worlds)
                Assert.That(Fingerprint(Painted(w.seed, w.paint)), Is.EqualTo(File.ReadAllText(File_(w.name, ".txt"))), w.name);
        }

        [Test]
        public void TheSampleWorldsGrowSomethingOfEveryKind()
        {
            foreach (var w in Worlds)
            foreach (string line in File.ReadAllLines(File_(w.name, ".txt")))
                Assert.That(int.Parse(line.Split(' ')[1]), Is.GreaterThan(0), w.name + ": " + line);
        }
    }
}
