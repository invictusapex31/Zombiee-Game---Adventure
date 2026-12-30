using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = System.Random;

namespace Wildbrush.Sound
{
    /// <summary>
    /// The whole sound of a game, free of what the game is about: a mixer with three layers that fade
    /// (music, nature, small sounds), the slow music, wind, steps, birds, and the volume keys (M off
    /// and on, - and = quieter and louder, both remembered).
    /// <para>
    /// The game calls <see cref="Move"/> every frame with how the player moves, and <see cref="Play"/>
    /// for its own sounds.
    /// </para>
    /// </summary>
    public sealed class Soundscape : MonoBehaviour
    {
        public enum Layer
        {
            Music,
            Nature,
            Effects
        }

        private const string VolumeKey = "sound.volume", MutedKey = "sound.muted";
        /// <summary>Ground covered between two steps.</summary>
        private const float Stride = 0.42f;

        /// <summary>Set false before the first change in recorded or test runs, to leave the player's choice alone.</summary>
        public bool Remember = true;

        private sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter Soften;
            public Layer Layer;
            public float Level;
        }

        private readonly List<Voice> voices = new List<Voice>();
        private readonly float[] layer = { 0f, 0f, 0f };
        private readonly float[] wanted = { 1f, 1f, 1f };
        private readonly float[] fade = { 3f, 2f, 1f };
        private readonly Random random = new Random();

        private Music music;
        private AudioSource wind;
        private AudioLowPassFilter windTone;
        private AudioClip[] steps, birds;
        private float gust, lift, walked, master, shownHelp;
        private int lastStep = -1;

        public float Volume { get; private set; } = 0.8f;
        public bool Muted { get; private set; }

        /// <param name="remember">False leaves the saved volume alone and starts at the usual one.</param>
        public static Soundscape Open(bool remember = true, int seed = 0)
        {
            var sound = new GameObject("Sound").AddComponent<Soundscape>();
            sound.Remember = remember;
            if (remember)
            {
                sound.Volume = PlayerPrefs.GetFloat(VolumeKey, sound.Volume);
                sound.Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            }
            sound.Begin(seed == 0 ? System.Environment.TickCount : seed);
            return sound;
        }

        private void Begin(int seed)
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            AudioListener.volume = 0f;
            music = new Music(this, seed);

            wind = gameObject.AddComponent<AudioSource>();
            wind.clip = Synth.Wind(5);
            wind.loop = true;
            wind.volume = 0f;
            windTone = gameObject.AddComponent<AudioLowPassFilter>();
            windTone.cutoffFrequency = 600f;
            wind.Play();

            var sounds = Resources.LoadAll<AudioClip>("Sound");
            steps = System.Array.FindAll(sounds, c => c.name.StartsWith("stone0") || c.name.StartsWith("wood"));
            birds = System.Array.FindAll(sounds, c => c.name.StartsWith("bird"));
        }

        /// <summary>Which recordings to walk on, by the start of their names.</summary>
        public void StepOn(params string[] kinds) =>
            steps = System.Array.FindAll(Resources.LoadAll<AudioClip>("Sound"),
                c => System.Array.Exists(kinds, k => c.name.StartsWith(k)));

        /// <param name="speed">How fast the player moves, units a second.</param>
        /// <param name="height">How high up, 0 to 1.</param>
        /// <param name="flying">Wind carries a flight.</param>
        /// <param name="stepped">Ground covered on foot since the last call.</param>
        public void Move(float speed, float height, bool flying, float stepped)
        {
            gust = flying ? Mathf.Clamp01(speed / 11f) : 0f;
            lift = Mathf.Clamp01(height) * (flying ? 1f : 0.4f);
            walked += stepped;
            if (walked < Stride) return;
            walked %= Stride;
            Step();
        }

        private void Step()
        {
            if (steps.Length == 0) return;
            int pick = random.Next(steps.Length);
            if (pick == lastStep) pick = (pick + 1) % steps.Length;
            lastStep = pick;
            Play(steps[pick], 0.11f, 0.92f + (float)random.NextDouble() * 0.16f);
        }

        /// <summary>One of the recorded birds, from one side.</summary>
        public void Bird()
        {
            if (birds.Length == 0) return;
            Play(birds[random.Next(birds.Length)], 0.35f, 0.95f + (float)random.NextDouble() * 0.1f,
                (float)random.NextDouble() * 1.4f - 0.7f, Layer.Nature);
        }

        public void PlayMusic(AudioClip clip, float volume) => Play(clip, volume, 1f, 0f, Layer.Music);

        /// <summary>One sound through the mixer. <paramref name="far"/> above 0 takes the edge off, as distance does.</summary>
        public void Play(AudioClip clip, float volume, float pitch = 1f, float side = 0f,
            Layer on = Layer.Effects, float far = 0f)
        {
            Voice voice = voices.Find(v => !v.Source.isPlaying);
            if (voice == null)
            {
                if (voices.Count >= 24) return; // many at once stay soft: the rest are simply not heard
                var go = new GameObject("Voice");
                go.transform.SetParent(transform, false);
                voice = new Voice { Source = go.AddComponent<AudioSource>(), Soften = go.AddComponent<AudioLowPassFilter>() };
                voice.Source.playOnAwake = false;
                voices.Add(voice);
            }
            voice.Layer = on;
            voice.Level = volume;
            voice.Source.clip = clip;
            voice.Source.pitch = pitch;
            voice.Source.panStereo = side;
            voice.Source.volume = volume * layer[(int)on];
            voice.Soften.cutoffFrequency = Mathf.Lerp(22000f, 900f, far);
            voice.Source.Play();
        }

        /// <summary>Fade a layer to a new level over some seconds.</summary>
        public void Fade(Layer which, float level, float seconds)
        {
            wanted[(int)which] = level;
            fade[(int)which] = Mathf.Max(0.1f, seconds);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Keys();
            master = Mathf.MoveTowards(master, Muted ? 0f : Volume, dt / 1.2f);
            AudioListener.volume = master;
            for (int i = 0; i < layer.Length; i++)
                layer[i] = Mathf.MoveTowards(layer[i], wanted[i], dt / fade[i]);
            foreach (Voice voice in voices)
                if (voice.Source.isPlaying)
                    voice.Source.volume = voice.Level * layer[(int)voice.Layer];

            music.Tick();

            float air = 0.3f + 0.12f * lift + 0.55f * gust;
            float ease = 1f - Mathf.Exp(-1.6f * dt);
            wind.volume = Mathf.Lerp(wind.volume, air * layer[(int)Layer.Nature], ease);
            wind.pitch = Mathf.Lerp(wind.pitch, 0.95f + 0.25f * gust, ease);
            windTone.cutoffFrequency = Mathf.Lerp(windTone.cutoffFrequency, 700f + 900f * lift + 2800f * gust, ease);
        }

        private void Keys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null || !Remember) return;
            bool changed = false;
            if (keys.mKey.wasPressedThisFrame)
            {
                Muted = !Muted;
                changed = true;
            }
            float turn = (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame ? 0.1f : 0f)
                         - (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame ? 0.1f : 0f);
            if (turn != 0f)
            {
                Volume = Mathf.Clamp01(Volume + turn);
                Muted = false;
                changed = true;
            }
            if (!changed) return;
            PlayerPrefs.SetFloat(VolumeKey, Volume);
            PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
