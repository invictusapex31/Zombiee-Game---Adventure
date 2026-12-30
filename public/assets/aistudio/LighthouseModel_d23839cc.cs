using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery.Room;
using Wildbrush.World;
using Plan = Wildbrush.World.LighthousePlan;

namespace Wildbrush.Scenery.Lighthouse
{
    /// <summary>
    /// The inside of a lighthouse: whitewashed round wall, stairs with a rope, the things by the door, the
    /// round room and the lamp room. Measures are <see cref="LighthousePlan"/>'s.
    /// </summary>
    public static class LighthouseModel
    {
        private const int Wood = RoomPaint.Wood, Stone = RoomPaint.Stone, Cloth = RoomPaint.Cloth, Mottle = RoomPaint.Mottle;

        private static readonly Color Lime = C(.80f, .76f, .70f), Dark = C(.34f, .22f, .20f), Old = C(.52f, .36f, .28f),
            Pale = C(.66f, .48f, .34f), Iron = C(.19f, .17f, .20f), Cream = C(.88f, .80f, .66f), Hemp = C(.72f, .60f, .44f),
            Brass = C(.70f, .50f, .34f), Red = C(.62f, .20f, .18f), Blue = C(.20f, .34f, .46f), Green = C(.24f, .42f, .34f),
            Flag = C(.50f, .46f, .50f);

        private static Color C(float r, float g, float b) => new Color(r, g, b);
        private static Color Shade(Color c, float by) => new Color(c.r * by, c.g * by, c.b * by);

        /// <summary>The point this far out at this angle and height.</summary>
        private static Vector3 P(float angle, float out_, float y)
        {
            var at = Plan.At(angle, out_);
            return new Vector3(at.x, y, at.z);
        }

        /// <summary>The turn whose +x runs round the wall and whose +z points out, at this angle.</summary>
        private static Quaternion Facing(float angle) => Quaternion.Euler(0, 180f - angle, 0);

        public static Mesh Make(int seed)
        {
            var m = new RoomMesh();
            var r = new Lcg(seed + 71);
            Walls(m, ref r);
            Windows(m, ref r);
            WallThings(m, ref r);
            Floors(m, ref r);
            Stairs(m, ref r);
            GroundRoom(m, ref r);
            RoundRoom(m, ref r);
            LampRoom(m, ref r);
            return m.Build();
        }

        private static Vector4 Foot(float angle, float out_, float y, float radius)
        {
            Vector3 p = P(angle, out_, y);
            return new Vector4(p.x, p.y, p.z, radius);
        }

        /// <summary>Where things stand on a floor (x, y, z, how wide), for their soft shadows.</summary>
        public static readonly Vector4[] Feet =
        {
            Foot(128f, 1.85f, Plan.Ground, .34f), Foot(303f, 1.84f, Plan.Ground, .14f), Foot(311f, 1.9f, Plan.Ground, .16f),
            Foot(317f, 1.9f, Plan.Ground, .16f), Foot(268f, 1.85f, Plan.Ground, .3f), Foot(328f, 1.93f, Plan.Ground, .3f),
            Foot(188f, 1.92f, Plan.Ground + 7.2f, .28f), Foot(84f, 1.42f, Plan.Ground + 7.2f, .26f), Foot(232f, 1.72f, Plan.Ground + 10.8f, .22f),
            Foot(180f, 1.8f, Plan.Ground + 10.8f, .28f), Foot(0f, 0f, Plan.Ground + 10.8f, .72f), Foot(0f, .66f, Plan.Ground + 10.8f, .12f)
        };

