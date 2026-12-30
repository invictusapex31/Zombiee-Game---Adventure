using System;

namespace Wildbrush.World
{
    /// <summary>
    /// The one clock of a world: an hour of it lasts five real minutes. Sun, sky, light, animals and
    /// sound all read the hour from here, so every direction always shows the same time.
    /// </summary>
    public sealed class DayClock
    {
        public const float SecondsPerHour = 300f, Start = 17f, Wake = 7f, GlideSeconds = 4f;

        /// <summary>Dawn, day, evening, night: where T goes.</summary>
        public static readonly float[] Parts = { 6f, 12f, 17f, 23f };

        private float from, span, glided = -1f;

        public bool Gliding => glided >= 0f;

        /// <summary>How brightly a lighthouse burns at this hour: from evening through to dawn.</summary>
        public static float Beacon(float hour)
        {
            hour = Wrap(hour);
            float on = hour >= 12f ? (hour - 16.4f) / 1f : (7f - hour) / 1f;
            return Math.Max(0f, Math.Min(1f, on));
        }

        public static float Wrap(float hour)
        {
            hour %= 24f;
            return hour < 0f ? hour + 24f : hour;
        }

        public void Tick(WorldData world, float dt)
        {
            if (Gliding)
            {
                glided += dt / GlideSeconds;
                float t = Math.Min(1f, glided);
                world.Hour = Wrap(from + span * t * t * (3f - 2f * t));
                if (glided >= 1f) glided = -1f;
            }
            else if (!world.Stopped) world.Hour = Wrap(world.Hour + dt / SecondsPerHour);
        }

        /// <summary>Move softly on to the next part of the day.</summary>
        public void Next(WorldData world)
        {
            float best = 24f;
            foreach (float part in Parts)
            {
                float ahead = Wrap(part - world.Hour);
                if (ahead > .25f && ahead < best) best = ahead;
            }
            from = world.Hour;
            span = best;
            glided = 0f;
        }

        public void Sleep(WorldData world)
        {
            glided = -1f;
            world.Hour = Wake;
        }
    }

    /// <summary>Every colour that depends on the time, at one hour. Red, green, blue from the offset.</summary>
    public static class DayPalette
    {
        public const int LowWarm = 0, LowCool = 3, MidWarm = 6, MidCool = 9, HighWarm = 12, HighCool = 15,
            MistWarm = 18, MistCool = 21, Halo = 24, Glow = 27, GlowStrength = 30, LandTint = 31, LandLift = 34,
            Faded = 37, Window = 38, Haze = 41, Sun = 42, Night = 43, Lamps = 44, Length = 45;

        private static readonly float[] Dawn =
        {
            .99f, .78f, .66f, .90f, .74f, .73f, 1f, .88f, .70f, .96f, .86f, .77f, .72f, .66f, .80f, .52f, .60f, .78f,
            1f, .88f, .80f, .95f, .85f, .83f, 1f, .86f, .62f, 1f, .95f, .72f, .9f,
            .95f, .93f, .98f, .012f, .006f, .014f, 0f, .70f, .72f, .88f, 1.9f, .8f, 0f, .15f
        };

        private static readonly float[] Noon =
        {
            .86f, .88f, .86f, .74f, .84f, .88f, .78f, .87f, .90f, .66f, .80f, .88f, .46f, .63f, .84f, .38f, .56f, .82f,
            .92f, .92f, .90f, .82f, .90f, .92f, .98f, .95f, .86f, 1f, .98f, .90f, .5f,
            1.06f, 1.12f, 1.02f, .012f, .018f, .006f, 0f, .86f, .92f, 1f, .5f, .9f, 0f, 0f
        };

        /// <summary>The approved look.</summary>
        private static readonly float[] Evening =
        {
            .98f, .71f, .61f, .62f, .70f, .75f, .99f, .82f, .68f, .68f, .75f, .79f, .74f, .58f, .72f, .39f, .49f, .68f,
            .98f, .84f, .76f, .68f, .86f, .89f, 1f, .82f, .66f, 1f, .94f, .78f, .85f,
            1f, 1f, 1f, 0f, 0f, 0f, 0f, .56f, .62f, .86f, 1f, 0f, 0f, 0f
        };

        private static readonly float[] Dark =
        {
            .22f, .30f, .50f, .19f, .27f, .48f, .16f, .24f, .45f, .14f, .22f, .43f, .06f, .09f, .25f, .05f, .08f, .22f,
            .32f, .41f, .62f, .28f, .38f, .60f, .34f, .42f, .66f, .55f, .66f, .90f, .25f,
            .46f, .58f, .86f, .018f, .034f, .074f, .42f, .22f, .30f, .56f, .9f, 0f, 1f, 1f
        };

        private static readonly (float hour, float[] look)[] Keys =
        {
            (0f, Dark), (4.2f, Dark), (6f, Dawn), (8.6f, Noon), (15f, Noon), (17f, Evening), (18.8f, Evening), (21.3f, Dark), (24f, Dark)
        };

        public static float[] At(float hour, float[] into = null)
        {
            into = into ?? new float[Length];
            hour = DayClock.Wrap(hour);
            int next = 1;
            while (next < Keys.Length - 1 && hour > Keys[next].hour) next++;
            (float a, float[] one) = Keys[next - 1];
            (float b, float[] two) = Keys[next];
            float t = Math.Max(0f, Math.Min(1f, (hour - a) / (b - a)));
            t = t * t * (3f - 2f * t);
            for (int i = 0; i < Length; i++) into[i] = one[i] + (two[i] - one[i]) * t;
            return into;
        }
    }
}
