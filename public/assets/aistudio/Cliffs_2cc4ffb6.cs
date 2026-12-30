// after Shadeland (MIT), src/world/cliffs.js
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Wildbrush.Core;

namespace Wildbrush.World
{
    // The cliffs and rocks' own file.

    /// <summary>What kind of rock shape; the first six in the order of Scenery's RockFamily.</summary>
    public enum CragKind
    {
        Pebble,
        Small,
        Rock,
        Great,
        Stack,
        Buttress,
        /// <summary>Grass hanging over the brow of a wall.</summary>
        Tuft
    }

    /// <summary>One rock to draw. Yaw in radians; its front (+z) looks that way.</summary>
    public struct Crag
    {
        public CragKind Kind;
        public int Variant;
        public float X, Y, Z, Yaw;
        /// <summary>Metres across and, for buttresses and stacks, from foot to top.</summary>
        public float Wide, High;
        /// <summary>A buttress leans back this many metres over its height, and its top rises this much per metre along the wall.</summary>
        public float Run, Skew;
        /// <summary>A number from 0 to 1 of its own, for its colours.</summary>
        public float Tone;
    }

    /// <summary>
    /// Rock that dresses steep ground: a few tall buttresses per wall, fallen blocks at their feet, half-buried
    /// boulders where the steep patch is too small for a wall, and grass over the brow. Only the shape of the
    /// final ground decides, and only the ground nearby: the same land gives the same rocks, and an edit
    /// changes nothing far from it.
    /// </summary>
    public static class Cliffs
    {
        /// <summary>Metres; each cell offers at most one buttress.</summary>
        public const float Cell = 6f;
        private const int Tries = 16;
        private const float Reach = 10f, Drop = 1.7f, Slim = 2f, Sunk = -2f, Turf = .15f;
        private const int Across = (int)(WorldData.Size / Cell);

        private sealed class Offer
        {
            public ulong Sign;
            public bool Has, Steep;
            public float X, Z, Nx, Nz, Foot, Wide, High, Run, Out, Skew, Rank;
            public float SteepX, SteepZ, SteepY;
            public readonly List<Crag> Tufts = new List<Crag>();
        }

        private static readonly ConditionalWeakTable<WorldData, Dictionary<int, Offer>> known =
            new ConditionalWeakTable<WorldData, Dictionary<int, Offer>>();

        /// <summary>The ground, metres above the water, sampled every half metre and remembered while one survey lasts.</summary>
        private sealed class Ground
        {
            private readonly WorldData world;
            private readonly Dictionary<long, float> had = new Dictionary<long, float>();

            public Ground(WorldData world) => this.world = world;

            private float Corner(int x, int z)
            {
                long key = ((long)x << 32) ^ (uint)z;
                if (had.TryGetValue(key, out float h)) return h;
                return had[key] = world.Height(x * .5f, z * .5f) - WorldData.WaterLevel;
            }

            public float At(float x, float z)
            {
                float gx = x * 2f, gz = z * 2f;
                int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
                float fx = gx - ix, fz = gz - iz;
                float a = Corner(ix, iz), b = Corner(ix + 1, iz), c = Corner(ix, iz + 1), d = Corner(ix + 1, iz + 1);
                float near = a + (b - a) * fx, far = c + (d - c) * fx;
                return near + (far - near) * fz;
            }

            /// <summary>Rise over run around this point, and the level way downhill.</summary>
            public float Slope(float x, float z, float r, out float nx, out float nz)
            {
                float gx = (At(x + r, z) - At(x - r, z)) / (2 * r), gz = (At(x, z + r) - At(x, z - r)) / (2 * r);
                float steep = (float)Math.Sqrt(gx * gx + gz * gz);
                nx = steep > 1e-4f ? -gx / steep : 0f;
                nz = steep > 1e-4f ? -gz / steep : 0f;
                return steep;
            }

            public bool Rock(float x, float z) => Slope(x, z, .75f, out _, out _) > .8f;
        }

        private static float Chance(int i, int j, int salt, int seed) =>
            (float)Hash.Seeded(seed).Add("crag").Add(i).Add(j).Add(salt).Unit;