        /// <summary>A flat piece of a ring, its top or (with the radii swapped) its underside.</summary>
        private static void Ring(RoomMesh m, float a0, float a1, float r0, float r1, float y, Color color, int slice)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 6f));
            m.Sheet(n, 1, (u, v) => P(Mathf.Lerp(a0, a1, u), Mathf.Lerp(r0, r1, v), y), (u, v) => color, slice, Mathf.Max(.6f, (a1 - a0) / 40f));
        }

        /// <summary>An upright curved face.</summary>
        private static void Face(RoomMesh m, float a0, float a1, float out_, float y0, float y1, Color color, int slice)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / 5f));
            m.Sheet(n, 1, (u, v) => P(Mathf.Lerp(a0, a1, u), out_, Mathf.Lerp(y0, y1, v)), (u, v) => color, slice, 1.5f);
        }

        /// <summary>An upright flat face running out from the middle.</summary>
        private static void End(RoomMesh m, float a, float r0, float r1, float y0, float y1, Color color, int slice) =>
            m.Sheet(1, 1, (u, v) => P(a, Mathf.Lerp(r0, r1, u), Mathf.Lerp(y0, y1, v)), (u, v) => color, slice, 1f);

        /// <summary>A solid curved block: a step, a bed, a shelf.</summary>
        private static void Sector(RoomMesh m, float a0, float a1, float r0, float r1, float y0, float y1, Color color, int slice)
        {
            Ring(m, a0, a1, r0, r1, y1, color, slice);
            Ring(m, a0, a1, r0, r1, y0, Shade(color, .7f), slice);
            Face(m, a0, a1, r0, y0, y1, Shade(color, .85f), slice);
            Face(m, a0, a1, r1, y0, y1, Shade(color, .85f), slice);
            End(m, a0, r0, r1, y0, y1, Shade(color, .8f), slice);
            End(m, a1, r0, r1, y0, y1, Shade(color, .8f), slice);
        }

        // ---- shell ----

        /// <summary>Whitewash on uneven plaster: patches, and stone showing low down.</summary>
        private static void Walls(RoomMesh m, ref Lcg r)
        {
            var holes = new List<(float a0, float a1, float y0, float y1)>();
            foreach (LighthouseOpening o in LighthouseOpening.All)
                holes.Add((o.Angle - o.HalfAt(Plan.In), o.Angle + o.HalfAt(Plan.In), o.Y0, o.Y1));
            var angles = Cuts(0f, 360f, 6f, holes, true);
            var heights = Cuts(Plan.Ground - .08f, Plan.Top, .45f, holes, false);
            for (int j = 0; j + 1 < heights.Count; j++)
            {
                float y0 = heights[j], y1 = heights[j + 1];
                for (int i = 0; i + 1 < angles.Count;)
                {
                    int end = i;
                    while (end + 1 < angles.Count && !Open(holes, (angles[end] + angles[end + 1]) / 2, (y0 + y1) / 2)) end++;
                    if (end == i)
                    {
                        i++;
                        continue;
                    }
                    int from = i, n = end - i;
                    m.Sheet(n, 1, (u, v) =>
                        {
                            float a = angles[from + Mathf.RoundToInt(u * n)], y = v < .5f ? y0 : y1;
                            return P(a, Plan.In + Lump(a, y), y);
                        },
                        (u, v) => Whitewash(angles[from + Mathf.RoundToInt(u * n)], v < .5f ? y0 : y1), Mottle, n * .28f);
                    i = end;
                }
            }
        }

        /// <summary>Old plaster showing through, a crack or two, pictures and a barometer.</summary>
        private static void WallThings(RoomMesh m, ref Lcg r)
        {
            foreach ((float a, float y, float w, float h) in new[]
            {
                (112f, Plan.Ground + 1.5f, .2f, .15f), (232f, Plan.Ground + 3.6f, .24f, .16f), (262f, Plan.Room + 1.5f, .18f, .15f)
            })
            {
                float seed = a * .13f;
                (float a, float y) Point(float u, float v)
                {
                    float t = u * Mathf.PI * 2f, round = v * (1f + .1f * Mathf.Sin(t * 3f + seed) + .05f * Mathf.Sin(t * 5f + seed * 2f));
                    return (a + Mathf.Cos(t) * w * round / Plan.In * Mathf.Rad2Deg, y + Mathf.Sin(t) * h * round);
                }
                m.Sheet(24, 4, (u, v) =>
                    {
                        (float at, float high) = Point(u, v);
                        return P(at, Plan.In - .014f, high);
                    },
                    (u, v) =>
                    {
                        (float at, float high) = Point(u, v);
                        // The rim has the wall's own colour, so there is no line round it.
                        return Color.Lerp(Shade(Whitewash(at, high), .88f), Whitewash(at, high), Mathf.Clamp01((v - .35f) / .65f));
                    }, Mottle, .7f);
            }
            foreach ((float a, float y) in new[] { (98f, Plan.Ground + 2.3f), (168f, Plan.Room + 2.7f), (305f, Plan.Ground + 6.9f) })
            {
                float at = a, high = y;
                for (int i = 0; i < 9; i++)
                {
                    float next = at + r.Range(-1.6f, 2.2f), down = high - r.Range(.06f, .16f);
                    m.Rod(P(at, Plan.In - .028f, high), P(next, Plan.In - .028f, down), .006f - i * .0004f, C(.34f, .27f, .30f), Mottle, 4);
                    at = next;
                    high = down;
                }
            }
            Painting(m, 56f, Plan.Room + 1.62f, .5f, .38f, false);
            Painting(m, 225f, Plan.Ground + 1.7f, .36f, .28f, true);
            // The barometer by the desk.
            Quaternion flat = Facing(108f) * Quaternion.Euler(-90f, 0, 0);
            Vector3 dial = P(108f, Plan.In - .04f, Plan.Room + 1.55f);
            m.Turned(dial, Old, Wood, flat, 24, (0, -.02f), (.15f, -.02f), (.15f, .02f), (0, .02f));
            m.Turned(dial, Brass, Mottle, flat, 24, (.125f, .02f), (.12f, .045f), (.1f, .045f), (.095f, .03f));
            m.Turned(dial, Cream, Mottle, flat, 24, (0, .03f), (.1f, .03f));
            m.Box(P(108f, Plan.In - .08f, Plan.Room + 1.57f), new Vector3(.012f, .085f, .008f), Iron, Mottle, .002f, Facing(108f) * Quaternion.Euler(0, 0, 35f));
        }

        private static void Painting(RoomMesh m, float a, float y, float w, float h, bool mirrored)
        {
            Quaternion turn = Facing(a);
            Vector3 centre = P(a, Plan.In - .05f, y), right = turn * Vector3.right;
            SmallBay(m, centre, right * (mirrored ? -w : w), Vector3.up * h, turn * Vector3.back);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(centre + Vector3.up * side * (h / 2 + .02f), new Vector3(w + .08f, .045f, .05f), Dark, Wood, .014f, turn);
                m.Box(centre + right * side * (w / 2 + .02f), new Vector3(.045f, h + .04f, .05f), Dark, Wood, .014f, turn);
            }
        }

        /// <summary>
        /// The bay at evening with a small ship, in flat strokes of colour. u runs across the picture and v up
        /// it; each layer lies a hair before the one behind.
        /// </summary>
        private static void SmallBay(RoomMesh m, Vector3 centre, Vector3 across, Vector3 up, Vector3 before)
        {
            void Shape(int layer, int n, Func<float, float> u0, Func<float, float> u1, float v0, float v1, Color low, Color high) =>
                m.Sheet(1, n, (u, v) => centre + across * (Mathf.Lerp(u0(v), u1(v), u) - .5f) + up * (Mathf.Lerp(v0, v1, v) - .5f) + before * (.002f * layer),
                    (u, v) => Color.Lerp(low, high, v), Mottle, .6f);

            void Block(int layer, float a, float b, float v0, float v1, Color color) => Shape(layer, 1, v => a, v => b, v0, v1, color, color);

            Shape(0, 4, v => 0f, v => 1f, .42f, 1f, C(.90f, .62f, .56f), C(.46f, .42f, .62f)); // sky
            Shape(0, 2, v => 0f, v => 1f, 0f, .42f, C(.10f, .16f, .30f), C(.36f, .40f, .56f)); // sea
            Shape(1, 6, v => .56f + .14f * v, v => 1f - .05f * v, .42f, .56f, C(.14f, .24f, .30f), C(.22f, .30f, .40f)); // headland
            Block(2, .80f, .835f, .54f, .76f, C(.92f, .86f, .80f)); // the tower on it
            Block(3, .80f, .835f, .63f, .68f, C(.70f, .24f, .22f));
            Block(3, .795f, .84f, .76f, .80f, C(1f, .80f, .42f));
            Shape(4, 1, v => .20f - .06f * v, v => .42f + .06f * v, .28f, .37f, C(.22f, .12f, .16f), C(.46f, .18f, .18f)); // hull
            Block(5, .308f, .318f, .37f, .72f, C(.20f, .14f, .18f));
            Shape(5, 1, v => .33f, v => .46f - .13f * v, .41f, .70f, C(.94f, .86f, .72f), C(.98f, .92f, .80f)); // sails
            Shape(5, 1, v => .20f + .095f * v, v => .295f, .40f, .62f, C(.84f, .70f, .62f), C(.94f, .84f, .72f));
            Block(1, .16f, .46f, .24f, .255f, C(.56f, .52f, .66f)); // strokes of light on the water
            Block(1, .52f, .74f, .17f, .182f, C(.50f, .46f, .62f));
            Block(1, .70f, .92f, .34f, .352f, C(.70f, .56f, .62f));
        }

        private static float Lump(float a, float y) => .028f * (Noise01(Plan.Mod(a) * .11f, y * 2.3f) - .35f);

        private static float Noise01(float x, float y)
        {
            float s = Mathf.Sin(x * 3.1f + Mathf.Sin(y * 2.2f)) + Mathf.Sin(y * 4.7f + x * 1.7f) + Mathf.Sin((x + y) * 7.3f);
            return Mathf.Clamp01(.5f + s / 5f);
        }

        private static Color Whitewash(float a, float y)
        {
            a = Plan.Mod(a); // the seam must match
            float worn = Noise01(a * .09f, y * 1.9f), damp = Mathf.Clamp01(1f - (y - Plan.Ground) / 1.2f);
            Color c = Color.Lerp(Shade(Lime, .86f), Shade(Lime, 1.06f), worn);
            return Color.Lerp(c, C(.50f, .46f, .46f), damp * (.4f + .5f * Noise01(a * .2f, y * 5f)));
        }

        private static List<float> Cuts(float from, float to, float step, List<(float a0, float a1, float y0, float y1)> holes, bool angle)
        {
            var at = new List<float>();
            for (float v = from; v < to - .01f; v += step) at.Add(v);
            at.Add(to);
            foreach (var h in holes)
                foreach (float edge in angle ? new[] { Plan.Mod(h.a0), Plan.Mod(h.a1) } : new[] { h.y0, h.y1 })
                    if (edge > from && edge < to)
                        at.Add(edge);
            at.Sort();
            return at;
        }

        private static bool Open(List<(float a0, float a1, float y0, float y1)> holes, float a, float y)
        {
            foreach (var h in holes)
                if (y > h.y0 && y < h.y1 && Plan.Mod(a - h.a0) < h.a1 - h.a0)
                    return true;
            return false;
        }

        /// <summary>Deep reveals through the wall, a sill and a wooden frame.</summary>
        private static void Windows(RoomMesh m, ref Lcg r)
        {
            foreach (LighthouseOpening o in LighthouseOpening.All)
            {
                float out_ = Plan.Out(o.Y0) - .1f, half = o.HalfAt(Plan.In), halfOut = o.HalfAt(out_);
                Color lime = Shade(Lime, .95f);
                for (int side = -1; side <= 1; side += 2)
                {
                    int s = side;
                    m.Sheet(1, 1, (u, v) => P(o.Angle + s * Mathf.Lerp(half, halfOut, u), Mathf.Lerp(Plan.In - .012f, out_, u), Mathf.Lerp(o.Y0, o.Y1, v)),
                        (u, v) => lime, Mottle, 1f);
                    float y = side < 0 ? o.Y0 : o.Y1;
                    m.Sheet(2, 1, (u, v) => P(o.Angle + (u - .5f) * 2f * Mathf.Lerp(half, halfOut, v), Mathf.Lerp(Plan.In - .012f, out_, v), y),
                        (u, v) => lime, Mottle, 1f);
                }
                Quaternion turn = Facing(o.Angle);
                float tall = o.Y1 - o.Y0;
                if (o.Door)
                {
                    for (int side = -1; side <= 1; side += 2)
                        m.Box(P(o.Angle + side * half, Plan.In, o.Y0 + tall / 2), new Vector3(.13f, tall, .16f), Old, Wood, .03f, turn);
                    m.Box(P(o.Angle, Plan.In, o.Y1 + .06f), new Vector3(o.Width + .3f, .16f, .18f), Old, Wood, .03f, turn);
                    continue;
                }
                m.Box(P(o.Angle, Plan.In - .02f, o.Y0 - .04f), new Vector3(o.Width + .2f, .07f, .22f), Pale, Wood, .025f, turn);
                // The frame and its cross, set deep in the wall.
                float deep = out_ - .08f;
                m.Box(P(o.Angle, deep, o.Y0 + tall / 2), new Vector3(.035f, tall, .035f), Old, Wood, .012f, turn);
                m.Box(P(o.Angle, deep, o.Y0 + tall * .6f), new Vector3(o.Width, .035f, .035f), Old, Wood, .012f, turn);
                for (int side = -1; side <= 1; side += 2)
                    m.Box(P(o.Angle + side * (halfOut - 1f), deep, o.Y0 + tall / 2), new Vector3(.06f, tall, .06f), Old, Wood, .02f, turn);
            }
        }

        private static void Floors(RoomMesh m, ref Lcg r)
        {
            // Flagstones at the bottom, with gaps of dark between.
            Ring(m, 0f, 360f, 0f, Plan.In + .08f, Plan.Ground - .03f, Shade(Flag, .5f), Mottle);
            for (int ring = 0; ring < 4; ring++)
            {
                float r0 = ring * .55f, r1 = r0 + .53f, turn = r.Range(0, 40f);
                int stones = 3 + ring * 4;
                for (int i = 0; i < stones; i++)
                    Ring(m, turn + i * 360f / stones, turn + (i + 1) * 360f / stones - 1.5f, r0, Mathf.Min(r1, Plan.In), Plan.Ground - .004f * (i % 2),
                        Shade(Flag, r.Range(.8f, 1.15f)), Stone);
            }
            Boards(m, ref r, Plan.Room, a => !Plan.RoomHole(a, 1.5f));
            Boards(m, ref r, Plan.Top, a => !Plan.TopHole(a, 1.5f));
        }

        /// <summary>A wooden floor of wedge boards, with a ceiling of beams under it.</summary>
        private static void Boards(RoomMesh m, ref Lcg r, float y, Func<float, bool> whole)
        {
            for (int i = 0; i < 36; i++)
            {
                float a0 = i * 10f, a1 = a0 + 10f, out_ = whole(a0 + 5f) ? Plan.In : Plan.StairIn;
                Color wood = Shade(Old, r.Range(.85f, 1.18f));
                Ring(m, a0, a1 - .5f, 0f, out_, y, wood, Wood);
                Ring(m, a0, a1, 0f, out_, y - Plan.Slab, Shade(wood, .65f), Wood);
                Face(m, a0, a1, out_, y - Plan.Slab, y, Dark, Wood);
                if (out_ < Plan.In)
                {
                    if (whole(a0 - 5f)) End(m, a0, Plan.StairIn, Plan.In, y - Plan.Slab, y, Dark, Wood);
                    if (whole(a1 + 5f)) End(m, a1, Plan.StairIn, Plan.In, y - Plan.Slab, y, Dark, Wood);
                }
                if (i % 6 == 3)
                    m.Box(P(a0, out_ / 2, y - Plan.Slab - .06f), new Vector3(.12f, .12f, out_), Dark, Wood, .03f, Facing(a0));
            }
        }

        // ---- stairs ----

        private static void Stairs(RoomMesh m, ref Lcg r)
        {
            Flight(m, ref r, Plan.Stair1From, Plan.Stair1Turn, Plan.Stair1Y, 36);
            Flight(m, ref r, Plan.Stair2From, Plan.Stair2Turn, Plan.Stair2Y, 17);
            // Ropes round the openings in the floors.
            Rope(m, Plan.StairIn, Plan.Stair2From + 16f, Plan.Stair2From + 200f, a => Plan.Room, true);
            Rope(m, Plan.StairIn, Plan.TopHoleFrom, Plan.TopHoleTo, a => Plan.Top, true);
            foreach (float out_ in new[] { Plan.StairIn, 1.7f, Plan.In - .08f })
                m.Rod(P(Plan.TopHoleFrom, out_, Plan.Top), P(Plan.TopHoleFrom, out_, Plan.Top + .9f), .03f, Old, Wood);
            foreach (float high in new[] { .5f, .9f })
                m.Rod(P(Plan.TopHoleFrom, Plan.StairIn, Plan.Top + high), P(Plan.TopHoleFrom, Plan.In, Plan.Top + high), .022f, Hemp, Cloth);
        }

        private static void Flight(RoomMesh m, ref Lcg r, float from, float turn, Func<float, float> height, int treads)
        {
            float step = turn / treads;
            for (int i = 0; i < treads; i++)
            {
                float a = from + i * step, top = height((i + .7f) * step);
                Sector(m, a, a + step + 2f, Plan.StairIn, Plan.In - .01f, top - .07f, top, Shade(Pale, r.Range(.82f, 1.1f)), Wood);
                // The riser, set back a little.
                End(m, a + .5f, Plan.StairIn + .02f, Plan.In, height(i * step) - .08f, top - .07f, Shade(Old, .7f), Wood);
            }
            // The board that carries them along the open side, and the boards under them.
            int n = Mathf.CeilToInt(turn / 6f);
            m.Sheet(n, 1, (u, v) => P(from + u * turn, Plan.StairIn + .03f, height(u * turn) - .24f + v * .22f), (u, v) => Dark, Wood, turn / 60f);
            m.Sheet(n, 2, (u, v) => P(from + u * turn, Mathf.Lerp(Plan.StairIn, Plan.In, v), height(u * turn) - .23f),
                (u, v) => Shade(Old, .62f), Wood, turn / 60f);
            Rope(m, Plan.StairIn, from, from + turn, a => height(a - from), false);
            // A second rope against the wall to hold on to.
            Rope(m, Plan.In - .09f, from + 14f, from + turn - 8f, a => height(a - from), false, false);
        }

        /// <summary>A rope from post to post (or ring to ring on the wall), sagging between.</summary>
        private static void Rope(RoomMesh m, float out_, float from, float to, Func<float, float> floor, bool level, bool posts = true)
        {
            int spans = Mathf.Max(1, Mathf.RoundToInt((to - from) / 34f));
            float span = (to - from) / spans;
            for (int i = 0; i <= spans; i++)
            {
                float a = from + i * span, y = floor(a);
                if (posts) m.Rod(P(a, out_, y - (level ? 0f : .05f)), P(a, out_, y + .95f), .033f, Old, Wood);
                else m.Box(P(a, out_ + .06f, y + .9f), new Vector3(.05f, .05f, .09f), Iron, Mottle, .015f, Facing(a));
                if (i == spans) break;
                Vector3 last = P(a, out_, y + .9f);
                const int bits = 6;
                for (int k = 1; k <= bits; k++)
                {
                    float f = k / (float)bits, b = a + f * span;
                    Vector3 next = P(b, out_, floor(b) + .9f - Mathf.Sin(f * Mathf.PI) * .07f);
                    m.Rod(last, next, .02f, Hemp, Cloth, 6);
                    last = next;
                }
            }
        }

        // ---- the ground room ----

        /// <summary>A coil of rope lying flat.</summary>
        private static void Coil(RoomMesh m, Vector3 at)
        {
            const int bits = 18;
            for (int turn = 0; turn < 4; turn++)
            {
                float wide = .27f - turn % 2 * .06f, up = .035f + turn * .045f;
                for (int i = 0; i < bits; i++)
                {
                    float a = i * Mathf.PI * 2 / bits, b = (i + 1.15f) * Mathf.PI * 2 / bits;
                    m.Rod(at + new Vector3(Mathf.Cos(a) * wide, up, Mathf.Sin(a) * wide),
                        at + new Vector3(Mathf.Cos(b) * wide, up, Mathf.Sin(b) * wide), .028f, Hemp, Cloth, 7);
                }
            }
        }

        private static void GroundRoom(RoomMesh m, ref Lcg r)
        {
            float y = Plan.Ground;
            Coil(m, P(128f, 1.85f, y));
            // An oar leaning on the wall, blade down, where the stair is high.
            Vector3 foot = P(303f, 1.84f, y + .03f), tip = P(301f, 2.14f, y + 1.95f);
            Quaternion lean = Quaternion.FromToRotation(Vector3.up, (tip - foot).normalized) * Facing(303f);
            m.Rod(foot, tip, .035f, Old, Wood);
            m.Box(Vector3.Lerp(foot, tip, .16f), new Vector3(.2f, .56f, .035f), Red, Wood, .016f, lean);
            m.Box(Vector3.Lerp(foot, tip, .3f), new Vector3(.205f, .09f, .04f), Cream, Wood, .012f, lean);
            m.Rod(Vector3.Lerp(foot, tip, .9f), tip, .048f, Dark, Wood);
            // Boots by the gear.
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = P(311f + i * 6f, 1.93f, y);
                m.Turned(at, Shade(Green, .7f), Mottle, (0, 0), (.075f, 0), (.07f, .1f), (.078f, .34f), (.09f, .36f), (0, .36f));
                m.Box(at + Facing(314f) * new Vector3(0, .05f, .09f), new Vector3(.14f, .1f, .2f), Shade(Green, .65f), Mottle, .045f, Facing(314f));
            }
            // A net hung on the wall, with floats caught in it.
            const float a0 = 205f, a1 = 250f;
            for (int i = 0; i <= 12; i++)
            for (int way = -1; way <= 1; way += 2)
            {
                float u = i / 12f;
                for (int k = 0; k < 6; k++)
                {
                    Vector3 Knot(int n)
                    {
                        float f = n / 6f, across = u + way * f * .35f, sag = Mathf.Sin(Mathf.Clamp01(across) * Mathf.PI) * .18f;
                        return P(Mathf.Lerp(a0, a1, Mathf.Clamp01(across)), Plan.In - .05f, y + 2.1f - f * 1.15f - sag);
                    }
                    m.Rod(Knot(k), Knot(k + 1), .006f, Shade(Hemp, .75f), Cloth, 4);
                }
            }
            for (int i = 0; i < 5; i++)
                m.Ball(P(210f + i * 8f + r.Range(-2f, 2f), Plan.In - .14f, y + r.Range(1.0f, 1.75f)), Vector3.one * r.Range(.17f, .23f),
                    i % 3 == 0 ? Red : i % 3 == 1 ? Green : Cream, Mottle);
            // A barrel and a crate on the other side.
            Barrel(m, P(268f, 1.85f, y));
            m.Box(P(328f, 1.93f, y + .17f), new Vector3(.44f, .34f, .34f), Pale, Wood, .03f, Facing(328f));
            Lantern(m, 195f, y + 2.05f);
            Lantern(m, StairLantern, StairLanternY);
        }

        /// <summary>The second lantern, on the wall up the stairs.</summary>
        public const float StairLantern = 60f, StairLanternY = Plan.Ground + 5.6f;

        private static void Barrel(RoomMesh m, Vector3 at)
        {
            (float r, float y)[] side = { (.21f, 0f), (.255f, .17f), (.27f, .34f), (.255f, .51f), (.21f, .68f) };
            m.Turned(at, Old, Wood, (0, .01f), side[0], side[1], side[2], side[3], side[4], (.19f, .68f), (.19f, .65f), (0, .65f));
            for (int i = 0; i < 16; i++)
            for (int k = 0; k + 1 < side.Length; k++)
            {
                Quaternion q = Quaternion.Euler(0, i * 22.5f, 0);
                m.Rod(at + q * new Vector3(side[k].r, side[k].y, 0), at + q * new Vector3(side[k + 1].r, side[k + 1].y, 0), .006f, Dark, Wood, 4);
            }
            foreach ((float r, float y) hoop in new[] { (.228f, .07f), (.267f, .24f), (.267f, .44f), (.228f, .61f) })
                m.Turned(at + Vector3.up * hoop.y, Iron, Mottle, (hoop.r - .004f, -.025f), (hoop.r + .012f, -.02f), (hoop.r + .012f, .02f), (hoop.r - .004f, .025f));
        }

        private static void Lantern(RoomMesh m, float angle, float y)
        {
            Vector3 lamp = P(angle, 1.93f, y);
            m.Rod(P(angle, Plan.In, y + .3f), lamp + Vector3.up * .3f, .018f, Iron, Mottle);
            m.Rod(lamp + Vector3.up * .3f, lamp + Vector3.up * .14f, .006f, Iron, Mottle);
            m.Turned(lamp + Vector3.up * .11f, Iron, Mottle, (0, .07f), (.1f, 0), (0, -.005f));
            m.Turned(lamp - Vector3.up * .13f, Iron, Mottle, (0, 0), (.09f, 0), (.09f, .025f), (0, .03f));
            m.Glow = .5f;
            m.Turned(lamp - Vector3.up * .1f, C(1f, .76f, .42f), Mottle, (0, 0), (.055f, .01f), (.07f, .1f), (.05f, .19f), (0, .2f));
            m.Glow = 0f;
        }

        // ---- the round room ----

        private static void RoundRoom(RoomMesh m, ref Lcg r)
        {
            float y = Plan.Room;
            // A round rug in the middle.
            var centre = new Vector3(0, y + .012f, 0);
            m.Sheet(32, 6, (u, v) => centre + new Vector3(Mathf.Sin(u * 6.2832f) * v, 0, Mathf.Cos(u * 6.2832f) * v) * .92f,
                (u, v) => v > .84f ? Shade(Blue, .8f) : v > .66f ? Cream : v > .34f ? Red : Shade(Blue, 1.1f), Cloth, 4f);

            // The bed, built into the curve: frame, mattress, a striped blanket, a pillow and a head board.
            Plan.Arc b = Plan.Bed;
            Sector(m, b.A0, b.A1, b.R0, Plan.In, y, y + .3f, Old, Wood);
            Sector(m, b.A0 + 1.5f, b.A1 - 1.5f, b.R0 + .04f, Plan.In - .02f, y + .3f, y + .44f, Cream, Cloth);
            float cover = b.A1 - 17f;
            for (float a = b.A0 + 1f; a < cover - .1f; a += 5f)
            {
                Color stripe = ((int)((a - b.A0) / 5f) % 3) == 0 ? Cream : ((int)((a - b.A0) / 5f) % 3) == 1 ? Red : Blue;
                float from = a, to = Mathf.Min(cover, a + 5f);
                m.Sheet(5, 16, (u, v) => Blanket(Mathf.Lerp(from, to, u), v), (u, v) => Shade(stripe, v > .76f ? .88f : 1f), Cloth, 1f);
            }
            m.Ball(P(b.A1 - 9f, 1.82f, y + .52f), new Vector3(.46f, .17f, .42f), Cream, Cloth, Facing(b.A1 - 9f));
            End(m, b.A0, b.R0, Plan.In, y, y + .66f, Old, Wood);
            End(m, b.A1, b.R0, Plan.In, y, y + .82f, Old, Wood);
            m.Rod(P(b.A0, b.R0, y), P(b.A0, b.R0, y + .7f), .04f, Dark, Wood);
            m.Rod(P(b.A1, b.R0, y), P(b.A1, b.R0, y + .86f), .04f, Dark, Wood);

            // A shelf above the bed: shells, bottles and books.
            float shelf = y + 1.95f;
            Sector(m, 104f, 180f, Plan.In - .24f, Plan.In, shelf - .045f, shelf, Pale, Wood);
            for (float a = 108f; a < 177f;)
            {
                float out_ = Plan.In - .13f, pick = r.Next();
                if (a > 130f && a < 150f) // clear of the window
                {
                    a = 150f;
                    continue;
                }
                if (pick < .4f)
                {
                    float tall = r.Range(.17f, .26f);
                    m.Box(P(a, out_, shelf + tall / 2), new Vector3(.05f, tall, .16f), r.Next() < .5f ? Shade(Red, r.Range(.7f, 1.1f)) : Shade(Blue, r.Range(.8f, 1.3f)), Cloth, .008f, Facing(a));
                    a += 1.6f;
                }
                else if (pick < .7f)
                {
                    m.Turned(P(a + 1f, out_, shelf), r.Next() < .5f ? Green : Shade(Blue, 1.3f), Mottle, (0, 0), (.045f, 0), (.05f, .13f), (.018f, .18f), (.018f, .24f), (0, .245f));
                    a += 4.5f;
                }
                else
                {
                    m.Ball(P(a + 1f, out_, shelf + .03f), new Vector3(r.Range(.08f, .12f), .06f, .09f), Color.Lerp(Cream, C(.82f, .52f, .46f), r.Next()), Mottle,
                        Quaternion.Euler(0, r.Range(0, 360f), r.Range(-20f, 20f)));
                    a += 4f;
                }
            }

            // A small night light at the shelf's end.
            Vector3 night = P(177f, Plan.In - .13f, shelf);
            m.Turned(night, Brass, Mottle, (0, 0), (.05f, 0), (.02f, .03f), (0, .03f));
            m.Glow = .5f;
            m.Turned(night + Vector3.up * .03f, C(1f, .72f, .40f), Mottle, (0, 0), (.028f, .005f), (.038f, .06f), (.018f, .11f), (0, .115f));
            m.Glow = 0f;

            // The desk under the window, with the sea map open on it.
            Plan.Arc d = Plan.Desk;
            Sector(m, d.A0, d.A1, d.R0, Plan.In - .01f, y + .7f, y + .76f, Pale, Wood);
            foreach (float a in new[] { d.A0 + 2f, d.A1 - 2f })
                m.Box(P(a, d.R0 + .1f, y + .35f), new Vector3(.07f, .7f, .09f), Old, Wood, .02f, Facing(a));
            float top = y + .766f;
            SeaMap(m, 82f, top);
            // The compass in its brass case.
            Vector3 compass = P(93.5f, 1.82f, top);
            m.Turned(compass, Brass, Mottle, (0, 0), (.075f, 0), (.08f, .03f), (.065f, .035f), (0, .03f));
            m.Turned(compass + Vector3.up * .031f, Cream, Mottle, (.062f, 0), (0, .004f));
            m.Box(compass + Vector3.up * .042f, new Vector3(.012f, .004f, .095f), Red, Mottle, .001f, Quaternion.Euler(0, 35f, 0));
            // The log book, with a pencil.
            Quaternion book = Facing(88f) * Quaternion.Euler(0, -14f, 0);
            Vector3 log = P(90f, 2.02f, top);
            m.Box(log + Vector3.up * .018f, new Vector3(.19f, .034f, .25f), Shade(Green, .8f), Cloth, .008f, book);
            m.Box(log + Vector3.up * .04f, new Vector3(.17f, .012f, .23f), Cream, Mottle, .004f, book);
            m.Rod(log + book * new Vector3(.13f, .012f, -.1f), log + book * new Vector3(.15f, .012f, .07f), .008f, Brass, Wood, 6);
            // The small lamp.
            Vector3 lamp = P(72f, 1.95f, top);
            m.Turned(lamp, Brass, Mottle, (0, 0), (.08f, 0), (.03f, .04f), (.02f, .13f), (0, .14f));
            m.Glow = .25f;
            m.Turned(lamp + Vector3.up * .14f, C(1f, .80f, .46f), Mottle, (0, 0), (.035f, .01f), (.05f, .08f), (.025f, .15f), (0, .155f));
            m.Glow = 0f;
            m.Turned(lamp + Vector3.up * .29f, Shade(Green, 1.1f), Cloth, (.13f, -.01f), (.06f, .08f), (0, .09f));

            // The chair.
            Vector3 seat = P(84f, 1.42f, y + .46f);
            Quaternion turn = Facing(84f);
            m.Box(seat, new Vector3(.4f, .06f, .38f), Pale, Wood, .025f, turn);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int end = -1; end <= 1; end += 2)
                    m.Rod(seat + turn * new Vector3(side * .17f, -.46f, end * .16f), seat + turn * new Vector3(side * .15f, 0, end * .14f), .024f, Old, Wood);
                m.Rod(seat + turn * new Vector3(side * .16f, 0, -.16f), seat + turn * new Vector3(side * .17f, .48f, -.2f), .024f, Old, Wood);
            }
            m.Box(seat + turn * new Vector3(0, .42f, -.195f), new Vector3(.36f, .11f, .035f), Pale, Wood, .016f, turn);

            // The little stove with its pipe and kettle.
            Vector3 stove = P(188f, 1.92f, y);
            for (int i = 0; i < 3; i++)
                m.Rod(stove + Quaternion.Euler(0, i * 120f, 0) * new Vector3(.17f, 0, 0), stove + Quaternion.Euler(0, i * 120f, 0) * new Vector3(.13f, .2f, 0), .025f, Iron, Mottle);
            m.Turned(stove + Vector3.up * .18f, Iron, Mottle, (0, 0), (.2f, 0), (.23f, .1f), (.21f, .5f), (.24f, .55f), (.24f, .58f), (0, .58f));
            m.Rod(stove + P(188f, .12f, .7f), stove + P(188f, .12f, 1.75f), .055f, Iron, Mottle);
            m.Rod(stove + P(188f, .12f, 1.75f), P(188f, Plan.In, y + 1.9f), .055f, Iron, Mottle);
            m.Glow = .75f;
            m.Box(stove + P(188f, -.215f, .45f), new Vector3(.17f, .13f, .03f), C(1f, .5f, .18f), Mottle, .008f, Facing(188f));
            m.Glow = 0f;
            Vector3 kettle = stove + Vector3.up * .76f + P(8f, .02f, 0);
            m.Turned(kettle, Shade(Red, 1.05f), Mottle, (0, 0), (.09f, 0), (.11f, .05f), (.085f, .13f), (.03f, .15f), (.025f, .18f), (0, .185f));
            m.Rod(kettle + new Vector3(.08f, .06f, 0), kettle + new Vector3(.17f, .15f, 0), .018f, Shade(Red, 1f), Mottle, 6);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 8, z = (i + 1) * Mathf.PI / 8;
                m.Rod(kettle + new Vector3(Mathf.Cos(a) * .08f, .13f + Mathf.Sin(a) * .11f, 0),
                    kettle + new Vector3(Mathf.Cos(z) * .08f, .13f + Mathf.Sin(z) * .11f, 0), .009f, Iron, Mottle, 5);
            }
        }

        /// <summary>A chart: paper, the land, soundings and a course pencilled across.</summary>
        private static void SeaMap(RoomMesh m, float angle, float y)
        {
            Quaternion q = Facing(angle);
            Vector3 centre = P(angle, 1.9f, y);
            m.Sheet(24, 18, (u, v) => centre + q * new Vector3((u - .5f) * .62f, Mathf.Sin(u * 9.4f) * .002f + Mathf.Abs(u - .5f) * .008f, (v - .5f) * .4f),
                (u, v) =>
                {
                    float coast = .3f + .12f * Mathf.Sin(v * 7f) + .06f * Mathf.Sin(v * 17f);
                    float isle = (u - .7f) * (u - .7f) + (v - .6f) * (v - .6f) * .5f;
                    if (u < coast || isle < .006f) return C(.74f, .60f, .38f);
                    if (u < coast + .08f || isle < .016f) return C(.58f, .70f, .70f);
                    return Mathf.Abs(v - .25f - (u - coast) * .5f) < .025f ? C(.66f, .26f, .22f) : C(.86f, .80f, .66f);
                }, Mottle, 1f);
            // Its rolled ends.
            for (int side = -1; side <= 1; side += 2)
                m.Rod(centre + q * new Vector3(side * .315f, .012f, -.2f), centre + q * new Vector3(side * .315f, .012f, .2f), .014f, Cream, Mottle, 7);
        }

        /// <summary>The blanket from the wall (v 0), over the bed's edge and down to its hem (v 1).</summary>
        private static Vector3 Blanket(float a, float v)
        {
            const float bend = .09f;
            float edge = Plan.Bed.R0 + .06f, top = Plan.Room + .49f;
            float swell = Mathf.Sin(a * .21f + v * 5f) * .012f + Mathf.Sin(a * .47f) * .007f;
            if (v < .55f) return P(a, Mathf.Lerp(Plan.In - .02f, edge, v / .55f), top + swell);
            if (v < .75f)
            {
                float t = (v - .55f) / .2f * Mathf.PI / 2f;
                return P(a, edge - Mathf.Sin(t) * bend, top - (1f - Mathf.Cos(t)) * bend + swell * Mathf.Cos(t));
            }
            float down = (v - .75f) / .25f, fold = Mathf.Sin(a * .55f) * .035f * down;
            float hem = .2f + .03f * Mathf.Sin(a * .31f);
            return P(a, edge - bend + fold, Mathf.Lerp(top - bend, Plan.Room + hem, down));
        }

        // ---- the lamp room ----

        private static void LampRoom(RoomMesh m, ref Lcg r)
        {
            float y = Plan.Top;
            // The stand under the lens, and its brass ring on the floor.
            m.Turned(new Vector3(0, y, 0), Iron, Mottle, Quaternion.identity, 24, (0, 0), (.52f, 0), (.52f, .06f), (.3f, .14f), (.24f, .72f), (.5f, .84f), (.52f, .9f), (0, .9f));
            m.Turned(new Vector3(0, y + .005f, 0), Brass, Mottle, Quaternion.identity, 32, (.55f, 0), (.57f, .025f), (.63f, .025f), (.65f, 0));
            // The roof over it: dark boards rising to the middle, with ribs.
            m.Turned(new Vector3(0, Plan.CapY, 0), Shade(Old, .8f), Wood, Quaternion.identity, 32, (Plan.Glass, 0), (1.4f, .35f), (.1f, .75f), (0, .75f));
            for (int i = 0; i < 8; i++)
                m.Rod(P(i * 45f + 22.5f, Plan.Glass - .05f, Plan.CapY - .03f), P(i * 45f + 22.5f, .1f, Plan.CapY + .7f), .035f, Dark, Wood);
            // A stool.
            Vector3 stool = P(232f, 1.72f, y);
            m.Turned(stool + Vector3.up * .41f, Pale, Wood, (0, 0), (.17f, 0), (.18f, .025f), (.16f, .05f), (0, .05f));
            for (int i = 0; i < 3; i++)
                m.Rod(stool + Quaternion.Euler(0, i * 120f, 0) * new Vector3(.17f, 0, 0), stool + Quaternion.Euler(0, i * 120f, 0) * new Vector3(.08f, .42f, 0), .022f, Old, Wood);
            // The brass telescope on three legs.
            Vector3 head = P(180f, 1.8f, y + 1.3f);
            Vector3 way = (P(180f, 1f, 0) + Vector3.down * .04f).normalized;
            for (int i = 0; i < 3; i++)
                m.Rod(P(180f, 1.8f, y) + Quaternion.Euler(0, i * 120f + 30f, 0) * new Vector3(.24f, 0, 0), head - Vector3.up * .07f, .018f, Old, Wood);
            m.Rod(head - way * .24f, head + way * .12f, .04f, Brass, Mottle);
            m.Rod(head + way * .12f, head + way * .38f, .055f, Brass, Mottle);
            m.Rod(head - way * .34f, head - way * .24f, .022f, Iron, Mottle);
            // The switch for the great light: a brass lever on a post.
            Vector3 post = P(0f, .66f, y);
            m.Rod(post, post + Vector3.up * 1.0f, .03f, Iron, Mottle);
            m.Box(post + Vector3.up * 1.03f, new Vector3(.13f, .1f, .09f), Brass, Mottle, .025f);
            m.Rod(post + Vector3.up * 1.05f, post + new Vector3(0, 1.2f, -.1f), .014f, Brass, Mottle);
            m.Ball(post + new Vector3(0, 1.21f, -.107f), Vector3.one * .05f, Red, Mottle);
        }
    }

    /// <summary>A hole through the tower's wall: a window, or the front door.</summary>
    public readonly struct LighthouseOpening
    {
        public readonly float Angle, Y0, Y1, Width;
        public readonly bool Door;

        private LighthouseOpening(float angle, float y0, float height, float width, bool door = false)
        {
            Angle = angle;
            Y0 = y0;
            Y1 = y0 + height;
            Width = width;
            Door = door;
        }

        /// <summary>Half the angle it takes of a circle this far out.</summary>
        public float HalfAt(float out_) => Width / 2f / out_ * Mathf.Rad2Deg;

        /// <summary>The windows follow the stairs round; two more light the desk and the bed.</summary>
        public static readonly LighthouseOpening[] All =
        {
            new LighthouseOpening(0f, Plan.Ground, Plan.DoorTop - Plan.Ground, Plan.DoorHalf * 2f, true),
            new LighthouseOpening(250f, Plan.Ground + 1f, .65f, .55f),
            new LighthouseOpening(150f, Plan.Ground + 2.7f, .75f, .55f),
            new LighthouseOpening(330f, Plan.Ground + 4.5f, .75f, .55f),
            new LighthouseOpening(235f, Plan.Ground + 6.05f, .7f, .5f),
            new LighthouseOpening(84f, Plan.Room + 1.15f, .7f, .7f),
            new LighthouseOpening(140f, Plan.Room + 1.05f, .65f, .65f),
            new LighthouseOpening(300f, Plan.Room + 2.15f, .65f, .45f)
        };
    }
}
