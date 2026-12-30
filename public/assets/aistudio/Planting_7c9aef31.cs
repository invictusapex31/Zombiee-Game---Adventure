// Placing a single tree, bush or plant. after Shadeland (MIT), src/ui/editor.js (place, room, scatter)
using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// Single plants: how big, how close and of which sort the next one is, where one may stand, and the
    /// painted card each shows. A placed plant is a <see cref="Thing"/>; its seed gives it its own turn of
    /// colour and shape, and the seed's last three bits are its sort.
    /// </summary>
    public static class Planting
    {
        /// <summary>The share of two feet that may not overlap when the player picks the spot.</summary>
        private const float Crowd = .35f;
        /// <summary>Metres for the natural size: a tree's height, a bush's width, a plant's height.</summary>
        private const float TreeHigh = 12f, BushWide = 2.2f, PlantHigh = .8f;
        /// <summary>How many pictures of pines, and after them of birches, are painted.</summary>
        public const int PineLooks = 10, BirchLooks = 2;

        private static readonly string[][] sorts =
        {
            new[] { "mixed", "pine", "birch" },
            new[] { "mixed", "red", "green", "gold" },
            new[] { "mixed", "fern", "tall grass", "flowers" }
        };

        private static readonly float[] size = { .5f, .5f, .4f };
        private static readonly int[] sort = new int[3];
        private static float density = .5f;

        /// <summary>Why the last one found no place.</summary>
        internal static string Why = "no room here";

        public static bool Is(ThingKind kind) => kind == ThingKind.Tree || kind == ThingKind.Bush || kind == ThingKind.Plant;

        private static int Row(ThingKind kind) => kind - ThingKind.Tree;

        /// <summary>The size slider of this kind, 0 to 1.</summary>
        public static float GetSize(ThingKind kind) => size[Row(kind)];
        public static void SetSize(ThingKind kind, float value) => size[Row(kind)] = Math.Max(0f, Math.Min(1f, value));

        /// <summary>How close a drag sets them, 0 to 1.</summary>
        public static float Density
        {
            get => density;
            set => density = Math.Max(0f, Math.Min(1f, value));
        }

        public static IReadOnlyList<string> Sorts(ThingKind kind) => sorts[Row(kind)];
        /// <summary>0 is a mix of all.</summary>
        public static int GetSort(ThingKind kind) => sort[Row(kind)];
        public static void SetSort(ThingKind kind, int value) =>
            sort[Row(kind)] = ((value % sorts[Row(kind)].Length) + sorts[Row(kind)].Length) % sorts[Row(kind)].Length;

        public static int SortOf(in Thing thing) => thing.Seed & 7;

        private static float Range(ThingKind kind, float at)
        {
            (float low, float high) = kind == ThingKind.Tree ? (.35f, 1.6f) : kind == ThingKind.Bush ? (.4f, 1.7f) : (.5f, 2f);
            return low + (high - low) * at;
        }

        /// <summary>The size in metres the slider now stands for.</summary>
        public static float Metres(ThingKind kind) =>
            Range(kind, size[Row(kind)]) * (kind == ThingKind.Tree ? TreeHigh : kind == ThingKind.Bush ? BushWide : PlantHigh);

        /// <summary>The ground one keeps for itself, in metres, for each unit of its size.</summary>
        private static float Foot(ThingKind kind) => kind == ThingKind.Tree ? 1.4f : kind == ThingKind.Bush ? 1f : .36f;

        /// <summary>The ring under the pointer, and how far round it a drag scatters.</summary>
        public static float Spread(ThingKind kind) => Math.Max(2.5f, Math.Min(14f, Foot(kind) * Range(kind, size[Row(kind)]) * 6f));

        /// <summary>How far apart, in shared feet, a drag sets them.</summary>
        private static float Spacing => 3.4f + (1.08f - 3.4f) * density;

        /// <summary>
        /// May one stand here, and how big? A click may crowd its neighbours and settle for a smaller size;
        /// a drag asks for the whole size, farther apart.
        /// </summary>
        private static bool Try(WorldData world, ThingKind kind, float x, float z, float turn, int seed, bool click, out Thing made)
        {
            made = default;
            Why = "needs dry land";
            if (x * x + z * z > (WorldData.WalkRadius + 5f) * (WorldData.WalkRadius + 5f)) return false;
            if (world.Shore(x, z) > -1f || world.Height(x, z) < WorldData.WaterLevel + .25f || world.OnWall(x, z)) return false;
            Why = "no room here";
            float want = Range(kind, size[Row(kind)]) * (.85f + .3f * (float)Hash.Seeded(seed).Add("size").Unit);
            want = Math.Max(Things.SmallestSize, Math.Min(Things.LargestSize, want));
            float foot = Foot(kind), fit = want, gap = click ? Crowd : Spacing;
            if (!Scatter.Clear(world, x, z, kind == ThingKind.Plant ? .2f : .8f)) return false;
            foreach (Thing other in world.Things)
            {
                if (!Is(other.Kind)) continue;
                float theirs = other.Size * Foot(other.Kind);
                // What is much smaller never stands in the way.
                if (theirs < fit * foot * .35f) continue;
                float dx = other.X - x, dz = other.Z - z, d = dx * dx + dz * dz;
                float near = (fit * foot + theirs) * (other.Kind == kind ? gap : click ? Crowd : 1f);
                if (d >= near * near) continue;
                fit = ((float)Math.Sqrt(d) / (other.Kind == kind ? gap : click ? Crowd : 1f) - theirs) / foot;
                if (fit < Range(kind, 0f) * .85f) return false;
            }
            if (!click && fit < want) return false;
            // Room beside the woods the brushes grew: no trunk in a trunk.
            if (kind == ThingKind.Tree)
            {
                var wild = new List<Plant>();
                Scatter.Trees(world, x - 3f, z - 3f, 6f, wild);
                foreach (Plant tree in wild)
                    if ((tree.X - x) * (tree.X - x) + (tree.Z - z) * (tree.Z - z) < 1f)
                        return false;
            }
            int of = sorts[Row(kind)].Length - 1, chosen = sort[Row(kind)];
            if (chosen == 0)
            {
                float pick = (float)Hash.Seeded(seed).Add("sort").Unit;
                // A mixed wood is mostly pine.
                chosen = kind == ThingKind.Tree ? (pick < .75f ? 1 : 2) : 1 + Math.Min(of - 1, (int)(pick * of));
            }
            made = new Thing
            {
                Kind = kind, X = x, Z = z, Seed = (seed & ~7) | chosen, Size = fit,
                Yaw = ((float)Hash.Seeded(seed).Add("turn").Unit * 360f + turn + 360f) % 360f
            };
            return true;
        }

        internal static bool Click(WorldData world, ThingKind kind, float x, float z, float turn, int seed, out Thing made) =>
            Try(world, kind, x, z, turn, seed, true, out made);

        /// <summary>One dab of a drag: a few tries round the pointer.</summary>
        internal static void Drag(Dab dab, ThingKind kind, ref Area area)
        {
            WorldData world = dab.World;
            float spread = Spread(kind);
            int tries = 3 + (int)(density * 9f);
            for (int i = 0; i < tries && world.Things.Count < Things.Most; i++)
            {
                var roll = Hash.Seeded(world.Seed).Add("strew").Add(dab.X).Add(dab.Z).Add((float)i);
                float far = (float)Math.Sqrt(roll.Add("far").Unit) * spread;
                // A way round the circle without the machine's own sine: every machine agrees.
                float ux = (float)roll.Add("x").Unit * 2f - 1f, uz = (float)roll.Add("z").Unit * 2f - 1f;
                float length = (float)Math.Sqrt(ux * ux + uz * uz);
                if (length < 1e-3f) continue;
                float x = dab.X + ux / length * far, z = dab.Z + uz / length * far;
                var seed = (int)(roll.Add("seed").Unit * int.MaxValue);
                if (!Try(world, kind, x, z, dab.Painting.Turn, seed, false, out Thing made)) continue;
                dab.Painting.Add(made);
                area.Add(Area.Around(x, z, ThingRules.Of(kind).Reach(made)));
            }
        }

        /// <summary>The painted card of a placed plant; false where the land has since left no room for it.</summary>
        private static bool Card(WorldData world, in Thing thing, out Plant plant)
        {
            plant = default;
            float ground = world.Height(thing.X, thing.Z);
            if (ground < WorldData.WaterLevel + .1f || !Scatter.Clear(world, thing.X, thing.Z, 0f)) return false;
            var r = new Lcg((thing.Seed >> 3) % 2000000 + 1);
            r.Next();
            float big = thing.Size, height, width, sink;
            PlantKind kind;
            int look, which = SortOf(thing);
            float red = 1f, green = 1f, blue = 1f;
            if (thing.Kind == ThingKind.Tree)
            {
                kind = PlantKind.Pine;
                bool birch = which == 2;
                look = birch ? PineLooks + (int)(r.Next() * BirchLooks) : (int)(r.Next() * PineLooks);
                // A birch is the lower tree, round in the crown.
                height = (birch ? TreeHigh * .64f : TreeHigh) * big;
                width = height * (birch ? .62f : .417f) * r.Range(.9f, 1.15f);
                sink = .3f;
                red = r.Range(.85f, 1.1f);
                green = r.Range(.9f, 1.12f);
                blue = r.Range(.9f, 1.08f);
            }
            else if (thing.Kind == ThingKind.Bush)
            {
                kind = PlantKind.Bush;
                look = Math.Max(0, which - 1);
                width = BushWide * big;
                height = width * .68f;
                sink = .08f;
                red = r.Range(.88f, 1.1f);
                green = r.Range(.9f, 1.1f);
                blue = r.Range(.9f, 1.1f);
            }
            else if (which == 2)
            {
                // Takes the colour of the ground under it, as the meadow's grass does.
                kind = PlantKind.Grass;
                look = (int)(r.Next() * 4);
                height = PlantHigh * 1.25f * big;
                width = height * r.Range(1f, 1.5f);
                sink = .06f;
            }
            else
            {
                bool flowers = which == 3;
                kind = flowers ? PlantKind.Flower : PlantKind.Fern;
                look = flowers ? 0 : (int)(r.Next() * 2);
                height = PlantHigh * big * (flowers ? .85f : 1f);
                width = height * (flowers ? 1.15f : 1.8f);
                sink = .06f;
                if (!flowers)
                {
                    red = r.Range(.75f, 1.1f);
                    green = r.Range(.8f, 1.1f);
                    blue = r.Range(.85f, 1.1f);
                }
            }
            long id = (1L << 60) ^ ((long)thing.Seed << 24) ^ ((long)(int)(thing.X * 16f) << 12) ^ (long)(int)(thing.Z * 16f);
            plant = new Plant
            {
                Kind = kind, Look = look, X = thing.X, Y = ground - sink, Z = thing.Z, Width = width, Height = height,
                Yaw = thing.Yaw / 360f - .5f, R = red, G = green, B = blue, Id = id
            };
            return true;
        }

        /// <summary>The placed plants standing in this square: the trees, or everything lower.</summary>
        internal static void Stand(WorldData world, bool trees, float x0, float z0, float size_, List<Plant> into)
        {
            foreach (Thing t in world.Things)
                if (Is(t.Kind) && (t.Kind == ThingKind.Tree) == trees && t.X >= x0 && t.X < x0 + size_ && t.Z >= z0 && t.Z < z0 + size_
                    && Card(world, t, out Plant plant))
                    into.Add(plant);
        }
    }

    internal abstract class PlantingRule : ThingRule
    {
        public override string Refusal => Planting.Why;
        public override float Ring => Planting.Spread(Kind);

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made) =>
            Planting.Click(world, Kind, x, z, turn, seed, out made);
    }

    internal sealed class TreeRule : PlantingRule
    {
        public override ThingKind Kind => ThingKind.Tree;
    }

    internal sealed class BushRule : PlantingRule
    {
        public override ThingKind Kind => ThingKind.Bush;
    }

    internal sealed class PlantRule : PlantingRule
    {
        public override ThingKind Kind => ThingKind.Plant;
    }
}
