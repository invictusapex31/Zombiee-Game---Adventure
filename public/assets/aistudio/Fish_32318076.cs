// after Shadeland (MIT), props/fish.js: schools of small silver fish that swim closed routes in the shallows.
// The motion is his: each school loops a smooth route, every fish keeps its own lag, drift and sway, and a fish's
// place is a function of the time alone. Added by us: fish near the walker or the boat turn away from them, which
// is still a function of the time and of where those are. The painting is the shader's job.
// No scene and no Unity types here: the caller gives the floor, the sea level and what stands in the water.

using System;
using System.Collections.Generic;

namespace Wildbrush.Wildlife
{
    /// <summary>A point in metres: x and z across the sea, y up.</summary>
    public struct Point3
    {
        public float X, Y, Z;

        public Point3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>What the fish need to know about the world: the floor, the sea level, and what stands in the water.</summary>
    public sealed class Sea
    {
        /// <summary>Schools swim only where the water is at least this deep...</summary>
        public const float MinDepth = .5f;
        /// <summary>...and at most this deep.</summary>
        public const float MaxDepth = 2.5f;

        private readonly Func<float, float, float> floor;
        private readonly Func<float, float, bool> obstacle;

        /// <summary>The sea level.</summary>
        public float Tide { get; }

        /// <param name="floor">Height of the sea floor, or of land, at x, z.</param>
        /// <param name="tide">Sea level.</param>
        /// <param name="obstacle">Boulders and the like that schools keep clear of; may be null.</param>
        public Sea(Func<float, float, float> floor, float tide, Func<float, float, bool> obstacle = null)
        {
            this.floor = floor ?? throw new ArgumentNullException(nameof(floor));
            Tide = tide;
            this.obstacle = obstacle;
        }

        /// <summary>Height of the floor, or of land, at x, z.</summary>
        public float Floor(float x, float z) => floor(x, z);

        /// <summary>How deep the water is at x, z in metres; below zero on land.</summary>
        public float Depth(float x, float z) => Tide - floor(x, z);

        /// <summary>Where a school may swim: 0.5 to 2.5 m deep, and clear of anything in the water.</summary>
        public bool Swimmable(float x, float z, float deepest = MaxDepth)
        {
            float depth = Depth(x, z);
            return depth >= MinDepth && depth <= deepest && (obstacle == null || !obstacle(x, z));
        }
    }

    /// <summary>
    /// A closed smooth loop, resampled at equal steps, with its corners rounded off and a bend measure for each step,
    /// so that schools open out in bends. after Shadeland (MIT), props/fish.js, class Route.
    /// </summary>
    public sealed class Route
    {
        /// <summary>Samples per loop.</summary>
        public const int Steps = 256;

        /// <summary>Schools narrow in bends, so inner fish keep swimming forward and outer ones need not race.</summary>
        private const float Squeeze = 2.2f;

        /// <summary>Length of the loop in metres.</summary>
        public readonly float Length;
        private readonly float[] xz = new float[Steps * 2];
        private readonly float[] bend = new float[Steps];

        /// <param name="loop">Corner points as x, z pairs; the loop closes back to the first.</param>
        public Route(float[] loop)
        {
            int n = loop.Length / 2;
            if (n < 3) throw new ArgumentException("a route needs three corners", nameof(loop));

            var dense = new List<float>(n * 64 + 2);
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 32; k++)
                {
                    float t = k / 32f;
                    dense.Add(Spline(loop, n, i, t, 0));
                    dense.Add(Spline(loop, n, i, t, 1));
                }
            dense.Add(dense[0]);
            dense.Add(dense[1]);

            int m = dense.Count / 2;
            var at = new float[m];
            for (int i = 1; i < m; i++)
                at[i] = at[i - 1] + Hypot(dense[2 * i] - dense[2 * i - 2], dense[2 * i + 1] - dense[2 * i - 1]);
            Length = at[m - 1];
            if (Length < .5f) throw new ArgumentException("a route must have some length", nameof(loop));

