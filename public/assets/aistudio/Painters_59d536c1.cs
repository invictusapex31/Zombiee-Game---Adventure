using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;

namespace Wildbrush.Scenery.Paint
{
    /// <summary>The recipes of Reference/sketch/g.js, one method for each picture it painted.</summary>
    public static class Painters
    {
        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static Color Rgb(float r, float g, float b, float a = 1f) => Canvas.Rgb(r, g, b, a);

        private static Color Mix(float r0, float g0, float b0, float r1, float g1, float b1, float t, float a = 1f) =>
            Rgb(r0 + (r1 - r0) * t, g0 + (g1 - g0) * t, b0 + (b1 - b0) * t, a);

        private static Color Lerp255(Color a, Color b, float t) => Color.LerpUnclamped(a, b, t);

        /// <summary>A tall pine: bare lower trunk, ragged drooping branches.</summary>
        public static Canvas Pine(int seed, float bare, float wide)
        {
            var x = new Canvas(640, 1536);
            var r = new Lcg(seed);
            const float cx = 320, top = 26, bot = 1530;
            float lean = r.Range(-16, 16);
            float Tx(float t) => cx + lean * Mathf.Sin(t * 2.6f) + 5 * Mathf.Sin(t * 13);
            float Y(float t) => bot + (top - bot) * t;

            void Trunk()
            {
                for (int i = 0; i < 260; i++)
                {
                    float t = i / 260f, w = 17 * Mathf.Pow(1 - t, .8f) + 1.5f;
                    x.Rect(Tx(t) - w, Y(t) - 7, w * 2, 8, Mix(26, 28, 58, 40, 46, 76, .5f + .2f * Mathf.Sin(i * .23f) + r.Range(-.08f, .08f)));
                    // The lit side wanders slowly; hard random steps read as brickwork from close by.
                    float side = .45f + .14f * Mathf.Sin(i * .09f + seed) + r.Range(-.04f, .04f);
                    x.Rect(Tx(t) - w, Y(t) - 7, w * side, 8, Rgb(150, 96, 92, .3f));
                }
            }

            void Bark()
            {
                var grain = new Lcg(seed + 9);
                for (int i = 0; i < 170; i++)
                {
                    float t = grain.Range(0, .82f), w = 17 * Mathf.Pow(1 - t, .8f) + 1.5f, at = grain.Range(-.85f, .85f) * w;
                    float length = grain.Range(.008f, .028f);
                    x.Line(V(Tx(t) + at, Y(t)), V(Tx(t + length) + at, Y(t + length)), grain.Range(1.4f, 2.8f), Rgb(20, 18, 40, .5f));
                }
            }

            for (int i = 0; i < 16; i++)
            {
                float t = r.Range(.06f, bare + .12f), d = r.Next() < .5f ? -1 : 1, l = r.Range(18, 80);
                float thick = r.Range(1.5f, 4);
                x.Curve(V(Tx(t), Y(t)), V(Tx(t) + d * l * .5f, Y(t) - 4), V(Tx(t) + d * l, Y(t) + r.Range(2, 26)), thick, Rgb(30, 30, 60));
            }

            var boughs = new List<(float t, float d, float z)>();
            const int n = 74;
            for (int i = 0; i < n; i++)
            {
                float t = bare + (1 - bare) * Mathf.Pow((i + r.Next() * .9f) / n, .93f);
                for (int d = -1; d <= 1; d += 2)
                    if (r.Next() < .94f)
                        boughs.Add((t, d, r.Next()));
            }
            float Whorl(float t) => .72f + .28f * Mathf.Sin(t * 58 + seed) + .16f * Mathf.Sin(t * 23 + seed * 2);

            void Draw((float t, float d, float z) b, int layer)
            {
                float t = b.t, d = b.d;
                float q = (t - bare) / (1 - bare);
                float l = Mathf.Max(7, wide * Mathf.Pow(Mathf.Max(0, 1 - q), .78f) * (.55f + .45f * Mathf.Min(1, q * 7)) *
                                       Whorl(t) * r.Range(.62f, 1.18f) * (layer > 0 ? .62f : 1));
                float x0 = Tx(t), y0 = Y(t), dr = l * r.Range(.26f, .52f) + 8, up = l * r.Range(.02f, .12f);
                int count = Mathf.CeilToInt(l / 3.2f);
                float lit = d < 0 ? 1 : .25f;
                for (int k = 0; k <= count; k++)
                {
                    float f = k / (float)count, px = x0 + d * l * f, py = y0 + dr * Mathf.Sin(f * 1.75f) - up * f * f * 2;
                    float hang = (10 + l * .17f) * (1 - f * .72f) * r.Range(.45f, 1.35f);
                    for (int j = 0; j < 3; j++)
                    {
                        float sh = r.Next();
                        Color c = Mix(14, 34, 62, 24, 66, 82, sh);
                        if (layer > 0) c = Lerp255(c, Rgb(36, 92, 92), .45f * sh);
                        if (j == 2) c = Lerp255(c, d < 0 ? Rgb(196, 132, 104) : Rgb(52, 128, 128), lit * .42f * r.Next());
                        c.a = .95f;
                        float width = r.Range(2.2f, 5.2f) * (1 - f * .5f);
                        float ox = r.Range(-4, 4);
                        Vector2 start = V(px + ox, py - r.Range(0, 4));
                        Vector2 control = V(px + ox + d * hang * .22f, py + hang * .4f);
                        Vector2 end = V(px + ox + d * hang * r.Range(.1f, .5f), py + hang * (j == 2 ? .5f : 1));
                        x.Curve(start, control, end, width, c);
                    }
                }
            }

            boughs.Sort((a, b) => a.z.CompareTo(b.z));
            foreach (var b in boughs)
                if (b.z < .45f)
                    Draw(b, 0);
            Trunk();
            Bark();
            foreach (var b in boughs)
                if (b.z >= .45f)
                    Draw(b, b.z > .72f ? 1 : 0);
            x.Line(V(Tx(.97f), Y(.97f)), V(Tx(1), top - 14), 3, Rgb(20, 48, 72));
            return x;
        }

