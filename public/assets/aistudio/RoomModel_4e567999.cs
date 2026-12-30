using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery.Room
{
    /// <summary>
    /// The inside of one cabin: log walls, plank floor, beams, loft, hearth, kitchen and everything
    /// lived with. Measures are <see cref="CabinPlan"/>'s; colours and clutter differ by the seed.
    /// </summary>
    internal sealed class RoomModel
    {
        private const int Wood = RoomPaint.Wood, Stone = RoomPaint.Stone, Cloth = RoomPaint.Cloth, Mottle = RoomPaint.Mottle;
        private const float F = CabinPlan.Floor, L = CabinPlan.Loft;

        private static readonly Color Log = C(.52f, .34f, .26f), Dark = C(.34f, .22f, .20f), Pale = C(.66f, .46f, .31f),
            Plank = C(.56f, .37f, .25f), Iron = C(.19f, .17f, .20f), Cream = C(.88f, .80f, .66f), Clay = C(.64f, .36f, .28f),
            Leaf = C(.26f, .42f, .28f);

        private static readonly Color[] Dyes =
        {
            C(.66f, .22f, .20f), C(.20f, .38f, .48f), C(.30f, .44f, .28f), C(.78f, .54f, .22f), C(.48f, .28f, .46f), C(.72f, .42f, .34f)
        };

        private readonly RoomMesh m = new RoomMesh();
        private Lcg r;
        private readonly Color blanket, rug, quilt, second;

        private static Color C(float red, float green, float blue) => new Color(red, green, blue);
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Color Shade(Color c, float by) => new Color(c.r * by, c.g * by, c.b * by);

        private RoomModel(int seed)
        {
            r = new Lcg(seed);
            int first = (int)(r.Next() * Dyes.Length) % Dyes.Length;
            blanket = Dyes[first];
            rug = Dyes[(first + 1 + (int)(r.Next() * 4)) % Dyes.Length];
            quilt = Dyes[(first + 2) % Dyes.Length];
            second = Dyes[(first + 4) % Dyes.Length];
        }

        public static Mesh Make(int seed)
        {
            var model = new RoomModel(seed);
            model.Floors();
            model.Walls();
            model.Roof();
            model.LoftAndStairs();
            model.Hearth();
            model.Sitting();
            model.Table();
            model.Books();
            model.Kitchen();
            model.Entry();
            model.Upstairs();
            return model.m.Build();
        }

        private Color Vary(Color c, float by = .12f) => Shade(c, 1f + r.Range(-by, by));

        private void Floors()
        {
            for (float x = -2.8f; x < 2.79f; x += .28f)
            {
                float z = -2.12f;
                while (z < 1.9f)
                {
                    float length = Mathf.Min(r.Range(1.1f, 2.4f), 1.9f - z);
                    m.Box(V(x + .14f, F - .035f, z + length / 2), V(.272f, .07f, length - .008f), Vary(Plank), Wood, .012f);
                    z += length;
                }
            }
        }

        private static bool Opening(float x, float y, out float from, out float to)
        {
            from = to = 0f;
            if (y < CabinPlan.DoorTop + .08f && x > -.66f && x < .66f) (from, to) = (-.66f, .66f);
            else if (y > 1.05f && y < 2.16f && Mathf.Abs(Mathf.Abs(x) - 1.95f) < .56f)
                (from, to) = (Mathf.Sign(x) * 1.95f - .56f, Mathf.Sign(x) * 1.95f + .56f);
            else if (y > 3.78f && y < 4.72f && x > -.46f && x < .46f) (from, to) = (-.46f, .46f);
            else return false;
            return true;
        }

        /// <summary>One course of a wall along x, with clay between the logs, broken at openings.</summary>
        private void Course(float y, float half, float z, float inward, bool front)
        {
            Color wood = Vary(Log);
            float start = -half;
            for (float x = -half; x <= half + .001f; x += .02f)
            {
                float from = 0f, to = 0f;
                bool cut = front && Opening(x, y, out from, out to);
                bool end = x + .02f > half + .001f;
                if (!cut && !end) continue;
                float stop = cut ? from : half;
                if (stop - start > .05f)
                {
                    m.Rod(V(start, y, z), V(stop, y, z), .112f, wood, Wood, 12);
                    m.Box(V((start + stop) / 2, y + .145f, z - inward * .03f), V(stop - start, .11f, .05f), Shade(Cream, .45f), Mottle, .01f);
                }
                if (!cut) break;
                start = to;
                x = to;
            }
        }

        private void Walls()
        {
            for (float y = F + .1f; y < 3.05f; y += .27f)
            {
                Course(y, 2.82f, -1.93f, 1f, true);
                Course(y, 2.82f, 1.93f, -1f, false);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 2.86f;
                    m.Rod(V(x, y + .13f, -1.9f), V(x, y + .13f, 1.9f), .112f, Vary(Log), Wood, 12);
                    m.Box(V(x + side * .03f, y, 0), V(.05f, .12f, 3.8f), Shade(Cream, .45f), Mottle, .01f);
                }
            }
            for (int side = -1; side <= 1; side += 2)
                {
                m.Rod(V(side * 2.86f, F + .06f, -1.9f), V(side * 2.86f, F + .06f, 1.9f), .112f, Vary(Log), Wood, 12);
                // The last log, right under the ceiling boards.
                m.Rod(V(side * 2.8f, 3.25f, -1.9f), V(side * 2.8f, 3.25f, 1.9f), .115f, Vary(Log), Wood, 12);
            }
            // The gables, narrowing to the ridge.
            for (float y = 3.1f; y < 5.55f; y += .27f)
            {
                float half = Mathf.Min(2.82f, 3.75f * (1f - (y + .08f - 2.72f) / 3.05f));
                Course(y, half, -1.93f, 1f, true);
                Course(y, half, 1.93f, -1f, false);
            }
            // Window frames with deep sills, and the door's.
            Window(-1.95f, 1.6f, 1.0f, .95f, true);
            Window(1.95f, 1.6f, 1.0f, .95f, true);
            Window(0f, 4.25f, .8f, .8f, false);
            for (int side = -1; side <= 1; side += 2)
                m.Box(V(side * .65f, 1.2f, -1.99f), V(.15f, 2.2f, .42f), Dark, Wood, .03f);
            m.Box(V(0, 2.33f, -1.99f), V(1.48f, .16f, .42f), Dark, Wood, .03f);
            m.Box(V(0, .15f, -2.1f), V(1.18f, .08f, .42f), Dark, Wood, .02f);
        }

        private void Window(float x, float y, float w, float h, bool curtains)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(V(x + side * (w / 2 + .05f), y, -2.03f), V(.11f, h + .2f, .42f), Dark, Wood, .02f);
                m.Box(V(x, y + side * (h / 2 + .05f), -2.03f), V(w + .2f, .11f, .42f), Dark, Wood, .02f);
            }
            m.Box(V(x, y - h / 2 - .09f, -1.84f), V(w + .3f, .07f, .28f), Pale, Wood, .025f);
            if (!curtains) return;
            Color cloth = Shade(second, 1.05f);
            m.Rod(V(x - w / 2 - .3f, y + h / 2 + .18f, -1.78f), V(x + w / 2 + .3f, y + h / 2 + .18f, -1.78f), .016f, Iron, Mottle, 6);
            for (int side = -1; side <= 1; side += 2)
            {
                float at = x + side * (w / 2 + .13f);
                m.Sheet(10, 8, (u, v) => V(at + (u - .5f) * (.24f + (1f - v) * .06f * (v > .3f ? 1 : 2)), y - h / 2 + .02f + v * (h + .17f),
                        -1.78f + Mathf.Sin(u * 14f) * .028f),
                    (u, v) => Shade(cloth, .88f + .18f * Mathf.Sin(u * 14f + 1.4f)), Cloth);
            }
            Plant(V(x - Sign(x) * .22f, y - h / 2 - .055f, -1.82f), .8f);
            Plant(V(x + Sign(x) * .2f, y - h / 2 - .055f, -1.83f), .55f);

            static float Sign(float v) => v < 0 ? -1f : 1f;
        }

        private void Plant(Vector3 foot, float size)
        {
            Color pot = Vary(Clay, .2f);
            m.Turned(foot, pot, Mottle, (0, 0), (.055f * size, 0), (.082f * size, .11f * size), (.095f * size, .12f * size), (.09f * size, .14f * size), (0, .13f * size));
            int leaves = 9 + (int)(r.Next() * 6);
            for (int i = 0; i < leaves; i++)
            {
                float a = r.Range(0, 6.28f), out2 = r.Range(0, .085f) * size;
                m.Ball(foot + V(Mathf.Sin(a) * out2, (.17f + r.Range(0, .12f)) * size, Mathf.Cos(a) * out2),
                    V(.09f, .045f, .07f) * size, Vary(Leaf, .3f), Mottle, Quaternion.Euler(r.Range(-35, 35), a * 57f, r.Range(-30, 30)));
            }
            if (r.Next() < .6f)
                for (int i = 0; i < 4; i++)
                    m.Ball(foot + V(r.Range(-.07f, .07f), r.Range(.27f, .34f), r.Range(-.04f, .04f)) * size, Vector3.one * .032f * size,
                        Dyes[(int)(r.Next() * Dyes.Length) % Dyes.Length] * 1.3f, Mottle);
        }

        private void Roof()
        {
            const float pitch = 39.1f; // atan(3.05 / 3.75)
            for (int side = -1; side <= 1; side += 2)
            {
                Quaternion tilt = Quaternion.Euler(0, 0, -side * pitch);
                for (float x = .14f; x < 3f; x += .215f)
                    m.Box(V(side * x, CabinPlan.RoofY(x) - .11f, 0), V(.272f, .05f, 3.96f), Vary(C(.50f, .33f, .25f), .1f), Wood, .012f, tilt);
                foreach (float z in new[] { -1.84f, -.62f, .62f, 1.84f })
                    m.Box(V(side * 1.45f, CabinPlan.RoofY(1.45f) - .2f, z), V(3.75f, .14f, .13f), Dark, Wood, .03f, tilt);
            }
            m.Box(V(0, CabinPlan.RoofY(0) - .26f, 0), V(.18f, .2f, 3.9f), Dark, Wood, .05f);
            // A tie beam over the open half, with things hung from it.
            m.Box(V(0, 3.12f, 1.1f), V(5.6f, .19f, .17f), Dark, Wood, .05f);
            m.Box(V(0, 3.75f, 1.1f), V(.13f, 1.1f, .13f), Dark, Wood, .03f);
            for (int i = 0; i < 4; i++)
            {
                float x = .35f + i * .3f + r.Range(-.05f, .05f), drop = r.Range(.18f, .32f);
                m.Rod(V(x, 3.04f, 1.1f), V(x, 3.04f - drop, 1.1f), .006f, Shade(Cream, .7f), Cloth, 5);
                Color herb = r.Next() < .5f ? Shade(Leaf, 1.1f) : C(.66f, .52f, .30f);
                for (int k = 0; k < 9; k++)
                    m.Rod(V(x, 3.04f - drop, 1.1f), V(x + r.Range(-.08f, .08f), 3.04f - drop - r.Range(.14f, .26f), 1.1f + r.Range(-.08f, .08f)),
                        .012f, Vary(herb, .25f), Mottle, 5);
            }
        }

        private void LoftAndStairs()
        {
            for (float z = -1.95f; z < CabinPlan.LoftEdge - .05f; z += .25f)
                m.Box(V(0, L - .035f, z + .125f), V(5.6f, .07f, .243f), Vary(Plank), Wood, .012f);
            foreach (float x in new[] { -2.2f, -1.15f, -.1f, .95f, 2.0f })
                m.Box(V(x, L - .15f, -.93f), V(.13f, .16f, 2.0f), Dark, Wood, .035f);
            m.Box(V(0, L - .15f, CabinPlan.LoftEdge - .07f), V(5.6f, .24f, .15f), Dark, Wood, .04f);
            // Posts under the loft.
            m.Box(V(StairSide(-1), (F + L) / 2 - .1f, CabinPlan.LoftEdge - .07f), V(.13f, L - F - .2f, .13f), Dark, Wood, .04f);

            float rail = L + .9f;
            void Railing(float from, float to)
            {
                m.Box(V((from + to) / 2, rail, CabinPlan.LoftEdge - .04f), V(to - from, .08f, .09f), Pale, Wood, .035f);
                for (float x = from + .05f; x <= to - .02f; x += (to - from - .1f) / Mathf.Max(1, Mathf.Round((to - from) / .34f)))
                    m.Rod(V(x, L, CabinPlan.LoftEdge - .04f), V(x, rail, CabinPlan.LoftEdge - .04f), .028f, Vary(Log), Wood, 8);
            }
            Railing(-2.78f, CabinPlan.StairX0 - .02f);
            Railing(CabinPlan.StairX1, 2.78f);
            // A blanket hung over the rail.
            m.Sheet(10, 14, (u, v) => V(-.55f + u * .7f, rail + .05f - Mathf.Abs(v - .5f) * 1.2f + Mathf.Sin(u * 9f) * .02f,
                    CabinPlan.LoftEdge - .04f + Mathf.Clamp((v - .5f) * 3f, -1f, 1f) * .075f),
                (u, v) => Stripes(second, v * 7f), Cloth);

            const int treads = 9;
            float run = CabinPlan.StairFoot - CabinPlan.LoftEdge, middle = (CabinPlan.StairX0 + CabinPlan.StairX1) / 2;
            for (int i = 0; i < treads; i++)
            {
                float t = (i + 1f) / treads;
                m.Box(V(middle, F + (L - F) * t - .03f, CabinPlan.StairFoot - run * t + .08f), V(.74f, .06f, .24f), Vary(Pale), Wood, .02f);
            }
            float angle = Mathf.Atan2(L - F, run) * Mathf.Rad2Deg, length = Mathf.Sqrt(run * run + (L - F) * (L - F));
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(V(StairSide(side), (F + L) / 2 - .06f, CabinPlan.StairFoot - run / 2 + .06f), V(.07f, .22f, length), Dark, Wood, .025f,
                    Quaternion.Euler(angle, 0, 0));
                m.Rod(V(StairSide(side), F + .85f, CabinPlan.StairFoot), V(StairSide(side), L + .85f, CabinPlan.LoftEdge), .03f, Pale, Wood, 8);
                m.Rod(V(StairSide(side), F, CabinPlan.StairFoot), V(StairSide(side), F + .87f, CabinPlan.StairFoot), .045f, Log, Wood, 8);
            }

            static float StairSide(int side) => side < 0 ? CabinPlan.StairX0 + .02f : CabinPlan.StairX1 - .02f;
        }

        private static Color Stripes(Color c, float at)
        {
            float s = at - Mathf.Floor(at);
            return s < .18f ? Color.Lerp(c, Cream, .65f) : s < .3f ? Shade(c, .7f) : c;
        }

        private void Rock(float x, float y, float z, float w, float h, float d)
        {
            Color stone = Color.Lerp(C(.44f, .40f, .44f), C(.62f, .52f, .46f), r.Next());
            m.Box(V(x + r.Range(-.012f, .012f), y, z), V(w, h, d) - V(.012f, .012f, .012f), stone, Stone, Mathf.Min(w, h, d) * .33f,
                Quaternion.Euler(r.Range(-2.5f, 2.5f), r.Range(-2.5f, 2.5f), r.Range(-2.5f, 2.5f)));
        }

        private void Hearth()
        {
            // Hearth stones, two cheeks, the arch and the breast up into the roof.
            for (float z = -.02f; z < 1.5f; z += .38f) Rock(-2.3f, F + .045f, z + .19f, .86f, .09f, .38f);
            for (float y = F + .09f; y < 1.25f; y += .19f)
            {
                Rock(-2.53f, y + .095f, .2f, .56f, .2f, .32f);
                Rock(-2.53f, y + .095f, 1.3f, .56f, .2f, .32f);
            }
            for (int i = 0; i < 4; i++) Rock(-2.53f, 1.37f, .2f + i * .367f, .56f, .22f, .37f);
            for (float y = 1.56f; y < 3.55f; y += .23f)
            for (int i = 0; i < 3; i++)
                Rock(-2.66f, y + .1f, .42f + i * .33f + r.Range(-.03f, .03f), .3f, .23f, .34f);
            m.Box(V(-2.3f, 1.54f, .75f), V(.42f, .11f, 1.66f), Pale, Wood, .035f);
            // The dark inside, blackened.
            m.Box(V(-2.76f, .75f, .75f), V(.06f, 1.06f, .8f), C(.12f, .08f, .09f), Stone, .01f);
            m.Box(V(-2.53f, F + .1f, .75f), V(.5f, .03f, .78f), C(.14f, .1f, .1f), Stone, .01f);
            for (int i = 0; i < 3; i++)
                m.Rod(V(-2.62f + i * .12f, F + .16f + (i == 1 ? .08f : 0), .45f), V(-2.5f + i * .06f, F + .16f + (i == 1 ? .09f : 0), 1.05f),
                    .065f, C(.30f, .17f, .12f), Wood, 8);
            m.Glow = .75f;
            for (int i = 0; i < 26; i++)
                m.Ball(V(-2.53f + r.Range(-.17f, .17f), F + .12f, .75f + r.Range(-.28f, .28f)), Vector3.one * r.Range(.025f, .07f),
                    Color.Lerp(C(.9f, .22f, .05f), C(1f, .62f, .16f), r.Next()), Mottle);
            m.Glow = 0f;
            // On the mantel.
            float top = 1.6f;
            Jar(V(-2.26f, top, .12f), .9f);
            Candle(V(-2.27f, top, .36f));
            Candle(V(-2.3f, top, .43f));
            m.Box(V(-2.4f, top + .22f, .9f), V(.04f, .42f, .52f), Dark, Wood, .015f);
            m.Picture(V(-2.375f, top + .22f, .9f), V(0, 0, .44f), V(0, .34f, 0), RoomPaint.Pictures + (int)(r.Next() * 3) % 3);
            Jar(V(-2.28f, top, 1.4f), .7f);
            // Firewood stacked beside, and a poker.
            for (int row = 0; row < 4; row++)
            for (int i = 0; i < 4 - row; i++)
            {
                float z = -.4f + i * .12f + row * .06f, y = F + .065f + row * .105f;
                m.Rod(V(-2.76f, y, z), V(-2.36f + r.Range(-.03f, .03f), y, z), .058f, Vary(C(.44f, .28f, .20f), .2f), Wood, 9);
                m.Ball(V(-2.355f, y, z), V(.02f, .095f, .095f), Vary(C(.80f, .60f, .40f), .1f), Wood);
            }
            m.Rod(V(-2.16f, F + .09f, 1.5f), V(-2.7f, F + 1.0f, 1.58f), .012f, Iron, Mottle, 6);
        }

        private void Candle(Vector3 foot)
        {
            float tall = r.Range(.09f, .17f);
            m.Turned(foot, Cream, Mottle, (0, 0), (.022f, 0), (.02f, tall), (0, tall + .004f));
            m.Glow = .75f;
            m.Ball(foot + V(0, tall + .028f, 0), V(.016f, .042f, .016f), C(1f, .8f, .4f), Mottle);
            m.Glow = 0f;
        }

        private void Jar(Vector3 foot, float size)
        {
            Color glaze = Color.Lerp(Dyes[(int)(r.Next() * Dyes.Length) % Dyes.Length], Cream, r.Range(.15f, .65f));
            float wide = .07f * size * r.Range(.85f, 1.2f), tall = .17f * size * r.Range(.8f, 1.35f);
            m.Turned(foot, glaze, Mottle, (0, 0), (wide * .8f, 0), (wide, tall * .3f), (wide, tall * .7f), (wide * .6f, tall * .92f), (wide * .7f, tall), (0, tall));
            if (r.Next() < .6f) m.Turned(foot + V(0, tall, 0), Vary(Clay, .25f), Wood, (0, .03f * size), (wide * .72f, .02f * size), (wide * .72f, 0));
        }

        private void Sitting()
        {
            // The rug: rings of colour with a soft edge.
            var centre = V(-1.4f, F + .014f, .28f);
            m.Sheet(36, 9, (u, v) => centre + V(Mathf.Sin(u * 6.2832f) * .84f * v * (1f + .02f * Mathf.Sin(u * 40f)), -v * v * .008f,
                    Mathf.Cos(u * 6.2832f) * 1.12f * v),
                (u, v) => v > .9f ? Shade(rug, .65f) : v > .72f ? Color.Lerp(rug, Cream, .6f) : v > .45f ? rug : v > .3f ? Color.Lerp(rug, second, .7f) : Shade(rug, .85f), Cloth, 5f);

            // The armchair faces the fire.
            Color cover = Color.Lerp(C(.42f, .34f, .30f), Dyes[2], r.Next() * .6f);
            const float x = -1.17f, z = 1.31f;
            m.Box(V(x, F + .24f, z), V(.66f, .2f, .68f), Shade(cover, .8f), Cloth, .07f);
            m.Box(V(x - .04f, F + .39f, z), V(.56f, .14f, .52f), cover, Cloth, .07f);
            m.Box(V(x + .29f, F + .66f, z), V(.17f, .7f, .7f), cover, Cloth, .09f, Quaternion.Euler(0, 0, -10));
            m.Box(V(x + .2f, F + .68f, z), V(.11f, .4f, .46f), Shade(cover, 1.1f), Cloth, .07f, Quaternion.Euler(0, 0, -10));
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(V(x - .02f, F + .48f, z + side * .33f), V(.62f, .2f, .15f), cover, Cloth, .075f);
                for (int end = -1; end <= 1; end += 2)
                    m.Rod(V(x + end * .27f, F, z + side * .28f), V(x + end * .26f, F + .17f, z + side * .27f), .032f, Dark, Wood, 8);
            }
            // A blanket thrown over one arm and part of the back.
            m.Sheet(16, 16, (u, v) =>
                {
                    float across = (u - .5f) * .62f, along = x - .3f + v * .56f;
                    float over = Mathf.Max(0f, Mathf.Abs(across) - .1f);
                    float y = F + .6f - over * 1.5f + Mathf.Sin(u * 17f + v * 5f) * .012f + Mathf.Max(0f, v - .65f) * 1.1f;
                    return V(along + Mathf.Sin(u * 11f) * .015f, y, z - .34f + Mathf.Clamp(across, -.115f, .115f) + Mathf.Sign(across) * Mathf.Min(over * .1f, .015f));
                },
                (u, v) => Stripes(blanket, v * 5f + .4f), Cloth, 2.5f);
        }

        private void Chair(float x, float z, float yaw)
        {
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            Vector3 at = V(x, 0, z);
            Vector3 P(float a, float b, float c) => at + q * V(a, b, c);
            m.Box(P(0, F + .45f, 0), V(.38f, .055f, .36f), Vary(Pale), Wood, .024f, q);
            m.Box(P(0, F + .485f, 0), V(.32f, .03f, .3f), Shade(second, .95f), Cloth, .015f, q);
            for (int a = -1; a <= 1; a += 2)
            {
                for (int c = -1; c <= 1; c += 2)
                    m.Rod(P(a * .17f, F, c * .16f), P(a * .15f, F + .45f, c * .14f), .022f, Log, Wood, 8);
                m.Rod(P(a * .15f, F + .45f, -.15f), P(a * .16f, F + .93f, -.19f), .022f, Log, Wood, 8);
            }
            m.Box(P(0, F + .86f, -.185f), V(.34f, .11f, .035f), Pale, Wood, .016f, q);
            m.Box(P(0, F + .68f, -.17f), V(.32f, .06f, .028f), Pale, Wood, .012f, q);
        }

        private void Table()
        {
            var top = V(.4f, F + .73f, .96f);
            m.Turned(top, Pale, Wood, Quaternion.identity, 28, (0, -.01f), (.38f, -.01f), (.41f, .012f), (.405f, .038f), (.37f, .045f), (0, .045f));
            m.Turned(V(.4f, F, .96f), Log, Wood, (0, 0), (.2f, 0), (.18f, .04f), (.06f, .1f), (.045f, .4f), (.075f, .68f), (.14f, .74f), (0, .74f));
            float y = F + .775f;
            // A mug, still warm, a book left open, bread on a board and the lamp.
            var mug = V(.55f, y, .82f);
            m.Turned(mug, Color.Lerp(second, Cream, .4f), Mottle, (0, 0), (.037f, 0), (.043f, .02f), (.044f, .095f), (.037f, .095f), (.034f, .072f), (0, .07f));
            for (int i = 0; i < 6; i++)
            {
                float a = -1.3f + i * .52f, b = a + .52f;
                m.Rod(mug + V(.042f + Mathf.Cos(a) * .03f, .05f + Mathf.Sin(a) * .03f, 0), mug + V(.042f + Mathf.Cos(b) * .03f, .05f + Mathf.Sin(b) * .03f, 0),
                    .008f, Color.Lerp(second, Cream, .4f), Mottle, 6);
            }
            Quaternion book = Quaternion.Euler(0, 24, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(V(.56f, y + .006f, 1.08f) + book * V(side * .066f, 0, 0), V(.135f, .012f, .18f), Dyes[1], Cloth, .004f, book);
                m.Box(V(.56f, y + .018f, 1.08f) + book * V(side * .062f, 0, 0), V(.122f, .014f, .166f), Cream, Mottle, .005f, book * Quaternion.Euler(0, 0, side * 4));
            }
            m.Box(V(.22f, y + .01f, .76f), V(.24f, .02f, .15f), Shade(Pale, 1.1f), Wood, .008f, Quaternion.Euler(0, -20, 0));
            m.Ball(V(.22f, y + .06f, .76f), V(.17f, .11f, .11f), C(.72f, .46f, .22f), Mottle, Quaternion.Euler(0, -20, 0));
            var (lx, ly, lz) = CabinPlan.Lamps[0];
            Lamp(V(lx, y, lz), .25f);
            Chair(-.24f, .94f, 90);
            Chair(.4f, 1.58f, 180);
        }

        private void Lamp(Vector3 foot, float glow)
        {
            m.Turned(foot, C(.50f, .36f, .22f), Mottle, (0, 0), (.09f, 0), (.085f, .025f), (.03f, .045f), (.026f, .12f), (.055f, .135f), (0, .14f));
            m.Glow = glow;
            m.Turned(foot + V(0, .14f, 0), C(1f, .76f, .42f), Mottle, (.03f, 0), (.058f, .04f), (.05f, .11f), (.026f, .15f));
            m.Glow = 0f;
            m.Turned(foot + V(0, .285f, 0), C(.45f, .32f, .2f), Mottle, (.035f, 0), (.04f, .015f), (.012f, .04f), (0, .045f));
        }

        private void Books()
        {
            const float x = -.32f, z = 1.71f;
            for (int side = -1; side <= 1; side += 2) m.Box(V(x + side * .39f, F + .97f, z), V(.05f, 1.94f, .27f), Dark, Wood, .015f);
            m.Box(V(x, F + .97f, z + .125f), V(.76f, 1.94f, .025f), Shade(Dark, .8f), Wood, .008f);
            for (int shelf = 0; shelf < 5; shelf++)
            {
                float y = F + .06f + shelf * .47f;
                m.Box(V(x, y, z), V(.76f, .04f, .26f), Log, Wood, .012f);
                if (shelf == 4) continue;
                float at = x - .36f;
                while (at < x + .34f)
                {
                    float kind = r.Next();
                    if (kind < .68f)
                    {
                        float wide = r.Range(.028f, .062f), tall = r.Range(.2f, .34f);
                        float lean = r.Next() < .12f ? r.Range(8, 16) : 0f;
                        m.Box(V(at + wide / 2, y + .02f + tall / 2, z + r.Range(-.02f, .02f)), V(wide - .004f, tall, r.Range(.15f, .2f)),
                            Vary(Dyes[(int)(r.Next() * Dyes.Length) % Dyes.Length], .25f), Cloth, .008f, Quaternion.Euler(0, 0, lean));
                        at += wide + (lean > 0 ? .05f : 0f);
                    }
                    else
                    {
                        if (at < x + .25f)
                        {
                            if (kind < .84f) Jar(V(at + .08f, y + .02f, z), r.Range(.8f, 1.2f));
                            else if (kind < .93f) Plant(V(at + .08f, y + .02f, z - .02f), .7f);
                            else m.Ball(V(at + .08f, y + .09f, z), V(.13f, .14f, .12f), Color.Lerp(C(.5f, .5f, .52f), Cream, r.Next()), Stone);
                        }
                        at += .17f;
                    }
                }
            }
            Jar(V(x - .2f, F + 1.98f, z), 1.3f);
            Plant(V(x + .18f, F + 1.96f, z), 1f);
            // Pictures on the back wall.
            Framed(V(.62f, 1.75f, 1.8f), .42f, .34f, RoomPaint.Pictures + (int)(r.Next() * 3) % 3);
            Framed(V(.95f, 2.3f, 1.8f), .28f, .34f, RoomPaint.Pictures + (int)(r.Next() * 3) % 3);
        }

        private void Framed(Vector3 at, float w, float h, int picture)
        {
            m.Box(at + V(0, 0, .02f), V(w + .08f, h + .08f, .035f), Vary(Pale, .3f), Wood, .012f);
            m.Picture(at - V(0, 0, .001f), V(w, 0, 0), V(0, h, 0), picture);
        }

        private void Kitchen()
        {
            // The stove, with a glowing door, a kettle and its pipe.
            const float sx = 2.46f, sz = -1.55f;
            m.Box(V(sx, F + .45f, sz), V(.6f, .66f, .56f), Iron, Mottle, .08f);
            m.Box(V(sx, F + .81f, sz), V(.66f, .06f, .62f), Shade(Iron, 1.25f), Mottle, .025f);
            for (int a = -1; a <= 1; a += 2)
            for (int c = -1; c <= 1; c += 2)
                m.Rod(V(sx + a * .24f, F, sz + c * .21f), V(sx + a * .23f, F + .14f, sz + c * .2f), .03f, Iron, Mottle, 8);
            m.Box(V(sx - .31f, F + .42f, sz), V(.02f, .28f, .32f), Shade(Iron, .7f), Mottle, .008f);
            m.Glow = .75f;
            for (int i = 0; i < 3; i++) m.Box(V(sx - .325f, F + .4f, sz - .08f + i * .08f), V(.008f, .14f, .04f), C(1f, .48f, .12f), Mottle, .003f);
            m.Glow = 0f;
            m.Rod(V(sx + .12f, F + .82f, sz - .08f), V(sx + .12f, 2.55f, sz - .08f), .065f, Iron, Mottle, 12);
            var kettle = V(sx - .1f, F + .84f, sz + .08f);
            m.Turned(kettle, C(.66f, .42f, .26f), Mottle, (0, 0), (.1f, 0), (.125f, .06f), (.1f, .13f), (.04f, .165f), (.018f, .19f), (0, .195f));
            m.Rod(kettle + V(-.09f, .07f, 0), kettle + V(-.21f, .15f, 0), .018f, C(.66f, .42f, .26f), Mottle, 8);
            m.Rod(kettle + V(-.07f, .15f, 0), kettle + V(0, .23f, 0), .012f, Dark, Wood, 6);
            m.Rod(kettle + V(0, .23f, 0), kettle + V(.07f, .15f, 0), .012f, Dark, Wood, 6);

            // The counter with its cupboard and a bowl of apples.
            m.Box(V(2.52f, F + .42f, -.76f), V(.5f, .84f, .9f), Vary(Log), Wood, .03f);
            m.Box(V(2.5f, F + .87f, -.76f), V(.56f, .06f, .96f), Pale, Wood, .022f);
            for (int i = 0; i < 2; i++)
            {
                m.Box(V(2.265f, F + .4f, -.98f + i * .44f), V(.025f, .66f, .38f), Vary(Pale, .1f), Wood, .01f);
                m.Ball(V(2.24f, F + .5f, -.83f + i * .14f), Vector3.one * .035f, Iron, Mottle);
            }
            var bowl = V(2.46f, F + .9f, -.6f);
            m.Turned(bowl, Color.Lerp(Dyes[1], Cream, .5f), Mottle, (0, 0), (.07f, 0), (.14f, .08f), (.13f, .085f), (.07f, .025f), (0, .025f));
            for (int i = 0; i < 5; i++)
                m.Ball(bowl + V(r.Range(-.06f, .06f), .07f + (i == 4 ? .05f : 0), r.Range(-.06f, .06f)), Vector3.one * .068f,
                    r.Next() < .5f ? C(.74f, .18f, .14f) : C(.82f, .62f, .2f), Mottle);
            Jar(V(2.55f, F + .9f, -1.05f), 1.1f);
            Jar(V(2.6f, F + .9f, -.9f), .8f);

            // Two shelves of pots and jars, and pans on hooks.
            foreach (float y in new[] { 1.66f, 2.05f })
            {
                m.Box(V(2.63f, y, -.83f), V(.24f, .04f, 1.2f), Log, Wood, .012f);
                for (float z = -1.35f; z < -.3f; z += r.Range(.15f, .24f))
                {
                    if (r.Next() < .72f) Jar(V(2.62f, y + .02f, z), r.Range(.75f, 1.15f));
                    else for (int i = 0; i < 3; i++) m.Box(V(2.68f, y + .12f, z + i * .022f - .02f), V(.04f, .19f, .012f), Color.Lerp(Cream, second, r.Next() * .3f), Mottle, .006f);
                }
            }
            m.Rod(V(2.69f, 1.47f, -1.3f), V(2.69f, 1.47f, -.4f), .01f, Iron, Mottle, 6);
            for (int i = 0; i < 3; i++)
            {
                float z = -1.15f + i * .3f;
                m.Rod(V(2.68f, 1.47f, z), V(2.68f, 1.3f, z), .01f, Iron, Mottle, 6);
                m.Turned(V(2.66f, 1.22f - i * .01f, z), C(.64f, .40f, .24f), Mottle, Quaternion.Euler(0, 0, 90), 16, (0, 0), (.08f - i * .01f, 0), (.09f - i * .01f, .035f), (.08f - i * .01f, .04f), (0, .02f));
            }
            // Beyond the stairs: a barrel, a basket and sacks.
            var barrel = V(2.52f, F, 1.5f);
            m.Turned(barrel, Vary(Log), Wood, (0, 0), (.2f, 0), (.25f, .28f), (.25f, .42f), (.2f, .72f), (0, .72f));
            foreach (float y in new[] { .12f, .58f })
                m.Turned(barrel + V(0, y, 0), Iron, Mottle, (.233f, 0), (.247f, .02f), (.236f, .045f));
            var basket = V(2.52f, F, .95f);
            m.Turned(basket, C(.66f, .48f, .26f), Cloth, (0, 0), (.17f, 0), (.22f, .24f), (.2f, .25f), (.15f, .06f), (0, .05f));
            for (int i = 0; i < 6; i++)
                m.Ball(basket + V(r.Range(-.1f, .1f), .21f, r.Range(-.1f, .1f)), V(.12f, .1f, .12f), Vary(second, .2f), Cloth);
            m.Ball(V(2.55f, F + .16f, .55f), V(.32f, .4f, .3f), C(.66f, .56f, .40f), Cloth);
            m.Ball(V(2.55f, F + .37f, .55f), V(.12f, .1f, .12f), C(.62f, .52f, .36f), Cloth);
        }

        private void Entry()
        {
            // Coat hooks with a coat and a scarf, and boots by the door.
            m.Box(V(-1.12f, 1.78f, -1.8f), V(.74f, .11f, .04f), Pale, Wood, .016f);
            for (int i = 0; i < 4; i++) m.Rod(V(-1.4f + i * .19f, 1.78f, -1.79f), V(-1.4f + i * .19f, 1.8f, -1.7f), .017f, Iron, Mottle, 7);
            Color coat = Shade(Dyes[(int)(r.Next() * Dyes.Length) % Dyes.Length], .8f);
            m.Sheet(14, 12, (u, v) => V(-1.4f + (u - .5f) * Mathf.Lerp(.46f, .13f, v * v), .92f + v * .87f,
                    -1.74f + Mathf.Sin(u * Mathf.PI) * .07f * (1f - v * .6f) + Mathf.Sin(u * 16f) * .012f),
                (u, v) => Shade(coat, .9f + .14f * Mathf.Sin(u * 16f + 1f)), Cloth);
            for (int side = -1; side <= 1; side += 2)
                m.Sheet(5, 10, (u, v) => V(-.83f + side * .055f + (u - .5f) * .1f, 1.79f - v * (side < 0 ? .7f : .5f), -1.72f + Mathf.Sin(u * 3f + v * 7f) * .012f),
                    (u, v) => Stripes(blanket, v * 9f), Cloth);
            for (int i = 0; i < 2; i++)
            {
                float x = -1.28f + i * .15f;
                m.Turned(V(x, F, -1.68f), C(.36f, .24f, .18f), Mottle, (0, .3f), (.055f, .3f), (.052f, .1f), (.062f, .05f), (.062f, 0), (0, 0));
                m.Box(V(x, F + .045f, -1.6f), V(.11f, .09f, .17f), C(.36f, .24f, .18f), Mottle, .045f);
            }
            // The bench under the window, with a cushion.
            m.Box(V(-2.05f, F + .4f, -1.68f), V(1.08f, .06f, .32f), Pale, Wood, .024f);
            for (int side = -1; side <= 1; side += 2) m.Box(V(-2.05f + side * .46f, F + .19f, -1.68f), V(.07f, .38f, .28f), Log, Wood, .02f);
            m.Box(V(-2.3f, F + .48f, -1.68f), V(.42f, .1f, .3f), second, Cloth, .05f);
        }

        private void Upstairs()
        {
            // The bed under the slope, its head towards the window wall.
            const float x = -1.475f;
            m.Box(V(x, L + .16f, -.87f), V(.96f, .18f, 1.76f), Log, Wood, .035f);
            m.Box(V(x, L + .31f, -.87f), V(.88f, .15f, 1.68f), Cream, Cloth, .065f);
            m.Box(V(x, L + .5f, -1.74f), V(.98f, .72f, .07f), Pale, Wood, .03f);
            m.Box(V(x, L + .3f, -.02f), V(.98f, .34f, .06f), Pale, Wood, .025f);
            m.Box(V(x, L + .43f, -1.45f), V(.6f, .14f, .34f), C(.94f, .9f, .82f), Cloth, .068f, Quaternion.Euler(-5, 3, 0));
            Color[] patches = { quilt, second, Color.Lerp(quilt, Cream, .55f), Shade(quilt, .7f), Color.Lerp(second, Cream, .4f) };
            int shift = (int)(r.Next() * 5) % 5;
            m.Sheet(36, 48, (u, v) =>
                {
                    float across = (u - .5f) * 1.12f, over = Mathf.Max(0f, Mathf.Abs(across) - .44f);
                    float puff = Mathf.Abs(Mathf.Sin(u * 6f * Mathf.PI) * Mathf.Sin(v * 8f * Mathf.PI)) * .022f;
                    return V(x + Mathf.Clamp(across, -.465f, .465f) + Mathf.Sign(across) * over * .12f,
                        L + .405f - over * 1.7f + puff + Mathf.Sin(u * 5f + v * 9f) * .009f, -1.2f + v * 1.18f);
                },
                (u, v) => patches[((int)(u * 5.999f) * 2 + (int)(v * 7.999f) * 3 + shift) % patches.Length], Cloth, 4f);
            // A crate for the lamp, a chest, a small rug and a picture under the slope.
            m.Box(V(-.72f, L + .21f, -1.7f), V(.3f, .42f, .3f), Vary(Log), Wood, .025f);
            m.Box(V(-.72f, L + .43f, -1.7f), V(.34f, .035f, .34f), Pale, Wood, .012f);
            var (lx, _, lz) = CabinPlan.Lamps[1];
            Lamp(V(lx, L + .448f, lz), .5f);
            m.Box(V(1.05f, L + .19f, -1.65f), V(.58f, .36f, .36f), Vary(Dark, .15f), Wood, .03f);
            m.Turned(V(.76f, L + .37f, -1.65f), Log, Wood, Quaternion.Euler(0, 0, -90), 16, (0, 0), (.18f, 0), (.18f, .58f), (0, .58f));
            foreach (float at in new[] { .84f, 1.26f }) m.Box(V(at, L + .28f, -1.65f), V(.04f, .5f, .39f), Iron, Mottle, .015f);
            m.Sheet(24, 6, (u, v) => V(-.35f + Mathf.Sin(u * 6.2832f) * .5f * v, L + .012f - v * .005f, -.75f + Mathf.Cos(u * 6.2832f) * .62f * v),
                (u, v) => v > .8f ? Color.Lerp(rug, Cream, .5f) : v > .4f ? Shade(second, .9f) : rug, Cloth, 4f);
            Framed(V(-1.5f, 3.62f, -1.8f), .3f, .24f, RoomPaint.Pictures + (int)(r.Next() * 3) % 3);
            Plant(V(0f, 3.795f, -1.82f), .65f);
            for (int i = 0; i < 3; i++)
                m.Box(V(.55f + r.Range(-.02f, .02f), L + .03f + i * .045f, -1.6f), V(.2f, .042f, .26f), Vary(Dyes[(i + 2) % Dyes.Length], .2f), Cloth, .008f,
                    Quaternion.Euler(0, r.Range(-18, 18), 0));
        }
    }
}