            for (int i = 0, j = 0; i < Steps; i++)
            {
                float d = i / (float)Steps * Length;
                while (j + 2 < m && at[j + 1] < d) j++;
                float span = at[j + 1] - at[j], k = span > 0f ? (d - at[j]) / span : 0f;
                for (int c = 0; c < 2; c++) xz[i * 2 + c] = Lerp(dense[j * 2 + c], dense[(j + 1) * 2 + c], k);
            }

            // Round off tight corners: a few binomial passes, about 0.3 m wide.
            for (int pass = 0; pass < 20; pass++)
            {
                var old = (float[])xz.Clone();
                for (int i = 0; i < Steps; i++)
                    for (int c = 0; c < 2; c++)
                        xz[i * 2 + c] = (old[Near(i - 1) + c] + 2 * old[i * 2 + c] + old[Near(i + 1) + c]) / 4f;
            }

            // Curvature averaged over about 0.6 of the loop (1/m).
            int reach = Math.Max(2, (int)Math.Round(.6f * Steps / Length));
            for (int i = 0; i < Steps; i++)
            {
                float sum = 0f;
                for (int w = -reach; w <= reach; w++)
                {
                    int a = Near(i + w - reach), b = Near(i + w), c = Near(i + w + reach);
                    float ux = xz[b] - xz[a], uz = xz[b + 1] - xz[a + 1], vx = xz[c] - xz[b], vz = xz[c + 1] - xz[b + 1];
                    float len = Hypot(ux, uz);
                    sum += Math.Abs((float)Math.Atan2(ux * vz - uz * vx, ux * vx + uz * vz)) / (len > 0f ? len : 1f);
                }
                bend[i] = sum / (2 * reach + 1);
            }
        }

        /// <summary>Middle of the loop, x and z.</summary>
        public void Centre(out float x, out float z)
        {
            x = 0f;
            z = 0f;
            for (int i = 0; i < Steps; i++)
            {
                x += xz[i * 2];
                z += xz[i * 2 + 1];
            }
            x /= Steps;
            z /= Steps;
        }

        /// <summary>The point s metres along the loop, and side metres to the right of travel; gives x and z.</summary>
        public void Point(double s, float side, out float x, out float z)
        {
            double w = s / Length;
            w -= Math.Floor(w);
            double f = w * Steps;
            int i = (int)Math.Floor(f) % Steps;
            float k = (float)(f - Math.Floor(f));
            int a = ((i + Steps - 1) % Steps) * 2, b = i * 2, c = ((i + 1) % Steps) * 2, d = ((i + 2) % Steps) * 2;
            float tx = Lerp(xz[c] - xz[a], xz[d] - xz[b], k), tz = Lerp(xz[c + 1] - xz[a + 1], xz[d + 1] - xz[b + 1], k);
            float l = Hypot(tx, tz);
            if (l == 0f) l = 1f;
            side /= 1 + Squeeze * Math.Abs(side) * Lerp(bend[i], bend[(i + 1) % Steps], k);
            x = Lerp(xz[b], xz[c], k) - (tz / l) * side;
            z = Lerp(xz[b + 1], xz[c + 1], k) + (tx / l) * side;
        }

        /// <summary>Index of loop step i as an offset into the x, z array, wrapping round the loop.</summary>
        private static int Near(int i) => ((i % Steps) + Steps) % Steps * 2;

        private static float Spline(float[] pts, int n, int i, float t, int c)
        {
            float P(int j) => pts[((i + j + n) % n) * 2 + c];
            return .5f * (2 * P(0) + (P(1) - P(-1)) * t + (2 * P(-1) - 5 * P(0) + 4 * P(1) - P(2)) * t * t + (3 * P(0) - P(-1) - 3 * P(1) + P(2)) * t * t * t);
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);
    }

    /// <summary>
    /// One school: a route and its fish, each with its own place along the route, side, depth, size and habits.
    /// after Shadeland (MIT), props/fish.js, the wild school and its habits.
    /// </summary>
    public sealed class School
    {
        /// <summary>One fish: where it is on the route, and the habits that make it its own.</summary>
        public sealed class Member
        {
            public float S, Side, Length, Depth, Seed, A, B, C, Fa, Fb, Fc, Sway0;
        }