        /// <summary>The same pine seen from above: rings of drooping boughs round the tip.</summary>
        /// <summary>A birch in the pines' manner: a pale barked trunk and a full round crown of leaves in clumps.</summary>
        public static Canvas Birch(int seed)
        {
            var x = new Canvas(640, 1536);
            var r = new Lcg(seed);
            const float cx = 320, top = 40, bot = 1530;
            float lean = r.Range(-22, 22);
            float Tx(float t) => cx + lean * Mathf.Sin(t * 2.4f) + 7 * Mathf.Sin(t * 8 + seed);
            float Y(float t) => bot + (top - bot) * t;

            // The trunk, up into the crown.
            for (int i = 0; i < 200; i++)
            {
                float t = i / 270f, w = 24 * Mathf.Pow(1 - t, .6f) + 3f;
                x.Rect(Tx(t) - w, Y(t) - 9, w * 2, 10, Mix(112, 112, 148, 150, 146, 172, r.Next()));
                float side = .5f + .12f * Mathf.Sin(i * .08f + seed);
                x.Rect(Tx(t) - w, Y(t) - 9, w * side, 10, Rgb(232, 196, 184, .8f));
            }
            for (int i = 0; i < 70; i++)
            {
                float t = r.Range(0, .6f), w = 24 * Mathf.Pow(1 - t, .6f) + 3f, at = r.Range(-.9f, .4f) * w;
                x.Line(V(Tx(t) + at, Y(t)), V(Tx(t) + at + r.Range(.3f, .8f) * w, Y(t) + r.Range(-3, 3)), r.Range(4f, 8f), Rgb(38, 34, 62, .85f));
            }

            // The crown: a round body two thirds of the tree high, its clumps placed round a golden spiral.
            const float crown = .64f, tall = 500, wide = 245;
            const int clumps = 42;
            var middle = V(Tx(crown), Y(crown));
            var order = new Vector2[clumps];
            for (int i = 0; i < clumps; i++)
            {
                float a = i * 2.39996f + seed, far = Mathf.Sqrt((i + .5f) / clumps);
                order[i] = middle + V(Mathf.Cos(a) * far * wide * r.Range(.85f, 1.05f), Mathf.Sin(a) * far * tall * r.Range(.88f, 1.04f));
            }
            for (int i = 0; i < 9; i++)
            {
                Vector2 end = order[clumps - 1 - i * 4];
                var from = V(Tx(.34f + i * .04f), Y(.34f + i * .04f));
                x.Curve(from, V((from.x + end.x) * .5f, Mathf.Min(from.y, end.y)), end, r.Range(5f, 8f), Rgb(52, 44, 72));
            }
            // The lower clumps first, so that each upper one lies over the one below it.
            System.Array.Sort(order, (a, b) => b.y.CompareTo(a.y));
            foreach (Vector2 at in order)
            {
                float round = r.Range(52, 82), high = Mathf.Clamp01((middle.y - at.y) / (tall * 2) + .5f);
                for (int i = 0; i < 90; i++)
                {
                    float a = r.Next() * Mathf.PI * 2, far = Mathf.Sqrt(r.Next()) * round;
                    float dx = Mathf.Cos(a) * far, dy = Mathf.Sin(a) * far * .72f;
                    // Each clump is lit from above and the left, and shaded underneath.
                    float light = Mathf.Clamp01(.45f - (dx + dy * 1.6f) / (round * 2.2f) + high * .35f - .15f + r.Range(-.12f, .12f));
                    Color c = Mix(34, 62, 66, 140, 140, 80, light);
                    if (dx < 0 && dy < 0 && r.Next() < .35f) c = Lerp255(c, Rgb(222, 170, 104), r.Range(.3f, .7f));
                    c.a = .97f;
                    x.Ellipse(at.x + dx, at.y + dy, r.Range(9, 15), r.Range(6, 10), r.Range(-.9f, .9f), c);
                }
            }
            return x;
        }

