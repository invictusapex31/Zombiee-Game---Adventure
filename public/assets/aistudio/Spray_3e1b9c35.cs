// after Shadeland (MIT), water/spray.js
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// Splashes where the waves strike rock, and droplets off the breaking roll. Nothing is simulated:
    /// this only lists where water can burst, and Spray.shader draws every shape from the clock and
    /// the waves' own timing. The list is made a little at a time.
    /// </summary>
    public sealed class Spray : MonoBehaviour
    {
        /// <summary>A tall splash has just struck: where, and how strong, 0 to 1. For the sound.</summary>
        public static event Action<Vector3, float> Struck;

        private const int MostBursts = 300, MostRolls = 150, Drops = 30, RollDrops = 7, Across = 8;
        /// <summary>Metres of rock that one wave strikes as a whole: one tall splash, the rest low.</summary>
        private const float Row = 9f, Slice = .0005f, Level = WorldData.WaterLevel;

        private struct Burst
        {
            public Vector2 Foot, Out, Middle;
            public Vector2[] Line;
            public float Tall, Seed, Off, Exposure;
            public int Place, Count, RowSeed, Heard;
        }

        private struct Roll
        {
            public Vector2 Foot, Out;
            public float Seed, Exposure;
        }

        private static Spray only;

        private WorldData world;
        private Material material;
        /// <summary>The mesh being drawn, and the one being filled for next time.</summary>
        private Mesh mesh, back;
        private MeshFilter filter;
        private MeshRenderer draws;
        private readonly List<Burst> bursts = new List<Burst>();
        private readonly List<Roll> rolls = new List<Roll>();
        private IEnumerator<bool> work;
        private readonly Stopwatch watch = new Stopwatch();
        private float due = -1f;
        private int step = -1, hearing;

        public static Spray Make()
        {
            if (only != null) return only;
            var go = new GameObject("Spray") { hideFlags = HideFlags.DontSave };
            only = go.AddComponent<Spray>();
            only.mesh = new Mesh { name = "Spray", indexFormat = IndexFormat.UInt32 };
            only.back = new Mesh { name = "Spray", indexFormat = IndexFormat.UInt32 };
            only.filter = go.AddComponent<MeshFilter>();
            only.filter.sharedMesh = only.mesh;
            only.draws = go.AddComponent<MeshRenderer>();
            only.draws.shadowCastingMode = ShadowCastingMode.Off;
            only.draws.receiveShadows = false;
            Shader shader = Resources.Load<Shader>("Sea/Spray");
            if (shader != null) only.material = new Material(shader);
            only.draws.sharedMaterial = only.material;
            only.draws.enabled = false;
            return only;
        }

        public void Show(WorldData next)
        {
            world = next;
            bursts.Clear();
            rolls.Clear();
            mesh.Clear();
            draws.enabled = false;
            work = null;
            due = 0f;
        }

        /// <summary>The land or the things on it changed: list again once the hand rests.</summary>
        public void Changed()
        {
            work = null;
            due = Time.unscaledTime + .6f;
        }

        private void Update()
        {
            if (world == null || material == null) return;
            if (Scenery.Quality.Step != step)
            {
                // Quality 0: none; 1: foam by the tall ones; 2 adds drops; all of it at 3.
                step = Scenery.Quality.Step;
                Changed();
            }
            if (step == 0)
            {
                draws.enabled = false;
                return;
            }
            if (work == null && due >= 0f && Time.unscaledTime >= due)
            {
                due = -1f;
                work = List();
            }
            if (work != null)
            {
                watch.Restart();
                while (watch.Elapsed.TotalSeconds < Slice)
                    if (!work.MoveNext())
                    {
                        work = null;
                        break;
                    }
            }
            Lamp();
            Listen();
        }

        /// <summary>The nearest lighthouse, so that its beam can light the spray as it passes.</summary>
        private void Lamp()
        {
            Vector4 lamp = default;
            Camera eye = Camera.main;
            float best = float.MaxValue;
            if (eye != null)
                foreach (Thing t in world.Things)
                {
                    if (t.Kind != ThingKind.Lighthouse) continue;
                    float d = (new Vector2(t.X, t.Z) - new Vector2(eye.transform.position.x, eye.transform.position.z)).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    float turn = (t.Yaw + Time.time * 14f % 360f) * Mathf.Deg2Rad;
                    lamp = new Vector4(t.X, t.Z, Mathf.Cos(turn), -Mathf.Sin(turn));
                }
            material.SetVector("_SprayLamp", lamp);
        }

        /// <summary>A few splashes a frame: has a wave just struck the one that throws the tall fan?</summary>
        private void Listen()
        {
            if (Struck == null || bursts.Count == 0 || work != null) return;
            for (int n = Math.Min(24, bursts.Count); n > 0; n--)
            {
                hearing = (hearing + 1) % bursts.Count;
                Burst b = bursts[hearing];
                SeaSurface.Strike(b.Foot.x, b.Foot.y, b.Off, b.Exposure, Time.time, out int wave, out float age, out float power);
                if (wave == b.Heard || age > .6f) continue;
                b.Heard = wave;
                bursts[hearing] = b;
                if (power < .22f || Away(b, wave) >= .5f) continue;
                Struck(new Vector3(b.Foot.x, Level + .5f, b.Foot.y), Mathf.Clamp01(power * b.Tall / 1.8f));
            }
        }

        private static float Away(in Burst b, int wave) =>
            Mathf.Abs(b.Place - Mathf.Floor(Noise.Value(wave, b.RowSeed) * b.Count));

        // ---- Listing ----

        private readonly Dictionary<long, List<Crag>> crags = new Dictionary<long, List<Crag>>();
        private readonly List<(Vector2 at, Vector2 out_, float size, long row, float clear)> found = new List<(Vector2, Vector2, float, long, float)>();

        private static long Key(float x, float z, float size) => ((long)Mathf.FloorToInt(x / size) << 32) ^ (uint)Mathf.FloorToInt(z / size);

        private void Keep(in Crag c)
        {
            if (c.Kind == CragKind.Pebble || c.Kind == CragKind.Tuft) return;
            long key = Key(c.X, c.Z, 8f);
            if (!crags.TryGetValue(key, out List<Crag> list)) crags[key] = list = new List<Crag>();
            list.Add(c);
        }

        private static float TopOf(in Crag c) =>
            c.Y + (c.Kind == CragKind.Buttress || c.Kind == CragKind.Stack ? c.High : c.Wide * .65f);

        /// <summary>How high rock or ground stands above the sea here.</summary>
        private float Stands(Vector2 p)
        {
            float top = world.Height(p.x, p.y) - Level;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                if (!crags.TryGetValue(Key(p.x + i * 8f, p.y + j * 8f, 8f), out List<Crag> list)) continue;
                foreach (Crag c in list)
                {
                    float x = p.x, z = p.y, high = TopOf(c) - Level;
                    if (high <= top) continue;
                    // Inside a rock is wherever it would push a body out from.
                    Cliffs.Push(c, ref x, ref z, Level + .05f, 0f);
                    if (x != p.x || z != p.y) top = high;
                }
            }
            return top;
        }

        /// <summary>
        /// Moves p along n to where rock and water meet, at most <paramref name="seaward"/> metres out or
        /// <paramref name="inland"/> metres in. False where nothing stands out of the water there.
        /// </summary>
        private bool Contact(ref Vector2 p, Vector2 n, float seaward, float inland)
        {
            bool inside = Stands(p) > .05f, met = false;
            Vector2 stride = n * (inside ? seaward : -inland) / 6f;
            for (int i = 0; i < 6 && !met; i++)
            {
                p += stride;
                met = Stands(p) > .05f != inside;
            }
            for (int i = 0; i < 3; i++)
            {
                stride *= .5f;
                p += Stands(p) > .05f == inside ? stride : -stride;
            }
            return met && Mathf.Max(Stands(p - n * .3f), Stands(p - n * .7f)) > .3f;
        }

        private IEnumerator<bool> List()
        {
            crags.Clear();
            found.Clear();
            var beaches = new List<Roll>();
            Coast coast = world.Coast;
            if (!coast.Any)
            {
                bursts.Clear();
                draws.enabled = false;
                yield break;
            }
            // The cliffs' rocks near the sea, a cell at a time.
            var loose = new List<Crag>();
            const float cell = Cliffs.Cell;
            for (float z = -WorldData.Half; z < WorldData.Half; z += cell)
            for (float x = -WorldData.Half; x < WorldData.Half; x += cell)
            {
                float shore = coast.At(x + cell * .5f, z + cell * .5f);
                if (shore < -9f || shore > 14f) continue;
                loose.Clear();
                Cliffs.Dress(world, x, z, cell, loose);
                foreach (Crag c in loose) Keep(c);
                yield return true;
            }
            var placed = new List<Crag>();
            foreach (Thing t in world.Things)
                if (Cliffs.IsRock(t.Kind))
                {
                    Crag c = Cliffs.Single(world, t);
                    Keep(c);
                    placed.Add(c);
                }
            // Along the waterline: walls take bursts, flat beaches take rolls.
            const float step = 2.4f;
            for (float z = -WorldData.Half + 1f; z < WorldData.Half - 1f; z += step)
            {
                for (float x = -WorldData.Half + 1f; x < WorldData.Half - 1f; x += step)
                {
                    float shore = coast.At(x, z);
                    if (Mathf.Abs(shore) > step * .5f || !coast.Seaward(x, z, out float dx, out float dz)) continue;
                    var n = new Vector2(dx, dz);
                    Vector2 p = new Vector2(x, z) - n * shore;
                    Vector2 wall = p;
                    if (Contact(ref wall, n, 4f, 1.5f))
                    {
                        found.Add((wall, n, 1.5f, Key(wall.x, wall.y, Row), 0f));
                        yield return true;
                    }
                    else if (world.Height(p.x - n.x * 2f, p.y - n.y * 2f) - Level < .45f && Noise.Value(x * 1.7f, z * 1.7f) < .7f)
                        beaches.Add(new Roll { Foot = p, Out = n, Seed = Noise.Value(x * 3.1f, z * 3.1f), Exposure = SeaSurface.Exposure(coast, p.x + n.x * 2f, p.y + n.y * 2f) });
                }
                yield return true;
            }
            // Rocks standing out at sea, the lighthouse's rock and the posts of piers.
            foreach (Crag c in placed)
            {
                if (TopOf(c) - Level < .3f || coast.At(c.X, c.Z) < 1.5f) continue;
                // Big rocks are drawn beyond the room they take. Start a little inside the shape: what is
                // inside the rock is hidden by it, so the foam always meets the stone.
                float drawn = c.Kind == CragKind.Stack ? c.High * .34f : c.Kind == CragKind.Great ? c.Wide * .38f : 0f;
                Around(new Vector2(c.X, c.Z), c.Wide * .42f, Key(c.X, c.Z, 1f), drawn, Mathf.Clamp(c.High * .4f, .8f, 2.4f));
                yield return true;
            }
            foreach (Thing t in world.Things)
            {
                if (t.Kind == ThingKind.Lighthouse && coast.At(t.X, t.Z) > -5f)
                {
                    Around(new Vector2(t.X, t.Z), 5f, Key(t.X, t.Z, 1f));
                    yield return true;
                }
                if (t.Kind != ThingKind.Pier) continue;
                Things.Way(t.Yaw, out float wx, out float wz);
                int bays = Mathf.Max(2, Mathf.RoundToInt(t.Length / 2.6f));
                float bay = (t.Length - .4f) / bays;
                for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i <= bays; i++)
                {
                    float along = .2f + i * bay;
                    var post = new Vector2(t.X + wx * along + wz * side * 1.03f, t.Z + wz * along - wx * side * 1.03f);
                    if (coast.At(post.x, post.y) < .5f || !coast.Seaward(post.x, post.y, out float dx, out float dz)) continue;
                    found.Add((post + new Vector2(dx, dz) * .12f, new Vector2(dx, dz), .55f, Key(t.X, t.Z, 1f) + side, 0f));
                }
                yield return true;
            }
            yield return true;
            foreach (bool more in Finish()) yield return more;
            foreach (bool more in Build(beaches)) yield return more;
        }

        /// <summary>Points round the sea side of something round that stands in the water.</summary>
        private void Around(Vector2 middle, float radius, long row, float drawn = 0f, float tall = 0f)
        {
            Coast coast = world.Coast;
            if (!coast.Seaward(middle.x, middle.y, out float dx, out float dz))
            {
                // Far out there is no shore to tell by: the waves come from the world's edge.
                float length = Mathf.Max(.001f, middle.magnitude);
                dx = middle.x / length;
                dz = middle.y / length;
            }
            int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.PI * radius / 2f));
            float first = Mathf.Atan2(dz, dx), span = 2.7f;
            if (drawn > 0f)
            {
                // Few and close together, on the side the waves come from.
                count = Mathf.Min(count, 3);
                span = 1.6f;
            }
            for (int i = 0; i < count; i++)
            {
                float a = first + ((i + .5f) / count - .5f) * span;
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                if (drawn > 0f)
                {
                    found.Add((middle + n * drawn, n, 1.8f, row, tall));
                    continue;
                }
                Vector2 p = middle + n * radius * .8f;
                // The lighthouse's own boulders are not listed as rocks: their rim is where they are.
                if (!Contact(ref p, n, 2f, 1f)) p = middle + n * radius;
                found.Add((p, n, Mathf.Clamp(radius * .8f, .6f, 1.8f), row, 0f));
            }
        }

        private IEnumerable<bool> Finish()
        {
            Coast coast = world.Coast;
            bursts.Clear();
            var taken = new HashSet<long>();
            var rows = new Dictionary<long, List<int>>();
            int done = 0;
            foreach ((Vector2 at, Vector2 n, float size, long row, float clear) in found)
            {
                // One emitter to a square: an edit elsewhere never moves it.
                if (!taken.Add(Key(at.x, at.y, size < 1f ? 1f : 2.2f))) continue;
                float exposure = SeaSurface.Exposure(coast, at.x + n.x * 2f, at.y + n.y * 2f);
                if (exposure < .25f) continue;
                var side = new Vector2(-n.y, n.x);
                var b = new Burst
                {
                    Foot = at, Out = n, Seed = Noise.Value(at.x * 5.3f, at.y * 5.3f), Exposure = exposure,
                    Off = Mathf.Clamp(coast.At(at.x, at.y), 0f, 16f), Heard = int.MinValue,
                    Line = new Vector2[Across + 1]
                };
                // No splash outgrows the rock it breaks on.
                float stands = Mathf.Max(Stands(at - n * .7f), Mathf.Max(Stands(at - n * 1.6f), Stands(at - n * 3f)));
                b.Tall = size < 1f ? size : Mathf.Min(size + .3f * exposure, .25f + .25f * Mathf.Max(stands, 1f));
                if (clear > 0f) b.Tall = clear;
                // The sheet stands on the line where rock and water meet, followed both ways up to the first gap.
                const int half = Across / 2;
                float stride = Mathf.Min(1.3f * b.Tall, 1.5f) / half;
                b.Line[half] = at;
                for (int way = -1; way <= 1; way += 2)
                {
                    Vector2 p = at;
                    bool on = size >= 1f;
                    for (int i = 1; i <= half; i++)
                    {
                        if (on)
                        {
                            Vector2 next = p + side * (way * stride), met = next;
                            on = Contact(ref met, n, .8f, .6f);
                            p = on ? met : next;
                        }
                        else if (size < 1f) p += side * (way * stride);
                        b.Line[half + way * i] = p;
                    }
                }
                b.Middle = at;
                if (!rows.TryGetValue(row, out List<int> in_)) rows[row] = in_ = new List<int>();
                in_.Add(bursts.Count);
                bursts.Add(b);
                if (++done % 3 == 0) yield return true;
            }
            foreach (KeyValuePair<long, List<int>> row in rows)
            {
                int seed = (int)(Noise.Value((int)row.Key, (int)(row.Key >> 32)) * 9999f);
                for (int i = 0; i < row.Value.Count; i++)
                {
                    Burst b = bursts[row.Value[i]];
                    b.Place = i;
                    b.Count = row.Value.Count;
                    b.RowSeed = seed;
                    bursts[row.Value[i]] = b;
                }
            }
            if (bursts.Count > MostBursts)
            {
                bursts.Sort((a, b) => a.Exposure != b.Exposure ? b.Exposure.CompareTo(a.Exposure) : a.Seed.CompareTo(b.Seed));
                bursts.RemoveRange(MostBursts, bursts.Count - MostBursts);
            }
        }

        // ---- The mesh ----

        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector3> outs = new List<Vector3>();
        private readonly List<Vector4> corners = new List<Vector4>(), seeds = new List<Vector4>(), rests = new List<Vector4>();
        private readonly List<int> triangles = new List<int>();

        private void Sheet(Vector3 foot, Vector3 out_, float x, float y, float kind, float number, Vector4 seed, Vector4 rest)
        {
            points.Add(foot);
            outs.Add(out_);
            corners.Add(new Vector4(x, y, kind, number));
            seeds.Add(seed);
            rests.Add(rest);
        }

        private void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(b);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(d);
        }

        private IEnumerable<bool> Build(List<Roll> beaches)
        {
            points.Clear();
            outs.Clear();
            corners.Clear();
            seeds.Clear();
            rests.Clear();
            triangles.Clear();
            int drops = step >= 3 ? Drops : step == 2 ? Drops / 3 : 0;
            int made = 0;
            foreach (Burst b in bursts)
            {
                var out_ = new Vector3(b.Out.x, b.Tall, b.Out.y);
                var seed = new Vector4(b.Seed, b.Off, b.Place, b.Count);
                var rest = new Vector4(b.RowSeed, b.Exposure, b.Middle.x, b.Middle.y);
                // Only the foam left churning round the foot (kind 1) and the drops. The shader can also
                // throw up sheets (kind 0) and wet the rock (kind 2); they are not built, because they
                // stood wrong against the drawn rocks and nothing here can check them against the meshes.
                {
                    int start = points.Count;
                    for (int y = 0; y <= 1; y++)
                    for (int x = 0; x <= Across; x++)
                        Sheet(new Vector3(b.Line[x].x, Level, b.Line[x].y), out_, x * 2f / Across - 1f, y, 1, 0, seed, rest);
                    for (int x = 0; x < Across; x++)
                        Quad(start + x, start + x + 1, start + x + Across + 1, start + x + Across + 2);
                }
                for (int i = 0; i < drops; i++) Speck(new Vector3(b.Foot.x, Level, b.Foot.y), out_, 3, i, seed, rest);
                if (++made % 4 == 0) yield return true;
            }
            if (step >= 3)
            {
                int stride = Math.Max(1, (beaches.Count + MostRolls - 1) / MostRolls);
                for (int r = 0; r < beaches.Count; r += stride)
                {
                    Roll roll = beaches[r];
                    if (roll.Exposure < .4f) continue;
                    var out_ = new Vector3(roll.Out.x, 0f, roll.Out.y);
                    var seed = new Vector4(roll.Seed, 0f, 0f, 1f);
                    var rest = new Vector4(0f, roll.Exposure, roll.Foot.x, roll.Foot.y);
                    for (int i = 0; i < RollDrops; i++) Speck(new Vector3(roll.Foot.x, Level, roll.Foot.y), out_, 4, i, seed, rest);
                }
            }
            back.Clear();
            if (points.Count == 0)
            {
                draws.enabled = false;
                yield break;
            }
            // One upload a frame, into the mesh not being drawn.
            yield return true;
            back.SetVertices(points);
            yield return true;
            back.SetNormals(outs);
            yield return true;
            back.SetUVs(0, corners);
            yield return true;
            back.SetUVs(1, seeds);
            yield return true;
            back.SetUVs(2, rests);
            yield return true;
            back.SetTriangles(triangles, 0, false);
            back.bounds = new Bounds(Vector3.zero, new Vector3(WorldData.Size * 2f, 40f, WorldData.Size * 2f));
            (mesh, back) = (back, mesh);
            filter.sharedMesh = mesh;
            draws.enabled = true;
        }

        private void Speck(Vector3 foot, Vector3 out_, float kind, int number, Vector4 seed, Vector4 rest)
        {
            int start = points.Count;
            for (int k = 0; k < 4; k++) Sheet(foot, out_, (k & 1) * 2 - 1, (k >> 1) * 2 - 1, kind, number, seed, rest);
            Quad(start, start + 1, start + 2, start + 3);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (back != null) Destroy(back);
            if (material != null) Destroy(material);
        }
    }
}
