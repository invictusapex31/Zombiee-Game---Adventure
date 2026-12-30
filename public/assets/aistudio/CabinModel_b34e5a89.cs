using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The log cabin of the sketch. Built in sketch coordinates (front towards +z), then mirrored, so
    /// here the front faces -z. One set of meshes serves every cabin.
    /// </summary>
    public sealed class CabinModel
    {
        /// <summary>Lamps, in the cabin's own space.</summary>
        public static readonly Vector3[] Lamps =
        {
            new Vector3(-2.0f, 2.3f, -4.0f), new Vector3(2.2f, 1.7f, -3.6f), new Vector3(-3.2f, 1.7f, -3.4f)
        };

        public Mesh Wood, Stones, Windows, Door;

        /// <summary>Where the door hangs, in the cabin's own space; its mesh is built round this.</summary>
        public static readonly Vector3 Hinge = new Vector3(-.56f, 0f, -2.2f);

        public static CabinModel Make() => new Builder().Build();

        /// <summary>Chimney smoke and lamp glow for one cabin standing at this place.</summary>
        public static void Airs(Vector3 at, Quaternion turn, List<Wisp> smoke, List<Wisp> glow)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = at + turn * new Vector3(-2.1f + i * .26f + Mathf.Sin(i) * .2f, 6.9f + i * .62f, 1.2f);
                smoke.Add(new Wisp { X = p.x, Y = p.y, Z = p.z, Width = .9f + i * .36f, Height = .9f + i * .36f, R = .96f, G = .89f, B = .86f, A = .24f - i * .017f });
            }
            foreach (Vector3 lamp in Lamps)
            {
                Vector3 p = at + turn * (lamp + new Vector3(0, 0, -.3f));
                glow.Add(new Wisp { X = p.x, Y = p.y, Z = p.z, Width = 3.4f, Height = 2.8f, R = 1f, G = .61f, B = .28f, A = .30f });
            }
        }

        private sealed class Builder
        {
            private SolidMesh wood = new SolidMesh();
            private readonly SolidMesh stones = new SolidMesh();
            private readonly SolidMesh windows = new SolidMesh();
            private Lcg r = new Lcg(300);

            private static readonly float[][] Woods =
            {
                new[] { .50f, .36f, .33f }, new[] { .44f, .32f, .32f }, new[] { .55f, .39f, .33f }, new[] { .40f, .30f, .33f }
            };

            private static Color C(float r, float g, float b) => new Color(r, g, b);
            private static Color Mix(Color a, Color b, float t) => Color.LerpUnclamped(a, b, t);

            private Color AnyWood()
            {
                float[] c = Woods[(int)(r.Next() * 4) % 4];
                return C(c[0], c[1], c[2]);
            }

            private static Matrix4x4 Rx(float a) => new Matrix4x4(new Vector4(1, 0, 0, 0),
                new Vector4(0, Mathf.Cos(a), Mathf.Sin(a), 0), new Vector4(0, -Mathf.Sin(a), Mathf.Cos(a), 0), new Vector4(0, 0, 0, 1));

            private static Matrix4x4 Ry(float a) => new Matrix4x4(new Vector4(Mathf.Cos(a), 0, -Mathf.Sin(a), 0),
                new Vector4(0, 1, 0, 0), new Vector4(Mathf.Sin(a), 0, Mathf.Cos(a), 0), new Vector4(0, 0, 0, 1));

            private static Matrix4x4 Rz(float a) => new Matrix4x4(new Vector4(Mathf.Cos(a), Mathf.Sin(a), 0, 0),
                new Vector4(-Mathf.Sin(a), Mathf.Cos(a), 0, 0), new Vector4(0, 0, 1, 0), new Vector4(0, 0, 0, 1));

            private static Matrix4x4 Place(float x, float y, float z, float rx = 0, float ry = 0, float rz = 0) =>
                Matrix4x4.Translate(new Vector3(x, y, z)) * Rx(rx) * Ry(ry) * Rz(rz);

            private Vector3 Wobbled(Vector3 p, float k)
            {
                const float phase = 300 % 7;
                return new Vector3(p.x + k * Mathf.Sin(p.y * 3.1f + p.z * 5), p.y + k * Mathf.Sin(p.x * 4.3f + p.z * 3 + phase),
                    p.z + k * Mathf.Sin(p.x * 2.7f + p.y * 6));
            }

            private static Vector3 Mirror(Vector3 v) => new Vector3(v.x, v.y, -v.z);

            private void Put(SolidMesh into, Matrix4x4 at, Vector3 p, Vector3 n, Color color, Vector2 uv) =>
                into.Add(Mirror(at.MultiplyPoint3x4(p)), Mirror(at.MultiplyVector(n)).normalized, color, uv);

            private void Log(float length, float radius, Color color, float x, float y, float z, float ry, float? upright = null)
            {
                const int around = 14, along = 10;
                float top = radius * r.Range(.9f, 1.02f), bottom = radius * r.Range(.98f, 1.1f), o = r.Next();
                float tiltZ = r.Range(-.006f, .006f);
                if (upright.HasValue) tiltZ = upright.Value;
                Matrix4x4 at = Place(x, y, z, 0, ry, tiltZ);
                Matrix4x4 lie = Rz(Mathf.PI / 2);
                int start = wood.Vertices;
                for (int j = 0; j <= along; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around, b = j / (float)along, angle = a * Mathf.PI * 2;
                    float ra = Mathf.Lerp(bottom, top, b);
                    var p = new Vector3(ra * Mathf.Sin(angle), (b - .5f) * length, ra * Mathf.Cos(angle));
                    var n = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                    Put(wood, at, lie.MultiplyPoint3x4(Wobbled(p, .018f)), lie.MultiplyVector(n), color, new Vector2(b * length / 5 + o, a + o));
                }
                for (int j = 0; j < along; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = start + j * (around + 1) + i, b = a + around + 1;
                    wood.Triangle(a, b, a + 1);
                    wood.Triangle(a + 1, b, b + 1);
                }
                for (int end = -1; end <= 1; end += 2)
                {
                    float ra = end > 0 ? top : bottom;
                    var n = lie.MultiplyVector(new Vector3(0, end, 0));
                    int centre = wood.Vertices;
                    Put(wood, at, lie.MultiplyPoint3x4(new Vector3(0, end * length / 2, 0)), n, color * .8f, new Vector2(o, o));
                    for (int i = 0; i <= around; i++)
                    {
                        float angle = i / (float)around * Mathf.PI * 2;
                        var p = new Vector3(ra * Mathf.Sin(angle), end * length / 2, ra * Mathf.Cos(angle));
                        Put(wood, at, lie.MultiplyPoint3x4(Wobbled(p, .018f)), n, color, new Vector2(o + p.x, o + p.z));
                        if (i > 0) wood.Triangle(centre, centre + i, centre + i + 1);
                    }
                }
            }

            /// <summary>A log along x with gaps left in it, for the door and the windows.</summary>
            private void Cut(float length, float radius, Color color, float y, float z, params (float from, float to)[] gaps)
            {
                float start = -length / 2;
                foreach ((float from, float to) in gaps)
                {
                    Log(from - start, radius, color, (from + start) / 2, y, z, 0, 0f);
                    start = to;
                }
                Log(length / 2 - start, radius, color, (length / 2 + start) / 2, y, z, 0, 0f);
            }

            private void Plank(float w, float h, float d, Color color, float x, float y, float z, float rx = 0, float ry = 0, float rz = 0)
            {
                Matrix4x4 at = Place(x, y, z, rx, ry, rz);
                var half = new Vector3(w, h, d) * .5f;
                for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int ua = axis == 0 ? 2 : 0, va = axis == 1 ? 2 : 1;
                    int nu = ua == 0 ? 8 : ua == 2 ? 2 : 1, nv = va == 2 ? 2 : 1;
                    var n = Vector3.zero;
                    n[axis] = side;
                    int start = wood.Vertices;
                    for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        var p = Vector3.zero;
                        p[axis] = side * half[axis];
                        p[ua] = (i / (float)nu - .5f) * 2 * half[ua];
                        p[va] = (j / (float)nv - .5f) * 2 * half[va];
                        Put(wood, at, Wobbled(p, .014f), n, color, new Vector2(i / (float)nu, j / (float)nv));
                    }
                    for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a = start + j * (nu + 1) + i, b = a + nu + 1;
                        wood.Triangle(a, b, a + 1);
                        wood.Triangle(a + 1, b, b + 1);
                    }
                }
            }

            private void Window(float x, float y, float z, float w, float h)
            {
                int start = windows.Vertices;
                for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= 1; i++)
                    windows.Add(Mirror(new Vector3(x + (i - .5f) * w, y + (j - .5f) * h, z)), Vector3.back, Color.white, new Vector2(i, j));
                windows.Triangle(start, start + 2, start + 1);
                windows.Triangle(start + 1, start + 2, start + 3);
                Color frame = C(.34f, .24f, .28f);
                for (int q = -1; q <= 1; q += 2)
                {
                    Plank(w + .26f, .12f, .12f, frame, x, y + q * h / 2, z + .03f);
                    Plank(.12f, h + .1f, .12f, frame, x + q * w / 2, y, z + .03f);
                }
                Plank(.05f, h, .06f, frame, x, y, z + .02f);
                Plank(w, .05f, .06f, frame, x, y + .05f, z + .02f);
                Plank(w + .3f, .2f, .24f, C(.36f, .27f, .29f), x, y - h / 2 - .18f, z + .14f);
            }

            public CabinModel Build()
            {
                const float side = Mathf.PI / 2;
                for (int i = 0; i < 10; i++)
                {
                    float y = .3f + i * .29f;
                    float length = 6.7f + r.Range(-.15f, .25f);
                    if (y > 1.1f && y < 2.15f) Cut(length, .165f, AnyWood(), y, 2.1f, (-2.49f, -1.41f), (-.66f, .66f), (1.41f, 2.49f));
                    else if (y < 2.32f) Cut(length, .165f, AnyWood(), y, 2.1f, (-.66f, .66f));
                    else Log(length, .165f, AnyWood(), 0, y, 2.1f, 0);
                    Log(4.9f + r.Range(-.1f, .2f), .165f, AnyWood(), -3, y + .14f, 0, side);
                    Log(4.9f + r.Range(-.1f, .2f), .165f, AnyWood(), 3, y + .14f, 0, side);
                    Log(6.7f, .165f, AnyWood(), 0, y, -2.1f, 0);
                }
                for (int i = 0; i < 8; i++)
                {
                    float w = 5.9f * (1 - i / 8.4f);
                    float high = 3.2f + i * .29f;
                    if (high > 3.75f && high < 4.75f) Cut(w, .16f, AnyWood(), high, 2.1f, (-.44f, .44f));
                    else Log(w, .16f, AnyWood(), 0, high, 2.1f, 0);
                    Log(w, .16f, AnyWood(), 0, 3.2f + i * .29f, -2.1f, 0);
                }

                // Shingle roof, uneven and mossy.
                for (int sd = -1; sd <= 1; sd += 2)
                for (int row = 0; row < 11; row++)
                {
                    float z = -3;
                    while (z < 3)
                    {
                        float w = r.Range(.24f, .52f), q = row / 10.5f;
                        float px = sd * (3.75f - q * 3.75f), py = 2.72f + q * 3.05f;
                        bool moss = Mathf.Sin(z * 1.9f + row * .7f + sd) + Mathf.Sin(row * .9f + z * .6f) > .75f;
                        Color c = moss
                            ? Mix(C(.20f, .36f, .30f), C(.34f, .44f, .26f), r.Next())
                            : Mix(C(.27f, .23f, .34f), C(.42f, .31f, .37f), r.Next());
                        float jitter = r.Range(-.02f, .03f);
                        Plank(.62f, .07f, w * .96f, c, px, py + jitter, z + w / 2, 0, r.Range(-.05f, .05f), -sd * (.68f + r.Range(-.05f, .05f)));
                        z += w;
                    }
                }
                Plank(.2f, .2f, 6.3f, C(.34f, .25f, .31f), 0, 5.83f, 0);
                for (int sd = -1; sd <= 1; sd += 2)
                    Plank(5.05f, .24f, .12f, C(.42f, .30f, .32f), sd * 1.93f, 4.2f, 3.03f, 0, 0, -sd * .68f);

                // Porch.
                for (int i = 0; i < 13; i++) Plank(.5f, .1f, 1.9f, AnyWood(), -3.05f + i * .51f, .12f + r.Range(-.01f, .02f), 3.15f);
                foreach (float px in new[] { -3.1f, -1.15f, 1.15f, 3.1f })
                    Log(2.6f, .085f, C(.44f, .32f, .32f), px, 1.42f, 3.95f, 0, Mathf.PI / 2 + r.Range(-.02f, .02f));
                for (int row = 0; row < 4; row++)
                {
                    float x = -3.6f;
                    while (x < 3.55f)
                    {
                        float w = r.Range(.26f, .5f);
                        Color c = r.Next() < .25f ? C(.24f, .36f, .29f) : Mix(C(.28f, .23f, .34f), C(.40f, .30f, .36f), r.Next());
                        Plank(w * .96f, .06f, .62f, c, x + w / 2, 3.02f - row * .13f + r.Range(-.01f, .01f), 2.55f + row * .47f, .27f, 0, r.Range(-.03f, .03f));
                        x += w;
                    }
                }
                Log(6.5f, .08f, C(.42f, .3f, .31f), 0, 2.68f, 3.95f, 0);
                foreach ((float a, float b) in new[] { (-3.1f, -1.15f), (1.15f, 3.1f) })
                {
                    Log(b - a, .05f, C(.42f, .3f, .31f), (a + b) / 2, .95f, 3.95f, 0);
                    for (int k = 0; k < 5; k++) Log(.8f, .035f, C(.40f, .3f, .32f), a + .2f + k * .39f, .55f, 3.95f, 0, Mathf.PI / 2);
                }
                Plank(1.7f, .13f, .42f, C(.44f, .33f, .34f), 0, -.02f, 4.35f);
                Plank(1.9f, .13f, .42f, C(.40f, .31f, .34f), 0, -.2f, 4.75f);
                // Foundation, so that a cabin on a slope does not hang in the air.
                Plank(6.4f, 1.4f, 4.4f, C(.30f, .26f, .32f), 0, -.6f, 0);
                // More steps below, for a cabin whose front hangs over falling ground.
                for (int i = 0; i < 3; i++)
                    Plank(1.9f, .13f, .42f, C(.40f, .31f, .34f), 0, -.38f - i * .18f, 5.15f + i * .4f);

                // Door and windows.
                // The door hangs on its own, round its hinge (sketch coordinates: the front is +z).
                SolidMesh house = wood;
                wood = new SolidMesh();
                for (int i = 0; i < 4; i++)
                    Plank(.275f, 2.07f, .09f, Mix(C(.24f, .34f, .40f), C(.30f, .42f, .44f), r.Next()), .14f + i * .28f, 1.2f, 0f);
                for (int face = -1; face <= 1; face += 2)
                {
                    Plank(1.04f, .09f, .04f, C(.34f, .26f, .30f), .56f, .55f, face * .06f);
                    Plank(1.04f, .09f, .04f, C(.34f, .26f, .30f), .56f, 1.85f, face * .06f);
                    Plank(.06f, .14f, .07f, C(.20f, .17f, .20f), .98f, 1.15f, face * .08f);
                }
                Mesh door = wood.Build();
                wood = house;
                Plank(1.4f, .14f, .16f, C(.36f, .26f, .28f), 0, 2.3f, 2.32f);
                for (int q = -1; q <= 1; q += 2) Plank(.14f, 2.2f, .16f, C(.36f, .26f, .28f), q * .65f, 1.2f, 2.32f);
                Window(-1.95f, 1.6f, 2.3f, 1.0f, .95f);
                Window(1.95f, 1.6f, 2.3f, 1.0f, .95f);
                Window(0, 4.25f, 2.3f, .8f, .8f);

                // Chimney.
                var s = new Lcg(88);
                for (int i = 0; i < 8; i++)
                for (int k = 0; k < 3; k++)
                {
                    Color c = Mix(C(.38f, .36f, .46f), C(.52f, .46f, .50f), s.Next());
                    stones.Boulder(new Rock
                    {
                        X = -1.9f + (k - 1) * .27f + s.Range(-.03f, .03f), Y = 4.1f + i * .33f, Z = 1.0f - s.Range(-.05f, .12f),
                        Sx = .21f, Sy = .19f, Sz = .34f, R = c.r, G = c.g, B = c.b
                    }, 2);
                }
                return new CabinModel { Wood = wood.Build(), Stones = stones.Build(), Windows = windows.Build(), Door = door };
            }
        }
    }
}