        public static Canvas BirchTop(int seed)
        {
            var x = new Canvas(512, 512);
            var r = new Lcg(seed * 7 + 3);
            for (int clump = 0; clump < 46; clump++)
            {
                float a = r.Next() * Mathf.PI * 2, far = Mathf.Sqrt(r.Next()) * 200;
                float cx = 256 + Mathf.Cos(a) * far, cy = 256 + Mathf.Sin(a) * far;
                for (int i = 0; i < 46; i++)
                {
                    float b = r.Next() * Mathf.PI * 2, near = Mathf.Sqrt(r.Next()) * 46;
                    Color c = Mix(40, 70, 70, 128, 132, 82, r.Next());
                    if (cx < 230 && r.Next() < .4f) c = Lerp255(c, Rgb(222, 170, 104), .5f);
                    c.a = .96f;
                    x.Ellipse(cx + Mathf.Cos(b) * near, cy + Mathf.Sin(b) * near, r.Range(6, 11), r.Range(4, 7), r.Range(-.9f, .9f), c);
                }
            }
            return x;
        }

        public static Canvas PineTop(int seed)
        {
            var x = new Canvas(512, 512);
            var r = new Lcg(seed * 7 + 3);
            var c = V(256, 256);
            for (int ring = 0; ring < 5; ring++)
            {
                float reach = 245 * (1 - ring * .17f);
                int arms = 15 - ring;
                for (int a = 0; a < arms; a++)
                {
                    float angle = (a + r.Range(-.3f, .3f)) / arms * Mathf.PI * 2 + ring * .7f;
                    float l = reach * r.Range(.6f, 1f);
                    var dir = V(Mathf.Cos(angle), Mathf.Sin(angle));
                    var side = V(-dir.y, dir.x);
                    for (float f = .05f; f < 1; f += 12f / l)
                    {
                        Vector2 p = c + dir * (l * f);
                        float hang = (14 + l * .14f) * (1 - f * .7f);
                        for (int j = -1; j <= 1; j += 2)
                        {
                            Color col = Mix(14, 34, 62, 30, 80, 90, r.Next() * .6f + ring * .1f);
                            if (dir.x < -.3f) col = Lerp255(col, Rgb(176, 122, 104), .25f * r.Next() * f);
                            col.a = .96f;
                            Vector2 end = p + side * (j * hang * r.Range(.6f, 1.2f)) + dir * (hang * .7f);
                            x.Curve(p, p + side * (j * hang * .5f), end, r.Range(5, 11) * (1 - f * .4f), col);
                        }
                    }
                }
            }
            x.Ellipse(256, 256, 9, 9, 0, Rgb(40, 100, 96));
            return x;
        }

