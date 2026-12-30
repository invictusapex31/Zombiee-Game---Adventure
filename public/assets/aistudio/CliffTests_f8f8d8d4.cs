using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class CliffTests
    {
        /// <summary>A wall of land raised seven metres, south of the line z = 0.</summary>
        private static void Raise(WorldData world, int x0, int x1, int z0, int z1, float metres)
        {
            for (int z = z0; z < z1; z++)
            for (int x = x0; x < x1; x++)
                world.Land[WorldData.Cell(x + (int)WorldData.Half, z + (int)WorldData.Half)] = (short)(metres * 16 + 1); // shaped land never ends on a whole quarter
        }

        private static List<Crag> Dressed(WorldData world)
        {
            var crags = new List<Crag>();
            Cliffs.Dress(world, -48, -48, 96, crags);
            return crags;
        }

        private static int Of(List<Crag> crags, CragKind kind) => crags.FindAll(c => c.Kind == kind).Count;

        [Test]
        public void SteepGroundGetsRockAndGrassAndFlatGroundNone()
        {
            var world = new WorldData(7);
            Assert.That(Dressed(world), Is.Empty);
            Raise(world, -30, 30, 0, 30, 7);
            List<Crag> crags = Dressed(world);
            Assert.That(Of(crags, CragKind.Buttress), Is.GreaterThan(4));
            Assert.That(Of(crags, CragKind.Tuft), Is.GreaterThan(20));
            Assert.That(Of(crags, CragKind.Pebble) + Of(crags, CragKind.Small) + Of(crags, CragKind.Rock), Is.GreaterThan(10));
        }

        [Test]
        public void TheSameLandGivesTheSameRocks()
        {
            var one = new WorldData(7);
            var two = new WorldData(7);
            Raise(one, -30, 30, 0, 30, 7);
            Raise(two, -30, 30, 0, 30, 7);
            Assert.That(Dressed(two), Is.EqualTo(Dressed(one)));
        }

        [Test]
        public void TheRocksDoNotDependOnHowTheWorldIsCutIntoPatches()
        {
            var world = new WorldData(7);
            Raise(world, -30, 30, 0, 30, 7);
            var parts = new List<Crag>();
            foreach (int z in new[] { -48, 0 })
            foreach (int x in new[] { -48, 0 })
                Cliffs.Dress(world.Clone(), x, z, 48, parts);
            Assert.That(parts, Is.EquivalentTo(Dressed(world)));
        }

        [Test]
        public void AnEditFarAwayChangesNothingHere()
        {
            var world = new WorldData(7);
            Raise(world, -30, 30, 0, 30, 7);
            List<Crag> before = Dressed(world);
            Raise(world, 90, 120, 90, 120, 9);
            Assert.That(Dressed(world), Is.EqualTo(before));
        }

        [Test]
        public void AStrokeThatTakesTheWallAwayTakesItsRocks()
        {
            var world = new WorldData(7);
            Raise(world, -30, 30, 0, 30, 7);
            Dressed(world);
            Raise(world, -30, 30, 0, 30, 0);
            Assert.That(Dressed(world), Is.Empty);
        }

        [Test]
        public void RocksStandClearOfCabinsAndEachOther()
        {
            var world = new WorldData(7);
            world.Cabins.Add(new Cabin { X = 0, Z = 0 });
            Assert.That(ThingRules.Of(ThingKind.Boulder).Fits(world, 2, 2, 0, 5, out _), Is.False);
            Assert.That(ThingRules.Of(ThingKind.Boulder).Fits(world, 20, 20, 0, 5, out Thing first), Is.True);
            world.Things.Add(first);
            Assert.That(ThingRules.Of(ThingKind.Rock).Fits(world, 20.5f, 20, 0, 5, out _), Is.False);
            Assert.That(ThingRules.Of(first.Kind).Clears(first, 20, 20, 0), Is.True);
        }

        [Test]
        public void TheWalkerIsPushedOutOfABoulder()
        {
            var world = new WorldData(7);
            Assert.That(ThingRules.Of(ThingKind.Boulder).Fits(world, 20, 20, 0, 5, out Thing stone), Is.True);
            world.Things.Add(stone);
            float x = 20.3f, z = 20f;
            new CliffWalls(world).Push(ref x, ref z, world.Height(x, z), .3f);
            Assert.That(x, Is.GreaterThan(21f));
        }

        [Test]
        public void EveryShapeIsMadeWhole()
        {
            foreach (RockFamily family in new[] { RockFamily.Pebble, RockFamily.Small, RockFamily.Rock, RockFamily.Great, RockFamily.Stack, RockFamily.Buttress })
                for (int i = 0; i < RockShapes.Variants(family); i++)
                {
                    RockMesh mesh = RockShapes.Get(family, i);
                    Assert.That(mesh.Triangles.Length, Is.GreaterThan(60), $"{family} {i}");
                    foreach (Vector3 p in mesh.Points)
                        Assert.That(p.sqrMagnitude, Is.LessThan(9f), $"{family} {i}");
                }
        }

        [Test]
        public void ShapedSteepLandIsAWallWhereNothingGrows()
        {
            var world = new WorldData(7);
            Raise(world, -30, 30, 0, 30, 7);
            int wall = 0;
            for (float z = -2f; z <= 2f; z += .25f)
                if (world.OnWall(0, z)) wall++;
            Assert.That(wall, Is.GreaterThan(3));
            Assert.That(world.OnWall(0, 15), Is.False);
        }

        [Test]
        public void WithoutShapedLandOnlyThePaintedBandIsAWall()
        {
            var world = new WorldData(7);
            for (int z = -10; z < 10; z++)
            for (int x = -10; x < 10; x++)
                world.Maps[(int)Layer.Cliff][WorldData.Cell(x + 192, z + 192)] = 255;
            int steepYetGrown = 0;
            for (float z = -20f; z <= 20f; z += .5f)
            for (float x = -20f; x <= 20f; x += .5f)
            {
                float paint = world.CliffAt(x, z);
                Assert.That(world.OnWall(x, z), Is.EqualTo(paint > .3f && paint < .72f));
                if (!world.OnWall(x, z) && Mathf.Abs(world.Height(x + .75f, z) - world.Height(x - .75f, z)) > 1.3f) steepYetGrown++;
            }
            Assert.That(steepYetGrown, Is.GreaterThan(0));
        }

        [Test]
        public void ABoatKeepsClearOfARockPlacedBeforeIt()
        {
            var world = new WorldData(7);
            for (int i = 0; i < world.Maps[(int)Layer.Sea].Length; i++) world.Maps[(int)Layer.Sea][i] = 255;
            world.Coast.Dirty();
            Assert.That(Things.Boat(world, 0, 0, 0, out Thing free), Is.True);
            var rock = new Thing { Kind = ThingKind.SeaStack, X = free.X, Z = free.Z, Size = 1f };
            world.Things.Add(rock);
            Assert.That(Things.Boat(world, rock.X, rock.Z, 0, out Thing boat), Is.True);
            Assert.That(new Vector2(boat.X - rock.X, boat.Z - rock.Z).magnitude, Is.GreaterThan(Cliffs.Radius(rock)));
        }

        private static string N(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>Writes a scene for tools/look/cliffs.html: real heights, real placement, real shapes.</summary>
        [Test, Explicit]
        public void DumpLookScene()
        {
            var world = new WorldData(7);
            const int size = 72;
            // Sea to the west, a headland of raised land beside it.
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 0; x < WorldData.Size; x++)
                if (x - WorldData.Half < -12 + 5 * Mathf.Sin((z - WorldData.Half) * .09f))
                    world.Maps[(int)Layer.Sea][WorldData.Cell(x, z)] = 255;
            world.Coast.Dirty();
            for (int z = -10; z < 34; z++)
            for (int x = -16; x < 26; x++)
            {
                float edge = Mathf.Sqrt((x - 6) * (x - 6) / 1.4f + (z - 12) * (z - 12)) + 2.5f * Mathf.Sin(x * .31f) + 2f * Mathf.Sin(z * .43f);
                world.Land[WorldData.Cell(x + 192, z + 192)] = (short)(16 * (edge < 17 ? 7.5f : 0));
            }
            // A cove cut into it.
            for (int z = 6; z < 15; z++)
            for (int x = -18; x < -2; x++) world.Land[WorldData.Cell(x + 192, z + 192)] = 0;
            foreach (var (kind, x, z) in new[]
            {
                (ThingKind.SeaStack, -23f, 2f), (ThingKind.SeaStack, -27f, 8f), (ThingKind.Boulder, -15f, -6f), (ThingKind.Rock, -13f, -9f),
                (ThingKind.Rock, -18f, -3f), (ThingKind.Boulder, -20f, 20f)
            })
                if (ThingRules.Of(kind).Fits(world, x, z, 0, (int)(x * 977 + z * 131) & 0xffff, out Thing made))
                    world.Things.Add(made);

            var crags = new List<Crag>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Cliffs.Dress(world, -48, -48, 96, crags);
            double dressed = watch.Elapsed.TotalMilliseconds;
            foreach (Thing t in world.Things) crags.Add(Cliffs.Single(world, t));
            var gather = new RockGather();
            watch.Restart();
            foreach (Crag c in crags) CragGather(gather, c);
            double shaped = watch.Elapsed.TotalMilliseconds;

            // A 96 m square as the game draws it: near, far, and at each quality step.
            var counts = new StringBuilder("// triangles near, far:");
            var measured = new List<Crag>();
            Cliffs.Dress(world, -48, -48, 96, measured);
            for (int quality = 3; quality >= 0; quality--)
            {
                counts.Append(" step ").Append(quality);
                foreach (bool far in new[] { false, true })
                {
                    var at = new RockGather();
                    CragMeshes.Add(at, measured, far, quality);
                    counts.Append(' ').Append(at.Triangles.Count / 3);
                }
            }
            var text = new StringBuilder(counts.Append('\n').ToString());
            text.Append($"// dress {N((float)dressed)} ms, shapes and gather {N((float)shaped)} ms, {crags.Count} rocks, {gather.Triangles.Count / 3} triangles\n");
            var v = new StringBuilder();
            for (int i = 0; i < gather.Points.Count; i++)
            {
                Vector3 p = gather.Points[i], n = gather.Normals[i];
                Vector4 a = gather.Paint[i], f = gather.Facets[i], o = gather.Own[i];
                Vector2 uv = gather.Uvs[i];
                foreach (float x in new[] { p.x, p.y, p.z, n.x, n.y, n.z, uv.x, uv.y, a.x, a.y, a.z, a.w, f.x, f.y, f.z, f.w, o.x, o.y, o.z, o.w })
                    v.Append(N(x)).Append(',');
            }
            text.Append("window.ROCKS={v:[").Append(v).Append("],i:[").Append(string.Join(",", gather.Triangles)).Append("]};\n");
            var h = new StringBuilder();
            for (int z = -size / 2; z <= size / 2; z++)
            for (int x = -size / 2; x <= size / 2; x++)
                h.Append(N(world.Height(x, z))).Append(',').Append(N(world.Shore(x, z))).Append(',');
            text.Append($"window.LAND={{size:{size},h:[").Append(h).Append("]};\n");
            Directory.CreateDirectory("/storage/tmp-wildbrush/cliffs");
            File.WriteAllText("/storage/tmp-wildbrush/cliffs/scene.js", text.ToString());
        }

        private static void CragGather(RockGather into, in Crag c) => CragMeshes.Add(into, c, false);
    }
}
