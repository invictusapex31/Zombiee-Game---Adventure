using NUnit.Framework;
using UnityEngine;
using Wildbrush.Sound;

namespace Wildbrush.Tests
{
    public class SoundTests
    {
        [Test]
        public void FiveDegreesUpIsTheSameNoteAnOctaveHigher()
        {
            for (int d = -5; d < 15; d++) Assert.AreEqual(Synth.Note(d) * 2f, Synth.Note(d + 5), 0.01f);
        }

        private static float[] Data(AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            clip.GetData(data, 0);
            return data;
        }

        private static void StartsAndEndsSoftAndStaysUnderHalf(AudioClip clip)
        {
            float[] data = Data(clip);
            Assert.AreEqual(0f, data[0], 0.01f, clip.name + " starts hard");
            Assert.AreEqual(0f, data[data.Length - 1], 0.01f, clip.name + " stops hard");
            Assert.LessOrEqual(Mathf.Max(Mathf.Max(data), -Mathf.Min(data)), 0.501f);
        }

        [Test]
        public void NothingStartsOrStopsHard()
        {
            foreach (AudioClip clip in new[]
                     { Synth.Piano(7), Synth.Chime(20), Synth.Bell(3), Synth.Plop(300f), Synth.Pad(0, 3, 7) })
                StartsAndEndsSoftAndStaysUnderHalf(clip);
        }

        [Test]
        public void TheWindLoopsWithoutAClick()
        {
            float[] data = Data(Synth.Wind(5));
            float usual = 0f;
            for (int i = 2; i < data.Length; i += 2) usual = Mathf.Max(usual, Mathf.Abs(data[i] - data[i - 2]));
            for (int channel = 0; channel < 2; channel++)
                Assert.LessOrEqual(Mathf.Abs(data[channel] - data[data.Length - 2 + channel]), usual);
        }
    }
}
