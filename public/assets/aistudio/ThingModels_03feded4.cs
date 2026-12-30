using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery.Lighthouse;
using Plan = Wildbrush.World.LighthousePlan;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The pier, the rowing boat and the lighthouse, built in code. Shapes after the approved sketch.
    /// Wood uses the wood picture (colour times 1.75), paint a plain white one.
    /// </summary>
    public static class ThingModels
    {
        private static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>A plank or beam: a box of this size, turned.</summary>
        private static void Box(SolidMesh m, Vector3 at, Vector3 size, Quaternion turn, Color color)
        {
            Vector3 h = size * .5f;
            foreach ((Vector3 n, Vector3 u, Vector3 v) in new[]
            {
                (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.forward),
                (Vector3.right, Vector3.forward, Vector3.up), (Vector3.left, Vector3.forward, Vector3.up),
                (Vector3.forward, Vector3.right, Vector3.up), (Vector3.back, Vector3.right, Vector3.up)
            })
            {
                int start = m.Vertices;
                float long_ = Mathf.Abs(Vector3.Dot(u, size)), wide = Mathf.Abs(Vector3.Dot(v, size));
                for (int i = 0; i < 4; i++)
                {
                    float a = i == 1 || i == 2 ? 1 : -1, b = i >= 2 ? 1 : -1;
                    Vector3 p = Vector3.Scale(n + u * a + v * b, h);
                    m.Add(at + turn * p, turn * n, color, new Vector2((a + 1) * .5f * long_, (b + 1) * .5f * wide) * .5f);
                }
                m.Triangle(start, start + 1, start + 2);
                m.Triangle(start, start + 2, start + 3);
            }
        }

        /// <summary>A round log or rope from one point to another.</summary>
        private static void Log(SolidMesh m, Vector3 from, Vector3 to, float radius, Color color, float toRadius = -1f, int sides = 8)
        {
            if (toRadius < 0f) toRadius = radius;
            Vector3 along = to - from;
            float length = along.magnitude;
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, along / Mathf.Max(length, 1e-4f));
            int start = m.Vertices;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 n = turn * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                m.Add(from + n * radius, n, color, new Vector2(i / (float)sides, 0));
                m.Add(to + n * toRadius, n, color, new Vector2(i / (float)sides, length * .5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                m.Triangle(a, a + 1, a + 2);
                m.Triangle(a + 2, a + 1, a + 3);
            }
            // The cut end on top.
            int middle = m.Vertices;
            Vector3 up = turn * Vector3.up;
            m.Add(to, up, color, new Vector2(.5f, .5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                m.Add(to + turn * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * toRadius, up, color, new Vector2(.5f, .5f));
            }
            for (int i = 0; i < sides; i++) m.Triangle(middle, middle + 1 + i, middle + 2 + i);
        }

        /// <summary>
        /// A pier in its own space: it starts at the origin and runs along +z, the deck at y = 0. Where
        /// the bed lies below the deck is asked of <paramref name="bed"/>, so every post reaches down.
        /// </summary>
        public static Mesh Pier(float length, System.Func<float, float> bed, int seed)
        {
            var m = new SolidMesh();
            var r = new Lcg(seed);
            for (float z = .15f; z < length; z += .44f)
                Box(m, new Vector3(r.Range(-.05f, .05f), -.045f + r.Range(-.012f, .016f), z), new Vector3(2.05f + r.Range(-.1f, .14f), .09f, .39f),
                    Quaternion.Euler(r.Range(-.6f, .6f), r.Range(-1.5f, 1.5f), r.Range(-.8f, .8f)),
                    Color.Lerp(C(.46f, .34f, .36f), C(.70f, .50f, .44f), r.Next()));
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 2.6f));
            float bay = (length - .4f) / bays;
            var wood = C(.36f, .27f, .33f);
            var rope = C(.74f, .62f, .50f);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(m, new Vector3(side * .82f, -.16f, length * .5f), new Vector3(.14f, .14f, length), Quaternion.identity, wood);
                for (int i = 0; i <= bays; i++)
                {
                    float z = .2f + i * bay, top = r.Range(.72f, 1.05f);
                    Log(m, new Vector3(side * 1.03f, Mathf.Min(bed(z) - .3f, -.3f), z + r.Range(-.05f, .05f)), new Vector3(side * 1.02f, top, z), .12f, wood, .1f);
                    if (i == bays) continue;
                    // The rope sags from post to post.
                    Vector3 last = new Vector3(side * 1.02f, .62f, z);
                    for (int k = 1; k <= 8; k++)
                    {
                        float f = k / 8f;
                        var next = new Vector3(side * 1.02f, .62f - Mathf.Sin(f * Mathf.PI) * .24f, z + f * bay);
                        Log(m, last, next, .024f, rope, -1f, 5);
                        last = next;
                    }
                }
            }
            // A lantern on a tall post near the far end.
            float at = length - .6f;
            Log(m, new Vector3(-1.02f, -.2f, at), new Vector3(-1.02f, 2.1f, at), .055f, C(.30f, .24f, .30f));
            Box(m, new Vector3(-1.02f, 2.46f, at), new Vector3(.34f, .06f, .34f), Quaternion.identity, C(.24f, .20f, .28f));
            return m.Build();
        }

        public static Vector3 PierLamp(float length) => new Vector3(-1.02f, 2.28f, length - .6f);

        private const float Long = 3.5f;

        private static float Beam(float t) => .72f * Mathf.Pow(Mathf.Sin(Mathf.Min(1f, .1f + t * .9f) * 3.0f), .62f) * (t > .9f ? 1f - (t - .9f) * 1.5f : 1f);
        private static float Sheer(float t) => .42f + .34f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2.3f);

        private static void Hull(SolidMesh m, Color color, float wide, float lift, float tall)
        {
            const int along = 28, around = 14;
            int start = m.Vertices;
            for (int i = 0; i <= along; i++)
            {
                float t = i / (float)along, z = (t - .5f) * Long * wide;
                float b = Mathf.Max(.015f, Beam(t)), top = Sheer(t), low = -.18f + .32f * Mathf.Pow(Mathf.Abs(t * 2f - 1f), 3.2f);
                for (int j = 0; j <= around; j++)
                {
                    float a = j / (float)around * 2f - 1f, q = Mathf.Abs(a);
                    var p = new Vector3(Mathf.Sign(a) * b * Mathf.Pow(q, .62f) * wide, (low + (top - low) * Mathf.Pow(q, 2.1f)) * tall + lift, z);
                    var n = new Vector3(Mathf.Sign(a) * (.3f + q), -(1.1f - q), 0).normalized;
                    m.Add(p, n, color, new Vector2(t * 1.6f, j / (float)around * 3f));
                }
            }
            // Close both ends.
            foreach (int end in new[] { 0, along })
            {
                int row = start + end * (around + 1), middle = m.Vertices;
                float t = end / (float)along;
                var face = end == 0 ? Vector3.back : Vector3.forward;
                m.Add(new Vector3(0, Sheer(t) * tall + lift, (t - .5f) * Long * wide), face, color, Vector2.zero);
                int first = m.Vertices;
                for (int j = 0; j <= around; j++)
                {
                    float a = j / (float)around * 2f - 1f, q = Mathf.Abs(a);
                    float b = Mathf.Max(.015f, Beam(t)), top = Sheer(t), low = -.18f + .32f;
                    m.Add(new Vector3(Mathf.Sign(a) * b * Mathf.Pow(q, .62f) * wide, (low + (top - low) * Mathf.Pow(q, 2.1f)) * tall + lift,
                        (t - .5f) * Long * wide), face, color, new Vector2(j / (float)around, 0));
                }
                for (int j = 0; j < around; j++) m.Triangle(middle, first + j, first + j + 1);
            }
            for (int i = 0; i < along; i++)
            for (int j = 0; j < around; j++)
            {
                int a = start + i * (around + 1) + j, b = a + around + 1;
                m.Triangle(a, a + 1, b);
                m.Triangle(a + 1, b + 1, b);
            }
        }

        /// <summary>The boat, bow towards +z, the waterline at y = 0.</summary>
        public static Mesh Boat()
        {
            var m = new SolidMesh();
            Hull(m, C(.62f, .22f, .21f), 1f, 0f, 1f);
            Hull(m, C(.64f, .48f, .38f), .93f, .045f, .96f);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 27; i++)
                {
                    float t = i / 28f, t2 = (i + 1) / 28f;
                    var a = new Vector3(side * Beam(t), Sheer(t), (t - .5f) * Long);
                    var b = new Vector3(side * Beam(t2), Sheer(t2), (t2 - .5f) * Long);
                    Log(m, a, b, .045f, C(.82f, .70f, .56f), -1f, 6);
                }
            // Floor boards, above the water line, so that no water shows inside.
            for (int i = -2; i <= 2; i++)
                Box(m, new Vector3(i * .17f, .005f, 0), new Vector3(.16f, .03f, 2.3f - Mathf.Abs(i) * .22f), Quaternion.identity, C(.56f, .40f, .32f));
            foreach (float z in new[] { -.95f, -.05f, .9f })
                Box(m, new Vector3(0, .25f, z), new Vector3(1.22f - Mathf.Abs(z) * .24f, .06f, .26f), Quaternion.identity, C(.72f, .52f, .40f));
            return m.Build();
        }

        /// <summary>One oar in its own space: the oarlock at the origin, the blade out along +x.</summary>
        public static Mesh Oar()
        {
            var m = new SolidMesh();
            var wood = C(.82f, .66f, .50f);
            Log(m, new Vector3(-.55f, 0, 0), new Vector3(1.5f, 0, 0), .03f, wood, -1f, 6);
            Box(m, new Vector3(1.72f, 0, 0), new Vector3(.52f, .03f, .17f), Quaternion.identity, wood);
            return m.Build();
        }

        public static readonly Vector3 Oarlock = new Vector3(.68f, .52f, -.1f);

        /// <summary>Lighthouse in its own space: y = 0 is the waterline or the ground under it. This is its lamp.</summary>
        public const float LampHeight = Plan.LampY;

        private static void Ring(SolidMesh m, float y0, float r0, float y1, float r1, Color color, int sides = 48)
        {
            int start = m.Vertices;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var out_ = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 n = (out_ * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                m.Add(out_ * r0 + Vector3.up * y0, n, color, new Vector2(i / (float)sides * 4f, y0 * .4f));
                m.Add(out_ * r1 + Vector3.up * y1, n, color, new Vector2(i / (float)sides * 4f, y1 * .4f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                m.Triangle(a, a + 1, a + 2);
                m.Triangle(a + 2, a + 1, a + 3);
            }
        }

        /// <summary>The point this far out at this angle from the door.</summary>
        private static Vector3 P(float angle, float out_, float y)
        {
            var at = Plan.At(angle, out_);
            return new Vector3(at.x, y, at.z);
        }

        private static Quaternion Facing(float angle) => Quaternion.Euler(0, 180f - angle, 0);

        /// <summary>A curved sheet from (a0, a1), its points and normal given by angle and 0 to 1.</summary>
        private static void Band(SolidMesh m, float a0, float a1, float r0, float y0, float r1, float y1, Color color, Vector3? flat = null)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 6f)), start = m.Vertices;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)n);
                Vector3 out_ = P(a, 1f, 0f);
                Vector3 normal = flat ?? (out_ * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                m.Add(P(a, r0, y0), normal, color, new Vector2(a / 90f, y0 * .4f));
                m.Add(P(a, r1, y1), normal, color, new Vector2(a / 90f, y1 * .4f));
            }
            for (int i = 0; i < n; i++)
            {
                int a = start + i * 2;
                m.Triangle(a, a + 1, a + 2);
                m.Triangle(a + 2, a + 1, a + 3);
            }
        }

        /// <summary>The striped wall with its doorway and windows, the balcony and the cap: paint, not wood.</summary>
        public static Mesh Tower()
        {
            var m = new SolidMesh();
            // Paint is drawn brighter than it is mixed (the shader multiplies by the wood picture's 1.75).
            Color white = C(.55f, .52f, .50f), red = C(.47f, .15f, .15f), dark = C(.17f, .14f, .21f), cap = C(.38f, .12f, .14f),
                brass = C(.42f, .29f, .19f);
            const float foot = Plan.PaintFrom, top = Plan.Top - .28f;
            const int bands = 5;

            var heights = new List<float>();
            for (int i = 0; i <= bands; i++) heights.Add(Mathf.Lerp(foot, top, i / (float)bands));
            var angles = new List<float>();
            for (int a = 0; a <= 360; a += 6) angles.Add(a);
            foreach (LighthouseOpening o in LighthouseOpening.All)
            {
                float half = o.HalfAt(Plan.Out(o.Y0) - .1f);
                foreach (float y in new[] { o.Y0, o.Y1 })
                    if (y > foot && y < top) heights.Add(y);
                angles.Add(Plan.Mod(o.Angle - half));
                angles.Add(Plan.Mod(o.Angle + half));
            }
            heights.Sort();
            angles.Sort();
            for (int j = 0; j + 1 < heights.Count; j++)
            {
                float y0 = heights[j], y1 = heights[j + 1], mid = (y0 + y1) / 2;
                Color paint = (int)((mid - foot) / (top - foot) * bands) % 2 == 0 ? white : red;
                for (int i = 0; i + 1 < angles.Count; i++)
                {
                    float a0 = angles[i], a1 = angles[i + 1];
                    if (a1 - a0 < .01f) continue;
                    bool hole = false;
                    foreach (LighthouseOpening o in LighthouseOpening.All)
                        hole |= mid > o.Y0 && mid < o.Y1 && Mathf.Abs(Mathf.DeltaAngle((a0 + a1) / 2, o.Angle)) < o.HalfAt(Plan.Out(o.Y0) - .1f);
                    if (!hole) Band(m, a0, a1, Plan.Out(y0), y0, Plan.Out(y1), y1, paint);
                }
            }

            // Stone surrounds round the doorway and the windows.
            var stone = C(.36f, .33f, .36f);
            foreach (LighthouseOpening o in LighthouseOpening.All)
            {
                float r = Plan.Out(o.Y0) - .02f, half = o.HalfAt(r), tall = o.Y1 - o.Y0;
                for (int side = -1; side <= 1; side += 2)
                    Box(m, P(o.Angle + side * half, r, o.Y0 + tall / 2), new Vector3(.11f, tall + .1f, .24f), Facing(o.Angle + side * half), stone);
                Box(m, P(o.Angle, r, o.Y1 + .07f), new Vector3(o.Width + .3f, .14f, .26f), Facing(o.Angle), stone);
                if (!o.Door) Box(m, P(o.Angle, r + .03f, o.Y0 - .05f), new Vector3(o.Width + .26f, .1f, .28f), Facing(o.Angle), stone);
            }

            // The balcony: its boards, the edge, brackets under it and the railing.
            float deck = Plan.BalconyOut;
            Band(m, 0, 360, Plan.In, Plan.Top, deck, Plan.Top, C(.30f, .22f, .24f), Vector3.up);
            Band(m, 0, 360, Plan.Out(top), Plan.Top - .2f, deck, Plan.Top - .2f, dark, Vector3.down);
            Band(m, 0, 360, deck, Plan.Top - .2f, deck, Plan.Top + .02f, dark);
            Ring(m, top, Plan.Out(top) + .08f, Plan.Top - .2f, Plan.Out(top) + .22f, dark);
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f + 11f;
                Log(m, P(a, Plan.Out(top) - .05f, top - .5f), P(a, deck - .18f, Plan.Top - .22f), .07f, dark, -1f, 6);
            }
            const int posts = 28;
            float rail = deck - .08f;
            for (int i = 0; i < posts; i++)
            {
                float a = i * 360f / posts, b = (i + 1) * 360f / posts;
                Log(m, P(a, rail, Plan.Top), P(a, rail, Plan.RailTop), .032f, dark, -1f, 6);
                Log(m, P(a, rail, Plan.RailTop), P(b, rail, Plan.RailTop), .045f, dark, -1f, 6);
                Log(m, P(a, rail, Plan.Top + .55f), P(b, rail, Plan.Top + .55f), .02f, dark, -1f, 5);
            }

            // Under the lens's feet the lamp room's floor, open over the stair.
            Band(m, 0, 360, 0f, Plan.Top - .12f, Plan.StairIn, Plan.Top - .12f, dark, Vector3.down);
            Band(m, Plan.TopHoleTo, Plan.TopHoleFrom + 360f, Plan.StairIn, Plan.Top - .12f, Plan.In, Plan.Top - .12f, dark, Vector3.down);

            // The lamp room's frame: uprights, two rails, and the lintel over the door.
            float glass = (Plan.In + Plan.Glass) / 2;
            float doorHalf = Plan.DoorHalf / glass * Mathf.Rad2Deg;
            for (int i = 0; i < 16; i++)
            {
                float a = i * 22.5f + 7.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(a, Plan.TopDoorAngle)) < doorHalf + 3f) continue;
                Log(m, P(a, glass, Plan.Top), P(a, glass, Plan.CapY), .04f, dark, -1f, 6);
            }
            for (int side = -1; side <= 1; side += 2)
                Log(m, P(Plan.TopDoorAngle + side * doorHalf, glass, Plan.Top), P(Plan.TopDoorAngle + side * doorHalf, glass, Plan.CapY), .07f, dark, -1f, 8);
            float from = Plan.TopDoorAngle + doorHalf, to = Plan.TopDoorAngle - doorHalf + 360f;
            foreach (float y in new[] { Plan.Top + .06f, Plan.Top + .75f })
                for (float a = from; a < to - .1f; a += (to - from) / 24f)
                    Log(m, P(a, glass, y), P(a + (to - from) / 24f, glass, y), y > Plan.Top + .5f ? .022f : .06f, dark, -1f, 6);
            Band(m, 0, 360, glass, Plan.TopDoorTop, glass, Plan.TopDoorTop + .07f, dark);
            Ring(m, Plan.CapY - .18f, Plan.Glass + .05f, Plan.CapY, Plan.Glass + .1f, dark);

            // The cap, its eaves and the weather vane.
            Band(m, 0, 360, Plan.Glass - .1f, Plan.CapY, Plan.CapOut, Plan.CapY, dark, Vector3.down);
            Ring(m, Plan.CapY, Plan.CapOut, Plan.CapY + .14f, Plan.CapOut - .02f, dark);
            float rise = Plan.CapTop - Plan.CapY - .14f;
            Ring(m, Plan.CapY + .14f, Plan.CapOut - .02f, Plan.CapY + .14f + rise * .45f, 1.75f, cap);
            Ring(m, Plan.CapY + .14f + rise * .45f, 1.75f, Plan.CapY + .14f + rise * .8f, .85f, cap);
            Ring(m, Plan.CapY + .14f + rise * .8f, .85f, Plan.CapTop, .02f, cap);
            Log(m, new Vector3(0, Plan.CapTop - .15f, 0), new Vector3(0, Plan.CapTop + .7f, 0), .07f, dark);
            Log(m, new Vector3(-.3f, Plan.CapTop + .55f, 0), new Vector3(.45f, Plan.CapTop + .55f, 0), .025f, dark, -1f, 5);

            // The brass of the lens.
            foreach (float y in new[] { Plan.Top + .9f, Plan.Top + 1.45f, Plan.Top + 2f })
            {
                float r = y == Plan.Top + 1.45f ? Plan.LensRadius + .02f : .4f;
                Ring(m, y - .035f, r, y + .035f, r, brass, 32);
                Ring(m, y + .035f, r, y + .035f, r - .06f, brass, 32);
            }
            for (int i = 0; i < 6; i++)
                Log(m, P(i * 60f + 30f, .42f, Plan.Top + .9f), P(i * 60f + 30f, .42f, Plan.Top + 2f), .016f, brass, -1f, 5);
            return m.Build();
        }

        /// <summary>The boulders a lighthouse stands on, the stone foot of the tower and the steps up to its door.</summary>
        public static Mesh LighthouseRock(int seed)
        {
            var m = new SolidMesh();
            var r = new Lcg(seed);
            for (int i = 0; i < 38; i++)
            {
                float a = r.Range(0, 6.283f), q = 1.5f + Mathf.Pow(r.Next(), .6f) * 4.1f;
                float tall = (1.5f - q * .17f) * r.Range(.8f, 1.35f);
                var rock = new Rock
                {
                    X = Mathf.Cos(a) * q, Y = -.45f + r.Range(0, .3f), Z = Mathf.Sin(a) * q,
                    Sx = r.Range(1.1f, 2.2f), Sy = tall + .35f, Sz = r.Range(1.1f, 2.1f),
                    R = r.Range(.40f, .56f), G = r.Range(.35f, .46f), B = r.Range(.46f, .52f), Turn = r.Range(0, 6.28f)
                };
                // Nothing pokes up into the rooms, and the way in from the water stays clear.
                if (q < 4f) rock.Sy = Mathf.Min(rock.Sy, Plan.PaintFrom - .3f - rock.Y);
                if (rock.Z < 0f && Mathf.Abs(rock.X) - rock.Sx < .9f) rock.Sy = Mathf.Min(rock.Sy, .12f - rock.Y);
                m.Boulder(rock, 2);
            }
            var foot = C(.45f, .41f, .47f);
            Band(m, 0, 360, Plan.Out(0f) + .18f, -1.6f, Plan.Out(0f) + .08f, Plan.PaintFrom - .12f, foot);
            Band(m, 0, 360, Plan.Out(0f) + .08f, Plan.PaintFrom - .12f, Plan.Out(Plan.PaintFrom) - .05f, Plan.PaintFrom - .02f, foot);
            // The landing and the stair up to it, stone on stone, with a rail each side.
            const int steps = 9;
            float deep = (Plan.LandingEdge - Plan.StairFootZ) / steps;
            for (int i = 0; i <= steps; i++)
            {
                float z0 = i < steps ? Plan.StairFootZ + i * deep : Plan.LandingEdge, z1 = i < steps ? z0 + deep : -2.85f;
                float high = Plan.Approach(0f, i < steps ? z0 + deep * .65f : z0 + .1f);
                for (int k = 0; k < 3; k++)
                    Box(m, new Vector3((k - 1) * Plan.LandingHalf * .66f, (high - 1.2f) / 2f - .008f * (k % 2), (z0 + z1) / 2f),
                        new Vector3(Plan.LandingHalf * .66f - .025f, high + 1.2f, z1 - z0 - .02f), Quaternion.identity,
                        C(r.Range(.46f, .58f), r.Range(.42f, .50f), r.Range(.48f, .55f)));
            }
            return m.Build();
        }

        /// <summary>The wooden posts and rails beside the stair to the door.</summary>
        private static void StairRails(SolidMesh m)
        {
            var wood = C(.30f, .22f, .28f);
            float[] at = { Plan.StairFootZ + .1f, (Plan.StairFootZ + Plan.LandingEdge) / 2f, Plan.LandingEdge, -3.05f };
            foreach (float side in new[] { -Plan.LandingHalf, Plan.LandingHalf })
                for (int i = 0; i < at.Length; i++)
                {
                    var foot = new Vector3(side, Plan.Approach(0f, at[i]) - .1f, at[i]);
                    Log(m, foot, foot + Vector3.up * 1.05f, .045f, wood, -1f, 6);
                    if (i + 1 < at.Length)
                        Log(m, foot + Vector3.up * 1f, new Vector3(side, Plan.Approach(0f, at[i + 1]) + .9f, at[i + 1]), .035f, wood, -1f, 6);
                }
        }

        /// <summary>The jetty the boat comes to, of old planks on posts.</summary>
        public static Mesh Jetty()
        {
            var m = new SolidMesh();
            var r = new Lcg(77);
            var s = (half: Plan.JettyHalf, z0: Plan.JettyEnd, z1: Plan.StairFootZ, top: Plan.JettyY);
            for (float z = s.z0 + .2f; z < s.z1; z += .34f)
                Box(m, new Vector3(r.Range(-.04f, .04f), s.top - .04f + r.Range(-.008f, .008f), z), new Vector3(s.half * 2f + r.Range(-.08f, .1f), .07f, .3f),
                    Quaternion.Euler(0, r.Range(-2f, 2f), 0), Color.Lerp(C(.46f, .34f, .36f), C(.70f, .50f, .44f), r.Next()));
            var wood = C(.36f, .27f, .33f);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(m, new Vector3(side * (s.half - .15f), s.top - .14f, (s.z0 + s.z1) / 2f), new Vector3(.12f, .12f, s.z1 - s.z0), Quaternion.identity, wood);
                for (float z = s.z0 + .25f; z < s.z1; z += 1.45f)
                    Log(m, new Vector3(side * (s.half + .06f), -1.8f, z), new Vector3(side * (s.half + .05f), s.top + (z < s.z0 + .5f ? .55f : .06f), z), .09f, wood, .08f);
            }
            StairRails(m);
            return m.Build();
        }

        /// <summary>A plank door in its own space: the hinge at the origin, the leaf along +x, its face to -z.</summary>
        public static Mesh LighthouseDoor(float width, float height, bool glazed)
        {
            var m = new SolidMesh();
            Color wood = C(.30f, .22f, .28f), iron = C(.13f, .11f, .16f), brass = C(.55f, .40f, .20f);
            float plank = width / 5f;
            for (int i = 0; i < 5; i++)
            {
                float x = plank * (i + .5f);
                Color c = wood * (1f + .09f * ((i * 7) % 3 - 1));
                c.a = 1f;
                if (!glazed)
                    Box(m, new Vector3(x, height / 2, 0), new Vector3(plank - .012f, height, .08f), Quaternion.identity, c);
                else
                    Box(m, new Vector3(x, height * .22f, 0), new Vector3(plank - .012f, height * .44f, .07f), Quaternion.identity, c);
            }
            if (glazed)
            {
                foreach (float x in new[] { .05f, width / 2, width - .05f })
                    Box(m, new Vector3(x, height * .72f, 0), new Vector3(.08f, height * .56f, .07f), Quaternion.identity, wood);
                foreach (float y in new[] { .44f, .72f, .98f })
                    Box(m, new Vector3(width / 2, height * y, 0), new Vector3(width, .08f, .08f), Quaternion.identity, wood);
            }
            foreach (float y in new[] { .16f, .82f })
                Box(m, new Vector3(width * .4f, height * (glazed ? y * .45f + .02f : y), -.048f), new Vector3(width * .8f, .07f, .016f), Quaternion.identity, iron);
            foreach (float z in new[] { -.075f, .075f })
                Box(m, new Vector3(width - .14f, height * .5f, z), new Vector3(.05f, .14f, .05f), Quaternion.identity, brass);
            return m.Build();
        }

        /// <summary>The panes seen from outside; from within one looks straight through them.</summary>
        public static Mesh LighthousePanes()
        {
            var m = new SolidMesh();
            foreach (LighthouseOpening o in LighthouseOpening.All)
            {
                if (o.Door) continue;
                float r = Plan.Out(o.Y0) - .14f, half = o.HalfAt(r) + 1f;
                int start = m.Vertices;
                for (int i = 0; i <= 2; i++)
                for (int j = 0; j <= 1; j++)
                {
                    float a = o.Angle + (i - 1) * half;
                    m.Add(P(a, r, Mathf.Lerp(o.Y0, o.Y1, j)), P(a, 1f, 0f), Color.white, new Vector2(i * .5f, j));
                }
                for (int i = 0; i < 2; i++)
                {
                    int a = start + i * 2;
                    m.Triangle(a, a + 1, a + 2);
                    m.Triangle(a + 2, a + 1, a + 3);
                }
            }
            return m.Build();
        }

        /// <summary>As <see cref="Ring"/>, with a colour of its own for each edge.</summary>
        private static void Sloped(SolidMesh m, float y0, float r0, Color c0, float y1, float r1, Color c1, int sides)
        {
            int start = m.Vertices;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var out_ = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 n = (out_ * (y1 - y0) + Vector3.up * (r0 - r1)).normalized;
                m.Add(out_ * r0 + Vector3.up * y0, n, c0, Vector2.zero);
                m.Add(out_ * r1 + Vector3.up * y1, n, c1, Vector2.zero);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i * 2;
                m.Triangle(a, a + 1, a + 2);
                m.Triangle(a + 2, a + 1, a + 3);
            }
        }

        /// <summary>The great lens: rings of glass one over the other.</summary>
        public static Mesh Lamp()
        {
            var m = new SolidMesh();
            const int rings = 11;
            float y0 = Plan.Top + .93f, y1 = Plan.Top + 1.97f, step = (y1 - y0) / rings;
            for (int i = 0; i < rings; i++)
            {
                float y = y0 + i * step, middle = Mathf.Sin((i + .5f) / rings * Mathf.PI), wide = Mathf.Lerp(.34f, Plan.LensRadius - .03f, middle);
                // Dark in the groove between two rings, light on each ring's edge.
                float height = middle * middle;
                Color groove = Color.Lerp(C(.46f, .28f, .18f), C(.66f, .44f, .26f), height);
                Color crest = Color.Lerp(C(.80f, .60f, .40f), C(1f, .96f, .82f), height);
                Sloped(m, y, wide - .07f, groove, y + step * .5f, wide, crest, 32);
                Sloped(m, y + step * .5f, wide, crest, y + step, wide - .07f, groove, 32);
            }
            return m.Build();
        }

        private static Mesh Flat(List<Vector3> points, List<Color> colors, List<Vector2> uvs, List<int> indices)
        {
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Two beams, one each way, each two crossed sheets widening outwards.</summary>
        public static Mesh Beams()
        {
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var indices = new List<int>();
            var warm = new Color(1f, .84f, .58f, .65f);
            foreach (float way in new[] { -1f, 1f })
            foreach (Vector3 across in new[] { Vector3.up, Vector3.forward })
            {
                int start = points.Count;
                for (int i = 0; i < 4; i++)
                {
                    float u = i >= 2 ? 1 : 0, v = i == 1 || i == 2 ? 1 : 0;
                    float half = Mathf.Lerp(.55f, across == Vector3.up ? 3.6f : 4.6f, u);
                    points.Add(new Vector3(way * u * 46f, LampHeight, 0) + across * ((v * 2f - 1f) * half));
                    colors.Add(warm);
                    uvs.Add(new Vector2(u, v));
                }
                indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
            return Flat(points, colors, uvs, indices);
        }
    }
}