        /// <summary>Where a fish's shadow seems to lie from it, in metres, for the usual view from the south.</summary>
        public const float ShadowX = .24f, ShadowZ = .55f;

        /// <summary>Metres kept between neighbours.</summary>
        public const float Apart = .42f;

        public readonly Route Route;
        public readonly float Speed, Phase;
        public readonly Member[] Fish;
        /// <summary>Middle of the school's route.</summary>
        public readonly float CentreX, CentreZ;

        /// <summary>Gives the school <paramref name="count"/> fish, spread out along the route.</summary>
        public School(Route route, int count, Random random)
        {
            Route = route;
            Speed = .4f + .2f * (float)random.NextDouble();
            Phase = (float)(random.NextDouble() * Math.PI * 2);
            float size = .285f + .07f * (float)random.NextDouble(); // fish of 25 to 40 cm
            route.Centre(out CentreX, out CentreZ);
            Fish = new Member[count];
            for (int i = 0; i < count; i++)
            {
                float lead = .5f * (float)random.NextDouble();
                float side = ((float)random.NextDouble() - .5f) * 1.7f * (float)Math.Sqrt(Math.Sin((i + 1) / (count + 1f) * Math.PI));
                float fishLength = size * (.88f + .24f * (float)random.NextDouble());
                float depth = .28f + .24f * (float)random.NextDouble();
                var f = Habits(random, -(i * .34f + lead), side, fishLength, depth);
                // Fix the drift so that the fish is exactly where it was placed at time zero.
                f.S -= Swum(0) + Drift(f, 0);
                f.Sway0 = Sway(f, 0);
                Fish[i] = f;
            }
        }

        private static Member Habits(Random random, float s, float side, float length, float depth) => new Member
        {
            S = s,
            Side = side,
            Length = length,
            Depth = depth,
            Seed = (float)random.NextDouble(),
            A = (float)(random.NextDouble() * Math.PI * 2),
            B = (float)(random.NextDouble() * Math.PI * 2),
            C = (float)(random.NextDouble() * Math.PI * 2),
            Fa = .25f + .25f * (float)random.NextDouble(),
            Fb = .8f + .6f * (float)random.NextDouble(),
            Fc = .22f + .2f * (float)random.NextDouble(),
        };

        /// <summary>Metres swum by time t: cruising with slow surges and a little burst now and then. Always forward.</summary>
        public float Swum(double t) =>
            (float)(Speed * (t + .48 * Math.Sin(t * .52 + Phase) + .16 * Math.Sin(t * 1.13 + Phase * 2.3) + .05 * Math.Sin(t * 2.6 + Phase * .7)));

        /// <summary>Each fish's own drift along the route.</summary>
        public static float Drift(Member f, double t) => (float)(.12 * Math.Sin(t * f.Fa + f.A) + .025 * Math.Sin(t * f.Fb + f.B));

        /// <summary>Each fish's own sway across the route.</summary>
        public static float Sway(Member f, double t) => (float)(.13 * Math.Sin(t * f.Fc + f.C) + .03 * Math.Sin(t * f.Fb + f.A));
    }

    /// <summary>
    /// The fish of one frame, for the shader in one instanced draw: <see cref="BodyFloats"/> numbers per fish in
    /// <see cref="Body"/> and <see cref="ShadeFloats"/> in <see cref="Shade"/>. Only the first <see cref="Count"/> are in use.
    /// </summary>
    public sealed class FishFrame
    {
        /// <summary>x, y, z, heading, length, tail phase, tail swing, body curve, seed, shown (0 to 1, fades in and out).</summary>
        public const int BodyFloats = 10;

        /// <summary>Shadow x, z and strength from 0 to 1.</summary>
        public const int ShadeFloats = 3;

        public int Count;
        public readonly float[] Body, Shade;

        public FishFrame(int capacity)
        {
            Body = new float[capacity * BodyFloats];
            Shade = new float[capacity * ShadeFloats];
        }
    }

