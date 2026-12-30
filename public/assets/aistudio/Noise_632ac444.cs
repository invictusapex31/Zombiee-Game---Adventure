using System;

namespace Wildbrush.Core
{
    /// <summary>The value noise of the sketch (and of Air.hlsl), so code and shaders agree on shapes.</summary>
    public static class Noise
    {
        public static float Value(float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Cell(ix, iy), b = Cell(ix + 1, iy), c = Cell(ix, iy + 1), d = Cell(ix + 1, iy + 1);
            float top = a + (b - a) * fx, bottom = c + (d - c) * fx;
            return top + (bottom - top) * fy;
        }

        public static float Fbm(float x, float y) =>
            Value(x, y) * .5f + Value(x * 2.03f + 7f, y * 2.03f + 7f) * .27f +
            Value(x * 4.1f + 3f, y * 4.1f + 3f) * .15f + Value(x * 8.3f, y * 8.3f) * .08f;

        public static float Smooth(float from, float to, float x)
        {
            float t = (x - from) / (to - from);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        private static float Cell(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x + 32768) * 1597334673u ^ (uint)(y + 32768) * 3812015801u;
                h = (h ^ (h >> 16)) * 1597334673u;
                return (h >> 8) / 16777216f;
            }
        }
    }

    /// <summary>The sketch's generator: a running sequence, for painting textures and fixed props only.</summary>
    public struct Lcg
    {
        private long s;

        public Lcg(int seed) => s = seed;

        public float Next()
        {
            s = s * 16807 % 2147483647;
            return (float)(s / 2147483647.0);
        }

        public float Range(float a, float b) => a + (b - a) * Next();
    }
}
