using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The sea, the cliffs and the things placed on them.</summary>
    public sealed class SeaTests
    {
        private static void Stroke(Painting brush, Tool tool, float radius, float x0, float z0, float x1, float z1)
        {
            brush.Begin(tool, radius, x0, z0);
            brush.Extend(x1, z1);
            brush.End();
        }

        /// <summary>A sea east of x = about 20, painted out to the edge of the world.</summary>
        private static WorldData Coasted(out Painting brush)
        {
            var world = new WorldData(7);
            brush = new Painting(world);
            foreach (float x in new[] { 45f, 90f, 135f })
                Stroke(brush, Tool.Sea, 30f, x, -90f, x, 90f);
            return world;
        }

        [Test]
        public void TheSeaIsShallowAtTheShoreAndDeeperOut()
        {
            WorldData world = Coasted(out _);
            float near = WorldData.WaterLevel - world.Height(22f, 0f), far = WorldData.WaterLevel - world.Height(60f, 0f);
            Assert.That(world.Shore(60f, 0f), Is.GreaterThan(20f));
            Assert.That(far, Is.GreaterThan(3f));
            Assert.That(near, Is.LessThan(1.5f));
        }

        [Test]
        public void ABeachRisesFromTheWater()
        {
            WorldData world = Coasted(out _);
            float x = 40f;
            while (world.Shore(x, 0f) > 0f) x -= .25f;
            Assert.That(world.Height(x - 3f, 0f), Is.InRange(WorldData.WaterLevel, WorldData.WaterLevel + .6f));
        }

        [Test]
        public void TheSeaGoesOnToTheHorizonWhereItReachesTheEdge()
        {
            WorldData world = Coasted(out _);
            Assert.That(world.Shore(185f, 0f), Is.GreaterThan(5f));
            Assert.That(world.Coast.Horizon[Coast.Around / 4], Is.EqualTo(1f).Within(.01f), "east");
            Assert.That(world.Coast.Horizon[Coast.Around * 3 / 4], Is.EqualTo(0f), "west");
        }

        [Test]
        public void UndoTakesTheSeaAwayAndAWorldWithoutOneKeepsItsHeights()
        {
            var plain = new WorldData(7);
            var world = new WorldData(7);
            var brush = new Painting(world);
            Stroke(brush, Tool.Sea, 20f, 30f, 0f, 30f, 20f);
            Assert.That(world.Underwater(30f, 10f));
            brush.Undo();
            Assert.That(world.Coast.Any, Is.False);
            Assert.That(world.Height(30f, 10f), Is.EqualTo(plain.Height(30f, 10f)));
        }

        [Test]
        public void ACliffStandsSteep()
        {
            var world = new WorldData(7);
            float before = world.Height(0f, 0f);
            Stroke(new Painting(world), Tool.Cliff, 12f, 0f, 0f, 6f, 0f);
            Assert.That(world.Height(0f, 0f) - before, Is.GreaterThan(5f));
            Assert.That(world.Height(0f, 20f), Is.EqualTo(new WorldData(7).Height(0f, 20f)));
        }

        [Test]
        public void APierTurnsTowardsTheWaterAndABoatNeedsIt()
        {
            WorldData world = Coasted(out Painting brush);
            float shore = 40f;
            while (world.Shore(shore, 0f) > 0f) shore -= .25f;
            brush.Begin(Tool.Place(ThingKind.Pier), 8f, shore - 1f, 0f);
            brush.End();
            Assert.That(world.Things.Count, Is.EqualTo(1));
            Thing pier = world.Things[0];
            Things.Way(pier.Yaw, out float wx, out float wz);
            Assert.That(wx, Is.GreaterThan(.6f), "it runs out east");
            Assert.That(world.Underwater(pier.X + wx * pier.Length, pier.Z + wz * pier.Length));

            brush.Begin(Tool.Place(ThingKind.Boat), 8f, -20f, 0f);
            brush.End();
            Assert.That(world.Things.Count, Is.EqualTo(1), "no boat in the meadow");
            brush.Begin(Tool.Place(ThingKind.Boat), 8f, 40f, 20f);
            brush.End();
            Assert.That(world.Things.Count, Is.EqualTo(2));
            brush.Undo();
            Assert.That(world.Things.Count, Is.EqualTo(1));
        }

        [Test]
        public void EraseTakesAThingAway()
        {
            WorldData world = Coasted(out Painting brush);
            brush.Begin(Tool.Place(ThingKind.Lighthouse), 8f, 60f, 0f);
            brush.End();
            Assert.That(world.Things.Count, Is.EqualTo(1));
            Stroke(brush, Tool.Erase, 6f, 61f, 0f, 62f, 0f);
            Assert.That(world.Things, Is.Empty);
        }

        [Test]
        public void ARowedBoatStaysOnTheWaterInTheWorldAndOneCanGetOut()
        {
            WorldData world = Coasted(out Painting brush);
            brush.Begin(Tool.Place(ThingKind.Boat), 8f, 30f, 0f);
            brush.End();
            var walker = new Explorer(world, new Vector3(0, 0, 0), 90f);
            Assert.That(walker.Board(1));
            // Out to sea for a long while, then hard back at the land.
            var row = new Controls { Stick = new Vector2(0f, 1f) };
            for (int i = 0; i < 30 * 200; i++) walker.Step(row, 1f / 30f);
            Thing boat = world.Things[0];
            Assert.That(new Vector2(boat.X, boat.Z).magnitude, Is.LessThan(WorldData.WalkRadius));
            var round = new Controls { Stick = new Vector2(1f, .3f) };
            for (int i = 0; i < 30 * 8; i++) walker.Step(round, 1f / 30f);
            for (int i = 0; i < 30 * 200; i++)
            {
                walker.Step(row, 1f / 30f);
                boat = world.Things[0];
                Assert.That(Things.Floats(world, boat.X, boat.Z, boat.Yaw), "never on land, step " + i);
            }
        }

        [Test]
        public void OneGetsOutAtTheShoreAndComesBackIntoTheBoat()
        {
            WorldData world = Coasted(out Painting brush);
            brush.Begin(Tool.Place(ThingKind.Boat), 8f, 20f, 0f);
            brush.End();
            var walker = new Explorer(world, new Vector3(0, 0, 0), 90f);
            walker.Board(1);
            walker.Step(new Controls(), .03f);
            var back = new Explorer(world, walker.Leaving);
            Assert.That(back.Rowing, Is.EqualTo(1));
            Assert.That(walker.Disembark(), "beside the shore");
            Assert.That(walker.Rowing, Is.Zero);
            Assert.That(walker.Position.y, Is.GreaterThan(WorldData.WaterLevel));
        }

        [Test]
        public void EverythingSurvivesSavingAndLoading()
        {
            WorldData world = Coasted(out Painting brush);
            Stroke(brush, Tool.Cliff, 8f, -30f, 0f, -26f, 0f);
            brush.Begin(Tool.Place(ThingKind.Boat), 8f, 30f, 0f);
            brush.End();
            world.Left = new Departure { X = 30f, Boat = 1 };
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-sea-test.wild");
            try
            {
                WorldStore.Save(world, path);
                WorldData read = WorldStore.Load(path);
                Assert.That(read.SameAs(world));
                Assert.That(read.Left.Value.Boat, Is.EqualTo(1));
                Assert.That(read.Height(60f, 0f), Is.EqualTo(world.Height(60f, 0f)));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void LighthouseBayHasWhatItsPictureShows()
        {
            WorldData world = Bay.Make();
            Assert.That(world.Things.Exists(t => t.Kind == ThingKind.Pier));
            Assert.That(world.Things.Exists(t => t.Kind == ThingKind.Lighthouse));
            Thing boat = world.Things.Find(t => t.Kind == ThingKind.Boat);
            Assert.That(Things.Floats(world, boat.X, boat.Z, boat.Yaw), "the boat floats");
            Assert.That(world.Cabins.Count, Is.EqualTo(1));
            Assert.That(world.Underwater(30f, 20f));
            Assert.That(world.Underwater(Bay.StandX, Bay.StandZ), Is.False);
            Assert.That(world.Sample("forest", -30f, 10f), Is.GreaterThan(100f));
            Thing pier = world.Things.Find(t => t.Kind == ThingKind.Pier);
            Things.Way(pier.Yaw, out float wx, out float wz);
            Assert.That(world.Underwater(pier.X + wx * pier.Length, pier.Z + wz * pier.Length), "the pier reaches water");
        }

        [Test]
        public void TheToolbarKeepsWhatItHadAndGainsTheSea()
        {
            Assert.That(Tool.Bar.Count, Is.GreaterThanOrEqualTo(10));
            Assert.That(Tool.Bar[5], Is.EqualTo(Tool.Cabin));
            Assert.That(Tool.Bar[6], Is.EqualTo(Tool.Sea));
            Assert.That(Tool.Bar[7], Is.EqualTo(Tool.Cliff));
            Assert.That(Tool.Bar[8].Kind, Is.EqualTo(ToolKind.Thing));
            Assert.That(Tool.Bar[9], Is.EqualTo(Tool.Erase));
        }
    }
}
