using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Scenery.Paint
{
    /// <summary>
    /// A small software canvas, enough of the browser's 2D one for the sketch's recipes: soft-edged
    /// strokes, filled shapes and gradients. Premultiplied alpha, y down. Safe off the main thread.
    /// </summary>
    public sealed class Canvas
    {
        public delegate Color Fill(float x, float y);

        public readonly int Width, Height;
        private readonly float[] px; // premultiplied r, g, b, a
        private float[] cover = new float[1024];

        public Canvas(int width, int height)
        {
            Width = width;
            Height = height;
            px = new float[width * height * 4];
        }

        /// <summary>0..255 channels, as the sketch writes them.</summary>
        public static Color Rgb(float r, float g, float b, float a = 1f) =>
            new Color(Mathf.Clamp01(r / 255f), Mathf.Clamp01(g / 255f), Mathf.Clamp01(b / 255f), a);

        private void Over(int x, int y, Color c, float coverage)
        {
            float a = c.a * coverage;
            if (a <= 0f) return;
            int i = (y * Width + x) * 4;
            float keep = 1f - a;
            px[i] = c.r * a + px[i] * keep;
            px[i + 1] = c.g * a + px[i + 1] * keep;
            px[i + 2] = c.b * a + px[i + 2] * keep;
            px[i + 3] = a + px[i + 3] * keep;
        }

        /// <summary>A round-capped stroke along a polyline, painted as one shape.</summary>
        public void Stroke(IReadOnlyList<Vector2> points, float width, Color color)
        {
            float half = width * .5f;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (Vector2 p in points)
            {
                minX = Math.Min(minX, p.x);
                maxX = Math.Max(maxX, p.x);
                minY = Math.Min(minY, p.y);
                maxY = Math.Max(maxY, p.y);
            }
            int x0 = Math.Max(0, (int)(minX - half - 1)), x1 = Math.Min(Width - 1, (int)(maxX + half + 1));
            int y0 = Math.Max(0, (int)(minY - half - 1)), y1 = Math.Min(Height - 1, (int)(maxY + half + 1));
            if (x1 < x0 || y1 < y0) return;
            int w = x1 - x0 + 1, n = w * (y1 - y0 + 1);
            if (cover.Length < n) cover = new float[n * 2];
            Array.Clear(cover, 0, n);
            float reach = half + .5f;
            for (int s = 1; s < points.Count; s++)
            {
                Vector2 a = points[s - 1], b = points[s];
                float dx = b.x - a.x, dy = b.y - a.y, len = dx * dx + dy * dy;
                int sx0 = Math.Max(x0, (int)(Math.Min(a.x, b.x) - reach)), sx1 = Math.Min(x1, (int)(Math.Max(a.x, b.x) + reach));
                int sy0 = Math.Max(y0, (int)(Math.Min(a.y, b.y) - reach)), sy1 = Math.Min(y1, (int)(Math.Max(a.y, b.y) + reach));
                for (int y = sy0; y <= sy1; y++)
                for (int x = sx0; x <= sx1; x++)
                {
                    float qx = x + .5f - a.x, qy = y + .5f - a.y;
                    float t = len > 0 ? (qx * dx + qy * dy) / len : 0f;
                    t = t < 0 ? 0 : t > 1 ? 1 : t;
                    qx -= dx * t;
                    qy -= dy * t;
                    float c = reach - (float)Math.Sqrt(qx * qx + qy * qy);
                    int k = (y - y0) * w + x - x0;
                    if (c > cover[k]) cover[k] = c > 1 ? 1 : c;
                }
            }
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float c = cover[(y - y0) * w + x - x0];
                if (c > 0) Over(x, y, color, c);
            }
        }

        public void Line(Vector2 a, Vector2 b, float width, Color color) => Stroke(new[] { a, b }, width, color);

        public void Curve(Vector2 a, Vector2 control, Vector2 b, float width, Color color)
        {
            var points = new List<Vector2>(8) { a };
            AddQuad(points, control, b);
            Stroke(points, width, color);
        }

        /// <summary>Continue a path with a quadratic curve.</summary>
        public static void AddQuad(List<Vector2> path, Vector2 control, Vector2 end)
        {
            Vector2 from = path[path.Count - 1];
            int steps = Mathf.Clamp((int)(((control - from).magnitude + (end - control).magnitude) / 6f) + 2, 3, 24);
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, u = 1 - t;
                path.Add(from * (u * u) + control * (2 * u * t) + end * (t * t));
            }
        }

        public void Polygon(IReadOnlyList<Vector2> poly, Color color) => Polygon(poly, (x, y) => color);

        /// <summary>Filled polygon (non-zero), antialiased with four sub-lines per row.</summary>
        public void Polygon(IReadOnlyList<Vector2> poly, Fill fill)
        {
            const int sub = 4;
            float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            foreach (Vector2 p in poly)
            {
                minX = Math.Min(minX, p.x);
                maxX = Math.Max(maxX, p.x);
                minY = Math.Min(minY, p.y);
                maxY = Math.Max(maxY, p.y);
            }
            int x0 = Math.Max(0, (int)minX - 1), x1 = Math.Min(Width - 1, (int)maxX + 1);
            int y0 = Math.Max(0, (int)minY), y1 = Math.Min(Height - 1, (int)maxY + 1);
            if (x1 < x0) return;
            int w = x1 - x0 + 2;
            if (cover.Length < w) cover = new float[w * 2];
            var hits = new List<(float x, int dir)>(8);
            for (int y = y0; y <= y1; y++)
            {
                Array.Clear(cover, 0, w);
                for (int s = 0; s < sub; s++)
                {
                    float line = y + (s + .5f) / sub;
                    hits.Clear();
                    for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                    {
                        Vector2 a = poly[j], b = poly[i];
                        if (a.y <= line == b.y <= line) continue;
                        hits.Add((a.x + (line - a.y) / (b.y - a.y) * (b.x - a.x), b.y > a.y ? 1 : -1));
                    }
                    hits.Sort((l, r) => l.x.CompareTo(r.x));
                    int wind = 0;
                    for (int h = 0; h < hits.Count - 1; h++)
                    {
                        wind += hits[h].dir;
                        if (wind == 0) continue;
                        float from = Math.Max(hits[h].x, x0), to = Math.Min(hits[h + 1].x, x1 + 1);
                        for (int x = (int)from; x < to; x++)
                            cover[x - x0] += (Math.Min(to, x + 1) - Math.Max(from, x)) / sub;
                    }
                }
                for (int x = x0; x <= x1; x++)
                {
                    float c = cover[x - x0];
                    if (c > 0) Over(x, y, fill(x + .5f, y + .5f), Math.Min(1f, c));
                }
            }
        }

        public void Rect(float x, float y, float w, float h, Color color) => Rect(x, y, w, h, (a, b) => color);

        public void Rect(float x, float y, float w, float h, Fill fill) =>
            Polygon(new[] { new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h) }, fill);

        public void Ellipse(float cx, float cy, float rx, float ry, float turn, Color color)
        {
            var poly = new Vector2[16];
            float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
            for (int i = 0; i < poly.Length; i++)
            {
                float a = i * Mathf.PI * 2 / poly.Length, x = Mathf.Cos(a) * rx, y = Mathf.Sin(a) * ry;
                poly[i] = new Vector2(cx + x * c - y * s, cy + x * s + y * c);
            }
            Polygon(poly, color);
        }

        /// <summary>Set every pixel from a function (straight alpha in).</summary>
        public void Each(Fill fill)
        {
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                Over(x, y, fill(x + .5f, y + .5f), 1f);
        }

        /// <summary>
        /// Premultiplied texels, bottom row first, resampled to the given size, with all mip levels. Each
        /// level keeps as much of its area above the alpha cut as the first, so far trees do not thin out.
        /// </summary>
        public Color32[][] Mips(int width, int height, float cut)
        {
            var level = new float[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int ya = y * Height / height, yb = Math.Max(ya + 1, (y + 1) * Height / height);
                for (int x = 0; x < width; x++)
                {
                    int xa = x * Width / width, xb = Math.Max(xa + 1, (x + 1) * Width / width);
                    int to = ((height - 1 - y) * width + x) * 4;
                    for (int sy = ya; sy < yb; sy++)
                    for (int sx = xa; sx < xb; sx++)
                    for (int c = 0; c < 4; c++)
                        level[to + c] += px[(sy * Width + sx) * 4 + c];
                    float n = (yb - ya) * (xb - xa);
                    for (int c = 0; c < 4; c++) level[to + c] /= n;
                }
            }
            var mips = new List<Color32[]>();
            float covered = cut > 0 ? Covered(level, cut, 1f) : 0f;
            int w = width, h = height;
            while (true)
            {
                float scale = 1f;
                if (cut > 0 && mips.Count > 0)
                {
                    float low = .5f, high = 4f;
                    for (int i = 0; i < 10; i++)
                    {
                        scale = (low + high) * .5f;
                        if (Covered(level, cut, scale) > covered) high = scale;
                        else low = scale;
                    }
                }
                var colors = new Color32[w * h];
                for (int i = 0; i < colors.Length; i++)
                {
                    float a = level[i * 4 + 3];
                    float k = a > 0 ? Math.Min(scale, 1f / a) : 0f;
                    colors[i] = new Color32(Byte(level[i * 4] * k), Byte(level[i * 4 + 1] * k),
                        Byte(level[i * 4 + 2] * k), Byte(a * k));
                }
                mips.Add(colors);
                if (w == 1 && h == 1) return mips.ToArray();
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                var next = new float[nw * nh * 4];
                for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                for (int c = 0; c < 4; c++)
                {
                    int x1 = Math.Min(w - 1, x * 2 + 1), y1 = Math.Min(h - 1, y * 2 + 1);
                    next[(y * nw + x) * 4 + c] = .25f * (level[(y * 2 * w + x * 2) * 4 + c] + level[(y * 2 * w + x1) * 4 + c] +
                                                         level[(y1 * w + x * 2) * 4 + c] + level[(y1 * w + x1) * 4 + c]);
                }
                level = next;
                w = nw;
                h = nh;
            }
        }

        private static float Covered(float[] level, float cut, float scale)
        {
            int n = 0, total = level.Length / 4;
            for (int i = 0; i < total; i++)
                if (level[i * 4 + 3] * scale >= cut)
                    n++;
            return n / (float)total;
        }

        private static byte Byte(float v) => (byte)(v <= 0 ? 0 : v >= 1 ? 255 : v * 255f + .5f);
    }
}