        /// <summary>Is there any steep ground in or beside this cell at all? Cheap: most of a world is flat.</summary>
        private static bool Rises(Ground ground, float x0, float z0)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (int b = -1; b <= 3; b++)
            for (int a = -1; a <= 3; a++)
            {
                float h = ground.At(x0 + a * 3f, z0 + b * 3f);
                low = Math.Min(low, h);
                high = Math.Max(high, h);
            }
            return high - low > 1.6f && high > .6f;
        }

        /// <summary>A fingerprint of everything near a cell that its ground is made of.</summary>
        private static ulong Sign(WorldData world, float cx, float cz)
        {
            ulong h = 1469598103934665603UL ^ (ulong)(uint)world.Seed;
            unchecked
            {
                int x0 = Math.Max(0, (int)(cx + WorldData.Half) - 15), x1 = Math.Min(WorldData.Size - 1, (int)(cx + WorldData.Half) + 15);
                int z0 = Math.Max(0, (int)(cz + WorldData.Half) - 15), z1 = Math.Min(WorldData.Size - 1, (int)(cz + WorldData.Half) + 15);
                byte[] water = world.Maps[(int)Layer.Water], cliff = world.Maps[(int)Layer.Cliff];
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = WorldData.Cell(x, z);
                    ulong v = (ushort)world.Land[c] | (ulong)water[c] << 16 | (ulong)cliff[c] << 24;
                    h = (h ^ v) * 1099511628211UL;
                }
                for (int z = -4; z <= 4; z++)
                for (int x = -4; x <= 4; x++)
                    h = (h ^ (ulong)(long)(Math.Max(-20f, Math.Min(20f, world.Shore(cx + x * 3.5f, cz + z * 3.5f))) * 16f)) * 1099511628211UL;
            }
            return h;
        }

        /// <summary>Foot of the wall below the rim: how far out, and at which level the fall ends.</summary>
        private static void FootOf(Ground ground, float x, float z, float nx, float nz, out float run, out float foot)
        {
            float At(float far) => ground.At(x + nx * far, z + nz * far);
            float d = .75f, h = At(d);
            // A narrow ledge on the way down does not end the wall.
            while (d < Reach - 2.5f && h > -2.5f && h - Math.Min(At(d + .5f), Math.Min(At(d + 1f), At(d + 2f))) > .35f) h = At(d += .5f);
            run = d;
            foot = h;
        }

        /// <summary>How far the front of a buttress of width 1 stands before its axis, across <paramref name="u"/> and up <paramref name="t"/>.</summary>
        private static float Front(float u, float t) => .27f - .28f * Math.Abs(u) - .1f * t;

        private static readonly float[] Lines = { -.42f, -.25f, -.08f, .08f, .25f, .42f }, Marks = { .15f, .3f, .45f, .6f, .7f, .8f, .88f, .95f };

        private struct Wall
        {
            public Ground Ground;
            public float X, Z, Nx, Nz;
            /// <summary>The ground <paramref name="u"/> metres along the wall and <paramref name="v"/> metres out from the rim.</summary>
            public float At(float u, float v) => Ground.At(X + Nz * u + Nx * v, Z - Nx * u + Nz * v);
        }

        /// <summary>
        /// Fits a buttress to the wall: moves it out until it stands proud of the rock from foot to top, or cuts
        /// it down to where it does, and keeps its corners out of the turf. False when most of it would stay buried
        /// or hang free.
        /// </summary>
        private static bool Seat(in Wall wall, float w, float run, float foot, float high, float skew, float proud,
            out float seatedHigh, out float seatedRun, out float seatedOut)
        {
            float step = Math.Min(.3f, w * .08f);
            var reach = new float[Lines.Length, 8];
            for (int i = 0; i < Lines.Length; i++)
            {
                float d = run + 2.5f, u = Lines[i];
                for (int k = 0; k < Marks.Length; k++)
                {
                    while (d > -1.5f && wall.At(u * w, d) < foot + Marks[k] * high + skew * u * w) d -= step;
                    reach[i, k] = d;
                }
            }
            float limit = .7f + .25f * w, shift = -.35f * w, top = 0f;
            for (int k = 0; k < Marks.Length; k++)
            {
                float push = float.MinValue;
                for (int i = 0; i < Lines.Length; i++) push = Math.Max(push, reach[i, k] - run * (1 - Marks[k]) - Front(Lines[i], Marks[k]) * w);
                float need = push + proud;
                if (need > limit && Marks[k] > .4f) break;
                shift = Math.Max(shift, Math.Min(need, limit));
                top = Marks[k];
            }
            float kept = Math.Min(top < .95f ? top : 1f, Slim * w / high), lean = run * kept, axis = run + shift;
            high *= kept;
            // Whatever part of the top lies behind the rim stays under the turf there.
            foreach (float u in new[] { -.48f, -.36f, -.12f, .12f, .36f, .48f })
            foreach (float v in new[] { -.12f, 0f, .12f })
            {
                float turf = wall.At(u * w, axis - lean + v * w);
                if (turf > foot + .45f * high && turf - wall.At(u * w, axis - lean + v * w + .6f) < .5f) high = Math.Min(high, turf + Turf - foot - skew * u * w);
            }
            int seen = 0, loose = 0;
            foreach (float u in Lines)
            foreach (float t in new[] { .12f, .35f, .58f, .8f, .96f })
            {
                float y = foot + t * high + skew * u * w, v = axis - lean * t;
                if (wall.At(u * w, v + Front(u, t) * w) < y) seen++;
                if (wall.At(u * w, v - .25f * w) < y - .5f) loose++;
            }
            int all = Lines.Length * 5;
            seatedHigh = high;
            seatedRun = lean;
            seatedOut = axis;
            return !(seen < .45f * all || loose > .15f * all || foot + high < Sunk);
        }

        /// <summary>What a cell offers: a buttress or none, its first steep spot and the grass over its brows.</summary>
        private static Offer Survey(WorldData world, Ground ground, int i, int j)
        {
            var found = new Offer();
            int seed = world.Seed;
            float x0 = i * Cell - WorldData.Half, z0 = j * Cell - WorldData.Half;
            Tufts(ground, i, j, seed, found.Tufts);
            int grassy = 0;
            for (int q = 0; q < Tries; q++)
            {
                float x = x0 + ((q * 7) % 4 + Chance(i, j, 100 + q, seed)) * (Cell / 4);
                float z = z0 + (((q * 7) % Tries) / 4 + Chance(i, j, 200 + q, seed)) * (Cell / 4);
                if (ground.At(x, z) < -1f || ground.Slope(x, z, 1f, out _, out _) < .9f) continue;
                if (ground.Slope(x, z, 2.2f, out float nx, out float nz) < 1e-3f) continue;
                var wall = new Wall { Ground = ground, X = x, Z = z, Nx = nx, Nz = nz };
                if (!found.Steep)
                {
                    found.Steep = true;
                    found.SteepX = x;
                    found.SteepZ = z;
                    found.SteepY = wall.At(0, 0);
                }
                // Up to the rim, where the ground behind turns level.
                for (int up = 0; up < 9 && wall.At(0, -1.2f) - wall.At(0, -.4f) > .65f; up++)
                {
                    x -= nx * .6f;
                    z -= nz * .6f;
                    wall.X = x;
                    wall.Z = z;
                }
                // On a small landform the rim is near.
                FootOf(ground, x, z, nx, nz, out float run, out float foot);
                float back = Math.Max(.3f, Math.Min(.9f, run * .35f)), crest = wall.At(0, -back), drop = crest - foot;
                if (crest < 1.2f || drop < Drop || run > .9f * drop || crest - wall.At(0, 0) > 1.6f || wall.At(0, -2.4f) - crest > 1.3f) continue;
                if (!ground.Rock(x + nx * run * .35f, z + nz * run * .35f))
                {
                    if (++grassy > 2) break;
                    continue;
                }
                // As wide as the wall allows: both shoulders need a crest of similar height with most of the drop below it.
                float usual = 6.2f + 3.2f * Chance(i, j, 53, seed);
                float widest = Math.Min(Math.Max(usual, Math.Min(.6f * drop, 12f)), 1.9f * drop);
                for (float w = widest; w > 1f; w *= .84f)
                {
                    float a = wall.At(-.4f * w, -back), b = wall.At(.4f * w, -back), low = crest - .3f * drop, least = .5f * drop;
                    if (a < low || b < low || a - wall.At(-.4f * w, run * .8f) < least || b - wall.At(.4f * w, run * .8f) < least) continue;
                    // One connected face of rock, not a bump on a meadow.
                    int face = 0;
                    foreach (float u in new[] { -.4f, 0f, .4f })
                    foreach (float v in new[] { .2f, .55f, .9f })
                        if (ground.Rock(x + nz * u * w + nx * v * run, z - nx * u * w + nz * v * run))
                            face++;
                    if (face < 5) continue;
                    float skew = Math.Max(-.22f, Math.Min(.22f, (b - a) / (.8f * w)));
                    // The top stays under the turf all along the wall.
                    float brow = crest;
                    foreach (float u in new[] { -.5f, -.4f, -.2f, .2f, .4f, .5f }) brow = Math.Min(brow, wall.At(u * w, -back) - skew * u * w);
                    if (crest - brow > .3f * drop) continue;
                    // Neighbours stand out by different amounts, so their feet do not line up.
                    if (!Seat(wall, w, run, foot, brow + Turf - foot, skew, .1f * w + .08f * w * Chance(i, j, 55, seed),
                            out float high, out float lean, out float axis) || high < Drop * .7f)
                        continue;
                    found.Has = true;
                    found.X = x;
                    found.Z = z;
                    found.Nx = nx;
                    found.Nz = nz;
                    found.Foot = foot;
                    found.Wide = w;
                    found.High = high;
                    found.Run = lean;
                    found.Out = axis;
                    found.Skew = skew;
                    found.Rank = Chance(i, j, 54, seed);
                    return found;
                }
            }
            return found;
        }

        /// <summary>Grass along every brow: flat behind, falling away in front.</summary>
        private static void Tufts(Ground ground, int i, int j, int seed, List<Crag> into)
        {
            const float gap = .75f;
            const int across = (int)(Cell / gap);
            float x0 = i * Cell - WorldData.Half, z0 = j * Cell - WorldData.Half;
            for (int b = 0; b < across; b++)
            for (int a = 0; a < across; a++)
            {
                int q = b * across + a;
                float x = x0 + (a + Chance(i, j, 300 + q, seed)) * gap, z = z0 + (b + Chance(i, j, 400 + q, seed)) * gap;
                if (ground.Slope(x, z, .75f, out float nx, out float nz) < .25f) continue;
                float h = ground.At(x, z);
                if (h < 1f || h - ground.At(x + nx * .9f, z + nz * .9f) < .85f || ground.At(x - nx * .9f, z - nz * .9f) - h > .45f) continue;
                into.Add(new Crag
                {
                    Kind = CragKind.Tuft, Variant = q, X = x, Y = h + WorldData.WaterLevel, Z = z, Yaw = (float)Math.Atan2(nx, nz),
                    Wide = .6f + .5f * Chance(i, j, 500 + q, seed), Tone = Chance(i, j, 600 + q, seed)
                });
            }
        }

        private sealed class Site
        {
            public WorldData World;
            public Ground Ground;
            public Dictionary<int, Offer> Known;
            private readonly Dictionary<int, Offer> now = new Dictionary<int, Offer>();
            private static readonly Offer Nothing = new Offer();

            public Offer Of(int i, int j)
            {
                if (i < 0 || j < 0 || i >= Across || j >= Across) return Nothing;
                int id = j * Across + i;
                if (now.TryGetValue(id, out Offer offer)) return offer;
                float x0 = i * Cell - WorldData.Half, z0 = j * Cell - WorldData.Half;
                if (!Rises(Ground, x0, z0)) return now[id] = Nothing;
                ulong sign = Sign(World, x0 + Cell / 2, z0 + Cell / 2);
                if (!Known.TryGetValue(id, out offer) || offer.Sign != sign)
                {
                    offer = Survey(World, Ground, i, j);
                    offer.Sign = sign;
                    Known[id] = offer;
                }
                return now[id] = offer;
            }

            /// <summary>Where buttresses crowd each other the one of higher rank stands. Looks only a few cells far.</summary>
            public bool Stands(int i, int j, int depth)
            {
                Offer a = Of(i, j);
                float rank = a.Rank + (j * Across + i) * 1e-6f;
                for (int v = j - 2; v <= j + 2; v++)
                for (int u = i - 2; u <= i + 2; u++)
                {
                    Offer b = Of(u, v);
                    if (!b.Has || (u == i && v == j) || b.Rank + (v * Across + u) * 1e-6f <= rank) continue;
                    float dx = b.X - a.X, dz = b.Z - a.Z, near = .32f * (a.Wide + b.Wide);
                    if (dx * dx + dz * dz <= near * near && (depth <= 0 || Stands(u, v, depth - 1))) return false;
                }
                return true;
            }
        }

        private static Site Begin(WorldData world) =>
            new Site { World = world, Ground = new Ground(world), Known = known.GetOrCreateValue(world) };

        /// <summary>
        /// Could anything in or around this square be steep? A look every three metres, far cheaper than dressing it.
        /// </summary>
        public static bool Rugged(WorldData world, float x0, float z0, float size)
        {
            const float step = 3f;
            int across = (int)Math.Ceiling((size + 2 * Cell) / step) + 1;
            var before = new float[across];
            bool Falls(float a, float b) => Math.Abs(a - b) > .9f && Math.Max(a, b) > WorldData.WaterLevel;
            for (int j = 0; j < across; j++)
            {
                float last = 0f;
                for (int i = 0; i < across; i++)
                {
                    float h = world.Height(x0 - Cell + i * step, z0 - Cell + j * step);
                    if ((i > 0 && Falls(h, last)) || (j > 0 && Falls(h, before[i]))) return true;
                    before[i] = last = h;
                }
            }
            return false;
        }

        /// <summary>The rocks of every cell whose corner lies in this square.</summary>
        public static void Dress(WorldData world, float x0, float z0, float size, List<Crag> into)
        {
            Site site = Begin(world);
            int from = (int)Math.Ceiling((x0 + WorldData.Half) / Cell), to = (int)Math.Ceiling((x0 + size + WorldData.Half) / Cell);
            int back = (int)Math.Ceiling((z0 + WorldData.Half) / Cell), front = (int)Math.Ceiling((z0 + size + WorldData.Half) / Cell);
            for (int j = Math.Max(0, back); j < Math.Min(Across, front); j++)
            for (int i = Math.Max(0, from); i < Math.Min(Across, to); i++)
                RocksOf(site, i, j, into);
        }

        private static bool Free(WorldData world, float x, float z, float radius)
        {
            foreach (Cabin c in world.Cabins)
            {
                float near = radius + 4.2f;
                if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < near * near) return false;
            }
            foreach (Thing t in world.Things)
                if (ThingRules.Of(t.Kind).Clears(t, x, z, radius))
                    return false;
            return true;
        }

        private static void RocksOf(Site site, int i, int j, List<Crag> into)
        {
            Offer a = site.Of(i, j);
            WorldData world = site.World;
            int seed = world.Seed;
            float Next(int k) => Chance(i, j, k, seed);
            foreach (Crag tuft in a.Tufts)
                if (Free(world, tuft.X, tuft.Z, .3f))
                    into.Add(tuft);
            void Loose(CragKind kind, float x, float z, float wide, float y, int k)
            {
                if (!Free(world, x, z, wide * .5f)) return;
                into.Add(new Crag
                {
                    Kind = kind, Variant = (int)(Next(k + 1) * 97), X = x, Y = y + WorldData.WaterLevel, Z = z, Wide = wide, High = wide,
                    Yaw = Next(k + 2) * 6.2832f, Tone = Next(k + 3)
                });
            }
            if (!a.Has)
            {
                if (!a.Steep || Next(61) > .35f) return;
                float s = 1.2f + 1.1f * Next(62), x = a.SteepX, z = a.SteepZ;
                float high = float.MinValue, low = float.MaxValue;
                foreach (var (u, v) in new[] { (3f, 0f), (-3f, 0f), (0f, 3f), (0f, -3f) })
                {
                    float h = site.Ground.At(x + u, z + v);
                    high = Math.Max(high, h);
                    low = Math.Min(low, h);
                }
                if (high - low < Drop * 2.5f) Loose(CragKind.Rock, x, z, s, a.SteepY - s * .28f, 63);
                return;
            }
            if (!site.Stands(i, j, 2)) return;
            if (Free(world, a.X + a.Nx * a.Out, a.Z + a.Nz * a.Out, a.Wide * .4f))
                into.Add(new Crag
                {
                    Kind = CragKind.Buttress, Variant = (int)(Next(70) * 97), X = a.X + a.Nx * a.Out, Y = a.Foot + WorldData.WaterLevel, Z = a.Z + a.Nz * a.Out,
                    Yaw = (float)Math.Atan2(a.Nx, a.Nz), Wide = a.Wide, High = a.High, Run = a.Run, Skew = a.Skew, Tone = Next(71)
                });
            // Fallen blocks: one or two big ones against the foot, small ones and pebbles further out.
            float share = Math.Min(1f, a.Wide / 5f);
            int stones = (int)Math.Round((5 + Next(64) * 5) * share), big = Next(65) < .5f ? 1 : 2;
            for (int k = 0; k < stones + 10; k++)
            {
                bool block = k < big, pebble = k >= stones;
                float r = Next(1000 + k);
                float s = block ? (.22f + .1f * r) * a.Wide : pebble ? .18f + .3f * r * r : (.35f + .8f * r * r) * Math.Min(1f, a.Wide / 4f);
                float u = (Next(2000 + k) - .5f) * a.Wide * (pebble ? 1.5f : 1.15f);
                float d = a.Out + .16f * a.Wide + (block ? .3f : .2f + (pebble ? 3.4f : 2.4f) * Next(3000 + k));
                float px = a.X + a.Nx * d + a.Nz * u, pz = a.Z + a.Nz * d - a.Nx * u, y = site.Ground.At(px, pz);
                if (y < a.Foot + 2f && y + s * .6f > Sunk)
                    Loose(block ? CragKind.Rock : pebble ? CragKind.Pebble : CragKind.Small, px, pz, s, y - s * .12f, 4000 + k * 4);
            }
        }

        /// <summary>The rock a placed thing stands for.</summary>
        public static Crag Single(WorldData world, in Thing thing)
        {
            float ground = world.Height(thing.X, thing.Z);
            var crag = new Crag
            {
                Variant = thing.Seed, X = thing.X, Z = thing.Z, Yaw = thing.Yaw * (float)Math.PI / 180f,
                Tone = (thing.Seed & 1023) / 1023f
            };
            switch (thing.Kind)
            {
                case ThingKind.SeaStack:
                    crag.Kind = CragKind.Stack;
                    crag.High = 6.5f * thing.Size;
                    crag.Wide = crag.High * .7f;
                    crag.Y = ground - .1f * thing.Size;
                    break;
                case ThingKind.Boulder:
                    crag.Kind = CragKind.Great;
                    crag.Wide = crag.High = 3.2f * thing.Size;
                    crag.Y = ground - .25f * thing.Size;
                    break;
                default:
                    crag.Kind = CragKind.Rock;
                    crag.Wide = crag.High = 1.5f * thing.Size;
                    crag.Y = ground - .12f * thing.Size;
                    break;
            }
            return crag;
        }

        public static bool IsRock(ThingKind kind) => kind == ThingKind.Rock || kind == ThingKind.Boulder || kind == ThingKind.SeaStack;

        /// <summary>The level room a placed rock takes, metres from its middle.</summary>
        public static float Radius(in Thing thing) =>
            thing.Size * (thing.Kind == ThingKind.SeaStack ? 2.3f : thing.Kind == ThingKind.Boulder ? 1.5f : .7f);

        /// <summary>Push a body of this radius, feet at <paramref name="y"/>, out of one rock.</summary>
        public static void Push(in Crag c, ref float x, ref float z, float y, float radius)
        {
            if (c.Kind == CragKind.Pebble || c.Kind == CragKind.Tuft || (c.Kind == CragKind.Small && c.Wide < 1f)) return;
            float dx = x - c.X, dz = z - c.Z;
            if (c.Kind == CragKind.Buttress)
            {
                float t = (y - c.Y) / Math.Max(c.High, .1f);
                if (t > .92f || t < -.6f) return;
                float sin = (float)Math.Sin(c.Yaw), cos = (float)Math.Cos(c.Yaw);
                float u = dx * cos - dz * sin, v = dx * sin + dz * cos;
                if (Math.Abs(u) > .46f * c.Wide + radius) return;
                t = Math.Max(0f, t);
                float face = Front(Math.Max(-.5f, Math.Min(.5f, u / c.Wide)), t) * c.Wide - c.Run * t + radius;
                if (v >= face || v < face - .5f * c.Wide - radius) return;
                x += (face - v) * sin;
                z += (face - v) * cos;
                return;
            }
            float top = c.Y + (c.Kind == CragKind.Stack ? c.High : c.Wide * .65f);
            if (y > top - .25f) return;
            float keep = radius + c.Wide * (c.Kind == CragKind.Stack ? .34f : .4f), far = (float)Math.Sqrt(dx * dx + dz * dz);
            if (far >= keep) return;
            if (far < .001f)
            {
                dx = 1f;
                dz = 0f;
                far = 1f;
            }
            x = c.X + dx / far * keep;
            z = c.Z + dz / far * keep;
        }
    }

    /// <summary>What the walker cannot pass through: the buttresses and fallen blocks nearby, and the placed rocks.</summary>
    public sealed class CliffWalls
    {
        private readonly WorldData world;
        private readonly List<Crag> near = new List<Crag>();
        private int cellX = int.MinValue, cellZ;

        public CliffWalls(WorldData world) => this.world = world;

        public void Push(ref float x, ref float z, float y, float radius)
        {
            int i = (int)Math.Floor(x / 8f), j = (int)Math.Floor(z / 8f);
            if (i != cellX || j != cellZ)
            {
                cellX = i;
                cellZ = j;
                near.Clear();
                Cliffs.Dress(world, i * 8f - 12f, j * 8f - 12f, 32f, near);
                foreach (Thing t in world.Things)
                    if (Cliffs.IsRock(t.Kind) && Math.Abs(t.X - x) < 24f && Math.Abs(t.Z - z) < 24f)
                        near.Add(Cliffs.Single(world, t));
            }
            foreach (Crag c in near) Cliffs.Push(c, ref x, ref z, y, radius);
        }
    }

    internal abstract class StoneRule : ThingRule
    {
        public override string Refusal => "no room for a rock here";
        /// <summary>The deepest water it may stand in.</summary>
        protected abstract float Deepest { get; }

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made)
        {
            made = new Thing
            {
                Kind = Kind, X = x, Z = z, Seed = seed, Size = .8f + (seed & 255) / 255f * .45f,
                Yaw = (float)((turn + Hash.Seeded(seed).Add("turn").Unit * 360) % 360)
            };
            float r = Cliffs.Radius(made);
            float far = (float)Math.Sqrt(x * x + z * z);
            if (far > WorldData.WalkRadius || WorldData.WaterLevel - world.Height(x, z) > Deepest) return false;
            foreach (Cabin c in world.Cabins)
                if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < (r + 4.5f) * (r + 4.5f))
                    return false;
            foreach (Thing other in world.Things)
            {
                if (Cliffs.IsRock(other.Kind))
                {
                    float apart = (r + Cliffs.Radius(other)) * .7f;
                    if ((other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z) < apart * apart) return false;
                }
                else if (other.Kind == ThingKind.Boat)
                {
                    float apart = r + Things.BoatHalfLength;
                    if ((other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z) < apart * apart) return false;
                }
                else if (ThingRules.Of(other.Kind).Clears(other, x, z, r)) return false;
            }
            return true;
        }

        public override float Ring => 1.3f;
        public override float Reach(in Thing thing) => Cliffs.Radius(thing) + 2f;
        public override bool Clears(in Thing thing, float x, float z, float margin) => Within(thing, x, z, Cliffs.Radius(thing) * .8f + margin);
    }

    internal sealed class RockRule : StoneRule
    {
        public override ThingKind Kind => ThingKind.Rock;
        protected override float Deepest => .7f;
    }

    internal sealed class BoulderRule : StoneRule
    {
        public override ThingKind Kind => ThingKind.Boulder;
        public override float Ring => 2f;
        protected override float Deepest => 1.6f;
    }

    internal sealed class SeaStackRule : StoneRule
    {
        public override ThingKind Kind => ThingKind.SeaStack;
        public override string Name => "sea stack";
        public override string Refusal => "no room for a sea stack here";
        public override float Ring => 3f;
        protected override float Deepest => 4f;
    }
}
