using System;
using UnityEngine;
using Random = System.Random;

namespace Wildbrush.Sound
{
    /// <summary>
    /// The sounds made in code: wind, soft piano, pads, chimes, bells and plops. Everything tuned
    /// sits on one slow pentatonic key, so whatever overlaps is in tune. All fade in and out; every
    /// clip is made at a known peak, so the mix is set by volumes alone.
    /// </summary>
    public static class Synth
    {
        public const int Rate = 44100;

        /// <summary>D major pentatonic, semitones above D.</summary>
        private static readonly int[] Steps = { 0, 2, 4, 7, 9 };

        /// <summary>Degree 0 is D3 (146.83 Hz); five degrees make an octave.</summary>
        public static float Note(int degree)
        {
            int octave = Mathf.FloorToInt(degree / 5f);
            return 146.832f * Mathf.Pow(2f, octave + Steps[degree - octave * 5] / 12f);
        }

        /// <summary>A felt piano: a few partials that die away, the high ones first.</summary>
        public static AudioClip Piano(int degree) => Tone("piano " + degree, Note(degree), 5f, 0.012f, 1.1f,
            new[] { 1f, 2f, 3f, 4f }, new[] { 1f, 0.32f, 0.1f, 0.04f }, 0.8f);

        /// <summary>A wind chime: thin, with partials a little off, short.</summary>
        public static AudioClip Chime(int degree) => Tone("chime " + degree, Note(degree), 2.2f, 0.006f, 2.2f,
            new[] { 1f, 2.76f, 5.4f }, new[] { 1f, 0.18f, 0.05f }, 1.6f);

        /// <summary>A far bell: low hum, soft strike, long tail.</summary>
        public static AudioClip Bell(int degree) => Tone("bell " + degree, Note(degree), 7f, 0.03f, 0.65f,
            new[] { 0.5f, 1f, 1.19f, 2f, 3f }, new[] { 0.45f, 1f, 0.25f, 0.2f, 0.05f }, 0.5f);

        /// <summary>A soft plop: a round tone that drops a little as it dies.</summary>
        public static AudioClip Plop(float frequency)
        {
            var data = new float[(int)(Rate * 0.35f)];
            double phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                phase += 2 * Math.PI * frequency * (1f + 0.6f * Mathf.Exp(-t * 45f)) / Rate;
                data[i] = (float)Math.Sin(phase) * Mathf.Min(1f, t / 0.008f) * Mathf.Exp(-t * 16f);
            }
            return Clip("plop " + frequency, data, 1, 0.5f);
        }

        /// <summary>Three soft voices of a chord, swelling in and out over ten seconds.</summary>
        public static AudioClip Pad(params int[] degrees)
        {
            var data = new float[Rate * 10];
            foreach (int degree in degrees)
                for (int voice = -1; voice <= 1; voice += 2)
                {
                    double step = 2 * Math.PI * Note(degree) * (1f + voice * 0.0022f) / Rate;
                    for (int i = 0; i < data.Length; i++)
                        data[i] += (float)(Math.Sin(step * i) + 0.12 * Math.Sin(2 * step * i));
                }
            for (int i = 0; i < data.Length; i++)
            {
                float swell = Mathf.Sin(Mathf.PI * i / data.Length);
                data[i] *= swell * swell;
            }
            return Clip("pad", data, 1, 0.5f);
        }

        /// <summary>
        /// Wind: low rumble and a band of air, breathing slowly, in two channels. The last second is
        /// folded into the first so the loop has no seam.
        /// </summary>
        public static AudioClip Wind(int seed)
        {
            const float Seconds = 12f;
            int length = (int)(Rate * Seconds), fold = Rate, total = length + fold;
            var data = new float[length * 2];
            var random = new Random(seed);
            for (int channel = 0; channel < 2; channel++)
            {
                var raw = new float[total];
                float brown = 0f, low = 0f, lower = 0f;
                for (int i = 0; i < total; i++)
                {
                    float white = (float)(random.NextDouble() * 2 - 1);
                    brown = brown * 0.995f + white * 0.06f;
                    low += (white - low) * 0.09f;
                    lower += (low - lower) * 0.02f;
                    float t = (i % length) / (float)length * 2f * Mathf.PI;
                    float breath = 1f + 0.25f * Mathf.Sin(t * 2f + channel) + 0.15f * Mathf.Sin(t * 5f + channel * 2f);
                    raw[i] = (brown * 0.55f + (low - lower) * 0.8f) * breath;
                }
                for (int i = 0; i < length; i++)
                {
                    float v = raw[i];
                    if (i < fold)
                    {
                        float a = i / (float)fold * Mathf.PI / 2f;
                        v = v * Mathf.Sin(a) + raw[length + i] * Mathf.Cos(a);
                    }
                    data[i * 2 + channel] = v;
                }
            }
            return Clip("wind", data, 2, 0.5f);
        }

        private static AudioClip Tone(string name, float frequency, float seconds, float attack, float decay,
            float[] partials, float[] levels, float upperDecay)
        {
            var data = new float[(int)(Rate * seconds)];
            for (int p = 0; p < partials.Length; p++)
            {
                double step = 2 * Math.PI * frequency * partials[p] / Rate;
                float fall = decay + upperDecay * p;
                for (int i = 0; i < data.Length; i++)
                    data[i] += (float)Math.Sin(step * i) * levels[p] * Mathf.Exp(-i / (float)Rate * fall);
            }
            int rise = Mathf.Max(1, (int)(attack * Rate)), release = Rate / 3;
            for (int i = 0; i < data.Length; i++)
                data[i] *= Mathf.Min(1f, i / (float)rise) * Mathf.Min(1f, (data.Length - 1 - i) / (float)release);
            return Clip(name, data, 1, 0.5f);
        }

        private static AudioClip Clip(string name, float[] data, int channels, float peak)
        {
            float top = 0f;
            foreach (float v in data) top = Mathf.Max(top, Mathf.Abs(v));
            if (top > 0f)
                for (int i = 0; i < data.Length; i++)
                    data[i] *= peak / top;
            var clip = AudioClip.Create(name, data.Length / channels, channels, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
