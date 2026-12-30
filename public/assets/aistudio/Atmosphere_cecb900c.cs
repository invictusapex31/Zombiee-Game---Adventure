using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>The sky, the fog and the painted filter. The colours of the hour come from one palette (World/Day.cs).</summary>
    public static class Atmosphere
    {
        /// <summary>Fog begins this far off when standing on the ground.</summary>
        public const float FogStart = 7f, FogDensity = .0215f;

        public static void Build(Camera camera)
        {
            RenderSettings.skybox = new Material(Resources.Load<Shader>("Sky"));
            RenderSettings.fog = false; // the shaders do their own coloured haze
            RenderSettings.ambientMode = AmbientMode.Flat;

            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            PaintedFilter.Attach(camera);
            Quality.Set(Quality.Best);
            Fog(0f);
            Day(DayClock.Start);
        }

        private static readonly float[] look = new float[DayPalette.Length];
        private static readonly string[] Colours =
            { "_SkyLo0", "_SkyLo1", "_SkyMi0", "_SkyMi1", "_SkyHi0", "_SkyHi1", "_Mist0", "_Mist1", "_Halo" };

        /// <summary>Light everything for this hour: sky, fog, land, sun and moon, together.</summary>
        public static void Day(float hour)
        {
            DayPalette.At(hour, look);
            for (int i = 0; i < Colours.Length; i++) Shader.SetGlobalVector(Colours[i], Three(i * 3, 1f));
            Shader.SetGlobalVector("_SunGlow", Three(DayPalette.Glow, look[DayPalette.GlowStrength]));
            Shader.SetGlobalVector("_LandTint", Three(DayPalette.LandTint, look[DayPalette.Faded]));
            Shader.SetGlobalVector("_LandLift", Three(DayPalette.LandLift, 0f));
            Shader.SetGlobalVector("_WindowLight", Three(DayPalette.Window, 1f));
            Shader.SetGlobalFloat("_Haze", look[DayPalette.Haze]);
            Shader.SetGlobalFloat("_Night", look[DayPalette.Night]);
            Shader.SetGlobalFloat("_Lamplight", look[DayPalette.Lamps]);

            // The sun goes once round the sky in a day; the moon stands opposite.
            float turn = (hour - DayClock.Start) * 15f;
            Vector3 sun = Quaternion.Euler(0, -23f + turn, 0) * Vector3.forward;
            Vector3 light = Quaternion.Euler(0, -71.6f + turn, 0) * Vector3.forward * .79f;
            Shader.SetGlobalVector("_SunWay", new Vector4(sun.x, sun.z, 0, 0));
            Shader.SetGlobalVector("_LightDir", new Vector3(light.x, .5f, light.z).normalized);
            float height = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
            Vector3 disc = new Vector3(sun.x, .12f + .4f * Mathf.Max(height, 0f), sun.z).normalized;
            Shader.SetGlobalVector("_SunDisc", new Vector4(disc.x, disc.y, disc.z, look[DayPalette.Sun]));
            Vector3 moon = new Vector3(-sun.x, .28f + .25f * Mathf.Max(-height, 0f), -sun.z).normalized;
            Shader.SetGlobalVector("_MoonDisc", new Vector4(moon.x, moon.y, moon.z, look[DayPalette.Night]));
        }

        /// <summary>0 by day to 1 in the night, at the last hour set.</summary>
        public static float Night => look[DayPalette.Night];

        private static Vector4 Three(int at, float w) => new Vector4(look[at], look[at + 1], look[at + 2], w);

        /// <summary>Seen from above, the fog starts further off and lies thinner.</summary>
        public static void Fog(float above, float distance = 0f)
        {
            Shader.SetGlobalFloat("_FogStart", Mathf.Lerp(FogStart, distance * .75f, above));
            Shader.SetGlobalFloat("_FogDensity", Mathf.Lerp(FogDensity, FogDensity * .27f, above));
            Shader.SetGlobalFloat("_NearShade", 1f - above); // the dark foreground belongs to the ground
        }
    }
}
