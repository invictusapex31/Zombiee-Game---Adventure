// after Shadeland (MIT), src/props/beach.js and src/world/scatter.js (the finds of the shore: shells, snails, starfish,
// pebbles, driftwood, seaweed). Our own rules: where they may lie, and the look is in Scenery/BeachModels.cs.
using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>What lies on the beach. Shell and driftwood can also be placed one by one, see <see cref="ThingKind"/>.</summary>
    public enum FindKind { Shell, Snail, Starfish, Pebble, Driftwood, Seaweed }

    /// <summary>One find on the sand or in the shallows. No Unity types: the look is made from this in Scenery.</summary>
    public struct Find
    {
        public FindKind Kind;
        public float X, Z;
        /// <summary>Metres: the width of a shell, a pebble or seaweed, the length of driftwood.</summary>
        public float Size;
        /// <summary>Degrees, the way it lies.</summary>
        public float Turn;
        /// <summary>0 to 1: nudges its colour within its kind.</summary>
        public float Tint;
        /// <summary>Which of the three shapes of its kind, 0 to 2.</summary>
        public int Variant;
    }

    /// <summary>
    /// The finds of a world. Each square of a grid on the walkable ground decides from the seed alone whether a find
    /// lies there, so painting somewhere else never moves or changes one. Finds gather near the last wave line.
    /// </summary>
    public static class BeachFinds
    {
        /// <summary>Metres: deeper sea has no finds; shallower sea may.</summary>
        public const float MaxDepth = .4f;
        /// <summary>Metres above the water level where the last wave leaves its line, and how far either side it reaches.</summary>
        public const float WaveLine = .44f, WaveReach = .2f;
        /// <summary>Metres: the side of one square of the group search, and how far from its centre a group's finds lie.</summary>
        public const float GroupSquare = 9f, GroupReach = 1.4f;
        /// <summary>Metres from a cabin, and from the lighthouse rock, that no find lies within.</summary>
        public const float CabinClear = 4f;

        private const float SlopeWave = .5f, SlopeDry = .25f;

        /// <summary>The high-water line itself is strewn thickly: one find in most squares of this side along it.</summary>
        private const float Strand = 1.5f, StrandChance = .85f, StrandReach = .18f;
        /// <summary>Metres a find is set above the ground, so that the coarser ground mesh does not swallow it.</summary>
        public const float Lift = .03f;
        /// <summary>Shells, stones and the like are drawn this much smaller than their size; driftwood is not.</summary>
        public const float Shown = .6f;

        /// <summary>How far above the ground its top stands, by the shapes of Scenery/BeachModels.cs.</summary>
        public static float Top(FindKind kind, float size) =>
            Lift + size * (kind == FindKind.Driftwood ? 1f : Shown) * (kind == FindKind.Shell ? .2f : kind == FindKind.Snail ? .5f : kind == FindKind.Starfish ? .07f
                : kind == FindKind.Pebble ? .5f : kind == FindKind.Driftwood ? .06f : .1f);

        /// <summary>Where a find may lie: on the shallows, on the dry sand or along the wave line.</summary>
        public enum Zone { None, Shallow, Dry, Wave }

        /// <summary>Every find of the walkable ground: groups of finds along the wave line, dry sand and shallows.</summary>
        public static List<Find> All(WorldData world)
        {
            var found = new List<Find>();
            for (int gi = 0; gi < GroupSquares; gi++)
            for (int gk = 0; gk < GroupSquares; gk++)
                Group(world, gi, gk, found, -1f, 0f, 0f);
            for (int i = 0; i < StrandSquares; i++)
            for (int k = 0; k < StrandSquares; k++)
                Washed(world, i, k, found, -1f, 0f, 0f);
            return found;
        }

        /// <summary>The finds within <paramref name="radius"/> metres of (x, z): the same as <see cref="All"/> there, in the same order,
        /// but only the groups that can reach the circle are looked at.</summary>
        public static List<Find> Around(WorldData world, float x, float z, float radius)
        {
            var found = new List<Find>();
            float reach = radius + GroupReach + GroupSquare;
            int i0 = Clamp(Math.Floor((x - reach + WorldData.WalkRadius) / GroupSquare), GroupSquares), i1 = Clamp(Math.Floor((x + reach + WorldData.WalkRadius) / GroupSquare), GroupSquares);
            int k0 = Clamp(Math.Floor((z - reach + WorldData.WalkRadius) / GroupSquare), GroupSquares), k1 = Clamp(Math.Floor((z + reach + WorldData.WalkRadius) / GroupSquare), GroupSquares);
            for (int gi = i0; gi <= i1; gi++)
            for (int gk = k0; gk <= k1; gk++)
                Group(world, gi, gk, found, radius, x, z);
            int a0 = Clamp(Math.Floor((x - radius + WorldData.WalkRadius) / Strand), StrandSquares), a1 = Clamp(Math.Floor((x + radius + WorldData.WalkRadius) / Strand), StrandSquares);
            int b0 = Clamp(Math.Floor((z - radius + WorldData.WalkRadius) / Strand), StrandSquares), b1 = Clamp(Math.Floor((z + radius + WorldData.WalkRadius) / Strand), StrandSquares);
            for (int i = a0; i <= a1; i++)
            for (int k = b0; k <= b1; k++)
                Washed(world, i, k, found, radius, x, z);
            return found;
        }

        /// <summary>Which finds a level of detail keeps: 3 all; 0 only driftwood and shells above 8 cm.</summary>
        public static bool Keeps(FindKind kind, float size, int step)
        {
            switch (step)
            {
                case 0: return kind == FindKind.Driftwood || (kind == FindKind.Shell && size > .08f);
                case 1: return kind != FindKind.Seaweed && !(kind == FindKind.Pebble && size < .08f);
                case 2: return !(kind == FindKind.Pebble && size < .05f);
                default: return true;
            }
        }

        private static int GroupSquares => (int)Math.Ceiling(2 * WorldData.WalkRadius / GroupSquare);

        private static int Clamp(double at, int count) => (int)Math.Max(0, Math.Min(count - 1, at));

        /// <summary>
        /// One group square: a centre on the sand or in the shallows, and 3 to 7 finds round it, the first the largest.
        /// The centre is decided by the ground's shape alone, so painting one spot changes only the find on it.
        /// Adds the finds to <paramref name="found"/>; with a radius, only those within it.
        /// </summary>
        private static void Group(WorldData world, int gi, int gk, List<Find> found, float radius, float x, float z)
        {
            float cx = -WorldData.WalkRadius + (gi + .25f + .5f * Roll(world.Seed, gi, gk, 20)) * GroupSquare;
            float cz = -WorldData.WalkRadius + (gk + .25f + .5f * Roll(world.Seed, gi, gk, 21)) * GroupSquare;
            if (cx * cx + cz * cz >= WorldData.WalkRadius * WorldData.WalkRadius) return;
            Zone zone = GeometryZone(world, cx, cz);
            if (zone == Zone.None || Roll(world.Seed, gi, gk, 22) >= GroupChance(zone)) return;
            int count = 3 + (int)(5f * Roll(world.Seed, gi, gk, 23));
            for (int m = 0; m < count; m++)
            {
                float angle = Roll(world.Seed, gi, gk * 16 + m, 24) * (float)Math.PI * 2f;
                float reach = m == 0 ? 0f : GroupReach * (float)Math.Sqrt(Roll(world.Seed, gi, gk * 16 + m, 25));
                float fx = cx + (float)Math.Cos(angle) * reach, fz = cz + (float)Math.Sin(angle) * reach;
                if (radius >= 0f && (fx - x) * (fx - x) + (fz - z) * (fz - z) > radius * radius) continue;
                if (!Member(world, zone, gi, gk * 16 + m, fx, fz, m == 0, out Find find)) continue;
                found.Add(find);
            }
        }

        private static int StrandSquares => (int)Math.Ceiling(2 * WorldData.WalkRadius / Strand);

        /// <summary>What the last wave left in one small square of the high-water line.</summary>
        private static void Washed(WorldData world, int i, int k, List<Find> found, float radius, float x, float z)
        {
            float fx = -WorldData.WalkRadius + (i + .1f + .8f * Roll(world.Seed, i, k, 40)) * Strand;
            float fz = -WorldData.WalkRadius + (k + .1f + .8f * Roll(world.Seed, i, k, 41)) * Strand;
            if (radius >= 0f && (fx - x) * (fx - x) + (fz - z) * (fz - z) > radius * radius) return;
            if (fx * fx + fz * fz >= WorldData.WalkRadius * WorldData.WalkRadius || Roll(world.Seed, i, k, 42) >= StrandChance) return;
            float shore = world.Shore(fx, fz);
            if (shore < -13f || shore > 0f) return;
            if (ZoneAt(world, fx, fz, out float rise) != Zone.Wave || Math.Abs(rise - WaveLine) > StrandReach) return;
            byte ground = world.GroundCell(fx, fz);
            FindKind kind = Pick(Zone.Wave, GroundPaint.Strength(ground) > 0 ? GroundPaint.Kind(ground) : GroundKind.Auto, Roll(world.Seed, i, k, 43));
            float u = Roll(world.Seed, i, k, 44);
            // Large enough to be noticed by someone walking past.
            float size = kind == FindKind.Driftwood ? Math.Max(1.2f, SizeOf(kind, u) * .6f) : Math.Max(.2f, SizeOf(kind, u) * 1.4f);
            found.Add(new Find
            {
                Kind = kind, X = fx, Z = fz, Size = size, Turn = 360f * Roll(world.Seed, i, k, 45),
                Tint = Roll(world.Seed, i, k, 46), Variant = Math.Min(2, (int)(3f * Roll(world.Seed, i, k, 47)))
            });
        }

        /// <summary>One find of a group, if its own spot may hold one.</summary>
        private static bool Member(WorldData world, Zone zone, int gi, int slot, float x, float z, bool largest, out Find find)
        {
            find = default;
            if (ZoneAt(world, x, z, out _) == Zone.None) return false;
            byte ground = world.GroundCell(x, z);
            int strength = GroundPaint.Strength(ground);
            GroundKind painted = strength > 0 ? GroundPaint.Kind(ground) : GroundKind.Auto;
            FindKind kind = Pick(zone, painted, Roll(world.Seed, gi, slot, 26));
            float u = Roll(world.Seed, gi, slot, 27);
            float size = SizeOf(kind, u) * (largest ? 1.6f : .6f + .4f * Roll(world.Seed, gi, slot, 28));
            find = new Find
            {
                Kind = kind, X = x, Z = z, Size = size,
                Turn = 360f * Roll(world.Seed, gi, slot, 29),
                Tint = Roll(world.Seed, gi, slot, 30),
                Variant = Math.Min(2, (int)(3f * Roll(world.Seed, gi, slot, 31)))
            };
            return true;
        }

        private static float GroupChance(Zone zone) => zone == Zone.Wave ? .6f : zone == Zone.Dry ? .3f : .25f;

        /// <summary>The shape of the ground at a spot: a zone, ignoring paint, cabins and woods.</summary>
        public static Zone GeometryZone(WorldData world, float x, float z)
        {
            float rise = world.Height(x, z) - WorldData.WaterLevel;
            if (rise < -MaxDepth) return Zone.None;
            float shore = world.Shore(x, z);
            if (shore < -13f || shore > 3f) return Zone.None;
            float slope = Slope(world, x, z);
            if (rise < 0f) return slope < SlopeWave ? Zone.Shallow : Zone.None;
            if (slope >= SlopeWave) return Zone.None;
            if (Math.Abs(rise - WaveLine) < WaveReach) return Zone.Wave;
            if (rise > .24f && rise < 1.6f && slope < SlopeDry) return Zone.Dry;
            return Zone.None;
        }

        /// <summary>The zone of a spot, and how far above the water it stands. None where no find may lie.</summary>
        public static Zone ZoneAt(WorldData world, float x, float z, out float rise)
        {
            rise = world.Height(x, z) - WorldData.WaterLevel;
            if (rise < -MaxDepth) return Zone.None;
            float shore = world.Shore(x, z);
            if (shore < -13f || shore > 3f) return Zone.None;
            if (Blocked(world, x, z)) return Zone.None;
            float slope = Slope(world, x, z);
            if (rise < 0f) return slope < SlopeWave ? Zone.Shallow : Zone.None;
            if (slope >= SlopeWave) return Zone.None;
            if (Math.Abs(rise - WaveLine) < WaveReach) return Zone.Wave;
            if (rise > .24f && rise < 1.6f && slope < SlopeDry) return Zone.Dry;
            return Zone.None;
        }

        /// <summary>No finds on cliffs, under woods, on grass, or where a cabin, a pier or the lighthouse stands.</summary>
        private static bool Blocked(WorldData world, float x, float z)
        {
            if (world.CliffAt(x, z) > .05f || world.OnWall(x, z)) return true;
            if (world.Cover(x, z) > .3f) return true;
            byte ground = world.GroundCell(x, z);
            if (GroundPaint.Kind(ground) == GroundKind.Grass && GroundPaint.Strength(ground) >= 12) return true;
            foreach (Cabin cabin in world.Cabins)
                if ((cabin.X - x) * (cabin.X - x) + (cabin.Z - z) * (cabin.Z - z) < CabinClear * CabinClear) return true;
            foreach (Thing thing in world.Things)
            {
                if (thing.Kind == ThingKind.Pier && Things.OnDeck(thing, x, z)) return true;
                float reach = Things.RockRadius + 1f;
                if (thing.Kind == ThingKind.Lighthouse && (thing.X - x) * (thing.X - x) + (thing.Z - z) * (thing.Z - z) < reach * reach) return true;
            }
            return false;
        }

        private static float Slope(WorldData world, float x, float z)
        {
            float dx = world.Height(x + .5f, z) - world.Height(x - .5f, z), dz = world.Height(x, z + .5f) - world.Height(x, z - .5f);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Which kind lies here. Painted rock brings pebbles, painted sand shells.</summary>
        private static FindKind Pick(Zone zone, GroundKind painted, float roll)
        {
            // Shell, snail, starfish, pebble, driftwood, seaweed.
            float[] weight;
            switch (zone)
            {
                case Zone.Wave: weight = new float[] { 25, 7, 3, 25, 10, 30 }; break;
                case Zone.Dry: weight = new float[] { 40, 20, 10, 30, 0, 0 }; break;
                default: weight = new float[] { 20, 0, 0, 30, 0, 50 }; break;
            }
            if (painted == GroundKind.Rock) weight[(int)FindKind.Pebble] *= 2f;
            if (painted == GroundKind.Sand) weight[(int)FindKind.Shell] *= 2f;
            float total = 0f;
            foreach (float w in weight) total += w;
            float at = roll * total;
            for (int kind = 0; kind < weight.Length; kind++)
            {
                at -= weight[kind];
                if (at < 0f && weight[kind] > 0f) return (FindKind)kind;
            }
            return FindKind.Pebble;
        }

        /// <summary>Metres. Most small: a few are only seen when one kneels down.</summary>
        public static float SizeOf(FindKind kind, float u)
        {
            switch (kind)
            {
                case FindKind.Shell: return .075f + .25f * u * u;
                case FindKind.Snail: return .125f + .175f * u;
                case FindKind.Starfish: return .25f + .25f * u;
                case FindKind.Pebble: return .1f + .25f * u * u;
                case FindKind.Driftwood: return 1.2f + 2.25f * u;
                default: return .12f + .25f * u;
            }
        }

        /// <summary>A shell placed by hand: only where finds may lie.</summary>
        public static bool PlaceShell(WorldData world, float x, float z, float turn, int seed, out Thing made)
        {
            made = default;
            if (ZoneAt(world, x, z, out _) == Zone.None) return false;
            made = new Thing { Kind = ThingKind.Shell, X = x, Z = z, Yaw = turn, Seed = seed };
            return true;
        }

        /// <summary>Driftwood placed by hand: only on the wave line or the dry sand, about two to four metres long.</summary>
        public static bool PlaceDriftwood(WorldData world, float x, float z, float turn, int seed, out Thing made)
        {
            made = default;
            Zone zone = ZoneAt(world, x, z, out _);
            if (zone != Zone.Wave && zone != Zone.Dry) return false;
            made = new Thing { Kind = ThingKind.Driftwood, X = x, Z = z, Yaw = turn, Length = 1.8f + 1.95f * Roll(seed, 0, 0, 9), Seed = seed };
            return true;
        }

        /// <summary>
        /// A fixed number from 0 up to but not including 1, from the seed, two numbers of the square and a salt.
        /// The same inputs always give the same number, on every machine.
        /// </summary>
        public static float Roll(int seed, int a, int b, int salt)
        {
            ulong h = Mix((ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (((ulong)(uint)a << 32) | (uint)b));
            h = Mix(h ^ Mix((ulong)salt * 0xD6E8FEB86659FD93UL));
            return (h >> 40) / 16777216f;
        }

        private static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>A shell placed by hand, one click. Ready: it is on the "place" toolbar group.</summary>
    internal sealed class ShellRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Shell;
        public override string Refusal => "a shell goes on the beach";
        public override float Ring => 1f;

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made) =>
            BeachFinds.PlaceShell(world, x, z, turn, seed, out made);

        public override float Reach(in Thing thing) => 2f;
    }

    /// <summary>Driftwood placed by hand, one click.</summary>
    internal sealed class DriftwoodRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Driftwood;
        public override string Refusal => "driftwood goes on the wave line or the dry sand";
        public override float Ring => 1.5f;

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made) =>
            BeachFinds.PlaceDriftwood(world, x, z, turn, seed, out made);

        public override float Reach(in Thing thing) => thing.Length + 2f;
    }
}
