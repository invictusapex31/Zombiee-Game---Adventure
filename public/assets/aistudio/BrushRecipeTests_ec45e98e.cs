using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.Wildlife;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class BrushRecipeTests
    {
        /// <summary>Only for tests: slim pines standing wider than the forest's, with no new pictures.</summary>
        private const string Birches = @"{
  ""version"": 1,
  ""id"": ""test-birches"",
  ""name"": ""Test birches"",
  ""icon"": ""tree"",
  ""ground"": { ""look"": ""meadow"", ""cover"": 0.5 },
  ""note"": { ""voice"": ""bell"", ""step"": 9, ""volume"": 0.1 },
  ""woods"": true,
  ""attracts"": [""squirrel""],
  ""grows"": [
    { ""kind"": ""pine"", ""density"": 0.8, ""spacing"": 4.4, ""looks"": [1, 2], ""size"": [7, 11] },
    { ""kind"": ""fern"", ""density"": 0.2, ""water"": [3, null], ""slope"": [0, 0.6] }
  ]
}";

        private const string Noise = "{}[]\",:0-9ex\\ ";

        private static BrushRecipe Read(string text)
        {
            var mistakes = new List<string>();
            BrushRecipe recipe = BrushFile.Read(text, mistakes);
            Assert.That(mistakes, Is.Empty);
            return recipe;
        }

        private static void Stroke(Painting brush, Tool tool, float radius, float x0, float z0, float x1, float z1)
        {
            brush.Begin(tool, radius, x0, z0);
            for (int i = 1; i <= 10; i++) brush.Extend(x0 + (x1 - x0) * i / 10f, z0 + (z1 - z0) * i / 10f);
            brush.End();
        }

        private static List<Plant> Trees(WorldData world)
        {
            var trees = new List<Plant>();
            Scatter.Trees(world, -192, -192, 384, trees);
            return trees;
        }

        private static string Temp() => Path.Combine(Path.GetTempPath(), "wildbrush-test-" + Guid.NewGuid() + ".world");

        private static WorldData ThroughAFile(WorldData world, out long bytes)
        {
            string path = Temp();
            try
            {
                WorldStore.Save(world, path);
                bytes = new FileInfo(path).Length;
                return WorldStore.Load(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ANewBrushPaintsSavesLoadsAndUndoes()
        {
            BrushRecipe birches = Read(Birches);
            var world = new WorldData(12);
            var brush = new Painting(world);
            Stroke(brush, Tool.Forest, 16, -60, 0, -20, 0);
            WorldData before = world.Clone();
            List<Plant> forest = Trees(world);

            Stroke(brush, Tool.Grow(birches), 16, 20, 0, 60, 0);
            List<Plant> both = Trees(world);
            List<Plant> added = both.FindAll(t => t.X > 0);
            Assert.That(added.Count, Is.GreaterThan(20));
            Assert.That(both.FindAll(t => t.X < 0), Is.EqualTo(forest), "painting elsewhere changes nothing there");
            foreach (Plant tree in added)
            {
                Assert.That(tree.Look, Is.InRange(1, 2));
                Assert.That(tree.Height, Is.InRange(7f * .55f, 11f));
            }
            var grid = new HashSet<long>();
            foreach (Plant tree in both) Assert.That(grid.Add(tree.Id), Is.True, "no two plants share a name");

            WorldData back = ThroughAFile(world, out _);
            Assert.That(back.SameAs(world), Is.True);
            Assert.That(back.Find("test-birches").Recipe, Is.Not.Null, "the world carries its recipe");
            Assert.That(Trees(back), Is.EquivalentTo(both));

            WorldData after = world.Clone();
            brush.Undo();
            Assert.That(world.SameAs(before), Is.True);
            Assert.That(Trees(world), Is.EqualTo(forest));
            brush.Redo();
            Assert.That(world.SameAs(after), Is.True);
            Assert.That(Trees(world), Is.EqualTo(both));
        }

        [Test]
        public void OverlappingBrushesAreAllKeptAndErasedTogether()
        {
            var world = new WorldData(3);
            var brush = new Painting(world);
            foreach (Tool tool in new[] { Tool.Forest, Tool.Meadow, Tool.Grow(Read(Birches)) })
                Stroke(brush, tool, 12, 0, 0, 10, 0);
            Assert.That(world.Painted.Count, Is.EqualTo(3));
            foreach (PaintLayer layer in world.Painted) Assert.That(layer.Sample(5, 0), Is.EqualTo(255f), layer.Id);
            for (int i = 0; i < 12; i++) Stroke(brush, Tool.Erase, 30, -5, 0, 15, 0);
            foreach (PaintLayer layer in world.Painted) Assert.That(layer.Empty, Is.True, layer.Id);
            Assert.That(world.SameAs(new WorldData(3)), Is.True);
        }

        [Test]
        public void AWorldHoldsSixteenBrushesAndNoMore()
        {
            var world = new WorldData(3);
            var brush = new Painting(world);
            for (int i = 0; i < WorldData.MostPainted + 1; i++)
                Stroke(brush, Tool.Grow(Read(Birches.Replace("test-birches", "brush-" + i))), 6, i * 10 - 80, 0, i * 10 - 79, 0);
            Assert.That(world.Painted.Count, Is.EqualTo(WorldData.MostPainted));
            Assert.That(ThroughAFile(world, out _).SameAs(world), Is.True);
        }

        [TestCase("\"version\": 1", "\"version\": 7", "version: 7 is too large")]
        [TestCase("\"version\": 1,", "\"version\": 1 ", "line 3: expected , or }")]
        [TestCase("test-birches", "Test Birches", "id: \"Test Birches\" may only have")]
        [TestCase("\"icon\": \"tree\"", "\"icon\": \"star\"", "icon: must be one of tree, flower, stones")]
        [TestCase("\"cover\": 0.5", "\"cover\": 2", "ground.cover: 2 is too large, the most is 1")]
        [TestCase("\"bell\"", "\"drum\"", "note.voice: must be one of piano, chime, plop, bell")]
        [TestCase("\"squirrel\"", "\"dragon\"", "attracts: \"dragon\" is not an animal")]
        [TestCase("\"kind\": \"pine\"", "\"kind\": \"palm\"", "grows[0].kind: must be one of")]
        [TestCase("\"spacing\": 4.4", "\"spacing\": 0.01", "grows[0].spacing: 0.01 is too small, the least is 2")]
        [TestCase("\"spacing\": 4.4", "\"spacnig\": 4.4", "grows[0].spacnig: is not a field")]
        [TestCase("\"looks\": [1, 2]", "\"looks\": [1, 99]", "grows[0].looks: 99 is not one of 0 to 9")]
        [TestCase("[7, 11]", "[11, 7]", "grows[0].size: the least, 11, is above the most, 7")]
        [TestCase("\"density\": 0.2", "\"density\": 1e999", "expected a value")]
        [TestCase("\"name\": \"Test birches\",", "", "name: is missing")]
        public void EveryMistakeIsNamed(string from, string to, string said)
        {
            var mistakes = new List<string>();
            Assert.That(BrushFile.Read(Birches.Replace(from, to), mistakes), Is.Null);
            Assert.That(string.Join("\n", mistakes), Does.Contain(said));
        }

        [Test]
        public void NonsenseNeverThrows()
        {
            var random = new Random(1);
            foreach (string text in new[] { null, "", "[", "{\"a\":", "nul", "\"", new string('[', 5000), new string('x', 100000) })
                Assert.That(BrushFile.Read(text, new List<string>()), Is.Null);
            for (int i = 0; i < 3000; i++)
            {
                var text = Birches.ToCharArray();
                for (int k = 0; k <= random.Next(4); k++) text[random.Next(text.Length)] = Noise[random.Next(Noise.Length)];
                var mistakes = new List<string>();
                BrushRecipe read = BrushFile.Read(new string(text), mistakes);
                Assert.That(read == null, Is.EqualTo(mistakes.Count > 0));
            }
        }

        [Test]
        public void TheBuiltInRecipesSurviveTheirTextUnchanged()
        {
            foreach (BrushRecipe recipe in BrushRecipe.Shelf)
                Assert.That(BrushFile.Write(Read(BrushFile.Write(recipe))), Is.EqualTo(BrushFile.Write(recipe)));
            BrushRecipe birches = Read(Birches);
            Assert.That(BrushFile.Write(Read(BrushFile.Write(birches))), Is.EqualTo(BrushFile.Write(birches)));
        }

        /// <summary>What a newer or a damaged file would hold: kept, not drawn, never a crash.</summary>
        [TestCase("{\"version\":2,\"id\":\"sea\"}")]
        [TestCase("not a recipe at all")]
        public void AnUnknownRecipeIsKeptButNotDrawn(string text)
        {
            var world = new WorldData(8);
            var layer = new PaintLayer("sea", text);
            for (int x = 180; x < 210; x++) layer.Set(x, 190, 200);
            world.Painted.Add(layer);
            Assert.That(layer.Recipe, Is.Null);

            WorldData back = ThroughAFile(world, out _);
            Assert.That(back.Find("sea").Text, Is.EqualTo(text));
            Assert.That(back.SameAs(world), Is.True);
            var grown = new List<Plant>();
            var bare = new List<Plant>();
            Scatter.Plants(back, -64, -64, 128, grown);
            Scatter.Plants(new WorldData(8), -64, -64, 128, bare);
            Assert.That(grown, Is.EqualTo(bare));
            Assert.That(back.Cover(0, -1), Is.Zero);
        }

        [Test]
        public void TheAnimalsARecipeNamesAreTheWildlifes()
        {
            foreach (Kind kind in (Kind[])Enum.GetValues(typeof(Kind)))
                Assert.That(((Draws)(1 << (int)kind)).ToString(), Is.EqualTo(kind.ToString()));
        }

        [Test]
        public void ADamagedWorldFileIsRefusedWithoutACrash()
        {
            var world = new WorldData(5);
            var brush = new Painting(world);
            Stroke(brush, Tool.Forest, 8, 0, 0, 10, 0);
            string path = Temp();
            try
            {
                WorldStore.Save(world, path);
                byte[] whole = File.ReadAllBytes(path);
                var random = new Random(2);
                for (int i = 0; i < 60; i++)
                {
                    byte[] bad = (byte[])whole.Clone();
                    bad[random.Next(bad.Length)] ^= (byte)(1 << random.Next(8));
                    if (i % 3 == 0) Array.Resize(ref bad, random.Next(bad.Length));
                    File.WriteAllBytes(path, bad);
                    try
                    {
                        WorldStore.Load(path);
                    }
                    catch (InvalidDataException)
                    {
                    }
                }
            }
            finally
            {
                File.Delete(path);
            }
        }

        /// <summary>Files from before and after, for the record.</summary>
        [Test]
        public void SavedFilesStayAboutAsSmall()
        {
            foreach (string old in Directory.GetFiles("Assets/Wildbrush/Tests/EditMode/Frozen", "*.wild"))
            {
                WorldData world = WorldStore.Load(old);
                ThroughAFile(world, out long now);
                long was = new FileInfo(old).Length;
                TestContext.WriteLine($"{Path.GetFileName(old)}: {was} bytes before, {now} now");
                UnityEngine.Debug.Log($"SIZE {Path.GetFileName(old)}: {was} bytes before, {now} now");
                Assert.That(now, Is.LessThan(was * 3 / 2 + 2000));
            }
        }
    }
}
