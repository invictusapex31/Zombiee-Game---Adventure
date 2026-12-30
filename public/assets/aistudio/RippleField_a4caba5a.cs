// after Shadeland (MIT), water/ripples.js
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// Real ripples: a small wave equation in a window round whatever touched the water, handed to
    /// Water.shader as a picture of height and slope. It sleeps while nothing moves. Shadeland runs it
    /// on the graphics card; here the window is small enough for the processor.
    /// </summary>
    public sealed class RippleField : MonoBehaviour
    {
        private const int N = 160, Coarse = 4;
        private const float Cell = .16f, Size = N * Cell, Step = 1f / 30f, Life = 7f;
        /// <summary>Waves run at about 1.4 m/s: (speed x step / cell) squared.</summary>
        private const float Push = .085f;

        private static RippleField only;

        private float[] now = new float[N * N], before = new float[N * N];
        private readonly bool[] wet = new bool[N / Coarse * (N / Coarse)];
        private readonly ushort[] pixels = new ushort[N * N * 4];
        private Texture2D map;
        private WorldData world;
        private float left, top, awake, owed;

        /// <summary>The one field of the game; a new world view takes over the old one.</summary>
        public static RippleField Make()
        {
            if (only != null) return only;
            var go = new GameObject("Ripples") { hideFlags = HideFlags.DontSave };
            only = go.AddComponent<RippleField>();
            return only;
        }

        public void Show(WorldData next)
        {
            world = next;
            Sleep();
        }

        /// <summary>
        /// Pushes the water down at (x, z): radius in metres, strength about .01 (a duck) to .08 (a
        /// falling stone), metres.
        /// </summary>
        public void Splash(float x, float z, float radius, float strength)
        {
            if (world == null || strength <= 0f || Scenery.Quality.Step == 0 || !world.Underwater(x, z)) return;
            float gx = (x - left) / Cell, gz = (z - top) / Cell;
            if (awake <= 0f) Wake(x, z);
            else if (gx < 8f || gz < 8f || gx > N - 8f || gz > N - 8f)
            {
                // The window moves only when the eye has walked away from its middle, and then to a
                // splash near the eye: a distant duck never wipes the rings at the walker's feet.
                if (!Near(x, z) || Near(left + Size * .5f, top + Size * .5f, 6f)) return;
                Wake(x, z);
            }
            gx = (x - left) / Cell;
            gz = (z - top) / Cell;
            float r = Mathf.Max(radius, Cell * 1.5f) / Cell;
            int reach = Mathf.CeilToInt(r * 1.6f);
            for (int j = Mathf.Max(1, (int)gz - reach); j <= Mathf.Min(N - 2, (int)gz + reach); j++)
            for (int i = Mathf.Max(1, (int)gx - reach); i <= Mathf.Min(N - 2, (int)gx + reach); i++)
            {
                float dx = (i + .5f - gx) / r, dz = (j + .5f - gz) / r, d = dx * dx + dz * dz;
                if (d > 2.6f || !Wet(i, j)) continue;
                now[j * N + i] = Mathf.Clamp(now[j * N + i] - strength * (1f - d) * Mathf.Exp(-d * 1.6f), -.2f, .2f);
            }
            awake = Life;
        }

        private static bool Near(float x, float z, float within = 14f)
        {
            Camera eye = Camera.main;
            if (eye == null) return false;
            Vector3 at = eye.transform.position;
            return (at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) < within * within;
        }

        private void Wake(float x, float z)
        {
            left = Mathf.Round(x - Size * .5f);
            top = Mathf.Round(z - Size * .5f);
            System.Array.Clear(now, 0, now.Length);
            System.Array.Clear(before, 0, before.Length);
            const int side = N / Coarse;
            for (int j = 0; j < side; j++)
            for (int i = 0; i < side; i++)
                wet[j * side + i] = world.Underwater(left + (i + .5f) * Coarse * Cell, top + (j + .5f) * Coarse * Cell);
            awake = Life;
        }

        private bool Wet(int i, int j) => wet[j / Coarse * (N / Coarse) + i / Coarse];

        private void Sleep()
        {
            awake = owed = 0f;
            Shader.SetGlobalVector("_RippleWin", Vector4.zero);
        }

        private void Update()
        {
            if (awake <= 0f) return;
            awake -= Time.deltaTime;
            if (awake <= 0f)
            {
                Sleep();
                return;
            }
            owed = Mathf.Min(owed + Time.deltaTime, Step * 2f);
            if (owed < Step) return;
            while (owed >= Step)
            {
                owed -= Step;
                Advance();
            }
            Upload();
        }

        private void Advance()
        {
            for (int j = 1; j < N - 1; j++)
            {
                // Calmer toward the rim, so nothing bounces back from the window's edge.
                float rim = Mathf.Min(1f, Mathf.Min(j, N - 1 - j) / 10f);
                for (int i = 1, o = j * N + 1; i < N - 1; i++, o++)
                {
                    if (!Wet(i, j))
                    {
                        before[o] = 0f;
                        continue;
                    }
                    float sum = now[o - 1] + now[o + 1] + now[o - N] + now[o + N];
                    float next = 2f * now[o] - before[o] + Push * (sum - 4f * now[o]);
                    float edge = Mathf.Min(rim, Mathf.Min(i, N - 1 - i) / 10f);
                    before[o] = (next + (sum * .25f - next) * .008f) * (.97f + .015f * edge);
                }
            }
            (now, before) = (before, now);
        }

        private void Upload()
        {
            if (map == null)
            {
                map = new Texture2D(N, N, TextureFormat.RGBAHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                Shader.SetGlobalTexture("_RippleMap", map);
            }
            for (int j = 1; j < N - 1; j++)
            for (int i = 1, o = j * N + 1; i < N - 1; i++, o++)
            {
                pixels[o * 4] = Mathf.FloatToHalf(now[o]);
                pixels[o * 4 + 1] = Mathf.FloatToHalf((now[o + 1] - now[o - 1]) / (2f * Cell));
                pixels[o * 4 + 2] = Mathf.FloatToHalf((now[o + N] - now[o - N]) / (2f * Cell));
            }
            map.SetPixelData(pixels, 0);
            map.Apply(false);
            Shader.SetGlobalVector("_RippleWin", new Vector4(left + Size * .5f, top + Size * .5f, 1f / Size, 1f));
        }

        private void OnDestroy()
        {
            if (map != null) Destroy(map);
        }
    }
}
