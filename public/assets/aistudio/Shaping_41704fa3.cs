// The land brushes: shaping and ground cover. after Shadeland (MIT), src/world/terrain.js and src/ui/editor.js
using System;
using System.Collections.Generic;
using System.Globalization;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// The land brushes' settings and what the screen asks of them: holding, the number beside the
    /// brush, the hint when a building is in the way, and what painted ground grows and sounds like.
    /// </summary>
    public static class Shaping
    {
        /// <summary>Holding the button works in steps of this many seconds, so a stroke is the same everywhere.</summary>
        public const float Tick = 1f / 30f;
        public const float Highest = 40f, Lowest = WorldData.WaterLevel - 5f;
        public const float MinStrength = .05f, MaxStrength = 1f, MinCliff = 1f, MaxCliff = 20f;

        private static float strength = .45f, cliff = 6f, owed;

        public static float Strength
        {
            get => strength;
            set => strength = Math.Max(MinStrength, Math.Min(MaxStrength, value));
        }

        /// <summary>How high the cliff brush lifts its plateau, in metres.</summary>
        public static float CliffHeight
        {
            get => cliff;
            set => cliff = Math.Max(MinCliff, Math.Min(MaxCliff, value));
        }

        /// <summary>The opposite (raise and lower), smoothing, or natural ground.</summary>
        public static bool Shift;

        /// <summary>Why the last dab held back, or null.</summary>
        public static string Refused { get; internal set; }

        /// <summary>How many steps the dab in hand is worth; a dab of a drag is worth two.</summary>
        internal static int Ticks = 2;

        /// <summary>Where a land stroke has painted the sea since it was last drawn exactly.</summary>
        public static Area SeaTouched;

        /// <summary>The land is stored in sixteenths. Whole quarters are what the hills brush and older
        /// worlds hold, so a hand-shaped cell never ends on one: that is how Height knows it.</summary>
        internal static int Mark(int land) => land != 0 && (land & 3) == 0 ? land + (land > 0 ? 1 : -1) : land;

        public static bool Holds(ToolKind kind) =>
            kind >= ToolKind.Raise && kind != ToolKind.Push || kind == ToolKind.Cliff;

        /// <summary>Is the height beside the brush worth showing?</summary>
        public static bool Shapes(ToolKind kind) => kind >= ToolKind.Raise && kind <= ToolKind.Roughen || kind == ToolKind.Cliff;

        /// <summary>
        /// The button is held down with this tool for so many seconds more: the brush goes on working
        /// where the pointer is. Push only works while it is dragged.
        /// </summary>
        public static Area Hold(this Painting painting, Tool tool, float x, float z, float seconds)
        {
            var area = new Area();
            if (!painting.Stroking || !Holds(tool.Kind)) return area;
            owed = Math.Min(owed + seconds, 4f * Tick);
            while (owed >= Tick * .999f)
            {
                owed -= Tick;
                Ticks = 1;
                area.Add(painting.Paint(x, z));
                Ticks = 2;
            }
            return area;
        }

        internal static void Pressed()
        {
            owed = 0f;
            Refused = null;
        }

        /// <summary>The height above the sea, as the number beside the brush shows it.</summary>
        public static string Readout(WorldData world, float x, float z) =>
            (world.Height(x, z) - WorldData.WaterLevel).ToString("0.0", CultureInfo.InvariantCulture) + " m";

        private static GroundKind Painted(WorldData world, float x, float z)
        {
            byte cell = world.GroundCell(x, z);
            return GroundPaint.Strength(cell) > GroundPaint.Strongest / 2 ? GroundPaint.Kind(cell) : GroundKind.Auto;
        }

        /// <summary>A wall of hand-shaped land: metres of rise in a metre from which it is rock.</summary>
        private const float Wall = 1.2f;

        /// <summary>Does anything grow here? Painted sand and bare rock stay bare, and so do walls.</summary>
        public static bool Grows(WorldData world, float x, float z)
        {
            float dx = world.LandAt(x + .5f, z) - world.LandAt(x - .5f, z), dz = world.LandAt(x, z + .5f) - world.LandAt(x, z - .5f);
            if (world.ShapedAt(x, z) != 0f && dx * dx + dz * dz > Wall * Wall) return false;
            GroundKind kind = Painted(world, x, z);
            return kind != GroundKind.Sand && kind != GroundKind.Rock;
        }

        /// <summary>Is meadow painted here?</summary>
        public static bool Meadow(WorldData world, float x, float z) => Painted(world, x, z) == GroundKind.Grass;

        /// <summary>The recordings one walks on here, by the start of their names; null where nothing is painted.</summary>
        public static string StepSound(WorldData world, float x, float z)
        {
            switch (Painted(world, x, z))
            {
                case GroundKind.Sand: return "gravel";
                case GroundKind.Rock: return "stone";
                case GroundKind.Grass: return "leaves";
                default: return null;
            }
        }
    }

    /// <summary>How much the land near buildings, piers and boats may change: 0 not at all, 1 freely.</summary>
    internal struct Guard
    {
        private const float Ease = 4f;

        private struct Zone
        {
            public float X, Z, Ex, Ez, Radius;
            public string Why;
        }

        private List<Zone> zones;

        public static Guard Around(WorldData world, float x, float z, float within)
        {
            var guard = new Guard { zones = new List<Zone>() };
            foreach (Cabin c in world.Cabins) guard.Add(x, z, within, c.X, c.Z, c.X, c.Z, 8f, "the cabin stands here");
            foreach (Thing t in world.Things)
                switch (t.Kind)
                {
                    case ThingKind.Lighthouse:
                        guard.Add(x, z, within, t.X, t.Z, t.X, t.Z, Things.RockRadius + 1.5f, "the lighthouse stands here");
                        break;
                    case ThingKind.Pier:
                        Things.Way(t.Yaw, out float wx, out float wz);
                        guard.Add(x, z, within, t.X, t.Z, t.X + wx * t.Length, t.Z + wz * t.Length, 3f, "the pier stands here");
                        break;
                    case ThingKind.Boat:
                        guard.Add(x, z, within, t.X, t.Z, t.X, t.Z, 3.5f, "a boat lies here");
                        break;
                }
            return guard;
        }

        private void Add(float x, float z, float within, float ax, float az, float bx, float bz, float radius, string why)
        {
            var zone = new Zone { X = ax, Z = az, Ex = bx - ax, Ez = bz - az, Radius = radius, Why = why };
            if (Far(zone, x, z) < within + radius + Ease) zones.Add(zone);
        }

        private static float Far(in Zone zone, float x, float z)
        {
            float length = zone.Ex * zone.Ex + zone.Ez * zone.Ez;
            float t = length > 0f ? Math.Max(0f, Math.Min(1f, ((x - zone.X) * zone.Ex + (z - zone.Z) * zone.Ez) / length)) : 0f;
            float dx = x - zone.X - zone.Ex * t, dz = z - zone.Z - zone.Ez * t;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public float Keep(float x, float z)
        {
            float keep = 1f;
            foreach (Zone zone in zones)
                keep = Math.Min(keep, Noise.Smooth(zone.Radius, zone.Radius + Ease, Far(zone, x, z)));
            return keep;
        }

        /// <summary>Why the middle of the brush may not work here, or null.</summary>
        public string Why(float x, float z)
        {
            foreach (Zone zone in zones)
                if (Far(zone, x, z) < zone.Radius)
                    return zone.Why;
            return null;
        }
    }

    /// <summary>
    /// What one stroke remembers: the heights in metres, without rounding, as the land would stand
    /// without sea, beach, cliff and river (<see cref="WorldData.Base"/> plus the land layer).
    /// </summary>
    internal sealed class Ground
    {
        private const int N = WorldData.Size;

        /// <summary>By cell; only those that were loaded in this stroke mean anything.</summary>
        internal static readonly float[] height = new float[N * N], began = new float[N * N];
        private static readonly float[] basis = new float[N * N], slopes = new float[N * N],
            lumps = new float[N * N], reliefs = new float[N * N];
        private static readonly int[] lumped = new int[N * N], relieved = new int[N * N];
        private static readonly int[] stamp = new int[N * N];
        private static int strokes;

        public Dab Dab;
        private int number;
        public Guard Guard;
        /// <summary>Slides run so far in this stroke.</summary>
        public int Turns;
        /// <summary>The ground where the stroke began, as it was seen.</summary>
        public float Level;
        /// <summary>Picks this stroke's lumps and spurs; from the place, so every machine agrees.</summary>
        public int Seed;
        /// <summary>Where the brush has stayed, and for how long, in seconds.</summary>
        public float SpotX, SpotZ, Held, Rested;
        /// <summary>The cells the dab in hand has changed.</summary>
        public int MinX, MinZ, MaxX, MaxZ;

        private static Ground now;

        public static Ground Start(Dab dab)
        {
            WorldData world = dab.World;
            return now = new Ground
            {
                Dab = dab, number = ++strokes, Level = world.Height(dab.X, dab.Z), SpotX = dab.X, SpotZ = dab.Z,
                Seed = (int)(Hash.Seeded(world.Seed).Add("shape").Add(dab.X).Add(dab.Z).Unit * 250)
            };
        }

        public static Ground Of(Dab dab) => now != null && now.Dab == dab ? now : Start(dab);

        /// <summary>Make a rectangle of cells readable straight from the arrays.</summary>
        public void Load(int x0, int z0, int x1, int z1)
        {
            x0 = Math.Max(0, x0);
            z0 = Math.Max(0, z0);
            x1 = Math.Min(N - 1, x1);
            z1 = Math.Min(N - 1, z1);
            for (int z = z0; z <= z1; z++)
            for (int c = z * N + x0, end = z * N + x1; c <= end; c++)
                if (stamp[c] != number)
                    Load(c);
        }

        /// <summary>The lumps of the pile brush: of the place, so worked out once a stroke.</summary>
        public float Lump(int x, int z, float radius)
        {
            int c = WorldData.Cell(x, z);
            if (lumped[c] == number) return lumps[c];
            lumped[c] = number;
            float px = (x + .5f - WorldData.Half) / radius, pz = (z + .5f - WorldData.Half) / radius;
            return lumps[c] = Slump.Signed(px / .75f, pz / .75f, Seed) + .2f * Slump.Signed(px / .29f, pz / .29f, Seed + 8);
        }

        public float Relief(int x, int z, float wave)
        {
            int c = WorldData.Cell(x, z);
            if (relieved[c] == number) return reliefs[c];
            relieved[c] = number;
            return reliefs[c] = ShapingBrush.Relief(x + .5f - WorldData.Half, z + .5f - WorldData.Half, wave);
        }

        private void Load(int c)
        {
            if (stamp[c] == number) return;
            stamp[c] = number;
            int x = c % N, z = c / N;
            basis[c] = Dab.World.Base(x + .5f - WorldData.Half, z + .5f - WorldData.Half);
            began[c] = height[c] = basis[c] + Dab.World.Land[c] * WorldData.LandStep;
            slopes[c] = 0f;
        }

        private static readonly float[] rock = new float[N * N * Patterns];
        private static readonly int[] patterned = new int[N * N];
        public const int Patterns = 7;

        /// <summary>This stroke's place for a cell's rock pattern; false while it has to be filled in.</summary>
        public bool Pattern(int x, int z, out float[] into, out int at)
        {
            int c = WorldData.Cell(x, z);
            into = rock;
            at = c * Patterns;
            if (patterned[c] == number) return true;
            patterned[c] = number;
            return false;
        }

        public float At(int x, int z)
        {
            int c = WorldData.Cell(x < 0 ? 0 : x >= N ? N - 1 : x, z < 0 ? 0 : z >= N ? N - 1 : z);
            Load(c);
            return height[c];
        }

        public float Began(int x, int z)
        {
            int c = WorldData.Cell(x, z);
            Load(c);
            return began[c];
        }

        /// <summary>The rest slope kept for this cell, or 0.</summary>
        public float Slope(int c) => slopes[c];
        public void Slope(int c, float value) => slopes[c] = value;

        /// <summary>Move a cell's ground, within the limits; where a building stands nothing moves.</summary>
        public void Set(int x, int z, float value)
        {
            int c = WorldData.Cell(x, z);
            Load(c);
            float was = height[c];
            // Never past the limits, and never yanked back to them either.
            value = value > was ? Math.Min(value, Math.Max(was, Shaping.Highest)) : Math.Max(value, Math.Min(was, Shaping.Lowest));
            value = was + (value - was) * Guard.Keep(x + .5f - WorldData.Half, z + .5f - WorldData.Half);
            if (value == was) return;
            height[c] = value;
            int land = Shaping.Mark((int)Math.Floor((value - basis[c]) / WorldData.LandStep + .5f));
            if (land == Dab.World.Land[c]) return;
            Dab.SetLand(x, z, land);
            if (x < MinX) MinX = x;
            if (x > MaxX) MaxX = x;
            if (z < MinZ) MinZ = z;
            if (z > MaxZ) MaxZ = z;
        }
    }

    /// <summary>A square of cells around a brush, copied before it is worked on.</summary>
    internal struct Block
    {
        public int X0, Z0, W, H;

        public static Block Around(float x, float z, float radius, int margin)
        {
            int Index(float v) => Math.Max(1, Math.Min(WorldData.Size - 2, (int)Math.Floor(v + WorldData.Half)));
            int x0 = Math.Max(1, Index(x - radius) - margin), x1 = Math.Min(WorldData.Size - 2, Index(x + radius) + margin);
            int z0 = Math.Max(1, Index(z - radius) - margin), z1 = Math.Min(WorldData.Size - 2, Index(z + radius) + margin);
            return new Block { X0 = x0, Z0 = z0, W = x1 - x0 + 1, H = z1 - z0 + 1 };
        }

        public float[] Heights(Ground ground)
        {
            var old = new float[W * H];
            ground.Load(X0, Z0, X0 + W - 1, Z0 + H - 1);
            for (int j = 0; j < H; j++)
                Array.Copy(Ground.height, WorldData.Cell(X0, Z0 + j), old, j * W, W);
            return old;
        }

        /// <summary>The soft, slightly ragged weight of each cell, 0 to 1.</summary>
        public float[] Mask(float x, float z, float radius)
        {
            var mask = new float[W * H];
            for (int j = 0, o = 0; j < H; j++)
            for (int i = 0; i < W; i++, o++)
            {
                float px = X0 + i + .5f - WorldData.Half, pz = Z0 + j + .5f - WorldData.Half;
                float q = ((px - x) * (px - x) + (pz - z) * (pz - z)) / (radius * radius);
                if (q >= 1f) continue;
                q *= 1f + .42f * q * Noise.Value(px * .7f, pz * .7f);
                if (q < 1f) mask[o] = (1f - q) * (1f - q);
            }
            return mask;
        }

        /// <summary>A box blur, both ways, twice.</summary>
        public float[] Blur(float[] from, int span)
        {
            var a = (float[])from.Clone();
            var b = new float[from.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                Line(a, b, W, H, 1, W, span);
                Line(b, a, H, W, W, 1, span);
            }
            return a;
        }

        private static void Line(float[] from, float[] to, int length, int lines, int step, int next, int span)
        {
            for (int line = 0; line < lines; line++)
            {
                int start = line * next;
                float sum = 0f;
                for (int k = -span; k <= span; k++) sum += from[start + Math.Max(0, Math.Min(length - 1, k)) * step];
                for (int i = 0; i < length; i++)
                {
                    to[start + i * step] = sum / (2 * span + 1);
                    sum += from[start + Math.Min(length - 1, i + span + 1) * step] - from[start + Math.Max(0, i - span) * step];
                }
            }
        }

        private static float Catmull(float a, float b, float c, float d, float x) =>
            b + .5f * x * (c - a + x * (2 * a - 5 * b + 4 * c - d + x * (3 * (b - c) + d - a)));

        public float Cubic(float[] f, float u, float v)
        {
            int i = Math.Max(1, Math.Min(W - 3, (int)Math.Floor(u))), j = Math.Max(1, Math.Min(H - 3, (int)Math.Floor(v)));
            float s = Math.Max(0f, Math.Min(1f, u - i)), t = Math.Max(0f, Math.Min(1f, v - j));
            int a = (j - 1) * W + i, b = a + W, c = b + W, d = c + W;
            return Catmull(
                Catmull(f[a - 1], f[a], f[a + 1], f[a + 2], s), Catmull(f[b - 1], f[b], f[b + 1], f[b + 2], s),
                Catmull(f[c - 1], f[c], f[c + 1], f[c + 2], s), Catmull(f[d - 1], f[d], f[d + 1], f[d + 2], s), t);
        }
    }

    /// <summary>Freshly moved ground sliding until it lies at its rest slope. after Shadeland (MIT), src/world/terrain.js</summary>
    internal static class Slump
    {
        public struct Pile
        {
            /// <summary>1 for heaped ground, -1 for dug.</summary>
            public int Sign;
            public float X, Z, Radius;
            /// <summary>The highest (for a hole, deepest) ground under the brush, and how much of it is rounded.</summary>
            public float Top, Crown;
        }

        /// <summary>How far from the middle of the brush ground can slide, in brush radii.</summary>
        private const float Reach = 1.7f;

        private static readonly float[] profile = new float[800], strata = new float[800];
        private static float eased;

        /// <summary>Signed noise, -1 to 1.</summary>
        public static float Signed(float x, float z, int seed) => Noise.Value(x + seed * 17.31f, z + seed * 7.77f) * 2f - 1f;

        private static float Small(float radius) => Noise.Smooth(6f, 2f, radius);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;

        /// <summary>How rest slopes change with height: gentle round the waterline, so new land gets a beach.</summary>
        private static void Ease(float radius, float[] profile, float[] strata)
        {
            float gentle = Lerp(.27f, .62f, Small(radius)), foot = Clamp(.45f * radius, .8f, 5.5f), step = Clamp(.32f * radius, 1.4f, 5f);
            for (int i = 0; i < profile.Length; i++)
            {
                float h = i / 16f - 10f, wave = Signed(h / step, .5f, 67) + .6f * Signed(h / step * 2.7f, .5f, 68);
                profile[i] = h < .3f ? Lerp(1.4f, gentle, Noise.Smooth(-2f, -.4f, h)) : Lerp(gentle, 1f, Noise.Smooth(.5f, .5f + foot, h));
                strata[i] = 1f + Clamp(1.4f * wave, -.6f, .7f) * Noise.Smooth(.5f, .8f + .5f * foot, h);
            }
        }

        /// <summary>
        /// Gentle along a few ridge lines that run out from the brush and steep between them, so a growing
        /// pile sends out spurs with gullies between, and each spur carries smaller ones.
        /// </summary>
        private static float RestNear(float x, float z, in Pile pile, int seed)
        {
            float cx = pile.X, cz = pile.Z, l = Clamp(pile.Radius / 12f, .3f, 1.6f);
            float u = x + 4f * l * Signed(x / 17f / l, z / 17f / l, seed + 1) + 1.2f * l * Signed(x / 6f / l, z / 6f / l, seed + 7);
            float v = z + 4f * l * Signed(x / 17f / l, z / 17f / l, seed + 2) + 1.2f * l * Signed(x / 6f / l, z / 6f / l, seed + 8);
            float dx = (u - cx) / l, dz = (v - cz) / l, r = (float)Math.Sqrt(dx * dx + dz * dz + 1f), turn = (.85f + r / 70f) / r;
            float p = dx * turn + .03f * cx / l, q = dz * turn + .03f * cz / l;
            float Spur(float k, int s) => Noise.Smooth(0f, .4f, Math.Abs(Signed(p * k, q * k, s)));
            float flank = .7f + .2f * Clamp(1.5f * Signed(x / 27f / l, z / 27f / l, seed + 5), -1f, 1f);
            float rest = Lerp(.36f, 1.25f * flank, Spur(1f, seed + 3)) * (1f + .4f * Signed(x / 12f / l, z / 12f / l, seed + 6));
            float least = Math.Max(1.8f, 1.2f * l);
            for (int k = 2; k <= 8; k *= 2)
            {
                float on = Noise.Smooth(least, 2f * least, r * l / k);
                if (on > 0f) rest *= 1f + on * Lerp(-.4f, .3f, Spur(k, seed + 9 + k));
            }
            return Lerp(.55f, Clamp(rest, .26f, 1.15f), Noise.Smooth(1f, 5f, r)) * (1f + .3f * Small(pile.Radius));
        }

        /// <summary>
        /// Sweep the block from each corner, raising (for a hole, lowering) what stands too steeply
        /// below ground that has moved in this stroke. Ground nobody moved stays as it is.
        /// </summary>
        public static void Run(Ground ground, in Pile pile)
        {
            if (eased != pile.Radius) Ease(eased = pile.Radius, profile, strata);
            var block = Block.Around(pile.X, pile.Z, pile.Radius * Reach, 2);
            // Half the corners each dab, in turn: all four every second one.
            int first = (ground.Turns++ & 1) * 2;
            float s = pile.Sign, crown = pile.Crown, summit = pile.Top - crown, bed = s > 0f ? 0f : .12f;
            float crease = Math.Max(.12f, 1.5f / pile.Radius);
            const int n = WorldData.Size;
            int x1 = block.X0 + block.W - 1, z1 = block.Z0 + block.H - 1;
            ground.Load(block.X0 - 1, block.Z0 - 1, x1 + 1, z1 + 1);
            float[] height = Ground.height, began = Ground.began;
            float far = pile.Radius * Reach, per = 1f / pile.Radius;
            // Each row of the circle from end to end.
            var from = new int[block.H];
            var to = new int[block.H];
            for (int r = 0; r < block.H; r++)
            {
                float fz = block.Z0 + r + .5f - WorldData.Half - pile.Z, wide = far * far - fz * fz;
                if (wide <= 0f)
                {
                    from[r] = 1;
                    to[r] = 0;
                    continue;
                }
                float middle = pile.X + WorldData.Half - .5f;
                wide = (float)Math.Sqrt(wide);
                from[r] = Math.Max(block.X0, (int)(middle - wide) + 1);
                to[r] = Math.Min(x1, (int)(middle + wide));
            }
            for (int turn = first; turn < first + 2; turn++)
            {
                int di = (turn & 1) != 0 ? 1 : -1, dj = (turn & 2) != 0 ? 1 : -1;
                for (int row = 0; row < block.H; row++)
                {
                    int r = dj > 0 ? row : block.H - 1 - row, j = block.Z0 + r;
                    int c = j * n + (di > 0 ? from[r] : to[r]);
                    for (int i = di > 0 ? from[r] : to[r], left = to[r] - from[r]; left >= 0; left--, i += di, c += di)
                    {
                        float own = s * height[c], west = s * height[c - 1], east = s * height[c + 1];
                        float north = s * height[c - n], south = s * height[c + n];
                        float a = west > east ? west : east, b = north > south ? north : south, up = a > b ? a : b;
                        float start = s * began[c], h = own;
                        // Level ground nobody has moved: nothing can happen here.
                        if (up - own < .2f && own - start <= .05f) continue;
                        if (up > h)
                        {
                            float fx = i + .5f - WorldData.Half - pile.X, fz = j + .5f - WorldData.Half - pile.Z;
                            float away = (float)Math.Sqrt(fx * fx + fz * fz) * per;
                            float share = ground.Slope(c);
                            if (share == 0f)
                            {
                                share = RestNear(i + .5f - WorldData.Half, j + .5f - WorldData.Half, pile, ground.Seed);
                                ground.Slope(c, share);
                            }
                            float at = (s * up - WorldData.WaterLevel + 10f) * 16f;
                            at = at < 0f ? 0f : at > 799f ? 799f : at;
                            float level = at + 50f * share - 25f;
                            level = level < 0f ? 0f : level > 799f ? 799f : level;
                            float rest = bed + share * profile[(int)at] * strata[(int)level];
                            if (crown > 0f && up > summit && away < 1.4f)
                                rest *= Lerp((float)Math.Sqrt(Math.Max(0f, pile.Top - up) / crown + .03f), 1f, Noise.Smooth(1f, 1.4f, away));
                            // Farther out it must be ever steeper to slide on, so the foot comes to an end.
                            if (away > 1.1f) rest += (away - 1.1f) * (away - 1.1f) * 6f;
                            float steepX = a > h ? a - h : 0f, steepZ = b > h ? b - h : 0f;
                            if (steepX * steepX + steepZ * steepZ > rest * rest * 1.0001f)
                            {
                                // Only moved ground pushes on. Slopes already there may stay.
                                float da = 0f, db = 0f;
                                a = b = -1000f;
                                if (east - s * began[c + 1] >= .005f) { a = east; da = s * began[c + 1] - start; }
                                if (west > a && west - s * began[c - 1] >= .005f) { a = west; da = s * began[c - 1] - start; }
                                if (north - s * began[c - n] >= .005f) { b = north; db = s * began[c - n] - start; }
                                if (south > b && south - s * began[c + n] >= .005f) { b = south; db = s * began[c + n] - start; }
                                up = a > b ? a : b;
                                if (up > h)
                                {
                                    if (da < 0f) da = 0f;
                                    if (db < 0f) db = 0f;
                                    float slope = (float)Math.Sqrt(da * da + db * db);
                                    float fall = Math.Max(rest, slope + Math.Min(.6f * slope, .35f * Math.Max(.1f, 1f - slope))), gap = a - b;
                                    float got = gap >= fall || -gap >= fall ? up - fall : (a + b - (float)Math.Sqrt(2f * fall * fall - gap * gap)) / 2f;
                                    if (got > h) h = got;
                                }
                            }
                        }
                        if (s > 0f && h - start > .05f)
                        {
                            // Pools that the gullies leave between spurs silt up.
                            float low = Math.Min(Math.Min(west, east), Math.Min(north, south));
                            if (low > h) h = low;
                        }
                        if (h - start > .05f)
                        {
                            // Takes the edge off sharp crests and creases.
                            float bend = (west + east + north + south) / 4f - h, sharp = bend > 0f ? bend - crease : bend + crease;
                            if (bend * sharp > 0f) h += .3f * sharp;
                        }
                        if (h - own > .001f || own - h > .001f) ground.Set(i, j, s * h);
                    }
                }
            }
        }
    }

    /// <summary>
    /// A brush that shapes the land. It works on a block of cells at once, after the dab, not cell by cell.
    /// </summary>
    internal abstract class ShapingBrush : Brush
    {
        public override Area Begin(Dab dab)
        {
            Shaping.Pressed();
            Ground.Start(dab);
            Shaping.Ticks = 3;
            Area area = dab.Here();
            Shaping.Ticks = 2;
            return area;
        }

        protected static float Seconds => Shaping.Ticks * Shaping.Tick;
        /// <summary>Metres a second at the middle for raising and digging: the wider the brush, the faster.</summary>
        protected static float Rate(float radius) => Shaping.Strength * Math.Min(Math.Min(3.4f * radius * radius, 2.7f + .75f * radius), 11f);
        protected static float Small(float radius) => Noise.Smooth(6f, 2f, radius);
        protected static float Lerp(float a, float b, float t) => a + (b - a) * t;
        protected static float Clamp(float v, float a = 0f, float b = 1f) => v < a ? a : v > b ? b : v;
        /// <summary>A share of the way to go, for a pull of this strength: never more than all of it.</summary>
        protected static float Share(float pull) => Math.Min(1f, pull / (1f + .5f * pull));

        public override void After(Dab dab, ref Area area)
        {
            Ground ground = Ground.Of(dab);
            ground.Guard = Guard.Around(dab.World, dab.X, dab.Z, dab.Radius + 12f);
            Shaping.Refused = ground.Guard.Why(dab.X, dab.Z);
            ground.MinX = ground.MinZ = int.MaxValue;
            ground.MaxX = ground.MaxZ = int.MinValue;
            float dx = dab.X - ground.SpotX, dz = dab.Z - ground.SpotZ;
            if (dx * dx + dz * dz > .16f * dab.Radius * dab.Radius)
            {
                ground.SpotX = dab.X;
                ground.SpotZ = dab.Z;
                ground.Held = ground.Rested = 0f;
            }
            ground.Held += Seconds;
            Work(dab, ground);
            // Only what really changed is drawn again.
            area = ground.MinX > ground.MaxX ? new Area() : new Area
            {
                MinX = ground.MinX - WorldData.Half - 1f, MinZ = ground.MinZ - WorldData.Half - 1f,
                MaxX = ground.MaxX - WorldData.Half + 2f, MaxZ = ground.MaxZ - WorldData.Half + 2f
            };
            Coast(dab, ground, ref area);
        }

        protected abstract void Work(Dab dab, Ground ground);

        /// <summary>What the dab does to the painted sea: 1 makes land of it, -1 lets it into what is dug, 0 leaves it.</summary>
        protected virtual int Sea => 0;

        private void Coast(Dab dab, Ground ground, ref Area area)
        {
            int sea = Sea;
            if (sea == 0 || !dab.World.Coast.Any) return;
            var block = Block.Around(dab.X, dab.Z, dab.Radius, 0);
            float[] mask = block.Mask(dab.X, dab.Z, dab.Radius);
            byte[] painted = dab.World.Maps[(int)Layer.Sea];
            bool any = false;
            for (int j = 0, o = 0; j < block.H; j++)
            for (int i = 0; i < block.W; i++, o++)
            {
                if (mask[o] <= 0f) continue;
                int x = block.X0 + i, z = block.Z0 + j, was = painted[WorldData.Cell(x, z)];
                if (sea > 0 ? was == 0 : was == 255 || ground.At(x, z) >= WorldData.WaterLevel - .15f || !BySea(painted, x, z)) continue;
                if (ground.Guard.Keep(x + .5f - WorldData.Half, z + .5f - WorldData.Half) < 1f) continue;
                int step = (int)(Math.Sqrt(mask[o]) * 20f * Shaping.Ticks + .5f);
                // The shore follows the paint a few times a second while the stroke goes on.
                dab.World.Coast.Lazy = true;
                dab.Set(Layer.Sea, x, z, was + (sea > 0 ? -step : step));
                any = true;
            }
            if (!any) return;
            Area touched = Area.Around(dab.X, dab.Z, dab.Radius + 2f);
            area.Add(touched);
            Shaping.SeaTouched.Add(touched);
        }

        /// <summary>Is there painted sea close by, so that water can run in from it?</summary>
        private static bool BySea(byte[] sea, int x, int z)
        {
            for (int far = 0; far <= 4; far += 2)
                if (sea[WorldData.Cell(Math.Max(0, x - far), z)] >= 100 || sea[WorldData.Cell(Math.Min(WorldData.Size - 1, x + far), z)] >= 100
                    || sea[WorldData.Cell(x, Math.Max(0, z - far))] >= 100 || sea[WorldData.Cell(x, Math.Min(WorldData.Size - 1, z + far))] >= 100)
                    return true;
            return false;
        }

        /// <summary>Softens bumps, draws towards a level, or roughens, by the soft weight of the brush.</summary>
        protected static void Level(Dab dab, Ground ground, ToolKind kind)
        {
            float radius = dab.Radius, amount = Shaping.Strength * Seconds, brisk = 1f + 1.5f * Small(radius);
            float wave = Clamp(.5f * radius, 3f, 12f);
            int span = (int)Math.Ceiling(kind == ToolKind.Roughen ? .4f * wave : .2f + .1f * radius);
            var block = Block.Around(dab.X, dab.Z, radius, 1);
            float[] old = block.Heights(ground), mask = block.Mask(dab.X, dab.Z, radius);
            float[] soft = null;
            if (kind != ToolKind.Flatten)
            {
                var wide = Block.Around(dab.X, dab.Z, radius, span * 2);
                float[] blurred = wide.Blur(wide.Heights(ground), span);
                if (kind == ToolKind.Roughen)
                {
                    // Only what the relief has over its own surroundings, so that bumps do not pile up.
                    var relief = new float[wide.W * wide.H];
                    for (int j = 0, o = 0; j < wide.H; j++)
                    for (int i = 0; i < wide.W; i++, o++)
                        relief[o] = ground.Relief(wide.X0 + i, wide.Z0 + j, wave);
                    float[] under = wide.Blur(relief, span);
                    for (int o = 0; o < blurred.Length; o++) blurred[o] += relief[o] - under[o];
                }
                soft = new float[old.Length];
                for (int j = 0, o = 0; j < block.H; j++)
                for (int i = 0; i < block.W; i++, o++)
                    soft[o] = blurred[(block.Z0 + j - wide.Z0) * wide.W + block.X0 + i - wide.X0];
            }
            for (int j = 0, o = 0; j < block.H; j++)
            for (int i = 0; i < block.W; i++, o++)
            {
                float m = mask[o], a = old[o];
                if (m <= 0f) continue;
                int x = block.X0 + i, z = block.Z0 + j;
                float v = kind == ToolKind.Flatten ? Lerp(a, ground.Level, Share(8f * amount * m))
                    // Roughening draws towards a goal too, so repeated strokes settle instead of growing spikes.
                    : Lerp(a, soft[o], Share((kind == ToolKind.Smooth ? 9f : 5f) * brisk * amount * m));
                ground.Set(x, z, v);
            }
        }

        /// <summary>Humps <paramref name="wave"/> metres wide with creases between, and smaller ones on those. Of the place alone.</summary>
        internal static float Relief(float x, float z, float wave)
        {
            float sum = 0f, high = 1f;
            int seed = 61;
            for (float w = wave; w > 1.9f && seed < 65; w /= 2.3f, high *= .75f, seed++)
                sum += w * high * (.2f * Math.Abs(Slump.Signed(x / w, z / w, seed)) + .2f * Slump.Signed(z / w, x / w, seed));
            return sum;
        }
    }

    /// <summary>
    /// Heaps up or digs down. The brush is a lumpy patch fixed to the ground, so no hill or lagoon comes out
    /// round, and what is moved slides to its rest slope. Digging that starts on land makes a pond that
    /// rests at wading depth; only holding on digs deeper.
    /// </summary>
    internal abstract class PileBrush : ShapingBrush
    {
        protected abstract int Way { get; }
        private int Sign => Shaping.Shift ? -Way : Way;
        protected override int Sea => Sign > 0 ? 1 : -1;

        protected override void Work(Dab dab, Ground ground)
        {
            int sign = Sign;
            float radius = dab.Radius, small = Small(radius), sea = WorldData.WaterLevel;
            bool pond = sign < 0 && ground.Level > sea;
            float held = pond ? Noise.Smooth(.2f, 1.2f, ground.Held) : 0f;
            float wade = Math.Min(.3f + .3f * radius, 1.45f), peak = (1.2f + .25f * small) * Rate(radius) * Seconds;
            // The ground itself, not what is seen: that depends on when the shore was last worked out.
            int mx = Math.Max(0, Math.Min(WorldData.Size - 1, (int)(dab.X + WorldData.Half)));
            int mz = Math.Max(0, Math.Min(WorldData.Size - 1, (int)(dab.Z + WorldData.Half)));
            if (pond && ground.At(mx, mz) < sea - .8f * wade) ground.Rested += Seconds;
            float bed = pond ? sea - wade - .5f * Math.Max(0f, ground.Rested - 2f) : Shaping.Lowest, brake = pond ? 2.2f : 1.5f;
            var block = Block.Around(dab.X, dab.Z, radius, 0);
            float top = float.MinValue, thick = 0f, per = 1f / (radius * radius);
            ground.Load(block.X0, block.Z0, block.X0 + block.W - 1, block.Z0 + block.H - 1);
            float[] height = Ground.height, began = Ground.began;
            for (int z = block.Z0; z < block.Z0 + block.H; z++)
            {
                float fz = z + .5f - WorldData.Half - dab.Z, fz2 = fz * fz * per;
                if (fz2 >= 1f) continue;
                for (int x = block.X0, c = WorldData.Cell(block.X0, z); x < block.X0 + block.W; x++, c++)
                {
                    float fx = x + .5f - WorldData.Half - dab.X, d = fx * fx * per + fz2;
                    if (d >= 1f) continue;
                    float lump = ground.Lump(x, z, radius);
                    float q = Clamp(d * (1.25f + .75f * lump) + .25f * lump);
                    float m = peak * (1f - q) * Lerp(1f - q, 1f + q, held);
                    if (d > .8f) m *= Noise.Smooth(1f, .8f, d);
                    float was = height[c];
                    if (m > 0f)
                    {
                        // Growth slows round the waterline, so a beach can form, and as the pile outgrows its brush.
                        float tall = (was - began[c]) / Math.Max(radius, 2.6f), at = (was - sea - .3f) / 1.6f;
                        float rate = m * (1f - .45f * Math.Max(0f, 1f - at * at)) / (1f + (1.5f + 1.5f * small) * tall * tall);
                        if (held > 0f) rate = Lerp(rate, m * (.55f + .17f * Clamp(was - sea, 0f, 15f)), held);
                        float shy = pond ? .9f * wade * (1f - m / peak) * (1f - m / peak) : 0f;
                        ground.Set(x, z, sign > 0 ? was + rate * Clamp((Shaping.Highest - was) / 6f)
                            : was - rate * Clamp((was - bed - shy) / brake));
                    }
                    float now = height[c];
                    if (sign * now > top)
                    {
                        top = sign * now;
                        thick = Math.Abs(now - began[c]);
                    }
                }
            }
            Slump.Run(ground, new Slump.Pile { Sign = sign, X = dab.X, Z = dab.Z, Radius = radius, Top = top, Crown = .42f * thick });
        }
    }

    internal sealed class RaiseBrush : PileBrush
    {
        public override ToolKind Kind => ToolKind.Raise;
        protected override int Way => 1;
    }

    internal sealed class LowerBrush : PileBrush
    {
        public override ToolKind Kind => ToolKind.Lower;
        protected override int Way => -1;
    }

    /// <summary>Carries what is there along, and shoves a heap before it that leaves a hollow behind.</summary>
    internal sealed class PushBrush : ShapingBrush
    {
        public override ToolKind Kind => ToolKind.Push;

        protected override void Work(Dab dab, Ground ground)
        {
            float length = (float)Math.Sqrt(dab.MoveX * dab.MoveX + dab.MoveZ * dab.MoveZ);
            if (length <= 0f) return;
            if (Shaping.Shift)
            {
                Level(dab, ground, ToolKind.Smooth);
                return;
            }
            float radius = dab.Radius, amount = Math.Min(1f, .3f + .7f * Shaping.Strength);
            float depth = amount * Math.Min(.2f + .35f * radius, 1.6f);
            int steps = (int)Math.Ceiling(length / (radius * .2f));
            float dx = dab.MoveX / steps, dz = dab.MoveZ / steps;
            for (int step = 0; step < steps; step++)
            {
                float x = dab.X + dab.MoveX * ((float)step / steps - 1f), z = dab.Z + dab.MoveZ * ((float)step / steps - 1f);
                var block = Block.Around(x, z, radius, (int)Math.Ceiling(length / steps) + 3);
                float[] old = block.Heights(ground), mask = block.Blur(block.Mask(x, z, radius), 1);
                for (int j = 1; j < block.H - 1; j++)
                for (int i = 1; i < block.W - 1; i++)
                {
                    float m = mask[j * block.W + i], next = Math.Max(0f, block.Cubic(mask, i - dx, j - dz));
                    if (m <= 0f && next <= 0f) continue;
                    float v = block.Cubic(old, i - amount * m * dx, j - amount * m * dz) + depth * (next - m);
                    ground.Set(block.X0 + i, block.Z0 + j, v);
                }
            }
            Slump.Run(ground, new Slump.Pile { Sign = 1, X = dab.X, Z = dab.Z, Radius = radius, Top = Shaping.Highest });
        }
    }

    internal sealed class SmoothBrush : ShapingBrush
    {
        public override ToolKind Kind => ToolKind.Smooth;
        protected override void Work(Dab dab, Ground ground) => Level(dab, ground, ToolKind.Smooth);
    }

    /// <summary>Levels to where the stroke began.</summary>
    internal sealed class FlattenBrush : ShapingBrush
    {
        public override ToolKind Kind => ToolKind.Flatten;
        protected override void Work(Dab dab, Ground ground) =>
            Level(dab, ground, Shaping.Shift ? ToolKind.Smooth : ToolKind.Flatten);
    }

    internal sealed class RoughenBrush : ShapingBrush
    {
        public override ToolKind Kind => ToolKind.Roughen;
        protected override void Work(Dab dab, Ground ground) =>
            Level(dab, ground, Shaping.Shift ? ToolKind.Smooth : ToolKind.Roughen);
    }

    /// <summary>
    /// Lifts a steep plateau of the chosen height. Every cell has a fixed goal, so repeated strokes settle
    /// instead of growing; the rim steps in and out from block to block, and its wall is bare rock.
    /// </summary>
    internal sealed class PlateauBrush : ShapingBrush
    {
        private const float Cell = 3.5f; // metres across a block of rock

        public override ToolKind Kind => ToolKind.Cliff;
        protected override int Sea => Shaping.Shift ? 0 : 1;

        /// <summary>Blocks of rock: each with two numbers of its own, blending only at their edges.</summary>
        private static void Crag(float x, float z, out float a, out float b)
        {
            float u = x / Cell, v = z / Cell;
            int i0 = (int)Math.Floor(u), j0 = (int)Math.Floor(v);
            float first = 1000f, second = 1000f, a1 = 0f, b1 = 0f, a2 = 0f, b2 = 0f;
            for (int j = j0 - 1; j <= j0 + 1; j++)
            for (int i = i0 - 1; i <= i0 + 1; i++)
            {
                // Whole numbers fall on the noise's own grid, so each block gets its own values.
                float ox = i + Noise.Value(i, j) - u, oz = j + Noise.Value(i + 57, j + 131) - v;
                float d = (float)Math.Sqrt(ox * ox + oz * oz) * Cell;
                float ka = Noise.Value(i + 211, j + 17) * 2f - 1f, kb = Noise.Value(i + 5, j + 307);
                if (d < first)
                {
                    second = first; a2 = a1; b2 = b1;
                    first = d; a1 = ka; b1 = kb;
                }
                else if (d < second)
                {
                    second = d; a2 = ka; b2 = kb;
                }
            }
            float blend = .5f * Clamp(1f - (second - first) / 1.2f);
            a = a1 + (a2 - a1) * blend;
            b = b1 + (b2 - b1) * blend;
        }

        protected override void Work(Dab dab, Ground ground)
        {
            if (Shaping.Shift)
            {
                Level(dab, ground, ToolKind.Smooth);
                return;
            }
            float radius = dab.Radius, x = dab.X, z = dab.Z, amount = Rate(radius) * Seconds, blend = Share(1.5f * amount);
            float level = ground.Level + Shaping.CliffHeight, lift = Shaping.CliffHeight;
            float wild = Noise.Smooth(2f, 6f, lift) * Noise.Smooth(3f, 8f, radius), roll = wild * Math.Min(1.6f, .08f * lift);
            float broad = Noise.Smooth(2.5f, 6f, radius), dense = Lerp(1.6f, 1f, broad), jut = Lerp(.35f, .6f, broad);
            var block = Block.Around(x, z, radius + 4f, 0);
            for (int cz = block.Z0; cz < block.Z0 + block.H; cz++)
            for (int cx = block.X0; cx < block.X0 + block.W; cx++)
            {
                float a = ground.At(cx, cz), wx = cx + .5f - WorldData.Half, wz = cz + .5f - WorldData.Half;
                float fx = wx - x, fz = wz - z, far = (float)Math.Sqrt(fx * fx + fz * fz), away = far - radius * .8f;
                if (far > radius + 4f || level + .6f + roll - 4.5f * Math.Max(0f, away - 4.4f) < a) continue;
                if (!ground.Pattern(cx, cz, out float[] p, out int at))
                {
                    Crag(wx * dense, wz * dense, out p[at], out p[at + 1]);
                    Crag(wx * dense * 2.6f + 40f, wz * dense * 2.6f, out p[at + 2], out p[at + 3]);
                    p[at + 4] = .3f * Slump.Signed(wx / 6f, wz / 6f, 64);
                    if (roll > 0f) p[at + 4] += roll * Clamp(2.4f * Slump.Signed(wx / 14f, wz / 14f, 71), -1f, 1f);
                    p[at + 5] = Noise.Smooth(.16f, .05f, Math.Abs(Slump.Signed(wx / 11f, wz / 11f, 72)));
                    p[at + 6] = Noise.Smooth(-.05f, .1f, Slump.Signed(wx / 19f, wz / 19f, 73));
                }
                float goal = level + p[at + 4];
                if (away > -3f)
                {
                    float c0 = p[at], c1 = p[at + 1], f0 = p[at + 2], f1 = p[at + 3];
                    // Rock blocks step in and out; each leaves a ledge of its own width part-way down.
                    float e = away + Math.Min(1.9f, .3f + radius * .25f) * c0 + jut * f0;
                    float ledge = broad * c1 * 1.8f;
                    if (roll > 0f)
                    {
                        float rim = Noise.Smooth(-3f, -1f, away);
                        float notch = rim * p[at + 5] * p[at + 6];
                        goal -= roll * (.7f * rim * c1 + notch);
                        e += .9f * wild * notch;
                    }
                    goal += .4f * (f1 - .5f) - Math.Max(4.5f, lift * .7f) * (Clamp(e) + Math.Max(0f, e - 1f - ledge));
                }
                if (goal <= a) continue;
                // One sweep of the pointer builds the wall; holding only finishes it.
                ground.Set(cx, cz, a + Math.Min(goal - a, (goal - a) * Math.Max(blend, Shaping.Strength) + Math.Max(2f * amount, lift * Shaping.Strength)));
            }
        }
    }

    /// <summary>Paints what covers the ground; with Shift, gives it back to nature.</summary>
    internal abstract class GroundBrush : Brush
    {
        protected abstract GroundKind Paint { get; }

        public override Area Begin(Dab dab)
        {
            Shaping.Pressed();
            Shaping.Ticks = 3;
            Area area = dab.Here();
            Shaping.Ticks = 2;
            return area;
        }

        public override void Cell(Dab dab, int x, int z)
        {
            byte cell = (byte)dab.Get(Layer.Ground, x, z);
            GroundKind had = GroundPaint.Kind(cell);
            int strength = GroundPaint.Strength(cell);
            // The brush's own shape is the limit, so holding it never hardens into a disc.
            int goal = (int)(GroundPaint.Strongest * Noise.Smooth(1f, .55f, dab.D) + .5f);
            int step = Math.Max(1, (int)(goal * Math.Min(1f, 10f * Shaping.Strength * Shaping.Tick * Shaping.Ticks) + .5f));
            if (goal == 0) return;
            if (Shaping.Shift || Paint == GroundKind.Auto) strength -= step;
            else if (had == Paint || had == GroundKind.Auto)
            {
                had = Paint;
                strength = Math.Max(strength, Math.Min(goal, strength + step));
            }
            else
            {
                // Over another cover: it gives way first, then the new one comes.
                strength -= step * 2;
                if (strength <= 0)
                {
                    had = Paint;
                    strength = Math.Min(goal, 1 - strength);
                }
            }
            dab.Set(Layer.Ground, x, z, GroundPaint.Pack(had, strength));
        }
    }

    internal sealed class SandBrush : GroundBrush
    {
        public override ToolKind Kind => ToolKind.Sand;
        protected override GroundKind Paint => GroundKind.Sand;
    }

    internal sealed class GrassBrush : GroundBrush
    {
        public override ToolKind Kind => ToolKind.Grass;
        protected override GroundKind Paint => GroundKind.Grass;
    }

    internal sealed class BareRockBrush : GroundBrush
    {
        public override ToolKind Kind => ToolKind.BareRock;
        protected override GroundKind Paint => GroundKind.Rock;
    }

    /// <summary>Gives the ground back to nature.</summary>
    internal sealed class NaturalBrush : GroundBrush
    {
        public override ToolKind Kind => ToolKind.Natural;
        protected override GroundKind Paint => GroundKind.Auto;
    }
}