        /// <summary>A clump of blades. Grey on purpose: the shader colours it from the ground under it.</summary>
        public static Canvas Clump(int seed)
        {
            var x = new Canvas(512, 256);
            var r = new Lcg(seed);
            for (int i = 0; i < 120; i++)
            {
                float b = 256 + r.Range(-90, 90) * 1.1f, f = r.Next();
                float h = r.Range(70, 228) * (1 - Mathf.Abs(b - 256) / 210), k = r.Range(-60, 74);
                Color bottom = Rgb(70, 70, 70), tip = Mix(120, 120, 120, 228, 214, 196, f);
                float w = r.Range(2.6f, 5.5f);
                var blade = new List<Vector2> { V(b - w, 256) };
                Canvas.AddQuad(blade, V(b - w * .4f, 256 - h * .6f), V(b + k, 256 - h));
                Canvas.AddQuad(blade, V(b + w * 1.5f, 256 - h * .55f), V(b + w, 256));
                x.Polygon(blade, (px, py) => Color.Lerp(bottom, tip, (256 - py) / h));
                if (f <= .86f) continue;
                for (int j = 0; j < 6; j++)
                {
                    float ex = b + k * (1 - j * .035f) + r.Range(-2, 2);
                    x.Ellipse(ex, 256 - h + j * 5, 2.6f, 5, k * .01f, Rgb(240, 226, 204));
                }
            }
            return x;
        }

        /// <summary>A leafy bush, shaded from one colour to another.</summary>
        public static Canvas Bush(int seed, Vector3 a, Vector3 b)
        {
            var x = new Canvas(512, 400);
            var r = new Lcg(seed);
            for (int i = 0; i < 20; i++)
            {
                float width = r.Range(2, 5);
                Vector2 start = V(256 + r.Range(-20, 20), 400);
                Vector2 control = V(256 + r.Range(-70, 70), 260);
                Vector2 end = V(256 + r.Range(-190, 190), r.Range(90, 280));
                x.Curve(start, control, end, width, Rgb(40, 26, 46));
            }
            var leaves = new List<Vector2>(1500);
            for (int i = 0; i < 1500; i++)
            {
                float angle = r.Next() * 6.283f, q = Mathf.Sqrt(r.Next());
                float ox = Mathf.Cos(angle) * q * 200, oy = Mathf.Sin(angle) * q * 140;
                float k = .75f + .25f * Mathf.Sin(angle * 5 + seed) + .12f * Mathf.Sin(angle * 11);
                leaves.Add(V(256 + ox * k, 215 + oy * k));
            }
            for (int i = leaves.Count - 1; i > 0; i--)
            {
                int j = (int)(r.Next() * (i + 1));
                j = Math.Min(i, j);
                (leaves[i], leaves[j]) = (leaves[j], leaves[i]);
            }
            for (int i = 0; i < leaves.Count; i++)
            {
                Vector2 p = leaves[i];
                float l = Mathf.Clamp01((300 - p.y) / 230 * .7f + (256 - p.x) / 600 + .1f + r.Range(-.18f, .18f)) *
                          (.35f + .65f * i / 1500f);
                Color color = Mix(a.x, a.y, a.z, b.x, b.y, b.z, l);
                float turn = r.Range(-1.2f, 1.2f) + (p.x - 256) * .005f;
                float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
                Vector2 At(float lx, float ly) => p + V(lx * c - ly * s, lx * s + ly * c);
                var leaf = new List<Vector2> { At(0, 8) };
                Canvas.AddQuad(leaf, At(-8, 0), At(0, -12));
                Canvas.AddQuad(leaf, At(8, 0), At(0, 8));
                x.Polygon(leaf, color);
            }
            return x;
        }