    /// <summary>
    /// The schools in the shallows round the walker. The sea is cut into cells; each cell has a school or none,
    /// decided by the seed and the cell alone, so the same seed and world give the same schools. At most
    /// <see cref="Groups"/> near the walker are placed at a time. No scene access.
    /// </summary>
    public sealed class FishSchools
    {
        /// <summary>Metres a cell of the sea spans.</summary>
        public const float Cell = 40f;

        /// <summary>Schools further away than this from the walker are not placed.</summary>
        public const float Near = 45f;

        /// <summary>Fish within this distance of the walker or the boat turn away from them.</summary>
        public const float ShyRange = 12f;

        /// <summary>How far a fish that is fully scared moves away, metres.</summary>
        public const float ShyPush = 1f;

        /// <summary>Fish nearer the land than this depth of water are not drawn.</summary>
        public const float Hidden = .3f;

        /// <summary>Fish per school.</summary>
        public const int Least = 16, Most = 20;

        /// <summary>Schools that have just left the walker's area keep swimming on, fading out, at most this many.</summary>
        public const int Leaving = 2;

        /// <summary>How fast a school fades in or out, per second (about 1.7 s to go in full).</summary>
        public const float FadeRate = .6f;

        /// <summary>Most schools placed at once; quality steps may lower it.</summary>
        public const int DefaultGroups = 5;

        private const double Look = .3; // seconds either side of the moment, for heading and speed
        private const double Tau = Math.PI * 2;

        private readonly Sea sea;
        private readonly int seed;
        private readonly int groups;
        private readonly Dictionary<long, School> cells = new Dictionary<long, School>();
        private readonly List<School> picked = new List<School>();
        private readonly List<float> pickedDistance = new List<float>();
        // Schools in use this frame: those near the walker, then those fading out, oldest first.
        private readonly List<School> tracked = new List<School>();
        private readonly Dictionary<School, float> shown = new Dictionary<School, float>();
        private double lastT = double.NaN;

        // Scratch arrays, one slot per fish of the frame.
        private readonly float[] x, z, depth, heading, length, tail, swing, curve, seedOf, shownOf;

        /// <summary>A school that lives by one of the homes swims within this far of it.</summary>
        public const float ByHome = 1.5f;
        private const float DeepByPier = 4f;

        private readonly List<School> homes = new List<School>();

        /// <summary>Seen from above while painting: nobody for the fish to turn from.</summary>
        public bool Undisturbed;

        /// <summary>How many schools the last <see cref="Frame"/> placed.</summary>
        public int LastGroups { get; private set; }

        public FishSchools(Sea sea, int seed, int groups = DefaultGroups, IReadOnlyList<Point3> piers = null)
        {
            this.sea = sea ?? throw new ArgumentNullException(nameof(sea));
            this.seed = seed;
            this.groups = Math.Max(0, groups);
            int capacity = (Math.Max(1, this.groups) + Leaving) * Most;
            x = new float[capacity];
            z = new float[capacity];
            depth = new float[capacity];
            heading = new float[capacity];
            length = new float[capacity];
            tail = new float[capacity];
            swing = new float[capacity];
            curve = new float[capacity];
            seedOf = new float[capacity];
            shownOf = new float[capacity];
            for (int i = 0; piers != null && i < piers.Count; i++)
            {
                School school = PlanHome(piers[i], i);
                if (school != null) homes.Add(school);
            }
        }

        /// <summary>
        /// Places the fish of the schools near the walker at time <paramref name="t"/> (seconds) and fills <paramref name="frame"/>.
        /// Threat 0 is the walker; any others (a boat) are only shied from. Same time and threats give the same place.
        /// </summary>
        public int Frame(double t, IReadOnlyList<Point3> threats, FishFrame frame)
        {
            LastGroups = 0;
            frame.Count = 0;
            if (threats == null || threats.Count == 0 || groups == 0) return 0;

            // Time since the last frame, for the fades; the first frame shows its schools in full.
            double dt = double.IsNaN(lastT) ? 10 : Math.Min(Math.Max(t - lastT, 0), .25);
            lastT = t;
            PickNear(threats[0].X, threats[0].Z);
            Fade(dt);

            int n = 0;
            foreach (School school in tracked)
            {
                float show = shown[school];
                foreach (School.Member f in school.Fish)
                {
                    if (n >= x.Length) break;
                    Place(school, f, t, n);
                    shownOf[n] = show;
                    n++;
                }
            }
            LastGroups = picked.Count;
            if (n == 0) return 0;

            for (int i = 0; i < n && !Undisturbed; i++) Shy(i, threats);
            Spread(n);
            return Write(n, frame);
        }

