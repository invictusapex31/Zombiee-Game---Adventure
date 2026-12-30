using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>Single trees, bushes and plants: placing, strewing, room, drawing, erasing and undo.</summary>
    public sealed class PlantTests
    {
        [SetUp, TearDown]
        public void UsualSettings()
        {
            Planting.SetSize(ThingKind.Tree, .5f);
            Planting.SetSize(ThingKind.Bush, .5f);
            Planting.SetSize(ThingKind.Plant, .4f);
            Planting.Density = .5f;
            foreach (ThingKind kind in new[] { ThingKind.Tree, ThingKind.Bush, ThingKind.Plant }) Planting.SetSort(kind, 0);
        }

        private static List<Plant> Drawn(WorldData world, bool trees)
        {
            var into = new List<Plant>();
            if (trees) Scatter.Trees(world, -20f, -20f, 40f, into);
            else Scatter.Plants(world, -20f, -20f, 40f, into);
            return into;
        }

        private static void Click(Painting brush, ThingKind kind, float x, float z)
        {
            brush.Begin(Tool.Place(kind), 10f, x, z);
            brush.End();
        }

        private static void Drag(Painting brush, ThingKind kind, float toX)
        {
            brush.Begin(Tool.Place(kind), 8f, -12f, 0f);
            brush.Extend(toX, 0f);
            brush.End();
        }

        [Test]
        public void AClickStandsOneTreeThatIsDrawnAndUndone()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            int wild = Drawn(world, true).Count;
            Click(brush, ThingKind.Tree, 0f, 0f);
            Assert.AreEqual(1, world.Things.Count);
            Assert.AreEqual(wild + 1, Drawn(world, true).Count);
            brush.Undo();
            Assert.AreEqual(0, world.Things.Count);
            brush.Redo();
            Assert.AreEqual(1, world.Things.Count);
        }

        [Test]
        public void EverySortShowsItsPicture()
        {
            foreach (ThingKind kind in new[] { ThingKind.Tree, ThingKind.Bush, ThingKind.Plant })
                for (int sort = 1; sort < Planting.Sorts(kind).Count; sort++)
                {
                    Planting.SetSort(kind, sort);
                    var world = new WorldData(11);
                    Click(new Painting(world), kind, 0f, 0f);
                    Assert.AreEqual(sort, Planting.SortOf(world.Things[0]), kind.ToString());
                    Assert.IsTrue(Drawn(world, kind == ThingKind.Tree).Exists(p => p.X == world.Things[0].X && p.Z == world.Things[0].Z));
                }
        }

        [Test]
        public void DraggingStrewsMoreWhenDenserAndKeepsThemApart()
        {
            int Count(float density, out WorldData world)
            {
                Planting.Density = density;
                world = new WorldData(11);
                Drag(new Painting(world), ThingKind.Bush, 12f);
                return world.Things.Count;
            }
            int thin = Count(.1f, out _), thick = Count(1f, out WorldData full);
            Assert.Greater(thin, 1);
            Assert.Greater(thick, thin + 3);
            foreach (Thing a in full.Things)
            foreach (Thing b in full.Things)
                if (a.X != b.X || a.Z != b.Z)
                    Assert.Greater((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z), .1f);
            Count(1f, out WorldData again);
            Assert.AreEqual(full.Things, again.Things, "the same drag strews the same");
        }

        [Test]
        public void NothingGrowsInWaterAndEraseTakesThem()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Drag(brush, ThingKind.Plant, 12f);
            Assert.Greater(world.Things.Count, 0);
            brush.Begin(Tool.Erase, 30f, 0f, 0f);
            brush.End();
            Assert.AreEqual(0, world.Things.Count);
            brush.Begin(Tool.Water, 10f, 0f, 0f);
            brush.End();
            Click(brush, ThingKind.Tree, 0f, 0f);
            Assert.AreEqual(0, world.Things.Count);
        }

        [Test]
        public void SizeIsTheSliders()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Planting.SetSize(ThingKind.Tree, 0f);
            Click(brush, ThingKind.Tree, -10f, 0f);
            Planting.SetSize(ThingKind.Tree, 1f);
            Click(brush, ThingKind.Tree, 10f, 0f);
            Assert.Greater(world.Things[1].Size, world.Things[0].Size * 2.5f);
        }
    }
}