        public static Canvas Fern(int seed)
        {
            var x = new Canvas(512, 320);
            var r = new Lcg(seed);
            for (int i = 0; i < 17; i++)
            {
                float d = (i / 16f * 2 - 1) + r.Range(-.1f, .1f), l = r.Range(150, 255), a0 = -1.571f + d * .9f;
                float px = 256, py = 318;
                float sh = r.Next();
                for (int k = 0; k < 34; k++)
                {
                    float f = k / 34f, a = a0 + d * f * 1.25f;
                    px += Mathf.Cos(a) * l / 34;
                    py += Mathf.Sin(a) * l / 34 + f * f * 2;
                    float w = 24 * Mathf.Sin(Mathf.Min(1, f * 3 + .25f) * 1.57f) * Mathf.Pow(1 - f, .7f) + 2;
                    for (int q = -1; q <= 1; q += 2)
                    {
                        Color color = Mix(16, 60, 66, 104, 168, 104, (1 - py / 320) * .8f + sh * .25f - (q > 0 ? .12f : 0));
                        x.Curve(V(px, py),
                            V(px + Mathf.Cos(a + q * 1.1f) * w * .6f, py + Mathf.Sin(a + q * 1.1f) * w * .6f),
                            V(px + Mathf.Cos(a + q * .8f) * w, py + Mathf.Sin(a + q * .8f) * w + w * .25f),
                            4.2f * (1 - f * .5f), color);
                    }
                }
            }
            return x;
        }

        public static Canvas Flowers(int seed)
        {
            var x = new Canvas(256, 256);
            var r = new Lcg(seed);
            var petals = new[] { Rgb(250, 214, 196), Rgb(246, 170, 150), Rgb(232, 236, 240) };
            for (int i = 0; i < 26; i++)
            {
                float px = r.Range(40, 216), h = r.Range(90, 235);
                x.Curve(V(128 + (px - 128) * .6f, 256), V(px, 256 - h * .5f), V(px, 256 - h), 2.6f, Rgb(40, 96, 86));
                for (int k = 0; k < 6; k++)
                {
                    float ex = px + r.Range(-5, 5);
                    x.Ellipse(ex, 256 - h + r.Range(-5, 9), 4.5f, 4, 0, petals[i % 3]);
                }
            }
            return x;
        }

        /// <summary>Weathered wood grain; tiles both ways.</summary>
        public static Canvas Wood()
        {
            var x = new Canvas(1024, 128);
            var r = new Lcg(44);
            x.Each((a, b) => Rgb(154, 148, 144));
            for (int i = 0; i < 900; i++)
            {
                float y = r.Next() * 128, l = r.Range(40, 420), p = r.Next() * 1024;
                Color color = Mix(70, 62, 66, 226, 208, 190, r.Next(), r.Range(.10f, .35f));
                float width = r.Range(1, 5);
                var path = new List<Vector2> { V(p, y) };
                Vector2 c1 = V(p + l * .3f, y + r.Range(-5, 5)), c2 = V(p + l * .6f, y + r.Range(-5, 5)), end = V(p + l, y + r.Range(-3, 3));
                for (int k = 1; k <= 14; k++)
                {
                    float t = k / 14f, u = 1 - t;
                    path.Add(path[0] * (u * u * u) + c1 * (3 * u * u * t) + c2 * (3 * u * t * t) + end * (t * t * t));
                }
                x.Stroke(path, width, color);
                if (p + l <= 1024) continue;
                for (int k = 0; k < path.Count; k++) path[k] -= V(1024, 0);
                x.Stroke(path, width, color);
            }
            for (int i = 0; i < 7; i++)
            {
                float a = r.Next() * 1024, b = r.Next() * 128;
                for (int k = 5; k > 0; k--)
                    x.Ellipse(a, b, k * 4.4f, k * 2.2f, 0, Mix(48, 38, 44, 150, 130, 122, k / 6f));
            }
            return x;
        }

