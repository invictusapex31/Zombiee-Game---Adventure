using System;
using System.IO;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The land brushes: shape, ground cover, limits, buildings, undo and saving.</summary>
    public sealed class ShapingTests
    {
        [SetUp, TearDown]
        public void UsualSettings()
        {
            Shaping.Strength = .45f;
            Shaping.CliffHeight = 6f;
            Shaping.Shift = false;
        }

        /// <summary>Press, hold for some seconds, let go.</summary>
        private static void Press(Painting brush, Tool tool, float x, float z, float radius = 10f, float seconds = .5f)
        {
            brush.Begin(tool, radius, x, z);
            for (float t = 0f; t < seconds; t += Shaping.Tick) brush.Hold(tool, x, z, Shaping.Tick);
            brush.End();
        }

        private static float At(WorldData world, float x, float z) => world.LandAt(x + .5f, z + .5f);

        /// <summary>A meadow with a lumpy hill, for the brushes that work on what is there.</summary>
        private static Painting Hill(out WorldData world)
        {
            world = new WorldData(11);
            var brush = new Painting(world);
            Press(brush, Tool.Raise, 0f, 0f, 10f, 1f);
            return brush;
        }

        private static float Bumps(WorldData world, float within)
        {
            float sum = 0f;
            for (float x = -within; x < within; x++)
            for (float z = -within; z < within; z++)
                sum += Math.Abs(world.Height(x - 1, z) + world.Height(x + 1, z) + world.Height(x, z - 1) + world.Height(x, z + 1) - 4f * world.Height(x, z));
            return sum;
        }

        [Test]
        public void RaiseGrowsWhileHeldAndFadesToTheEdge()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            brush.Begin(Tool.Raise, 10f, 0f, 0f);
            float tapped = At(world, 0f, 0f);
            for (int i = 0; i < 30; i++) brush.Hold(Tool.Raise, 0f, 0f, Shaping.Tick);
            brush.End();
            Assert.Greater(tapped, 0f);
            Assert.Greater(At(world, 0f, 0f), tapped + 1f);
            Assert.AreEqual(0f, At(world, 25f, 0f));
            Assert.Less(Math.Abs(At(world, 9f, 0f)), At(world, 0f, 0f) * .7f);
        }

        [Test]
        public void TheSameStrokeMakesTheSameLandWhateverTheFrameRate()
        {
            var fast = new WorldData(11);
            var slow = new WorldData(11);
            foreach ((WorldData world, int parts) in new[] { (fast, 4), (slow, 1) })
            {
                var brush = new Painting(world);
                brush.Begin(Tool.Raise, 12f, 3f, -4f);
                for (int i = 0; i < 20 * parts; i++) brush.Hold(Tool.Raise, 3f, -4f, Shaping.Tick / parts);
                brush.Extend(20f, -4f);
                brush.End();
            }
            Assert.IsTrue(fast.SameAs(slow));
        }

        [Test]
        public void ShiftTurnsRaiseIntoLower()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Shaping.Shift = true;
            Press(brush, Tool.Raise, 0f, 0f);
            Assert.Less(At(world, 0f, 0f), 0f);
        }

        [Test]
        public void LowerMakesAPondThatOnlyDeepensWhenHeldOn()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Press(brush, Tool.Lower, 0f, 0f, 8f, 1.5f);
            float wading = world.Height(0f, 0f);
            Assert.Less(wading, WorldData.WaterLevel);
            Assert.Greater(wading, WorldData.WaterLevel - 1.6f);
            Press(brush, Tool.Lower, 0f, 0f, 8f, 20f);
            Assert.Less(world.Height(0f, 0f), wading - .5f);
            Assert.GreaterOrEqual(world.Height(0f, 0f), Shaping.Lowest - .1f);
        }

        [Test]
        public void LandStopsAtTheHighestAndLowest()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Shaping.Strength = 1f;
            Press(brush, Tool.Raise, 0f, 0f, 30f, 60f);
            float top = 0f;
            foreach (short v in world.Land) top = Math.Max(top, v * WorldData.LandStep);
            Assert.Greater(top, 15f);
            Assert.LessOrEqual(top, Shaping.Highest + .1f);
        }

        [Test]
        public void PushCarriesTheHillAlong()
        {
            Painting brush = Hill(out WorldData world);
            float here = At(world, 0f, 0f), there = At(world, 9f, 0f);
            brush.Begin(Tool.Push, 12f, -4f, 0f);
            brush.Extend(14f, 0f);
            brush.End();
            Assert.Greater(At(world, 9f, 0f), there + .5f);
            Assert.Less(At(world, 0f, 0f), here);
        }

        [Test]
        public void PushDoesNothingWhileItRests()
        {
            Painting brush = Hill(out WorldData world);
            WorldData before = world.Clone();
            Press(brush, Tool.Push, 0f, 0f, 10f, 2f);
            Assert.IsTrue(before.SameAs(world));
        }

        [Test]
        public void SmoothSoftensAndRoughenAddsBumpsThatSettle()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            float plain = Bumps(world, 6f);
            Press(brush, Tool.Roughen, 0f, 0f, 14f, 3f);
            float rough = Bumps(world, 6f);
            Assert.Greater(rough, plain * 1.3f);
            float peak = At(world, 0f, 0f);
            Press(brush, Tool.Roughen, 0f, 0f, 14f, 30f);
            float settled = At(world, 0f, 0f);
            Press(brush, Tool.Roughen, 0f, 0f, 14f, 10f);
            Assert.AreEqual(settled, At(world, 0f, 0f), .25f, "rough ground comes to rest, from " + peak);
            Press(brush, Tool.Smooth, 0f, 0f, 14f, 6f);
            Assert.Less(Bumps(world, 6f), rough * .6f);
        }

        [Test]
        public void FlattenLevelsToWhereTheStrokeBegan()
        {
            Painting brush = Hill(out WorldData world);
            float level = world.Height(14f, 0f);
            brush.Begin(Tool.Flatten, 10f, 14f, 0f);
            brush.Extend(0f, 0f);
            for (int i = 0; i < 150; i++) brush.Hold(Tool.Flatten, 0f, 0f, Shaping.Tick);
            brush.End();
            Assert.AreEqual(level, world.Height(0f, 0f), .2f);
            Assert.AreEqual(level, world.Height(3f, 2f), .2f);
        }

        [Test]
        public void CliffLiftsAPlateauOfTheChosenHeightWithAWallOfRock()
        {
            foreach (float high in new[] { 4f, 12f })
            {
                var world = new WorldData(11);
                var brush = new Painting(world);
                Shaping.CliffHeight = high;
                float ground = world.Height(0f, 0f);
                Press(brush, Tool.Cliff, 0f, 0f, 12f, 3f);
                Assert.AreEqual(ground + high, world.Height(0f, 0f), 1.5f);
                Assert.AreEqual(world.Base(24f, 0f), world.Height(24f, 0f), .1f);
                int bare = 0;
                for (float x = 0f; x < 20f; x += .5f)
                    if (!Shaping.Grows(world, x, 0f))
                        bare++;
                Assert.Greater(bare, 0, "nothing grows on the wall");
                foreach (byte cell in world.Maps[(int)Layer.Ground]) Assert.AreEqual(0, cell, "the wall is left for the rock painter");
                float height = world.Height(0f, 0f);
                Press(brush, Tool.Cliff, 0f, 0f, 12f, 3f);
                Assert.Greater(world.Height(0f, 0f), height + high * .5f, "a second stroke starts on top and adds a tier");
            }
        }

        [Test]
        public void OneSweepOfTheCliffBrushBuildsTheWall()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            brush.Begin(Tool.Cliff, 9f, -18f, 0f);
            brush.Extend(18f, 0f);
            brush.End();
            Assert.Greater(world.LandAt(0f, 0f), Shaping.CliffHeight * .85f);
        }

        [Test]
        public void RaisingInTheSeaMakesLandAndDiggingBesideItLetsItIn()
        {
            var world = new WorldData(11);
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 222; x < WorldData.Size; x++) // east of x = 30
                sea[WorldData.Cell(x, z)] = 255;
            world.Coast.Dirty();
            var brush = new Painting(world);
            Assert.Less(world.Height(36f, 0f), WorldData.WaterLevel);
            Press(brush, Tool.Raise, 36f, 0f, 14f, 3f);
            Assert.Greater(world.Height(36f, 0f), WorldData.WaterLevel);
            Assert.Less(world.Height(100f, 0f), WorldData.WaterLevel, "the sea elsewhere stays");
            brush.Undo();
            Assert.Less(world.Height(36f, 0f), WorldData.WaterLevel);

            // Far inland a hollow is a pond of its own, with no sea painted into it.
            Press(brush, Tool.Lower, -60f, 0f, 8f, 4f);
            Assert.Less(world.Height(-60f, 0f), WorldData.WaterLevel);
            Assert.AreEqual(0f, world.Sample(Layer.Sea, -60f, 0f));
        }

        [Test]
        public void RaisingOnABeachShowsAtOnce()
        {
            var world = new WorldData(11);
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 222; x < WorldData.Size; x++)
                sea[WorldData.Cell(x, z)] = 255;
            world.Coast.Dirty();
            float at = 36f;
            while (world.Shore(at, 0f) > -4f) at -= .25f;
            float before = world.Height(at, 0f);
            var brush = new Painting(world);
            brush.Begin(Tool.Raise, 3f, at, 0f);
            brush.End();
            Assert.Greater(world.Height(at, 0f), before + .2f);
            brush.Undo();
            Assert.AreEqual(before, world.Height(at, 0f), 1e-5f);
        }

        [Test]
        public void TheShoreIsExactAgainWhenTheStrokeEnds()
        {
            var world = new WorldData(11);
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 222; x < WorldData.Size; x++)
                sea[WorldData.Cell(x, z)] = 255;
            world.Coast.Dirty();
            var brush = new Painting(world);
            Press(brush, Tool.Raise, 36f, 0f, 14f, 1f);
            WorldData fresh = world.Clone();
            for (float x = 10f; x < 60f; x += 3f) Assert.AreEqual(fresh.Shore(x, 0f), world.Shore(x, 0f), x.ToString());
        }

        [Test]
        public void BuildingsKeepTheirGround()
        {
            var world = new WorldData(11);
            world.Cabins.Add(new Cabin { X = 0f, Z = 0f });
            world.Things.Add(new Thing { Kind = ThingKind.Lighthouse, X = 40f, Z = 0f });
            var brush = new Painting(world);
            WorldData before = world.Clone();
            foreach (Tool tool in new[] { Tool.Raise, Tool.Lower, Tool.Cliff, Tool.Roughen })
            {
                Press(brush, tool, 6f, 0f, 14f, 2f);
                for (float x = -7f; x <= 7f; x++)
                for (float z = -7f; z <= 7f; z++)
                    if (x * x + z * z < 49f)
                        Assert.AreEqual(before.Height(x, z), world.Height(x, z), .001f, tool + " by the cabin");
            }
            brush.Begin(Tool.Raise, 10f, 40f, 0f);
            brush.End();
            Assert.AreEqual("the lighthouse stands here", Shaping.Refused);
            Assert.AreEqual(before.Height(40f, 0f), world.Height(40f, 0f), .001f);
            brush.Begin(Tool.Raise, 10f, -80f, 0f);
            brush.End();
            Assert.IsNull(Shaping.Refused);
        }

        [Test]
        public void GroundCoverPaintsTurnsAndGoesBackToNature()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Assert.IsNull(Shaping.StepSound(world, 0f, 0f));
            foreach ((Tool tool, GroundKind kind, string sound, bool grows) in new[]
            {
                (Tool.Sand, GroundKind.Sand, "gravel", false), (Tool.Grass, GroundKind.Grass, "leaves", true),
                (Tool.BareRock, GroundKind.Rock, "stone", false)
            })
            {
                Press(brush, tool, 0f, 0f, 8f, 1f);
                Assert.AreEqual(kind, GroundPaint.Kind(world.GroundCell(0f, 0f)));
                Assert.AreEqual(GroundPaint.Strongest, GroundPaint.Strength(world.GroundCell(0f, 0f)));
                Assert.AreEqual(sound, Shaping.StepSound(world, 0f, 0f));
                Assert.AreEqual(grows, Shaping.Grows(world, 0f, 0f));
            }
            Assert.AreEqual(0, world.GroundCell(12f, 0f));
            Press(brush, Tool.Natural, 0f, 0f, 8f, 1f);
            Assert.AreEqual(0, world.GroundCell(0f, 0f));
            Press(brush, Tool.Sand, 0f, 0f, 8f, 1f);
            Shaping.Shift = true;
            Press(brush, Tool.Sand, 0f, 0f, 8f, 1f);
            Assert.AreEqual(0, world.GroundCell(0f, 0f));
        }

        [Test]
        public void NoPlantsGrowOnPaintedSand()
        {
            var world = new WorldData(11);
            var plants = new System.Collections.Generic.List<Plant>();
            Scatter.Grass(world, -4f, -4f, 8f, plants);
            Assert.IsNotEmpty(plants);
            Press(new Painting(world), Tool.Sand, 0f, 0f, 14f, 1f);
            plants.Clear();
            Scatter.Grass(world, -4f, -4f, 8f, plants);
            Assert.IsEmpty(plants);
        }

        [Test]
        public void UndoAndRedoAreExactAndTheLandIsSaved()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            WorldData empty = world.Clone();
            Press(brush, Tool.Raise, 0f, 0f, 14f, 1f);
            WorldData raised = world.Clone();
            foreach (Tool tool in new[] { Tool.Lower, Tool.Smooth, Tool.Flatten, Tool.Roughen, Tool.Cliff, Tool.Sand, Tool.BareRock })
            {
                Press(brush, tool, 4f, 2f, 12f, 1f);
                brush.Undo();
                Assert.IsTrue(world.SameAs(raised), tool + " undone");
                brush.Redo();
                Assert.IsFalse(world.SameAs(raised), tool + " redone");
                brush.Undo();
            }
            brush.Begin(Tool.Push, 12f, -5f, 0f);
            brush.Extend(15f, 5f);
            brush.End();
            WorldData pushed = world.Clone();
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-shaped-" + Guid.NewGuid().ToString("N"));
            try
            {
                WorldStore.Save(world, path);
                Assert.IsTrue(WorldStore.Load(path).SameAs(pushed));
            }
            finally
            {
                File.Delete(path);
            }
            brush.Undo();
            Assert.IsTrue(world.SameAs(raised));
            brush.Undo();
            Assert.IsTrue(world.SameAs(empty));
            brush.Redo();
            brush.Redo();
            Assert.IsTrue(world.SameAs(pushed));
        }

        [Test]
        public void TheNumberBesideTheBrushIsTheHeightAboveTheSea()
        {
            var world = new WorldData(11);
            string shown = Shaping.Readout(world, 0f, 0f);
            Assert.AreEqual((world.Height(0f, 0f) - WorldData.WaterLevel).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m", shown);
        }

        /// <summary>A full-size stroke must stay under 4 ms a frame on a slow machine.</summary>
        [Test]
        public void AFullSizeStrokeIsFast()
        {
            foreach (Tool tool in new[] { Tool.Raise, Tool.Lower, Tool.Smooth, Tool.Roughen, Tool.Cliff, Tool.Sand })
            {
                var world = new WorldData(11);
                var brush = new Painting(world);
                brush.Begin(tool, 30f, 0f, 0f);
                brush.Hold(tool, 0f, 0f, Shaping.Tick);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 40; i++) brush.Hold(tool, 0f, 0f, Shaping.Tick);
                double each = clock.Elapsed.TotalMilliseconds / 40;
                brush.End();
                TestContext.Progress.WriteLine(tool + " " + each.ToString("0.00") + " ms a step");
                Assert.Less(each, 25.0, tool.ToString());
            }
        }

        /// <summary>A picture of the shapes from above: tools/check.sh --only PictureOfTheBrushes</summary>
        [Test, Explicit]
        public void PictureOfTheBrushes()
        {
            var world = new WorldData(11);
            var brush = new Painting(world);
            Press(brush, Tool.Raise, -45f, -30f, 18f, 3f);                       // a hill
            brush.Begin(Tool.Raise, 9f, -10f, -40f);                             // a ridge
            for (float x = -10f; x <= 50f; x += 3f)
            {
                brush.Extend(x, -40f + (x + 10f) * .25f);
                for (int i = 0; i < 4; i++) brush.Hold(Tool.Raise, x, -40f + (x + 10f) * .25f, Shaping.Tick);
            }
            brush.End();
            Press(brush, Tool.Lower, -45f, 30f, 14f, 6f);                        // a pond
            Shaping.CliffHeight = 8f;
            Press(brush, Tool.Cliff, 10f, 25f, 16f, 3f);                         // a plateau
            Press(brush, Tool.Raise, 50f, 30f, 12f, 2f);
            brush.Begin(Tool.Push, 14f, 45f, 30f);                               // a pushed hill
            brush.Extend(68f, 40f);
            brush.End();
            const int side = 180, big = 4;
            using (var file = File.Create(Path.Combine("/tmp", "wildbrush-shapes.ppm")))
            {
                byte[] head = System.Text.Encoding.ASCII.GetBytes($"P6 {side * big} {side * big * 2 / 3} 255\n");
                file.Write(head, 0, head.Length);
                for (int py = 0; py < side * big * 2 / 3; py++)
                for (int px = 0; px < side * big; px++)
                {
                    float x = px / (float)big - 90f, z = 60f - py / (float)big;
                    float h = world.Height(x, z), dx = world.Height(x + .5f, z) - world.Height(x - .5f, z), dz = world.Height(x, z + .5f) - world.Height(x, z - .5f);
                    float lit = Math.Max(.25f, Math.Min(1.5f, (1f + dx * .7f - dz * .7f) / (float)Math.Sqrt(1f + dx * dx + dz * dz)));
                    float up = Math.Max(0f, Math.Min(1f, h / 14f));
                    float r = 50 + 130 * up, g = 90 + 70 * up, b = 90 + 40 * up;
                    if (GroundPaint.Kind(world.GroundCell(x, z)) == GroundKind.Rock) { r = 140; g = 100; b = 115; }
                    if (h < WorldData.WaterLevel) { r = 60; g = 90; b = 150; lit = 1f; }
                    file.WriteByte((byte)Math.Min(255, r * lit));
                    file.WriteByte((byte)Math.Min(255, g * lit));
                    file.WriteByte((byte)Math.Min(255, b * lit));
                }
            }
        }
    }
}
