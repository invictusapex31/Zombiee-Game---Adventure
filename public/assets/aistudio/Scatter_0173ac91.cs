using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// What grows where. Every plant has a fixed spot on a grid of its kind and is decided by a hash
    /// of the seed and that spot, so painting elsewhere never moves or changes it. The painted brushes'
    /// recipes say how likely each spot is to grow.
    /// </summary>
    public static class Scatter
    {
        private const float FarTreeGap = 5.2f;
        private const float WoodsFrom = WorldData.WalkRadius + 8f;
        public const float WoodsTo = WorldData.WalkRadius + 115f;

        private const int RedBush = 0, GreenBush = 1, GoldBush = 2;
        /// <summary>Trees and flowers need more than a trace of paint.</summary>
        private const float Trace = .05f;
        private const float WaterProbe = 2f;

        private struct Spot
        {
            public float X, Z;
            public long Id;
            private ulong state;

            public static Spot At(int seed, int kind, int gx, int gz, float gap)
            {
                var s = new Spot { Id = ((long)kind << 48) ^ ((long)(gx + 100000) << 24) ^ (uint)(gz + 100000) };
                s.state = (ulong)s.Id * 0x9E3779B97F4A7C15UL ^ (ulong)(seed + 1) * 0xBF58476D1CE4E5B9UL;
                s.X = (gx + .5f + (s.Next() - .5f) * .95f) * gap;
                s.Z = (gz + .5f + (s.Next() - .5f) * .95f) * gap;
                return s;
            }

            public float Next()
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return (uint)((z ^ (z >> 31)) >> 40) / 16777216f;
            }

            public float Range(float a, float b) => a + (b - a) * Next();
        }

        /// <summary>One brush's say about one grid of spots.</summary>
        private readonly struct Part
        {
            public readonly PaintLayer Layer;
            public readonly Growth Growth;

            public Part(PaintLayer layer, Growth growth)
            {
                Layer = layer;
                Growth = growth;
            }
        }

        /// <summary>
        /// The spots of one kind at one spacing. Brushes that ask for the same spacing share them, so
        /// that their chances add up instead of standing two plants on one place.
        /// </summary>
        private sealed class Grid
        {
            public int Number;
            public float Gap;
            /// <summary>The kind's own grid, where things also grow unpainted.</summary>
            public bool Own;
            public readonly List<Part> Parts = new List<Part>();
        }

        /// <summary>What the brushes together make of one spot.</summary>
        private struct Mix
        {
            public float Chance, Strongest, Gold;
            // Kept as a product and a rest: rounding the first product by itself would move heights by a hair.
            public float Tall, TallBy, TallRest;
            /// <summary>The growth with the largest say: it gives the size, the looks and the limits.</summary>
            public Growth Lead;
        }

        /// <summary>The grids of a kind that matter in this square: the kind's own first.</summary>
        private static List<Grid> Grids(WorldData world, GrowKind kind, float x0, float z0, float size)
        {
            KindRules rules = KindRules.Of(kind);
            var own = new Grid { Number = rules.Grid, Gap = rules.Spacing, Own = true };
            var grids = new List<Grid> { own };
            float reach = KindRules.Of(GrowKind.Pine).Spacing * 2f;
            foreach (PaintLayer layer in world.Painted)
            {
                if (layer.Recipe == null) continue;
                foreach (Growth growth in layer.Recipe.Grows)
                {
                    if (growth.Kind != kind) continue;
                    float spare = reach + growth.Spacing;
                    if (!layer.Touches(x0 - spare, z0 - spare, x0 + size + spare, z0 + size + spare)) continue;
                    int centimetres = (int)Math.Round(growth.Spacing * 100f);
                    int number = centimetres == (int)Math.Round(rules.Spacing * 100f) ? rules.Grid : rules.Grid | centimetres << 4;
                    Grid grid = grids.Find(g => g.Number == number);
                    if (grid == null) grids.Add(grid = new Grid { Number = number, Gap = centimetres / 100f });
                    grid.Parts.Add(new Part(layer, growth));
                }
            }
            // The order the brushes were first used in must not show.
            foreach (Grid grid in grids) grid.Parts.Sort((a, b) => string.CompareOrdinal(a.Layer.Id, b.Layer.Id));
            if (grids.Count > 1) grids.Sort((a, b) => a.Number.CompareTo(b.Number));
            return grids;
        }

        private static Mix Weigh(WorldData world, Grid grid, float x, float z, float least, float drift)
        {
            var mix = new Mix();
            float say = float.MinValue;
            foreach (Part part in grid.Parts)
            {
                float strength = part.Layer.Sample(x, z) / 255f;
                if (strength <= least) continue;
                Growth g = part.Growth;
                if (!Fits(world, g, x, z)) continue;
                float chance = strength * (g.Density + g.Clump * drift);
                mix.Chance += chance;
                mix.Gold += strength * g.Gold;
                if (g.Taller != 0f && mix.TallBy == 0f)
                {
                    mix.Tall = strength;
                    mix.TallBy = g.Taller;
                }
                else mix.TallRest += strength * g.Taller;
                mix.Strongest = Math.Max(mix.Strongest, strength);
                if (chance > say)
                {
                    say = chance;
                    mix.Lead = g;
                }
            }
            return mix;
        }

        /// <summary>The limits a recipe may set beyond dry ground and room beside cabins.</summary>
        private static bool Fits(WorldData world, Growth g, float x, float z)
        {
            if (g.HeightMax < Growth.Never && world.Height(x, z) > WorldData.WaterLevel + g.HeightMax) return false;
            if (g.SlopeMin > 0f || g.SlopeMax < Growth.Never)
            {
                float dx = world.Height(x + .5f, z) - world.Height(x - .5f, z), dz = world.Height(x, z + .5f) - world.Height(x, z - .5f);
                float slope = (float)Math.Sqrt(dx * dx + dz * dz);
                if (slope < g.SlopeMin || slope > g.SlopeMax) return false;
            }
            if (g.WaterMin > 0f && WaterWithin(world, x, z, g.WaterMin)) return false;
            if (g.WaterMax < Growth.Never && !WaterWithin(world, x, z, g.WaterMax)) return false;
            if (g.CabinMax < Growth.Never && Clear(world, x, z, g.CabinMax)) return false;
            return true;
        }

        private static bool WaterWithin(WorldData world, float x, float z, float far)
        {
            if (world.Underwater(x, z)) return true;
            for (float r = Math.Min(WaterProbe, far);; r = Math.Min(far, r + WaterProbe))
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    if (world.Underwater(x + (float)Math.Sin(a) * r, z + (float)Math.Cos(a) * r)) return true;
                }
                if (r >= far) return false;
            }
        }

        private static int Pick(int[] looks, float r) => looks[Math.Min(looks.Length - 1, (int)(r * looks.Length))];

        /// <summary>Spots of one grid whose cell starts inside the square.</summary>
        private static IEnumerable<Spot> Spots(int seed, int kind, float gap, float x0, float z0, float size)
        {
            int fromX = (int)Math.Ceiling(x0 / gap), toX = (int)Math.Ceiling((x0 + size) / gap);
            int fromZ = (int)Math.Ceiling(z0 / gap), toZ = (int)Math.Ceiling((z0 + size) / gap);
            for (int gz = fromZ; gz < toZ; gz++)
            for (int gx = fromX; gx < toX; gx++)
                yield return Spot.At(seed, kind, gx, gz, gap);
        }

        /// <summary>Is there room beside the cabins? Distance in metres from the nearest one's walls.</summary>
        internal static bool Clear(WorldData world, float x, float z, float margin)
        {
            foreach (Cabin c in world.Cabins)
            {
                float dx = x - c.X, dz = z - c.Z;
                if (dx * dx + dz * dz > (margin + 6f) * (margin + 6f)) continue;
                double turn = c.Yaw * Math.PI / 180;
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                float lx = dx * cos - dz * sin, lz = dx * sin + dz * cos;
                if (Math.Abs(lx) < 3.6f + margin && lz > -5.2f - margin && lz < 2.6f + margin) return false;
            }
            foreach (Thing t in world.Things)
                if (!Planting.Is(t.Kind) && ThingRules.Of(t.Kind).Clears(t, x, z, margin))
                    return false;
            return true;
        }

        /// <summary>Sand reaches this many metres inland from the sea; only dune grass grows on the upper part.</summary>
        private const float Sand = 7f, BareSand = 4.5f, Dunes = 11.5f;

        private static bool Dry(WorldData world, float x, float z, float above, out float height, float sand = Sand)
        {
            height = 0f;
            // Painted ground has its say: nothing on sand and bare rock, meadow down to the water.
            if (!Shaping.Grows(world, x, z)) return false;
            if (Shaping.Meadow(world, x, z)) sand = Math.Min(sand, 1f);
            if (-world.Shore(x, z) < sand || world.OnWall(x, z)) return false;
            height = world.Height(x, z);
            return height > WorldData.WaterLevel + above;
        }

        private static Plant Make(PlantKind kind, int look, in Spot s, float y, float width, float height) =>
            new Plant { Kind = kind, Look = look, X = s.X, Y = y, Z = s.Z, Width = width, Height = height, R = 1, G = 1, B = 1, Id = s.Id };

        /// <summary>Painted pines.</summary>
        public static void Trees(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            foreach (Grid grid in Grids(world, GrowKind.Pine, x0, z0, size))
            {
                if (grid.Parts.Count == 0) continue;
                foreach (Spot spot in Spots(world.Seed, grid.Number, grid.Gap, x0, z0, size))
                {
                    Spot s = spot;
                    if (s.X * s.X + s.Z * s.Z >= WoodsFrom * WoodsFrom) continue;
                    Mix mix = Weigh(world, grid, s.X, s.Z, Trace, Drift(world, grid, s.X, s.Z));
                    Growth g = mix.Lead;
                    if (g == null || s.Next() > mix.Chance) continue;
                    if (!Dry(world, s.X, s.Z, g.HeightMin, out float y) || !Clear(world, s.X, s.Z, g.CabinMin)) continue;
                    into.Add(Pine(ref s, y, g));
                }
            }
            Planting.Stand(world, true, x0, z0, size, into);
        }

        /// <summary>The woods around the walking ground, which frame the meadow and are never painted.</summary>
        public static void FarTrees(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            var usual = new Growth(GrowKind.Pine, 0f);
            foreach (Spot spot in Spots(world.Seed, 8, FarTreeGap, x0, z0, size))
            {
                Spot s = spot;
                float r = (float)Math.Sqrt(s.X * s.X + s.Z * s.Z);
                if (r < WoodsFrom || r > WoodsTo) continue;
                float patch = Noise.Value(s.X * .045f + world.Seed % 31, s.Z * .045f);
                if (s.Next() > .15f + patch * 1.15f * Noise.Smooth(WoodsFrom, WoodsFrom + 25, r)) continue;
                if (world.Shore(s.X, s.Z) > -10f || !Dry(world, s.X, s.Z, usual.HeightMin, out float y)) continue;
                into.Add(Pine(ref s, y, usual));
            }
        }

        private static Plant Pine(ref Spot s, float ground, Growth g)
        {
            float h = s.Range(g.SizeMin, g.SizeMax) * (s.Next() < .18f ? .55f : 1f);
            int look = Pick(g.Looks, s.Next());
            Plant p = Make(PlantKind.Pine, look, s, ground - .3f, h * .417f * s.Range(.9f, 1.15f), h);
            p.R = s.Range(.85f, 1.1f);
            p.G = s.Range(.9f, 1.12f);
            p.B = s.Range(.9f, 1.08f);
            return p;
        }

        /// <summary>Flowers and such gather in drifts.</summary>
        private static float Drift(WorldData world, Grid grid, float x, float z)
        {
            foreach (Part part in grid.Parts)
                if (part.Growth.Clump > 0f)
                    return Noise.Smooth(.45f, .65f, Noise.Value(x * .22f + world.Seed % 53, z * .22f));
            return 0f;
        }

        /// <summary>Bushes, ferns and flowers.</summary>
        public static void Plants(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            Bushes(world, x0, z0, size, into);
            Ferns(world, x0, z0, size, into);
            Flowers(world, x0, z0, size, into);
            Planting.Stand(world, false, x0, z0, size, into);
        }

        private static void Bushes(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            KindRules rules = KindRules.Of(GrowKind.Bush);
            var usual = new Growth(GrowKind.Bush, 0f);
            foreach (Grid grid in Grids(world, GrowKind.Bush, x0, z0, size))
            foreach (Spot spot in Spots(world.Seed, grid.Number, grid.Gap, x0, z0, size))
            {
                Spot s = spot;
                Mix mix = Weigh(world, grid, s.X, s.Z, 0f, Drift(world, grid, s.X, s.Z));
                Growth g = mix.Lead ?? usual;
                if (s.Next() > mix.Chance + (grid.Own ? rules.Wild : 0f)) continue;
                if (!Dry(world, s.X, s.Z, g.HeightMin, out float y) || !Clear(world, s.X, s.Z, g.CabinMin)) continue;
                float kind = s.Next();
                int look = kind < .16f ? RedBush : kind < .2f + mix.Gold ? GoldBush : GreenBush;
                if (Array.IndexOf(g.Looks, look) < 0) look = Pick(g.Looks, kind);
                float w = s.Range(g.SizeMin, g.SizeMax);
                into.Add(Make(PlantKind.Bush, look, s, y - .08f, w, w * .68f));
            }
        }

        private static void Ferns(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            KindRules rules = KindRules.Of(GrowKind.Fern);
            var usual = new Growth(GrowKind.Fern, 0f);
            foreach (Grid grid in Grids(world, GrowKind.Fern, x0, z0, size))
            foreach (Spot spot in Spots(world.Seed, grid.Number, grid.Gap, x0, z0, size))
            {
                Spot s = spot;
                Mix mix = Weigh(world, grid, s.X, s.Z, 0f, Drift(world, grid, s.X, s.Z));
                Growth g = mix.Lead ?? usual;
                if (s.Next() > mix.Chance + (grid.Own ? rules.Wild : 0f)) continue;
                if (!Dry(world, s.X, s.Z, g.HeightMin, out float y) || !Clear(world, s.X, s.Z, g.CabinMin)) continue;
                float h = s.Range(g.SizeMin, g.SizeMax);
                Plant p = Make(PlantKind.Fern, Pick(g.Looks, s.Next()), s, y - .06f, h * 1.8f, h);
                p.R = s.Range(.75f, 1.1f);
                p.G = s.Range(.8f, 1.1f);
                p.B = s.Range(.85f, 1.1f);
                into.Add(p);
            }
        }

        private static void Flowers(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            foreach (Grid grid in Grids(world, GrowKind.Flower, x0, z0, size))
            {
                if (grid.Parts.Count == 0) continue;
                foreach (Spot spot in Spots(world.Seed, grid.Number, grid.Gap, x0, z0, size))
                {
                    Spot s = spot;
                    Mix mix = Weigh(world, grid, s.X, s.Z, Trace, Drift(world, grid, s.X, s.Z));
                    Growth g = mix.Lead;
                    if (g == null || s.Next() > mix.Chance) continue;
                    if (!Dry(world, s.X, s.Z, g.HeightMin, out float y) || !Clear(world, s.X, s.Z, g.CabinMin)) continue;
                    float h = s.Range(g.SizeMin, g.SizeMax);
                    into.Add(Make(PlantKind.Flower, g.Looks[0], s, y - .06f, h * 1.15f, h));
                }
            }
        }

        /// <summary>Grass clumps, everywhere it is dry; brushes thicken, thin or lengthen it.</summary>
        public static void Grass(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            KindRules rules = KindRules.Of(GrowKind.Grass);
            foreach (Grid grid in Grids(world, GrowKind.Grass, x0, z0, size))
            foreach (Spot spot in Spots(world.Seed, grid.Number, grid.Gap, x0, z0, size))
            {
                Spot s = spot;
                float patch = .5f + .5f * (float)(Math.Sin(s.X * .5 + Math.Cos(s.Z * .6) * 2) * Math.Cos(s.Z * .45 + s.X * .1));
                Mix mix = Weigh(world, grid, s.X, s.Z, 0f, 0f);
                float inland = -world.Shore(s.X, s.Z);
                bool dune = inland < Dunes + patch * 3f && mix.Chance < .25f && !Shaping.Meadow(world, s.X, s.Z);
                // Dune grass stands in tufts with sand between them.
                if (s.Next() > (dune ? Noise.Smooth(.36f, .66f, Noise.Value(s.X * .4f, s.Z * .4f)) * .95f + mix.Chance : .3f + patch * .7f + mix.Chance)) continue;
                if (!Dry(world, s.X, s.Z, rules.AboveWater, out float y, BareSand) || !Clear(world, s.X, s.Z, rules.FromCabin)) continue;
                float h = (.2f + .5f * patch + mix.Tall * mix.TallBy + mix.TallRest) * s.Range(.65f, 1.25f);
                if (dune) h = s.Range(.35f, .85f);
                Plant p = Make(PlantKind.Grass, (int)(s.Next() * rules.Looks), s, y - .06f, s.Range(.9f, 1.6f), h);
                p.Yaw = s.Range(-.5f, .5f);
                if (inland < Dunes + 5f)
                {
                    // Pale gold, the colour of grass that stands in salt wind.
                    p.R = 2.3f;
                    p.G = 1.45f;
                    p.B = .8f;
                }
                into.Add(p);
            }
        }

        public static void Rocks(WorldData world, float x0, float z0, float size, List<Rock> into)
        {
            var usual = new Growth(GrowKind.Rock, 0f);
            foreach (Grid grid in Grids(world, GrowKind.Rock, x0, z0, size))
            foreach (Spot spot in Spots(world.Seed, grid.Number, grid.Gap, x0, z0, size))
            {
                Spot s = spot;
                Mix mix = Weigh(world, grid, s.X, s.Z, 0f, Drift(world, grid, s.X, s.Z));
                Growth g = mix.Lead ?? usual;
                // A few stones also lie along the water.
                float water = grid.Own ? world.Sample(Layer.Water, s.X, s.Z) / 255f : 0f;
                float chance = mix.Chance + (water > .08f && water < .6f ? .12f : 0f);
                // Rocks that fell from a cliff lie at its foot.
                bool fallen = false;
                if (grid.Own)
                {
                    float foot = world.CliffAt(s.X, s.Z);
                    fallen = foot > .1f && foot <= .34f;
                    if (fallen) chance += .35f;
                }
                if (chance <= 0f || s.Next() > chance) continue;
                if (!Clear(world, s.X, s.Z, g.CabinMin) || world.OnWall(s.X, s.Z)) continue;
                float big = mix.Strongest > .3f && s.Next() < .18f ? s.Range(g.BigMin, g.BigMax) : s.Range(g.SizeMin, g.SizeMax);
                if (fallen) big *= 2.1f;
                float tall = big * s.Range(.55f, .75f);
                float ground = world.Height(s.X, s.Z);
                if (g.HeightMin > usual.HeightMin && ground <= WorldData.WaterLevel + g.HeightMin) continue;
                float y = Math.Max(ground, WorldData.WaterLevel);
                into.Add(new Rock { X = s.X, Y = y + tall * .12f, Z = s.Z, Sx = big, Sy = tall, Sz = big * .8f, R = .44f, G = .40f, B = .50f, Turn = s.Range(0, 6.28f) });
            }
        }
    }
}