        /// <summary>The schools in the cells near the walker, nearest first, at most <see cref="groups"/> of them.</summary>
        private void PickNear(float wx, float wz)
        {
            picked.Clear();
            pickedDistance.Clear();
            int cx = (int)Math.Floor(wx / Cell), cz = (int)Math.Floor(wz / Cell);
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    School school = CellSchool(cx + i, cz + j);
                    if (school == null) continue;
                    float d = Hypot(school.CentreX - wx, school.CentreZ - wz);
                    if (d <= Near) Pick(school, d);
                }
            // The school by a pier comes before others at a like distance: that is where one looks for fish.
            foreach (School school in homes)
            {
                float d = Hypot(school.CentreX - wx, school.CentreZ - wz);
                if (d <= Near) Pick(school, d * .25f);
            }
            if (picked.Count > groups)
            {
                picked.RemoveRange(groups, picked.Count - groups);
                pickedDistance.RemoveRange(groups, pickedDistance.Count - groups);
            }
        }

        private void Pick(School school, float order)
        {
            int at = 0;
            while (at < pickedDistance.Count && pickedDistance[at] <= order) at++;
            picked.Insert(at, school);
            pickedDistance.Insert(at, order);
        }

        /// <summary>A short loop close by a pier's far end, or null where the water there will not do.</summary>
        private School PlanHome(Point3 home, int number)
        {
            var random = new Random(unchecked(seed * 83492791 ^ (number + 1) * 19349663));
            for (int tries = 0; tries < 200; tries++)
            {
                float x = home.X + ((float)random.NextDouble() - .5f) * 2f, z = home.Z + ((float)random.NextDouble() - .5f) * 2f;
                float bend = (float)(random.NextDouble() * Math.PI * 2), wide = .8f + .4f * (float)random.NextDouble(), long_ = 1.4f + .6f * (float)random.NextDouble();
                // A pier ends over deep water; its fish swim near the top of it.
                Route route = Loop(x, z, bend, wide, long_, random.NextDouble() < .5 ? 1f : -1f, DeepByPier);
                if (route == null) continue;
                var school = new School(route, Least + random.Next(Most - Least + 1), random);
                if (Hypot(school.CentreX - home.X, school.CentreZ - home.Z) <= ByHome) return school;
            }
            return null;
        }

