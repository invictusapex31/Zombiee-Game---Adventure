using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class WorldTests
    {
        private static void Stroke(Painting brush, Tool tool, float radius, float x0, float z0, float x1, float z1)
        {
            brush.Begin(tool, radius, x0, z0);
            for (int i = 1; i <= 10; i++) brush.Extend(x0 + (x1 - x0) * i / 10f, z0 + (z1 - z0) * i / 10f);
            brush.End();
        }

        private static WorldData Painted(int seed)
        {
            var world = new WorldData(seed);
            var brush = new Painting(world);
            Stroke(brush, Tool.Hills, 14, -40, 30, 10, 40);
            Stroke(brush, Tool.Forest, 16, -50, 0, -10, 45);
            Stroke(brush, Tool.Meadow, 12, 0, -10, 30, 0);
            Stroke(brush, Tool.Rocks, 6, 15, 15, 25, 20);
            Stroke(brush, Tool.Water, 7, 20, -40, 25, 40);
            brush.Begin(Tool.Cabin, 8, -5, -25);
            brush.End();
            return world;
        }

        private static List<Plant> Grown(WorldData world, float x, float z, float size)
        {
            var plants = new List<Plant>();
            Scatter.Trees(world, x, z, size, plants);
            Scatter.Plants(world, x, z, size, plants);
            Scatter.Grass(world, x, z, size, plants);
            return plants;
        }

        private static string Describe(IEnumerable<Plant> plants)
        {
            var text = new System.Text.StringBuilder();
            foreach (Plant p in plants) text.Append($"{p.Id}:{p.Kind}:{p.Look}:{p.X}:{p.Y}:{p.Z}:{p.Height};");
            return text.ToString();
        }

        [Test]
        public void SameStrokesAndSeedGiveTheSameWorld()
        {
            WorldData a = Painted(5), b = Painted(5);
            Assert.That(a.SameAs(b), Is.True);
            Assert.That(Describe(Grown(a, -64, -64, 128)), Is.EqualTo(Describe(Grown(b, -64, -64, 128))));
            Assert.That(a.Cabins.Count, Is.EqualTo(1));
        }

        [Test]
        public void AnotherSeedGivesAnotherWorld() =>
            Assert.That(Describe(Grown(Painted(5), -64, -64, 128)), Is.Not.EqualTo(Describe(Grown(Painted(6), -64, -64, 128))));

        [Test]
        public void PaintingElsewhereChangesNothingThere()
        {
            WorldData world = Painted(5);
            string before = Describe(Grown(world, -64, -16, 80));
            float height = world.Height(-20, 30);
            var brush = new Painting(world);
            Stroke(brush, Tool.Forest, 20, 90, 90, 120, 100);
            Stroke(brush, Tool.Hills, 20, 80, -90, 110, -100);
            Stroke(brush, Tool.Water, 10, -110, -90, -90, -110);
            brush.Begin(Tool.Cabin, 8, 100, -40);
            brush.End();
            Assert.That(Describe(Grown(world, -64, -16, 80)), Is.EqualTo(before));
            Assert.That(world.Height(-20, 30), Is.EqualTo(height));
        }

        [Test]
        public void UndoGivesBackTheEarlierWorldAndRedoTheLaterOne()
        {
            var world = new WorldData(3);
            var brush = new Painting(world);
            var states = new List<WorldData> { world.Clone() };
            Stroke(brush, Tool.Hills, 14, -40, 30, 10, 40);
            states.Add(world.Clone());
            Stroke(brush, Tool.Forest, 16, -50, 0, -10, 45);
            states.Add(world.Clone());
            brush.Begin(Tool.Cabin, 8, 40, 0);
            brush.End();
            states.Add(world.Clone());
            Stroke(brush, Tool.Erase, 20, -40, 30, 45, 0);
            states.Add(world.Clone());
            Assert.That(world.Cabins, Is.Empty, "erasing takes the cabin away");

            for (int i = states.Count - 2; i >= 0; i--)
            {
                brush.Undo();
                Assert.That(world.SameAs(states[i]), Is.True, $"undo to step {i}");
            }
            Assert.That(brush.CanUndo, Is.False);
            for (int i = 1; i < states.Count; i++)
            {
                brush.Redo();
                Assert.That(world.SameAs(states[i]), Is.True, $"redo to step {i}");
            }
        }

        [Test]
        public void NoPlantStandsInWater()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Stroke(brush, Tool.Forest, 30, -30, 0, 30, 0);
            Stroke(brush, Tool.Meadow, 30, -30, 0, 30, 0);
            Stroke(brush, Tool.Water, 9, 0, -40, 4, 40);
            Assert.That(world.Underwater(0, -40), Is.True, "the brush digs below the water");
            List<Plant> plants = Grown(world, -48, -48, 96);
            Assert.That(plants.Count, Is.GreaterThan(2000));
            foreach (Plant p in plants) Assert.That(world.Height(p.X, p.Z), Is.GreaterThan(WorldData.WaterLevel), p.Kind.ToString());
        }

        [Test]
        public void TheUnpaintedMeadowIsDry()
        {
            var world = new WorldData(2);
            for (float x = -180; x <= 180; x += 3)
            for (float z = -180; z <= 180; z += 3)
                Assert.That(world.Height(x, z), Is.GreaterThan(WorldData.WaterLevel + .5f));
        }

        [Test]
        public void HillsKeepTheirTrees()
        {
            var world = new WorldData(4);
            var brush = new Painting(world);
            Stroke(brush, Tool.Forest, 20, -20, 0, 20, 0);
            var flat = new List<Plant>();
            Scatter.Trees(world, -32, -32, 64, flat);
            Stroke(brush, Tool.Hills, 20, -20, 0, 20, 0);
            var high = new List<Plant>();
            Scatter.Trees(world, -32, -32, 64, high);
            Assert.That(high.Count, Is.EqualTo(flat.Count));
            Assert.That(world.Height(0, 0), Is.GreaterThan(6f));
        }

        [Test]
        public void CabinsDoNotStandInWaterOrOnEachOther()
        {
            var world = new WorldData(4);
            var brush = new Painting(world);
            Stroke(brush, Tool.Water, 10, 0, 0, 1, 0);
            brush.Begin(Tool.Cabin, 8, 0, 0);
            brush.End();
            Assert.That(world.Cabins, Is.Empty);
            brush.Begin(Tool.Cabin, 8, 40, 40);
            brush.Begin(Tool.Cabin, 8, 42, 40);
            brush.End();
            Assert.That(world.Cabins.Count, Is.EqualTo(1));
        }

        [Test]
        public void SaveAndLoadGiveTheSameWorld()
        {
            WorldData world = Painted(77);
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-test-" + System.Guid.NewGuid() + ".world");
            try
            {
                WorldStore.Save(world, path);
                WorldStore.Save(world, path); // over itself
                WorldData back = WorldStore.Load(path);
                Assert.That(back.SameAs(world), Is.True);
                File.WriteAllText(path, "not a world");
                Assert.That(() => WorldStore.Load(path), Throws.InstanceOf<InvalidDataException>());
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
