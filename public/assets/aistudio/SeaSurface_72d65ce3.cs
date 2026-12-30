// after Shadeland (MIT), water/swash.js and water/water.js
using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// The height of the sea's surface at a place and time, for whatever floats on it. The same
    /// formula as SeaHeight in Scenery/Resources/Sea/Swash.hlsl; change both together.
    /// </summary>
    public static class SeaSurface
    {
        private const float Period = 5.4f, Pace = 13.5f, Breaker = .38f, Runup = .22f, Slope = .085f;
        /// <summary>The shaders' picture of the shore holds no more than this.</summary>
        private const float Held = 16f;

        /// <summary>
        /// Metres above <see cref="WorldData.WaterLevel"/>. <paramref name="time"/> is the game's clock,
        /// Time.time, as the shaders' _Now. Zero on land and in worlds without a sea.
        /// </summary>
        public static float Height(Coast coast, float x, float z, float time)
        {
            if (!coast.Any) return 0f;
            float shore = Math.Max(-Held, Math.Min(Held, coast.At(x, z)));
            if (shore < -1f) return 0f;
            float exposure = Exposure(coast, x, z);
            float phase = Clock(x, z, time), k = (float)Math.Floor(phase);
            float h = Swell(x, z, shore, exposure, time);
            if (shore < Held) h += Crest(x, z, shore, exposure, k, phase - k) * Noise.Smooth(-.4f, 1f, shore);
            return h;
        }

        /// <summary>The length of one wave, seconds.</summary>
        public const float WaveSeconds = Period;

        /// <summary>0 to 1, how much the waves reach a spot: SeaExposure in Swash.hlsl.</summary>
        public static float Exposure(Coast coast, float x, float z)
        {
            float open = coast.Openness(x, z);
            return open + (1f - open) * Noise.Smooth(10f, 15f, Math.Max(-Held, Math.Min(Held, coast.At(x, z))));
        }

        /// <summary>
        /// The wave that last struck something standing <paramref name="off"/> metres out from the still
        /// waterline, at the moment its crest (as drawn) got there: its number, how many seconds ago,
        /// and how strong it was. SprayHit in Scenery/Resources/Sea/Spray.shader is the same.
        /// </summary>
        public static void Strike(float x, float z, float off, float exposure, float time, out int wave, out float age, out float power)
        {
            float phase = Clock(x, z, time) + off / Pace;
            // Each wave's line meanders, so it gets there a little early or late: less than a tenth of
            // a wave either way, so only the neighbours of the one due need asking.
            float n = (float)Math.Floor(phase);
            float late = Late(x, z, off, n);
            if (phase < n + late) late = Late(x, z, off, --n);
            else if (phase >= n + 1f + Late(x, z, off, n + 1f)) late = Late(x, z, off, ++n);
            wave = (int)n;
            age = (phase - n - late) * Period;
            power = Power(x, z, exposure, n);
        }

        private static float Late(float x, float z, float off, float n) =>
            (Noise.Value(x / 6f + n * 13.1f, z / 6f + n * 5.7f) - .5f) * 1.8f * Noise.Smooth(0f, 3.5f, off) / Pace;

        private static float Power(float x, float z, float exposure, float n) =>
            Math.Min(Strength(n) * exposure, 1.15f) * Noise.Smooth(.1f, .6f, exposure)
                * (.5f + .5f * Noise.Smooth(.36f, .60f, Noise.Value(x / 13f + n * 3.7f, z / 13f + n * 9.2f)));

        /// <summary>Heavy (odd) and light waves take turns.</summary>
        private static float Strength(float k)
        {
            float r = Noise.Value((int)k, 91f);
            return k - 2f * (float)Math.Floor(k * .5f) > .5f ? .85f + .30f * r : .45f + .40f * r * r;
        }

        private static float Clock(float x, float z, float time)
        {
            float beat = time / Period + .20f * Sin(x * .045f + z * .054f) + .10f * Sin(z * .075f - x * .110f);
            return beat - .10f * (float)Math.Cos(3.14159265f * (beat - .22f)) - .045f * (float)Math.Cos(2.32f * beat);
        }

        private static float Excursion(float x)
        {
            if (x < .44f) return 1f - (float)Math.Pow(Math.Max(1f - x / .44f, 0f), 2.2f);
            float down = 1f - (float)Math.Pow(Math.Max(x - .50f, 0f) / .36f, 1.7f);
            float h = Clamp01(.5f + (down + .35f) / .3f);
            return -.35f + (down + .35f) * h + .15f * h * (1f - h);
        }

        private static float Run(float k, float x, float z, float exposure) =>
            Runup / Slope * exposure * (.45f + .6f * Strength(k)) * (.55f + .9f * Noise.Value(x / 9f + k * 7.31f, z / 9f + k * 3.17f));

        private static float Front(float age, float run)
        {
            if (age >= 0f) return -run * Excursion(age);
            float ease = Math.Max(age + .15f, 0f) / .15f;
            return -age * Pace + (Pace - run * 5f) * age * ease * ease;
        }

        /// <summary>What the next breaker adds.</summary>
        private static float Crest(float x, float z, float shore, float exposure, float k, float since)
        {
            float next = k + 1f;
            float at = Front(since - 1f, Run(next, x, z, exposure));
            at += (Noise.Value(x / 6f + next * 13.1f, z / 6f + next * 5.7f) - .5f) * 1.8f * Noise.Smooth(0f, 3.5f, at);
            float power = Power(x, z, exposure, next);
            float far = Math.Max(6f, Math.Min(.92f * Pace, 17f * power));
            // Rises out at sea, stands, and falls away at the waterline.
            float env = Noise.Smooth(far, far * .6f, at) * Noise.Smooth(0f, 1.3f, at);
            float d = shore - at;
            float face = .7f + 1.1f * Noise.Smooth(.5f, 7f, at);
            float shape = d < 0f ? 1f - Noise.Smooth(0f, face, -d) : (float)Math.Exp(-d / 2.2f);
            return Breaker * power * env * shape;
        }

        private static float Swell(float x, float z, float shore, float exposure, float time)
        {
            float amp = Noise.Smooth(3f, 15f, shore) * (.45f + .55f * exposure);
            if (amp <= 0f) return 0f;
            float Wave(float dx, float dz, float length, float height, int i)
            {
                float k = 6.2831853f / length;
                return height * Sin((x * dx + z * dz) * k - time * (float)Math.Sqrt(9.8f * k) * .55f + i * 1.7f);
            }
            return amp * (Wave(.80f, .60f, 17f, .085f, 0) + Wave(.97f, -.24f, 11f, .055f, 1)
                + Wave(.35f, .94f, 7.3f, .035f, 2) + Wave(-.55f, .83f, 4.6f, .018f, 3));
        }

        private static float Sin(float a) => (float)Math.Sin(a);
        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
