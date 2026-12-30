// after Shadeland (MIT), src/props/rock-shapes.js
using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The triangles of one rock. Unit space: width 1 along the longer side (a stack: height 1), ground at y 0.
    /// </summary>
    public sealed class RockMesh
    {
        public Vector3[] Points, Normals;
        public Vector2[] Uvs;
        /// <summary>Distance to the facet's border, random per facet, outline number, openness of creases.</summary>
        public Vector4[] Paint;
        /// <summary>The facet's normal, and in w its kind: 0 water-worn, 1 cut, 2 grass, 3 wall.</summary>
        public Vector4[] Facets;
        public int[] Triangles;
        public float Height;
    }

    /// <summary>
    /// Many rocks set into place, gathered for one mesh. Per vertex: uv in metres; paint (distance to the
    /// facet border in metres, random per facet, outline number, openness); the facet's normal and kind; and
    /// colour (the rock's own tone, height of its foot above the water, its width, its family).
    /// </summary>
    public sealed class RockGather
    {
        public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Vector4> Paint = new List<Vector4>(), Facets = new List<Vector4>(), Own = new List<Vector4>();
        public readonly List<int> Triangles = new List<int>();

        public void Clear()
        {
            Points.Clear();
            Normals.Clear();
            Uvs.Clear();
            Paint.Clear();
            Facets.Clear();
            Own.Clear();
            Triangles.Clear();
        }

        /// <summary>
        /// Set one rock into place: sheared so that its top rises with <paramref name="skew"/> and it leans
        /// back with <paramref name="lean"/> (both per unit of the shape), scaled, turned by <paramref name="yaw"/>
        /// radians and moved to <paramref name="at"/>.
        /// </summary>
        public void Add(RockMesh mesh, Vector3 at, float yaw, Vector3 scale, float lean, float skew, float tone, float foot, float family)
        {
            int first = Points.Count;
            float sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw), least = Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z));
            Vector3 Turn(Vector3 v) => new Vector3(cos * v.x + sin * v.z, v.y, -sin * v.x + cos * v.z);
            Vector3 Bent(Vector3 n, float y)
            {
                n = new Vector3(n.x - skew * y * n.y, n.y + lean * n.z, n.z);
                return Turn(new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z)).normalized;
            }
            var own = new Vector4(tone, foot, Mathf.Max(scale.x, scale.z), family);
            for (int i = 0; i < mesh.Points.Length; i++)
            {
                Vector3 p = mesh.Points[i];
                float y = p.y;
                p.y *= 1 + skew * p.x;
                p.z -= lean * p.y;
                Points.Add(at + Turn(Vector3.Scale(p, scale)));
                Normals.Add(Bent(mesh.Normals[i], y));
                Vector4 f = mesh.Facets[i];
                Vector3 fn = Bent(new Vector3(f.x, f.y, f.z), y);
                Facets.Add(new Vector4(fn.x, fn.y, fn.z, f.w));
                Uvs.Add(new Vector2(mesh.Uvs[i].x * scale.x, mesh.Uvs[i].y * (f.w > 2.5f ? scale.y : scale.x)) + Vector2.one * (tone * 17));
                Vector4 q = mesh.Paint[i];
                Paint.Add(new Vector4(q.x * least, q.y, q.z, q.w));
                Own.Add(own);
            }
            foreach (int t in mesh.Triangles) Triangles.Add(first + t);
        }
    }

    /// <summary>The shape each <see cref="World.Crag"/> stands for, set into a gathered mesh.</summary>
    public static class CragMeshes
    {
        /// <summary>
        /// A patch of cliffs. Far off, and on a slow machine, the plainer shapes; pebbles get fewer with each
        /// quality step and are not seen far off; grass over the brow halves far off and goes at the lowest step.
        /// </summary>
        public static void Add(RockGather into, System.Collections.Generic.List<World.Crag> crags, bool far, int quality)
        {
            // Of every six pebbles, how many are kept at this step.
            int kept = far ? 0 : quality >= 3 ? 6 : quality == 2 ? 3 : quality == 1 ? 2 : 0;
            foreach (World.Crag c in crags)
            {
                int pick = (int)(c.Tone * 997f);
                if (c.Kind == World.CragKind.Pebble && pick % 6 >= kept) continue;
                if (c.Kind == World.CragKind.Tuft && (quality == 0 || (far && pick % 2 == 0))) continue;
                Add(into, c, far || quality < 3);
            }
        }

        public static void Add(RockGather into, in World.Crag c, bool coarse)
        {
            float foot = c.Y - World.WorldData.WaterLevel;
            var at = new Vector3(c.X, c.Y, c.Z);
            float family = (int)c.Kind;
            if (c.Kind == World.CragKind.Tuft)
            {
                into.Add(RockShapes.Tuft(c.Variant), at, c.Yaw, Vector3.one * c.Wide, 0, 0, c.Tone, foot, family);
                return;
            }
            RockMesh mesh = RockShapes.Get((RockFamily)(int)c.Kind, c.Variant, coarse);
            if (c.Kind == World.CragKind.Buttress)
                into.Add(mesh, at, c.Yaw, new Vector3(c.Wide, c.High / RockShapes.ButtressHigh, c.Wide), c.Run / (RockShapes.ButtressHigh * c.Wide),
                    c.Skew * c.Wide / c.High, c.Tone, foot, family);
            else into.Add(mesh, at, c.Yaw, Vector3.one * (c.Kind == World.CragKind.Stack ? c.High : c.Wide), 0, 0, c.Tone, foot, family);
        }
    }

    public enum RockFamily
    {
        Pebble,
        Small,
        Rock,
        Great,
        Stack,
        Buttress
    }

    /// <summary>
    /// Rocks built from convex bodies, each a list of planes (inside: n.p &lt;= d). Hard bodies are cut into
    /// exact polygons with a narrow bevel, so every facet can be painted as one brush plane; soft bodies are
    /// a sphere shrunk onto the planes, for water-worn boulders. Each shape is made once, when first asked for,
    /// so the work is spread over the frames that build the world.
    /// </summary>
    public static class RockShapes
    {
        public const float Hard = 1, Soft = 0, Grass = 2, Wall = 3;
        /// <summary>Height of the unit buttress.</summary>
        public const float ButtressHigh = 1.25f;
        private const float Tau = Mathf.PI * 2;
        /// <summary>Distance from which a body no longer matters to a point.</summary>
        private const float Away = .16f;

        private static readonly int[] counts = { 3, 5, 9, 5, 4, 8 };
        private static readonly Dictionary<int, RockMesh> made = new Dictionary<int, RockMesh>();

        public static int Variants(RockFamily family) => counts[(int)family];

        private static readonly RockMesh[] tufts = new RockMesh[6];

        /// <summary>A bunch of grass, 1 across, hanging over an edge towards +z.</summary>
        public static RockMesh Tuft(int variant)
        {
            variant = ((variant % tufts.Length) + tufts.Length) % tufts.Length;
            if (tufts[variant] != null) return tufts[variant];
            var rand = new Lcg(900 + variant);
            var points = new List<Vector3>();
            var paint = new List<Vector4>();
            for (int i = 0; i < 16; i++)
            {
                float u = rand.Next() - .5f, back = rand.Next() * .25f;
                var root = new Vector3(u, .02f, -back);
                float length = .35f + .5f * rand.Next();
                // Most arch out over the edge and hang down; a few stand up.
                bool hangs = i % 4 != 0;
                var mid = root + new Vector3((rand.Next() - .5f) * .2f, hangs ? .12f : length * .5f, .18f + .1f * rand.Next());
                var tip = mid + new Vector3((rand.Next() - .5f) * .3f, hangs ? -length : length * .35f, .06f + .15f * rand.Next());
                var side = new Vector3(.045f, 0, 0);
                float face = rand.Next();
                foreach (var (p, t) in new[] { (root - side, 0f), (root + side, 0f), (mid + side * .7f, .5f), (root - side, 0f), (mid + side * .7f, .5f), (mid - side * .7f, .5f), (mid - side * .7f, .5f), (mid + side * .7f, .5f), (tip, 1f) })
                {
                    points.Add(p);
                    paint.Add(new Vector4(t, face, 0, 1));
                }
            }
            var mesh = new RockMesh
            {
                Points = points.ToArray(), Paint = paint.ToArray(), Normals = new Vector3[points.Count], Facets = new Vector4[points.Count],
                Uvs = new Vector2[points.Count], Triangles = new int[points.Count], Height = 1
            };
            Vector3 up = new Vector3(0, 1, .55f).normalized;
            for (int i = 0; i < points.Count; i++)
            {
                mesh.Normals[i] = up;
                mesh.Facets[i] = new Vector4(up.x, up.y, up.z, Grass);
                mesh.Triangles[i] = i;
            }
            return tufts[variant] = mesh;
        }

        /// <summary><paramref name="coarse"/> leaves out bevels and most curvature, for slow machines.</summary>
        public static RockMesh Get(RockFamily family, int variant, bool coarse = false)
        {
            variant = ((variant % counts[(int)family]) + counts[(int)family]) % counts[(int)family];
            int key = (int)family * 64 + variant * 2 + (coarse ? 1 : 0);
            if (made.TryGetValue(key, out RockMesh mesh)) return mesh;
            RockMesh fine = null;
            if (coarse) fine = Get(family, variant);
            var b = Make(family, variant, out bool tall, out Fit? frame);
            Fit? fit = frame;
            if (coarse && !fit.HasValue) fit = fits[key - 1];
            var skin = new Skin(b.Seed + 1, coarse);
            foreach (Action<Skin> part in b.Parts) part(skin);
            mesh = skin.Pack(tall, fit, out Fit used);
            fits[key] = used;
            if (fine != null) mesh.Height = fine.Height;
            return made[key] = mesh;
        }

        private static readonly Dictionary<int, Fit> fits = new Dictionary<int, Fit>();

        private struct Fit
        {
            public float S, Cx, Cz, Height;
        }

        private struct Plane3
        {
            public Vector3 N;
            public float D;
        }

        private static Plane3 Plane(Vector3 n, float d) => new Plane3 { N = n / n.magnitude, D = d };
        /// <summary>The half space n.p &lt;= d for a normal of any length.</summary>
        private static Plane3 HalfSpace(Vector3 n, float d) => new Plane3 { N = n / n.magnitude, D = d / n.magnitude };

        private static Plane3[] Moved(IReadOnlyList<Plane3> planes, Vector3 c)
        {
            var to = new Plane3[planes.Count];
            for (int i = 0; i < to.Length; i++) to[i] = new Plane3 { N = planes[i].N, D = planes[i].D + Vector3.Dot(planes[i].N, c) };
            return to;
        }

        private static float Outside(Plane3[] planes, Vector3 p)
        {
            float m = float.NegativeInfinity;
            foreach (Plane3 q in planes)
            {
                m = Mathf.Max(m, Vector3.Dot(q.N, p) - q.D);
                if (m > Away) break;
            }
            return m;
        }

        private static float R(ref Lcg rand) => rand.Next();
        private static Vector3 Rand3(ref Lcg r) => new Vector3(R(ref r) - .5f, R(ref r) - .5f, R(ref r) - .5f);

        /// <summary>A smooth random push that keeps edges from being ruler-straight.</summary>
        private sealed class Warp
        {
            private readonly Vector3[] k = new Vector3[5], a = new Vector3[5];
            private readonly float[] phase = new float[5];

            public Warp(ref Lcg rand, float amount, float freq)
            {
                for (int i = 0; i < 5; i++)
                {
                    float f = freq * (.7f + i * .45f);
                    Vector3 dir = Rand3(ref rand).normalized;
                    var push = new Vector3(R(ref rand) - .5f, (R(ref rand) - .5f) * .6f, R(ref rand) - .5f);
                    k[i] = dir * f;
                    phase[i] = R(ref rand) * Tau;
                    a[i] = push.normalized * (amount / (1 + i * .5f));
                }
            }

            public Vector3 Bend(Vector3 p)
            {
                Vector3 q = p;
                for (int i = 0; i < 5; i++) q += a[i] * Mathf.Sin(Vector3.Dot(k[i], p) + phase[i]);
                return q;
            }
        }

        private static void Tangents(Vector3 n, out Vector3 t, out Vector3 b)
        {
            t = (Mathf.Abs(n.y) < .9f ? Vector3.Cross(Vector3.up, n) : Vector3.Cross(new Vector3(0, 0, -1), n)).normalized;
            b = Vector3.Cross(n, t);
        }

        private struct Corner
        {
            public Vector3 P;
            /// <summary>Which plane made the edge that starts here.</summary>
            public int Edge;
        }

        /// <summary>Polygon of plane <paramref name="i"/> inside all others.</summary>
        private static List<Corner> Face(IReadOnlyList<Plane3> planes, int i)
        {
            Plane3 face = planes[i];
            Tangents(face.N, out Vector3 t, out Vector3 b);
            Vector3 o = face.N * face.D;
            const float r = 8;
            var poly = new List<Corner>();
            foreach (var (u, v) in new[] { (-r, -r), (r, -r), (r, r), (-r, r) })
                poly.Add(new Corner { P = o + t * u + b * v, Edge = -1 });
            var next = new List<Corner>();
            for (int j = 0; j < planes.Count && poly.Count > 0; j++)
            {
                if (j == i) continue;
                Plane3 q = planes[j];
                next.Clear();
                for (int k = 0; k < poly.Count; k++)
                {
                    Corner a = poly[k], c = poly[(k + 1) % poly.Count];
                    float da = Vector3.Dot(q.N, a.P) - q.D, dc = Vector3.Dot(q.N, c.P) - q.D;
                    if (da <= 0) next.Add(a);
                    if (da <= 0 != dc <= 0) next.Add(new Corner { P = a.P + (c.P - a.P) * (da / (da - dc)), Edge = da <= 0 ? j : a.Edge });
                }
                (poly, next) = (next, poly);
            }
            var kept = new List<Corner>();
            if (poly.Count > 2)
                for (int k = 0; k < poly.Count; k++)
                    if ((poly[k].P - poly[(k + 1) % poly.Count].P).magnitude > 1e-6f)
                        kept.Add(poly[k]);
            return kept;
        }

        /// <summary>Every side of a convex polygon moved inward by <paramref name="w"/>; null when it is too narrow.</summary>
        private static Vector3[] Inset(List<Corner> poly, Vector3 n, float w)
        {
            int count = poly.Count;
            var inward = new Vector3[count];
            var to = new Vector3[count];
            for (int k = 0; k < count; k++) inward[k] = Vector3.Cross(n, poly[(k + 1) % count].P - poly[k].P).normalized;
            for (int k = 0; k < count; k++)
            {
                Vector3 a = inward[(k + count - 1) % count], m = a + inward[k];
                float s = Vector3.Dot(m, a);
                if (s < .25f) return null;
                to[k] = poly[k].P + m * (w / s);
            }
            for (int k = 0; k < count; k++)
                if (Vector3.Dot(to[(k + 1) % count] - to[k], poly[(k + 1) % count].P - poly[k].P) <= 0)
                    return null;
            return to;
        }

        private static readonly Dictionary<int, (Vector3[], int[])> spheres = new Dictionary<int, (Vector3[], int[])>();

        /// <summary>Geodesic sphere with 20 f² triangles.</summary>
        private static (Vector3[] Dirs, int[] Index) Sphere(int f)
        {
            if (spheres.TryGetValue(f, out var s)) return s;
            float g = (1 + Mathf.Sqrt(5)) / 2;
            Vector3[] v =
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
                new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            var dirs = new List<Vector3>();
            var index = new List<int>();
            var seen = new Dictionary<(int, int, int), int>();
            for (int face = 0; face < faces.Length; face += 3)
            {
                Vector3 a = v[faces[face]], b = v[faces[face + 1]], c = v[faces[face + 2]];
                int Id(int i, int j)
                {
                    Vector3 p = (a * (f - i - j) + b * i + c * j).normalized;
                    var key = (Mathf.RoundToInt(p.x * 1e4f), Mathf.RoundToInt(p.y * 1e4f), Mathf.RoundToInt(p.z * 1e4f));
                    if (seen.TryGetValue(key, out int at)) return at;
                    dirs.Add(p);
                    return seen[key] = dirs.Count - 1;
                }
                for (int i = 0; i < f; i++)
                for (int j = 0; j < f - i; j++)
                {
                    index.Add(Id(i, j));
                    index.Add(Id(i + 1, j));
                    index.Add(Id(i, j + 1));
                    if (i + j >= f - 1) continue;
                    index.Add(Id(i + 1, j));
                    index.Add(Id(i + 1, j + 1));
                    index.Add(Id(i, j + 1));
                }
            }
            return spheres[f] = (dirs.ToArray(), index.ToArray());
        }

        private struct Vert
        {
            public Vector3 P, N, Fn;
            public Vector2 Uv;
            public float Edge, Face, Kind;
            public int Body, Group;
        }

        /// <summary>Turns bodies into triangles.</summary>
        private sealed class Skin
        {
            private Lcg rand;
            private readonly bool coarse;
            private readonly List<Vert> verts = new List<Vert>();
            private readonly List<int> index = new List<int>();
            private readonly List<Plane3[]> bodies = new List<Plane3[]>();

            public Skin(int seed, bool coarse)
            {
                rand = new Lcg(seed);
                this.coarse = coarse;
            }

            private int Add(in Vert v)
            {
                verts.Add(v);
                return verts.Count - 1;
            }

            private void Triangle(int a, int b, int c)
            {
                index.Add(a);
                index.Add(b);
                index.Add(c);
            }

            /// <summary>Flat-faced body; bodies of one <paramref name="group"/> share an outline.</summary>
            public void HardBody(Plane3[] planes, float bevel, float warp, float freq, float seg, float kind, int group)
            {
                bodies.Add(planes);
                int body = bodies.Count - 1;
                var bend = new Warp(ref rand, warp, freq);
                int Put(Vector3 p, Vector3 n, Vert rest)
                {
                    Tangents(n, out Vector3 t, out Vector3 b);
                    Vector3 q = bend.Bend(p);
                    rest.P = q;
                    rest.N = Vector3.Cross(bend.Bend(p + t * .01f) - q, bend.Bend(p + b * .01f) - q).normalized;
                    return Add(rest);
                }
                for (int i = 0; i < planes.Length; i++)
                {
                    List<Corner> poly = Face(planes, i);
                    int count = poly.Count;
                    if (count < 3) continue;
                    Vector3 n = planes[i].N;
                    Tangents(n, out Vector3 t, out Vector3 b);
                    Vector3 mid = Vector3.zero;
                    foreach (Corner c in poly) mid += c.P;
                    mid /= count;
                    float inner = float.MaxValue;
                    for (int k = 0; k < count; k++)
                    {
                        Vector3 v = poly[k].P, c = poly[(k + 1) % count].P;
                        inner = Mathf.Min(inner, Vector3.Cross(c - v, mid - v).magnitude / (c - v).magnitude);
                    }
                    if (inner < 1e-3f) continue;
                    float w = Mathf.Min(bevel, inner * .45f);
                    Vector3[] inset = Inset(poly, n, w);
                    if (inset == null)
                    {
                        inset = new Vector3[count];
                        for (int k = 0; k < count; k++) inset[k] = mid + (poly[k].P - mid) * (1 - w / inner);
                    }
                    float face = R(ref rand);
                    var shift = new Vector2(R(ref rand) * 9, R(ref rand) * 9);
                    Vert Attr(Vector3 p, float edge) => new Vert
                    {
                        Uv = new Vector2(Vector3.Dot(p, t) + shift.x, Vector3.Dot(p, b) + shift.y), Edge = edge, Face = face,
                        Body = body, Group = group < 0 ? body : group, Fn = n, Kind = kind
                    };
                    if (coarse)
                    {
                        int first = verts.Count;
                        foreach (Corner v in poly) Put(v.P, n, Attr(v.P, inner));
                        for (int k = 2; k < count; k++) Triangle(first, first + k - 1, first + k);
                        continue;
                    }
                    int centre = Put(mid, n, Attr(mid, inner));
                    var outer = new List<int>();
                    var within = new List<int>();
                    for (int k = 0; k < count; k++)
                    {
                        Corner v = poly[k], c = poly[(k + 1) % count];
                        int before = poly[(k + count - 1) % count].Edge;
                        Vector3 side = v.Edge < 0 ? n : planes[v.Edge].N, last = before < 0 ? n : planes[before].N;
                        int steps = Mathf.Max(1, Mathf.RoundToInt((c.P - v.P).magnitude / seg));
                        for (int s = 0; s < steps; s++)
                        {
                            float f = (float)s / steps;
                            Vector3 m = (s > 0 ? n + side : n + side + last).normalized;
                            float least = s > 0 ? Vector3.Dot(n, side) : Mathf.Min(Vector3.Dot(n, side), Vector3.Dot(n, last), Vector3.Dot(side, last));
                            float sink = bevel * .3f * (1 - least);
                            Vector3 p = v.P + (c.P - v.P) * f - m * sink;
                            Vector3 q = inset[k] + (inset[(k + 1) % count] - inset[k]) * f;
                            outer.Add(Put(p, m, Attr(p, 0)));
                            within.Add(Put(q, n, Attr(q, w)));
                        }
                    }
                    for (int k = 0; k < outer.Count; k++)
                    {
                        int l = (k + 1) % outer.Count;
                        Triangle(outer[k], outer[l], within[l]);
                        Triangle(outer[k], within[l], within[k]);
                        Triangle(within[k], within[l], centre);
                    }
                }
            }

            /// <summary>Water-worn body around <paramref name="at"/>: an ellipsoid ground flat by planes.</summary>
            public void SoftBody(Vector3 radii, Plane3[] planes, Vector3 at, float k, int f, float warp, float freq)
            {
                bodies.Add(Moved(planes, at));
                int body = bodies.Count - 1;
                var bend = new Warp(ref rand, warp, freq);
                float size = 0;
                foreach (Plane3 q in planes) size += q.D;
                size /= planes.Length;
                var (dirs, tris) = Sphere(coarse ? Mathf.CeilToInt(f * .3f) : f);
                int first = verts.Count;
                float face = R(ref rand);
                var shift = new Vector2(R(ref rand) * 9, R(ref rand) * 9);
                var g = new float[planes.Length + 1];
                foreach (Vector3 dir in dirs)
                {
                    float high = float.NegativeInfinity, second = float.NegativeInfinity;
                    for (int i = 0; i < planes.Length; i++)
                    {
                        g[i] = Vector3.Dot(planes[i].N, dir) * size / planes[i].D;
                        if (g[i] > high)
                        {
                            second = high;
                            high = g[i];
                        }
                        else if (g[i] > second) second = g[i];
                    }
                    float oval = new Vector3(dir.x / radii.x, dir.y / radii.y, dir.z / radii.z).magnitude;
                    g[planes.Length] = oval * size;
                    float top = Mathf.Max(high, g[planes.Length]);
                    float sum = 0;
                    Vector3 crisp = Vector3.zero;
                    for (int i = 0; i < g.Length; i++)
                    {
                        sum += Mathf.Exp((g[i] - top) * k);
                        Vector3 slope = i < planes.Length
                            ? planes[i].N / planes[i].D
                            : new Vector3(dir.x / (radii.x * radii.x), dir.y / (radii.y * radii.y), dir.z / (radii.z * radii.z)) / oval;
                        crisp += slope * Mathf.Exp((g[i] - top) * k * 2.2f);
                    }
                    float r = size / (top + Mathf.Log(sum) / k);
                    float flat = new Vector2(dir.x, dir.z).magnitude;
                    if (flat <= 0) flat = 1;
                    float polar = Mathf.Acos(Mathf.Clamp(dir.y, -1, 1)) * size;
                    Add(new Vert
                    {
                        P = bend.Bend(at + dir * r), Fn = crisp.normalized, Kind = Soft, Face = face, Body = body, Group = body,
                        Uv = new Vector2(dir.x / flat * polar + shift.x, dir.z / flat * polar + shift.y),
                        Edge = (high - second) / top * r * .7f
                    });
                }
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int a = tris[i] + first, b = tris[i + 1] + first, c = tris[i + 2] + first;
                    Vector3 n = Vector3.Cross(verts[b].P - verts[a].P, verts[c].P - verts[a].P);
                    foreach (int j in new[] { a, b, c })
                    {
                        Vert v = verts[j];
                        v.N += n;
                        verts[j] = v;
                    }
                    Triangle(a, b, c);
                }
                for (int i = first; i < verts.Count; i++)
                {
                    Vert v = verts[i];
                    v.N /= v.N.magnitude;
                    verts[i] = v;
                }
            }

            /// <summary>Grass blades hanging and standing around the polygon <paramref name="rim"/>.</summary>
            public void Fringe(Vector3[] rim, float size, int count)
            {
                Vector3 mid = Vector3.zero;
                foreach (Vector3 p in rim) mid += p;
                mid /= rim.Length;
                var lengths = new float[rim.Length];
                float round = 0;
                for (int k = 0; k < rim.Length; k++) round += lengths[k] = (rim[(k + 1) % rim.Length] - rim[k]).magnitude;
                for (int i = 0; i < (coarse ? count / 2 : count); i++)
                {
                    float at = R(ref rand) * round;
                    int k = 0;
                    while (k < rim.Length - 1 && at > lengths[k]) at -= lengths[k++];
                    Vector3 edge = rim[k] + (rim[(k + 1) % rim.Length] - rim[k]) * (at / lengths[k]);
                    Vector3 away = new Vector3(edge.x - mid.x, 0, edge.z - mid.z).normalized, side = new Vector3(-away.z, 0, away.x);
                    float length = size * (.6f + R(ref rand) * .8f);
                    Vector3 root = edge + (mid - edge) * (R(ref rand) * .2f);
                    Vector3 tip = root + away * (length * (.2f + R(ref rand) * .5f)) + side * (length * (R(ref rand) - .5f))
                                  + Vector3.up * (length * (R(ref rand) * 1.5f - 1.1f));
                    Vector3 n = (away + Vector3.up * 1.4f).normalized;
                    var rest = new Vert { N = n, Fn = n, Kind = Grass, Face = R(ref rand), Body = bodies.Count - 1, Group = bodies.Count - 1, Edge = 1, Uv = new Vector2(R(ref rand), R(ref rand)) };
                    int first = verts.Count;
                    foreach (Vector3 p in new[] { root + side * (size * .13f), root - side * (size * .13f), tip })
                    {
                        rest.P = p;
                        Add(rest);
                    }
                    Triangle(first, first + 1, first + 2);
                }
            }

            /// <summary>Fits the unit box, darkens creases between bodies and drops buried triangles.</summary>
            public RockMesh Pack(bool tall, Fit? given, out Fit used)
            {
                int n = verts.Count;
                var depth = new float[n];
                var open = new float[n];
                for (int i = 0; i < n; i++)
                {
                    Vert v = verts[i];
                    float inside = float.PositiveInfinity, near = float.PositiveInfinity;
                    Vector3 ahead = v.P + v.N * .05f;
                    for (int b = 0; b < bodies.Count; b++)
                    {
                        if (b == v.Body) continue;
                        inside = Mathf.Min(inside, Outside(bodies[b], v.P));
                        near = Mathf.Min(near, Outside(bodies[b], ahead));
                    }
                    depth[i] = inside;
                    open[i] = Noise.Smooth(-.02f, .11f, near);
                }
                var kept = new List<int>(index.Count);
                for (int i = 0; i < index.Count; i += 3)
                    if (!(depth[index[i]] < -.035f && depth[index[i + 1]] < -.035f && depth[index[i + 2]] < -.035f))
                    {
                        kept.Add(index[i]);
                        kept.Add(index[i + 1]);
                        kept.Add(index[i + 2]);
                    }
                if (given.HasValue) used = given.Value;
                else
                {
                    float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue, y1 = 0;
                    foreach (Vert v in verts)
                    {
                        if (v.P.y < 0) continue;
                        x0 = Mathf.Min(x0, v.P.x);
                        x1 = Mathf.Max(x1, v.P.x);
                        z0 = Mathf.Min(z0, v.P.z);
                        z1 = Mathf.Max(z1, v.P.z);
                        y1 = Mathf.Max(y1, v.P.y);
                    }
                    float scale = 1 / (tall ? y1 : Mathf.Max(x1 - x0, z1 - z0));
                    used = new Fit { S = scale, Cx = tall ? 0 : (x0 + x1) / 2, Cz = tall ? 0 : (z0 + z1) / 2, Height = y1 * scale };
                }
                var mesh = new RockMesh
                {
                    Points = new Vector3[n], Normals = new Vector3[n], Uvs = new Vector2[n], Paint = new Vector4[n], Facets = new Vector4[n],
                    Triangles = kept.ToArray(), Height = used.Height
                };
                for (int i = 0; i < n; i++)
                {
                    Vert v = verts[i];
                    mesh.Points[i] = new Vector3((v.P.x - used.Cx) * used.S, v.P.y * used.S, (v.P.z - used.Cz) * used.S);
                    mesh.Normals[i] = v.N;
                    mesh.Uvs[i] = v.Uv * used.S;
                    mesh.Paint[i] = new Vector4(v.Edge * used.S, v.Face, v.Group, open[i]);
                    mesh.Facets[i] = new Vector4(v.Fn.x, v.Fn.y, v.Fn.z, v.Kind);
                }
                return mesh;
            }
        }

        /// <summary>The bodies of one rock, skinned later.</summary>
        private sealed class Builder
        {
            public readonly int Seed;
            public Lcg Rand;
            public readonly List<Action<Skin>> Parts = new List<Action<Skin>>();

            public Builder(int seed)
            {
                Seed = seed;
                Rand = new Lcg(seed);
            }

            public void Hard(Plane3[] planes, float bevel = .03f, float warp = .012f, float freq = 5, float seg = .16f, float kind = RockShapes.Hard, int group = -1) =>
                Parts.Add(s => s.HardBody(planes, bevel, warp, freq, seg, kind, group));

            public void Soft(Vector3 r, Plane3[] planes, float k = 12, int f = 8, float warp = .02f, float freq = 4) =>
                Parts.Add(s => s.SoftBody(r, planes, Vector3.zero, k, f, warp, freq));
        }

        /// <summary>Planes touching a rounded ellipsoid, pulled in unevenly so faces differ in size.</summary>
        private static Plane3[] Boulder(ref Lcg rand, Vector3 r, int count, float cut = .16f, Vector3? top = null, float topAt = .8f, float under = .25f)
        {
            var planes = new List<Plane3> { Plane(top ?? new Vector3(.1f, 1, .05f), r.y * topAt), Plane(Vector3.down, under) };
            float turn = R(ref rand) * Tau;
            for (int i = 0; i < count; i++)
            {
                float y = Mathf.Lerp(.72f, -.3f, (i + .5f) / count) + (R(ref rand) - .5f) * .2f, round = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                float w = turn + i * 2.4f + (R(ref rand) - .5f) * .7f;
                var n = new Vector3(Mathf.Cos(w) * round, y, Mathf.Sin(w) * round);
                planes.Add(Plane(n, Vector3.Scale(n, r).magnitude * (1 - cut * R(ref rand))));
            }
            return planes.ToArray();
        }

        private static float Reach(List<Plane3> planes, Vector3 n)
        {
            float most = float.NegativeInfinity;
            for (int i = 0; i < planes.Count; i++)
                foreach (Corner c in Face(planes, i))
                    most = Mathf.Max(most, Vector3.Dot(c.P, n));
            return most;
        }

        /// <summary>Narrowest width of a body seen from the side.</summary>
        private static float Narrowest(List<Plane3> planes)
        {
            var corners = new List<Vector3>();
            for (int i = 0; i < planes.Count; i++)
                foreach (Corner c in Face(planes, i))
                    corners.Add(c.P);
            float least = float.MaxValue;
            foreach (float w in new[] { 0f, .8f, 1.6f, 2.4f })
            {
                float a = float.MaxValue, b = float.MinValue;
                foreach (Vector3 p in corners)
                {
                    float along = p.x * Mathf.Sin(w) + p.z * Mathf.Cos(w);
                    a = Mathf.Min(a, along);
                    b = Mathf.Max(b, along);
                }
                least = Mathf.Min(least, b - a);
            }
            return least;
        }

        /// <summary>One wall of a column: heading (0 faces +z), distance at the ground, taper per unit of height.</summary>
        private struct Side
        {
            public float W, D, Up;
            public Side(float w, float d, float up)
            {
                W = w;
                D = d;
                Up = up;
            }
        }

        private struct Column
        {
            public Vector2 At, Cap, Tilt, Lean;
            public Side[] Sides;
            public float Top, Base, Scar, Ledge, Rise, Bevel;
            public float[] Beds;
            public int Nicks, Steps, Group;
            public bool Sod;
        }

        /// <summary>
        /// Tall column of rock. Tilted breaks run through it at its beds, each bed standing out or back a
        /// little; upright edges are split off; the top breaks into terraces, each leaving part of the one
        /// below free; turf grows on the lowest.
        /// </summary>
        private static void Pillar(Builder b, Column c)
        {
            ref Lcg rand = ref b.Rand;
            Side[] sides = c.Sides;
            int n = sides.Length;
            var heights = new float[c.Steps];
            float crown = c.Top;
            for (int i = 0; i < c.Steps; i++) crown -= heights[i] = c.Rise * (.65f + .7f * R(ref rand));
            var ends = new List<float> { -c.Base };
            foreach (float y0 in c.Beds)
                if (y0 < crown - .08f)
                    ends.Add(y0);
            ends.Add(crown);
            var under = new Vector3(-c.Cap.x, -1, -c.Cap.y);
            var over = new Vector3(c.Cap.x, 1, c.Cap.y);
            Plane3 WallAt(Side side, float back)
            {
                var m = new Vector3(Mathf.Sin(side.W), 0, Mathf.Cos(side.W));
                m.y = side.Up - c.Lean.x * m.x - c.Lean.y * m.z;
                return HalfSpace(m, side.D - back);
            }
            var offset = new Vector3(c.At.x, 0, c.At.y);
            void Put(List<Plane3> planes, float bevel, float seg, float kind) =>
                b.Hard(Moved(planes, offset), bevel, .01f, 6, seg, kind, c.Group);
            float broad = float.MaxValue;
            foreach (Side s in sides) broad = Mathf.Min(broad, s.D);
            float set = 0;
            var cuts = new List<Plane3>();
            for (int k = 0; k + 1 < ends.Count; k++)
            {
                bool last = k + 2 == ends.Count;
                var planes = new List<Plane3>();
                foreach (Side s in sides)
                {
                    float w = s.W + (R(ref rand) - .5f) * c.Ledge * 7;
                    float back = set + (R(ref rand) - .5f) * c.Ledge;
                    planes.Add(WallAt(new Side(w, s.D, s.Up), back));
                }
                planes.Add(HalfSpace(new Vector3(-c.Tilt.x, -1, -c.Tilt.y), .02f - ends[k]));
                planes.Add(last ? HalfSpace(over, crown) : HalfSpace(new Vector3(c.Tilt.x, 1, c.Tilt.y), ends[k + 1]));
                int whole = planes.Count;
                for (int i = 0; i < c.Nicks; i++)
                {
                    int s = (int)(R(ref rand) * n) % n;
                    float a = sides[s].W, z = sides[(s + 1) % n].W;
                    float w = (a + z) / 2 + (z < a ? Mathf.PI : 0) + (R(ref rand) - .5f) * .4f;
                    var m = new Vector3(Mathf.Sin(w), (R(ref rand) - .25f) * (last ? .25f : .8f), Mathf.Cos(w)).normalized;
                    planes.Add(Plane(m, Reach(planes, m) - c.Scar * (.35f + .9f * R(ref rand))));
                }
                // Oblique scars shear off big corners, so planes end in slants instead of boxes.
                for (int i = last ? 2 : 0; i > 0; i--)
                {
                    float w = (i - 1.5f) * (.6f + R(ref rand) * 1.4f);
                    var m = new Vector3(Mathf.Sin(w), .3f + R(ref rand) * .45f, Mathf.Cos(w)).normalized;
                    planes.Add(Plane(m, Reach(planes, m) - c.Scar * (.3f + .7f * R(ref rand))));
                }
                Put(planes, c.Bevel, .34f, Wall);
                cuts = planes.GetRange(whole, planes.Count - whole);
                set = c.Ledge * (k * .45f + 1.6f * (R(ref rand) - .5f));
            }
            var inset = new float[n];
            for (int i = 0; i < n; i++) inset[i] = set + .01f;
            int first = (int)(R(ref rand) * n) % n;
            float y = crown;
            for (int k = 0; k < c.Steps; k++)
            {
                float h = heights[k];
                // Every terrace gives up the ground along one or two sides; what was cut off below stays cut.
                int s = (first + k * 2) % n;
                float open = sides[s].D * (.3f + .3f * R(ref rand));
                if (c.Sod && k == 0)
                {
                    var turf = new List<Plane3> { HalfSpace(over, y + .012f), HalfSpace(under, .02f - y) };
                    for (int i = 0; i < n; i++) turf.Add(WallAt(sides[i], set + (i == s ? 0 : .02f)));
                    turf.AddRange(cuts);
                    Put(turf, .008f, .05f, Grass);
                    var face = Face(turf, 0);
                    var rim = new Vector3[face.Count];
                    for (int i = 0; i < rim.Length; i++) rim[i] = face[i].P + offset;
                    if (rim.Length > 2) b.Parts.Add(skin => skin.Fringe(rim, .034f, 180));
                }
                inset[s] += open;
                inset[(s + 1) % n] += sides[(s + 1) % n].D * .35f * R(ref rand);
                var block = new List<Plane3>();
                for (int i = 0; i < n; i++) block.Add(WallAt(sides[i], inset[i]));
                block.AddRange(cuts);
                block.Add(HalfSpace(under, .05f - y));
                block.Add(HalfSpace(over, y + h));
                if (Narrowest(block) > broad * .8f) Put(block, c.Bevel, .34f, Wall); // no splinters
                y += h;
            }
        }

        /// <summary>Where breaks cross a column of height <paramref name="top"/>: uneven beds.</summary>
        private static float[] Bedding(ref Lcg rand, float top, int n)
        {
            var beds = new float[n - 1];
            for (int i = 0; i < beds.Length; i++) beds[i] = top * (i + .8f + (R(ref rand) - .5f) * .4f) / n;
            return beds;
        }

        private struct Prow
        {
            public int Seed;
            public float M, Ridge, Open, Left, Right, Toe, Lean;
        }

        private static Prow P(int seed, float m, float ridge = 0, float open = .55f, float left = .86f, float right = .7f, float toe = .36f, float lean = 0) =>
            new Prow { Seed = seed, M = m, Ridge = ridge, Open = open, Left = left, Right = right, Toe = toe, Lean = lean };

        /// <summary>
        /// Cliff buttress facing +z with the rim of the wall along x: a prow with one broad plane each side of
        /// its ridge, lower shoulders beside it, a block leaning on its side and a broken one at its foot. Its
        /// back leans into the slope.
        /// </summary>
        private static Builder Buttress(Prow o)
        {
            var b = new Builder(o.Seed);
            float m = o.M, lean = o.Lean;
            float Vary(float v, float by) => v + (R(ref b.Rand) - .5f) * by;
            var tilt = new Vector2(m * Vary(.1f + lean * .5f, .1f), Vary(.06f, .06f));
            var back = new Side(Mathf.PI, .4f, .2f);
            void Put(int group, float x, float z, Side[] sides, float top, float cap, int beds, int steps = 2, float rise = .07f)
            {
                var walls = new Side[sides.Length + 1];
                for (int i = 0; i < sides.Length; i++) walls[i] = new Side(m * sides[i].W, sides[i].D, sides[i].Up);
                walls[sides.Length] = back;
                var capped = new Vector2(m * cap, Vary(.06f, .1f));
                Pillar(b, new Column
                {
                    At = new Vector2(m * x, z), Sides = walls, Top = top, Cap = capped, Beds = Bedding(ref b.Rand, top, beds),
                    Tilt = tilt, Group = group, Lean = new Vector2(m * lean, 0), Base = .5f, Scar = .09f, Ledge = .012f, Nicks = 1,
                    Steps = steps, Rise = rise, Bevel = .016f
                });
            }
            float up0 = Vary(.13f, .08f), d1 = Vary(.28f, .03f), u1 = Vary(.07f, .04f), d2 = Vary(.29f, .03f), u2 = Vary(.06f, .04f), up3 = Vary(.12f, .08f);
            Put(0, o.Ridge - lean * .5f, 0, new[] { new Side(-1.38f, .38f, up0), new Side(-o.Open, d1, u1), new Side(o.Open + .12f, d2, u2), new Side(1.42f, .36f, up3) },
                ButtressHigh, Vary(0, .24f), 3, 3, .06f);
            float a0 = Vary(.15f, .08f), a1 = Vary(-.35f, .3f), a2 = Vary(.05f, .03f);
            Put(1, o.Ridge - .33f - lean * .4f, -.05f, new[] { new Side(-1.3f, .28f, a0), new Side(a1, .23f, a2), new Side(.95f, .25f, .03f) },
                ButtressHigh * o.Left, Vary(-.1f, .2f), 2);
            float b0 = Vary(.3f, .3f), b1 = Vary(.05f, .03f), b2 = Vary(.15f, .08f);
            Put(2, o.Ridge + .34f - lean * .4f, -.07f, new[] { new Side(-.8f, .26f, .03f), new Side(b0, .24f, b1), new Side(1.3f, .28f, b2) },
                ButtressHigh * o.Right, Vary(.1f, .2f), 2);
            float x3 = o.Ridge + Vary(-.2f, .1f), c0 = Vary(-.4f, .2f);
            Put(3, x3, .1f, new[] { new Side(-1.2f, .16f, .08f), new Side(c0, .19f, .08f), new Side(.7f, .18f, .08f), new Side(1.5f, .15f, .08f) },
                ButtressHigh * Vary(.58f, .12f), Vary(0, .24f), 2);
            float x4 = o.Ridge + Vary(.16f, .3f), e0 = Vary(-.3f, .2f);
            Put(4, x4, .16f, new[] { new Side(-1.2f, .17f, .12f), new Side(e0, .2f, .14f), new Side(.8f, .2f, .12f), new Side(1.5f, .18f, .1f) },
                ButtressHigh * o.Toe, Vary(0, .3f), 1);
            return b;
        }

        /// <summary>
        /// Sea stack: columns {x, z, size, top, slantX, slantZ} of unequal height crowded together, their tops
        /// stepped and turfed, with blocks leaning against them and smaller ones around the foot.
        /// </summary>
        private static Builder Stack(int seed, float[][] columns, Vector2 lean, float wide)
        {
            var b = new Builder(seed);
            ref Lcg rand = ref b.Rand;
            var tilt = new Vector2(.1f * (R(ref rand) - .5f) + .08f, .1f);
            for (int group = 0; group < columns.Length; group++)
            {
                float[] c = columns[group];
                float size = c[2], top = c[3];
                int n = 5 + (group == 0 ? 1 : 0);
                float turn = R(ref rand) * Tau, taper = .36f * wide * size;
                var sides = new Side[n];
                for (int i = 0; i < n; i++)
                {
                    float w = turn + (i + (R(ref rand) - .5f) * .6f) / n * Tau;
                    float d = wide * size * (.8f + R(ref rand) * .3f);
                    sides[i] = new Side(w, d, taper * (.7f + R(ref rand) * .6f));
                }
                Pillar(b, new Column
                {
                    At = new Vector2(c[0], c[1]), Sides = sides, Top = top, Cap = new Vector2(c[4], c[5]), Beds = Bedding(ref rand, top, top > .6f ? 6 : 4),
                    Tilt = tilt, Lean = new Vector2(lean.x * (1 - .7f * group), lean.y), Group = group, Base = .15f, Scar = .08f, Ledge = .03f,
                    Nicks = 2, Steps = 3 - (group > 0 ? 1 : 0), Rise = .075f, Sod = group == 0, Bevel = .011f
                });
            }
            float first = R(ref rand) * Tau;
            for (int i = 0; i < 7; i++)
            {
                bool tall = i < 2;
                float w = first + (i * 2 + R(ref rand) * .6f) / 7 * Tau, r = tall ? .12f + R(ref rand) * .03f : .06f + R(ref rand) * .06f, q = wide * 1.3f + r * .7f;
                var slant = new Vector3((R(ref rand) - .5f) * .7f, 1, (R(ref rand) - .5f) * .7f);
                var size = new Vector3(r * 1.25f, tall ? .36f + R(ref rand) * .16f : .16f + R(ref rand) * .2f, r);
                b.Hard(Moved(Boulder(ref rand, size, tall ? 11 : 9, .2f, slant, under: .2f), new Vector3(Mathf.Cos(w) * q, 0, Mathf.Sin(w) * q)),
                    .012f, .008f, seg: .28f);
            }
            return b;
        }

        /// <summary>A big boulder broken into steps, with smaller stones at its foot. Parts {x, z, a, h, c, faces}.</summary>
        private static Builder Cluster(int seed, float[][] parts, float[][] stones)
        {
            var b = new Builder(seed);
            ref Lcg rand = ref b.Rand;
            foreach (float[] p in parts)
            {
                var top = new Vector3((R(ref rand) - .6f) * .35f, 1, (R(ref rand) - .3f) * .35f);
                b.Hard(Moved(Boulder(ref rand, new Vector3(p[2], p[3], p[4]), (int)p[5], .22f, top, .86f), new Vector3(p[0], 0, p[1])), .045f, .02f);
            }
            foreach (float[] s in stones)
            {
                float r = s[2];
                b.Hard(Moved(Boulder(ref rand, new Vector3(r, r * .85f, r * .9f), 9, .2f, under: r * .5f), new Vector3(s[0], 0, s[1])), r * .12f, .01f);
            }
            return b;
        }

        private static Builder Pebble(int seed, Vector3 r)
        {
            var b = new Builder(seed);
            b.Soft(r, Boulder(ref b.Rand, r, 7, .08f, topAt: .95f, under: .2f), 9, 5, .015f);
            return b;
        }

        private static Builder Worn(int seed, Vector3 r, int count = 9, float k = 13, int f = 10, float cut = .16f, Vector3? top = null, float topAt = .8f)
        {
            var b = new Builder(seed);
            b.Soft(r, Boulder(ref b.Rand, r, count, cut, top, topAt), k, f, .025f, 3);
            return b;
        }

        private static Builder Faceted(int seed, Vector3 r, int count, Vector3? top = null)
        {
            var b = new Builder(seed);
            b.Hard(Boulder(ref b.Rand, r, count, .24f, top), .05f, .02f);
            return b;
        }

        /// <summary>A great water-worn boulder from hand-placed planes {x, y, z, distance}.</summary>
        private static Builder Sculpted(int seed, float k, int f, params float[] q)
        {
            var b = new Builder(seed);
            var planes = new Plane3[q.Length / 4];
            for (int i = 0; i < planes.Length; i++) planes[i] = Plane(new Vector3(q[i * 4], q[i * 4 + 1], q[i * 4 + 2]), q[i * 4 + 3]);
            b.Soft(new Vector3(1, .68f, .8f), planes, k, f, .035f, 3);
            return b;
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static float[] A(params float[] v) => v;

        private static Builder Make(RockFamily family, int i, out bool tall, out Fit? frame)
        {
            tall = family == RockFamily.Stack;
            frame = null;
            switch (family)
            {
                case RockFamily.Pebble:
                    return i == 0 ? Pebble(3, V(.5f, .3f, .4f)) : i == 1 ? Pebble(8, V(.5f, .26f, .33f)) : Pebble(15, V(.5f, .34f, .45f));
                case RockFamily.Small:
                    switch (i)
                    {
                        case 0: return Worn(21, V(.5f, .36f, .4f), f: 6);
                        case 1: return Worn(34, V(.5f, .32f, .44f), 8, f: 6);
                        case 2: return Worn(47, V(.5f, .42f, .42f), k: 16, f: 6);
                        case 3: return Faceted(52, V(.5f, .42f, .42f), 15, V(.3f, 1, .12f));
                        default: return Faceted(63, V(.5f, .36f, .45f), 16, V(-.22f, 1, .2f));
                    }
                case RockFamily.Rock:
                    switch (i)
                    {
                        case 0: return Worn(101, V(.5f, .42f, .42f), 16, 26, 13, .34f, V(.35f, 1, .3f), .95f);
                        case 1: return Worn(117, V(.5f, .38f, .42f), 15, 24, 13, .34f, V(-.35f, 1, .3f), .92f);
                        case 2: return Faceted(203, V(.5f, .48f, .44f), 19);
                        case 3: return Faceted(219, V(.5f, .42f, .42f), 18);
                        case 4: return Faceted(233, V(.5f, .54f, .46f), 21);
                        case 5:
                            return Cluster(301, new[] { A(0, -.04f, .44f, .5f, .38f, 21), A(-.2f, .16f, .28f, .3f, .24f, 17), A(.22f, .14f, .27f, .24f, .24f, 16) },
                                new[] { A(.4f, .28f, .07f) });
                        case 6:
                            return Cluster(317, new[] { A(-.06f, 0, .42f, .36f, .36f, 20), A(.2f, -.08f, .28f, .44f, .27f, 18), A(.12f, .2f, .24f, .2f, .2f, 15) },
                                new[] { A(-.36f, .3f, .08f) });
                        case 7:
                            return Cluster(401, new[]
                            {
                                A(.02f, -.08f, .3f, .55f, .26f, 18), A(-.22f, .02f, .24f, .37f, .24f, 16), A(.12f, .16f, .25f, .3f, .19f, 16),
                                A(.3f, -.06f, .18f, .42f, .22f, 15), A(-.1f, .18f, .2f, .24f, .17f, 14), A(.02f, -.26f, .24f, .34f, .16f, 14)
                            }, new[] { A(-.36f, .3f, .09f), A(.32f, .27f, .09f), A(-.08f, .41f, .045f) });
                        default:
                            return Cluster(433, new[]
                            {
                                A(.05f, -.06f, .26f, .38f, .24f, 15), A(-.08f, .08f, .24f, .27f, .2f, 14), A(-.32f, -.16f, .17f, .25f, .16f, 12),
                                A(.32f, -.12f, .16f, .22f, .17f, 12), A(.22f, .24f, .19f, .17f, .15f, 13)
                            }, new[] { A(-.27f, .24f, .1f), A(-.05f, .36f, .035f), A(.44f, .12f, .05f) });
                    }
                case RockFamily.Great:
                    switch (i)
                    {
                        case 0:
                            return Sculpted(501, 26, 16, -.16f, 1, .02f, .55f, .3f, 1, .12f, .57f, -.6f, .72f, .4f, .73f, -.4f, .62f, .68f, .64f, -.1f, .12f, .99f, .74f,
                                .12f, .8f, .58f, .6f, .62f, .16f, .77f, .64f, .86f, .36f, .3f, .76f, .55f, -.4f, .73f, .66f, -.9f, .3f, .2f, .9f, -.35f, .7f, -.7f, .7f,
                                .5f, .65f, -.6f, .77f, 0, -1, 0, .4f);
                        case 1:
                            return Sculpted(517, 26, 15, -.22f, 1, .2f, .55f, .34f, 1, .2f, .58f, -.62f, .62f, .45f, .72f, -.36f, .3f, .88f, .62f, .3f, .62f, .74f, .62f,
                                .55f, .2f, .8f, .7f, .82f, .5f, .1f, .8f, -.5f, .6f, -.7f, .72f, .4f, .7f, -.6f, .72f, 0, -1, 0, .4f);
                        case 2:
                            return Sculpted(533, 30, 16, -.3f, 1, .16f, .56f, .1f, 1, .3f, .6f, -.52f, .58f, .62f, .68f, -.12f, .3f, .95f, .6f, .7f, .55f, .34f, .6f,
                                .5f, .2f, .85f, .66f, -.86f, .45f, .2f, .82f, .3f, .7f, -.75f, .74f, 0, -1, 0, .4f);
                        case 3:
                            return Sculpted(549, 24, 12, -.1f, 1, .2f, .54f, .36f, 1, .16f, .6f, -.6f, .6f, .5f, .76f, -.1f, .4f, .92f, .62f, .45f, .45f, .78f, .66f,
                                .8f, .5f, .2f, .8f, .1f, .7f, -.7f, .72f, 0, -1, 0, .4f);
                        default:
                            return Sculpted(563, 26, 10, -.16f, 1, .12f, .52f, .36f, .9f, .3f, .6f, -.4f, .45f, .85f, .62f, .25f, .4f, .9f, .6f, .76f, .5f, .35f, .68f,
                                -.85f, .5f, .1f, .8f, .4f, .7f, -.6f, .72f, 0, -1, 0, .4f);
                    }
                case RockFamily.Stack:
                    switch (i)
                    {
                        case 0:
                            return Stack(601, new[] { A(0, 0, .96f, 1, .42f, .2f), A(.2f, .09f, .78f, .78f, .5f, .2f), A(-.18f, .12f, .72f, .55f, -.4f, .35f), A(.02f, .2f, .55f, .88f, .1f, .5f) },
                                new Vector2(-.09f, -.03f), .27f);
                        case 1:
                            return Stack(613, new[] { A(-.03f, 0, 1, 1, .18f, .22f), A(.21f, .1f, .8f, .7f, .45f, .4f), A(-.17f, .15f, .7f, .5f, -.35f, .45f), A(.05f, -.2f, .6f, .86f, .3f, -.3f) },
                                new Vector2(.07f, -.05f), .28f);
                        case 2:
                            return Stack(631, new[] { A(.03f, -.02f, .94f, 1, -.5f, .25f), A(-.19f, .07f, .82f, .8f, -.55f, .2f), A(.17f, .14f, .7f, .52f, .4f, .45f), A(-.06f, .2f, .55f, .66f, -.2f, .5f) },
                                new Vector2(.1f, .02f), .27f);
                        default:
                            return Stack(647, new[] { A(0, 0, .96f, 1, .5f, -.15f), A(-.19f, .11f, .82f, .62f, -.3f, .5f), A(.18f, .13f, .68f, .8f, .45f, .4f), A(-.03f, .21f, .52f, .9f, .1f, .45f) },
                                new Vector2(-.06f, .08f), .28f);
                    }
                default:
                    frame = new Fit { S = 1, Height = ButtressHigh };
                    switch (i)
                    {
                        case 0: return Buttress(P(701, 1, lean: .22f));
                        case 1: return Buttress(P(719, -1, .05f, .62f, .74f, .92f, .3f));
                        case 2: return Buttress(P(733, 1, -.06f, .46f, .94f, .58f, .46f, .3f));
                        case 3: return Buttress(P(751, -1, open: .7f, left: .82f, right: .8f, toe: .24f));
                        case 4: return Buttress(P(769, 1, .08f, .5f, .62f, .88f, .4f, -.18f));
                        case 5: return Buttress(P(787, -1, -.04f, .58f, .9f, .66f, .5f));
                        case 6: return Buttress(P(809, 1, open: .66f, left: .7f, right: .96f, toe: .32f, lean: .26f));
                        default: return Buttress(P(823, -1, .03f, .52f, .96f, .74f, .42f));
                    }
            }
        }
    }
}