        /// <summary>A lit window: warm glow, curtains and a shape inside.</summary>
        public static Canvas WindowGlow()
        {
            var x = new Canvas(128, 128);
            Color a = Rgb(255, 240, 189), b = Rgb(255, 199, 104), c = Rgb(217, 121, 58);
            x.Each((px, py) =>
            {
                float t = Mathf.Clamp01((Vector2.Distance(V(px, py), V(64, 72)) - 4) / 82f);
                return t < .5f ? Color.Lerp(a, b, t * 2) : Color.Lerp(b, c, t * 2 - 1);
            });
            Color curtain = Rgb(120, 50, 30, .55f);
            var left = new List<Vector2> { V(0, 0) };
            Canvas.AddQuad(left, V(40, 50), V(14, 128));
            left.Add(V(0, 128));
            x.Polygon(left, curtain);
            var right = new List<Vector2> { V(128, 0) };
            Canvas.AddQuad(right, V(90, 50), V(114, 128));
            right.Add(V(128, 128));
            x.Polygon(right, curtain);
            x.Rect(48, 100, 14, 28, curtain);
            x.Ellipse(55, 92, 13, 13, 0, curtain);
            return x;
        }

        /// <summary>A round soft spot, white, for mist, specks and glows.</summary>
        public static Canvas Soft()
        {
            var x = new Canvas(128, 128);
            x.Each((px, py) =>
            {
                float t = Vector2.Distance(V(px, py), V(64, 64)) / 64f;
                float a = t >= 1 ? 0 : t < .4f ? Mathf.Lerp(1, .4f, t / .4f) : Mathf.Lerp(.4f, 0, (t - .4f) / .6f);
                return new Color(1, 1, 1, a);
            });
            return x;
        }

        /// <summary>A shaft of light: soft across, fading at both ends.</summary>
        public static Canvas Ray()
        {
            var x = new Canvas(256, 256);
            x.Each((px, py) =>
            {
                float across = 1 - Mathf.Abs(px / 128f - 1);
                float t = py / 256f;
                float along = t < .25f ? t / .25f : 1 - (t - .25f) / .75f;
                return new Color(1, 1, 1, across * along);
            });
            return x;
        }

        /// <summary>A far treeline on a ridge. Tiles sideways.</summary>
        public static Canvas Ridge(int seed)
        {
            var x = new Canvas(2048, 512);
            var r = new Lcg(seed * 97 + 5);
            Color white = Color.white;
            for (int i = 0; i < 1050; i++)
            {
                float at = r.Next() * 2048;
                float b = 300 - 70 * Mathf.Sin(at / 2048 * 6.283f + seed) - 34 * Mathf.Sin(at / 2048 * 12.566f + 1);
                float h = r.Range(40, 125) * (r.Next() < .12f ? 1.3f : 1);
                var tiers = new float[13 * 2];
                for (int k = 0; k < 13; k++)
                {
                    tiers[k * 2] = .5f + k * .62f * r.Range(.55f, 1.35f);
                    tiers[k * 2 + 1] = r.Range(9, 16);
                }
                for (int wrap = -1; wrap <= 1; wrap++)
                {
                    float px = at + wrap * 2048, y = b - h;
                    if (px < -20 || px > 2068) continue;
                    x.Polygon(new[] { V(px, y - 16), V(px + .9f, y + h), V(px - .9f, y + h) }, white);
                    for (int k = 0; k < 13; k++)
                    {
                        float w = tiers[k * 2] * .6f, drop = tiers[k * 2 + 1];
                        x.Polygon(new[] { V(px, y), V(px + w, y + drop), V(px - w, y + drop) }, white);
                        y += h / 13;
                    }
                    x.Rect(px - 4, b - 10, 8, 260, white);
                }
            }
            // Solid from the foot of the trees down: a gap between trunks shows the sky through as a pale
            // streak, and reads as a reflection once seen from higher up.
            for (int px = 0; px < 2048; px += 2)
            {
                float b = 300 - 70 * Mathf.Sin(px / 2048f * 6.283f + seed) - 34 * Mathf.Sin(px / 2048f * 12.566f + 1);
                x.Rect(px, b - 2, 2, Mathf.Max(0, 384 - b), white);
            }
            x.Rect(0, 380, 2048, 132, white);
            return x;
        }
    }
}
