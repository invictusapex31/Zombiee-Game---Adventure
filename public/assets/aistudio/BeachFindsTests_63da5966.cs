using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The finds of the beach: where they lie, that they are the same for a seed, and the placed shell and driftwood.</summary>
    public sealed class BeachFindsTests
    {
        private const int Seed = 7;

        /// <summary>An unpainted world has no sea, so no beach: paint the sea east of x = 60 as the sea map does.</summary>
        private static WorldData Beach()
        {
            var world = new WorldData(Seed);
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 0; x < WorldData.Size; x++)
                if (x - WorldData.Half > 60f) sea[WorldData.Cell(x, z)] = 255;
            world.Coast.Dirty();
            return world;
        }

        [Test]
        public void SameSeedGivesTheSameFinds()
        {
            List<Find> first = BeachFinds.All(Beach()), second = BeachFinds.All(Beach());
            Assert.Greater(first.Count, 0);
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].Kind, second[i].Kind);
                Assert.AreEqual(first[i].X, second[i].X);
                Assert.AreEqual(first[i].Z, second[i].Z);
                Assert.AreEqual(first[i].Size, second[i].Size);
                Assert.AreEqual(first[i].Turn, second[i].Turn);
                Assert.AreEqual(first[i].Variant, second[i].Variant);
            }
        }

        [Test]
        public void PaintingOneSpotChangesOnlyThatSpot()
        {
            var world = Beach();
            List<Find> before = BeachFinds.All(world);
            Find spot = before[before.Count / 2];
            // Grass over one find takes that find away and nothing else.
            world.Maps[(int)Layer.Ground][WorldData.Cell((int)Math.Floor(spot.X + WorldData.Half), (int)Math.Floor(spot.Z + WorldData.Half))] =
                GroundPaint.Pack(GroundKind.Grass, 40);
            List<Find> after = BeachFinds.All(world);
            var expected = new List<Find>();
            // Only the find in that one cell of ground goes; its neighbours keep theirs.
            foreach (Find find in before)
                if (Math.Floor(find.X + WorldData.Half) != Math.Floor(spot.X + WorldData.Half)
                    || Math.Floor(find.Z + WorldData.Half) != Math.Floor(spot.Z + WorldData.Half)) expected.Add(find);
            Assert.AreEqual(expected.Count, after.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.AreEqual(expected[i].X, after[i].X);
                Assert.AreEqual(expected[i].Z, after[i].Z);
                Assert.AreEqual(expected[i].Kind, after[i].Kind);
            }
        }

        [Test]
        public void NoFindInTheDeepSea()
        {
            var world = Beach();
            foreach (Find find in BeachFinds.All(world))
                Assert.LessOrEqual(WorldData.WaterLevel - world.Height(find.X, find.Z), BeachFinds.MaxDepth + 1e-3f);
        }

        [Test]
        public void NoFindOnCliffs()
        {
            var world = Beach();
            foreach (Find find in BeachFinds.All(world))
            {
                Assert.LessOrEqual(world.CliffAt(find.X, find.Z), .05f);
                Assert.IsFalse(world.OnWall(find.X, find.Z));
            }
        }

        [Test]
        public void NoFindUnderACabin()
        {
            var world = Beach();
            List<Find> finds = BeachFinds.All(world);
            Assert.Greater(finds.Count, 0);
            Find under = finds[0];
            world.Cabins.Add(new Cabin { X = under.X, Z = under.Z, Yaw = 0f });
            foreach (Find find in BeachFinds.All(world))
                Assert.GreaterOrEqual((find.X - under.X) * (find.X - under.X) + (find.Z - under.Z) * (find.Z - under.Z),
                    BeachFinds.CabinClear * BeachFinds.CabinClear);
        }

        [Test]
        public void FindsLieOnTheBeachAndTheWaveLineHasSome()
        {
            var world = Beach();
            var waveLine = 0;
            foreach (Find find in BeachFinds.All(world))
            {
                BeachFinds.Zone zone = BeachFinds.ZoneAt(world, find.X, find.Z, out float rise);
                Assert.AreNotEqual(BeachFinds.Zone.None, zone);
                if (Math.Abs(rise - BeachFinds.WaveLine) < BeachFinds.WaveReach) waveLine++;
            }
            Assert.Greater(waveLine, 0);
        }

        [Test]
        public void KindsAndSizesStayInTheirRanges()
        {
            foreach (Find find in BeachFinds.All(Beach()))
            {
                Assert.GreaterOrEqual(find.Variant, 0);
                Assert.LessOrEqual(find.Variant, 2);
                Assert.GreaterOrEqual(find.Turn, 0f);
                Assert.Less(find.Turn, 360f);
                if (find.Kind == FindKind.Driftwood) Assert.That(find.Size, Is.InRange(1.2f, 3.5f * 1.6f));
                else Assert.That(find.Size, Is.InRange(.05f, .5f * 1.6f));
            }
        }

        [Test]
        public void RollIsTheSameForTheSameInputsAndBelowOne()
        {
            Assert.AreEqual(BeachFinds.Roll(Seed, 3, 4, 5), BeachFinds.Roll(Seed, 3, 4, 5));
            Assert.AreNotEqual(BeachFinds.Roll(Seed, 3, 4, 5), BeachFinds.Roll(Seed, 3, 4, 6));
            for (int i = 0; i < 1000; i++)
            {
                float roll = BeachFinds.Roll(Seed, i, -i, 2);
                Assert.That(roll, Is.InRange(0f, .99999f));
            }
        }

        [Test]
        public void ShellAndDriftwoodArePlacedOnlyWhereFindsMayLie()
        {
            var world = Beach();
            Assert.IsTrue(ThingRules.Of(ThingKind.Shell).Ready);
            Assert.IsTrue(ThingRules.Of(ThingKind.Driftwood).Ready);

            // Deep sea: neither may stand there.
            bool deepFound = false;
            for (float x = -100f; x <= 100f && !deepFound; x += 4f)
            for (float z = -100f; z <= 100f && !deepFound; z += 4f)
            {
                if (WorldData.WaterLevel - world.Height(x, z) < 1f) continue;
                deepFound = true;
                Assert.IsFalse(ThingRules.Of(ThingKind.Shell).Fits(world, x, z, 0f, 1, out _));
                Assert.IsFalse(ThingRules.Of(ThingKind.Driftwood).Fits(world, x, z, 0f, 1, out _));
            }
            Assert.IsTrue(deepFound);

            // On a find: a shell goes there, and driftwood too where it is on the wave line or dry sand.
            List<Find> finds = BeachFinds.All(world);
            Assert.Greater(finds.Count, 0);
            Thing made;
            Assert.IsTrue(ThingRules.Of(ThingKind.Shell).Fits(world, finds[0].X, finds[0].Z, 45f, 3, out made));
            Assert.AreEqual(ThingKind.Shell, made.Kind);
            Assert.AreEqual(45f, made.Yaw);
            foreach (Find find in finds)
            {
                BeachFinds.Zone zone = BeachFinds.ZoneAt(world, find.X, find.Z, out _);
                if (zone != BeachFinds.Zone.Wave && zone != BeachFinds.Zone.Dry) continue;
                Assert.IsTrue(ThingRules.Of(ThingKind.Driftwood).Fits(world, find.X, find.Z, 0f, 5, out made));
                Assert.AreEqual(ThingKind.Driftwood, made.Kind);
                Assert.That(made.Length, Is.InRange(1.8f, 3.75f));
                break;
            }
        }

        [Test]
        public void AroundIsAllInsideTheCircle()
        {
            var world = Beach();
            List<Find> all = BeachFinds.All(world);
            Assert.Greater(all.Count, 0);
            Find centre = all[all.Count / 3];
            foreach (float radius in new[] { 4f, 12f, 40f })
            {
                var expected = new List<Find>();
                foreach (Find find in all)
                    if ((find.X - centre.X) * (find.X - centre.X) + (find.Z - centre.Z) * (find.Z - centre.Z) <= radius * radius) expected.Add(find);
                List<Find> near = BeachFinds.Around(world, centre.X, centre.Z, radius);
                Assert.AreEqual(expected.Count, near.Count, "radius " + radius);
                for (int i = 0; i < expected.Count; i++)
                {
                    Assert.AreEqual(expected[i].X, near[i].X);
                    Assert.AreEqual(expected[i].Z, near[i].Z);
                    Assert.AreEqual(expected[i].Kind, near[i].Kind);
                }
            }
        }

        [Test]
        public void TheBaysHighWaterLineIsStrewnBesideTheWalker()
        {
            WorldData world = Bay.Make();
            // Where the picture of the line stands, and on the wave line itself.
            foreach (float back in new[] { -2.5f, -5f })
            {
                float x = -30f;
                while (x < 100f && world.Shore(x, -5f) < back) x += .25f;
                List<Find> near = BeachFinds.Around(world, x, -5f, 8f);
                Assert.GreaterOrEqual(near.Count, 12, "walker " + back + " m inland");
                foreach (Find find in near) Assert.Greater(BeachFinds.Top(find.Kind, find.Size), .04f, find.Kind.ToString());
            }
        }

        [Test]
        public void AroundFarAwayHasNothing()
        {
            Assert.AreEqual(0, BeachFinds.Around(Beach(), -150f, -150f, 5f).Count);
        }

        [Test]
        public void QualityStepKeepsTheRightFinds()
        {
            Assert.IsTrue(BeachFinds.Keeps(FindKind.Driftwood, 1f, 0));
            Assert.IsTrue(BeachFinds.Keeps(FindKind.Shell, .1f, 0));
            Assert.IsFalse(BeachFinds.Keeps(FindKind.Shell, .05f, 0));
            Assert.IsFalse(BeachFinds.Keeps(FindKind.Pebble, .3f, 0));
            foreach (FindKind kind in System.Enum.GetValues(typeof(FindKind)))
                Assert.IsTrue(BeachFinds.Keeps(kind, .01f, 3));
        }
    }
}