        /// <summary>Schools near the walker fade in; schools that have left fade out, still swimming, and then are dropped.</summary>
        private void Fade(double dt)
        {
            foreach (School s in picked)
            {
                if (!shown.ContainsKey(s))
                {
                    shown[s] = 0f;
                    tracked.Add(s);
                }
                shown[s] = Math.Min(1f, shown[s] + (float)(dt * FadeRate));
            }
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                School s = tracked[i];
                if (picked.Contains(s)) continue;
                shown[s] -= (float)(dt * FadeRate);
                if (shown[s] <= 0f)
                {
                    shown.Remove(s);
                    tracked.RemoveAt(i);
                }
            }
            // At most Leaving schools fade out; the oldest go first.
            for (int i = 0; tracked.Count - picked.Count > Leaving && i < tracked.Count; i++)
            {
                if (picked.Contains(tracked[i])) continue;
                shown.Remove(tracked[i]);
                tracked.RemoveAt(i);
                i--;
            }
        }

        /// <summary>Puts fish slot <paramref name="n"/> where its school says it is at time t.</summary>
        private void Place(School school, School.Member f, double t, int n)
        {
            float breathe = (float)(.72 + .28 * Math.Cos(t * .21));
            float x0, z0, x1, z1, x2, z2, s0, s1, s2;
            PointOf(school, f, t - Look, breathe, out x0, out z0, out s0);
            PointOf(school, f, t, breathe, out x1, out z1, out s1);
            PointOf(school, f, t + Look, breathe, out x2, out z2, out s2);

            float ax = x1 - x0, az = z1 - z0, bx = x2 - x1, bz = z2 - z1;
            float l = Hypot(ax, az) + Hypot(bx, bz);
            float speed = l / (2f * (float)Look);
            float turn = (float)Math.Atan2(ax * bz - az * bx, ax * bx + az * bz) / Math.Max(l * .5f, .08f);

            x[n] = x1;
            z[n] = z1;
            heading[n] = (float)Math.Atan2(z2 - z0, x2 - x0);
            length[n] = f.Length;
            depth[n] = f.Depth;
            seedOf[n] = f.Seed;
            // The tail beats in step with the swim.
            tail[n] = (float)(((t * 3.2 + (s1 + School.Drift(f, t)) * 11 + f.A) % Tau + Tau) % Tau);
            swing[n] = .02f + .03f * Clamp(speed, 0f, 1f);
            curve[n] = Clamp(turn, -1.6f, 1.6f);
        }

        /// <summary>Where fish f of a school is at time t, with its along-route offset (s) for its tail.</summary>
        private static void PointOf(School school, School.Member f, double t, float breathe, out float px, out float pz, out float along)
        {
            along = school.Swum(t);
            school.Route.Point(f.S + along + School.Drift(f, t), f.Side * breathe + School.Sway(f, t) - f.Sway0, out px, out pz);
        }

        /// <summary>Turns fish away from the walker and the boat. Only the fish that are close move, and only into the water.</summary>
        private void Shy(int i, IReadOnlyList<Point3> threats)
        {
            for (int k = 0; k < threats.Count; k++)
            {
                float dx = x[i] - threats[k].X, dz = z[i] - threats[k].Z, d = Hypot(dx, dz);
                if (d >= ShyRange || d < 1e-3f) continue;
                float scare = 1f - d / ShyRange;
                float ux = dx / d, uz = dz / d;
                float nx = x[i] + ux * scare * ShyPush, nz = z[i] + uz * scare * ShyPush;
                // Only into water a fish can be in.
                if (sea.Depth(nx, nz) < Hidden) continue;
                x[i] = nx;
                z[i] = nz;
                // Turn the nose to the way it went, part of the way.
                float w = Math.Min(1f, scare * .8f);
                float hx = (float)Math.Cos(heading[i]) * (1 - w) + ux * w, hz = (float)Math.Sin(heading[i]) * (1 - w) + uz * w;
                heading[i] = (float)Math.Atan2(hz, hx);
            }
        }

        /// <summary>Eases apart fish that come too close, or that cover another's shadow, evenly, without a jump when two cross.</summary>
        private void Spread(int n)
        {
            for (int pass = 0; pass < 3; pass++)
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        float dx = x[j] - x[i], dz = z[j] - z[i];
                        if (Math.Abs(dx) > 1 || Math.Abs(dz) > 1) continue;
                        for (int k = -1; k < 2; k++)
                        {
                            float sx = dx - k * School.ShadowX, sz = dz - k * School.ShadowZ, d = Hypot(sx, sz);
                            float free = k != 0 ? .32f : School.Apart;
                            if (d >= free) continue;
                            float push = ((k != 0 ? .25f : .5f) * (free - d)) / (d + .03f);
                            x[i] -= sx * push;
                            z[i] -= sz * push;
                            x[j] += sx * push;
                            z[j] += sz * push;
                        }
                    }
        }

        /// <summary>Writes the fish that are in the water to the frame; those on the sand or above it are left out.</summary>
        private int Write(int n, FishFrame frame)
        {
            int count = 0;
            for (int i = 0; i < n && (count + 1) * FishFrame.BodyFloats <= frame.Body.Length; i++)
            {
                float room = sea.Depth(x[i], z[i]);
                if (room < Hidden) continue;
                // A fish sits no deeper than the water allows over shallow sand.
                float below = Math.Min(depth[i], Math.Max(room - .13f, .5f * room));
                int o = count * FishFrame.BodyFloats;
                frame.Body[o] = x[i];
                frame.Body[o + 1] = sea.Tide - below;
                frame.Body[o + 2] = z[i];
                frame.Body[o + 3] = heading[i];
                frame.Body[o + 4] = length[i];
                frame.Body[o + 5] = tail[i];
                frame.Body[o + 6] = swing[i];
                frame.Body[o + 7] = curve[i];
                frame.Body[o + 8] = seedOf[i];
                frame.Body[o + 9] = shownOf[i];
                int s = count * FishFrame.ShadeFloats;
                frame.Shade[s] = x[i] + School.ShadowX;
                frame.Shade[s + 1] = z[i] + School.ShadowZ;
                // Shadows show best over shallow sand; deep water veils them.
                frame.Shade[s + 2] = Clamp(1.1f - .35f * Clamp((room - 1.2f) / 1.8f, 0f, 1f), 0f, 1f);
                count++;
            }
            frame.Count = count;
            return count;
        }

        /// <summary>The school of cell (cx, cz), or null when the cell has none. Planned once, then kept.</summary>
        private School CellSchool(int cx, int cz)
        {
            long key = ((long)cx << 32) ^ (uint)cz;
            if (cells.TryGetValue(key, out School school)) return school;
            school = Plan(cx, cz);
            cells[key] = school;
            return school;
        }

        /// <summary>Finds a loop for the cell, through the shallows, with its fish; null when there is no room.</summary>
        private School Plan(int cx, int cz)
        {
            var random = new Random(unchecked(seed * 73856093 ^ cx * 19349663 ^ cz * 83492791));
            if (random.NextDouble() > .6) return null;
            for (int tries = 0; tries < 40; tries++)
            {
                float x = (cx + (float)random.NextDouble()) * Cell, z = (cz + (float)random.NextDouble()) * Cell;
                float bend = (float)(random.NextDouble() * Math.PI * 2), wide = 2 + 1.8f * (float)random.NextDouble(), long_ = 5 + 6 * (float)random.NextDouble();
                float turn = random.NextDouble() < .5 ? 1f : -1f;
                Route route = Loop(x, z, bend, wide, long_, turn);
                if (route == null) continue;
                int count = Least + random.Next(Most - Least + 1);
                return new School(route, count, random);
            }
            return null;
        }

        /// <summary>A rounded loop round x, z that stays in water a school may swim, or null.</summary>
        private Route Loop(float x, float z, float bend, float wide, float long_, float turn, float deepest = Sea.MaxDepth)
        {
            if (!sea.Swimmable(x, z, deepest)) return null;
            float dx = (float)Math.Cos(bend), dz = (float)Math.Sin(bend);
            var pts = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float a = turn * i / 10f * (float)Math.PI * 2;
                float r = 1 + .22f * (float)Math.Sin(a * 2 + bend) + .12f * (float)Math.Sin(a * 3 + bend * 2);
                float u = (float)Math.Cos(a) * long_ * r, v = (float)Math.Sin(a) * wide * r;
                pts[2 * i] = x - dz * u + dx * v;
                pts[2 * i + 1] = z + dx * u + dz * v;
            }
            for (int i = 0; i < 10; i++)
            {
                int j = (i + 1) % 10;
                if (!sea.Swimmable(pts[2 * i], pts[2 * i + 1], deepest)
                    || !sea.Swimmable((pts[2 * i] + pts[2 * j]) / 2, (pts[2 * i + 1] + pts[2 * j + 1]) / 2, deepest)) return null;
            }
            var route = new Route(pts);
            return Clear(route, deepest) ? route : null;
        }

        /// <summary>True when the whole loop lies in the water, checked at sixteen points per loop.</summary>
        private bool Clear(Route route, float deepest)
        {
            for (int i = 0; i < Route.Steps; i += 16)
            {
                route.Point(i / (double)Route.Steps * route.Length, 0f, out float px, out float pz);
                if (!sea.Swimmable(px, pz, deepest)) return false;
            }
            return true;
        }

        private static float Hypot(float a, float b) => (float)Math.Sqrt(a * a + b * b);
        private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
