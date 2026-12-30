using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;

namespace Wildbrush.Showcase
{
    /// <summary>
    /// The scene of the approved picture, rebuilt from Reference/sketch/g.js: the fixed test world the
    /// look is judged in. Positions are written in the sketch's coordinates (z negated in this world).
    /// </summary>
    public sealed class Showcase : ILand
    {
        private Lcg random = new Lcg(991);

        private float R() => random.Next();
        private float Rr(float a, float b) => random.Range(a, b);

        private static Vector2 River(float z) =>
            new Vector2(8.6f + 3.2f * Mathf.Sin(z * .06f + .3f) - Mathf.Max(0, -z - 18) * .16f, 4.2f + Mathf.Max(0, -z) * .055f);

        private static float Ss(float x, float from, float to) => Noise.Smooth(from, to, x);

        /// <summary>The ground, in sketch coordinates.</summary>
        private static float Hy(float x, float z)
        {
            float h = Mathf.Sin(x * .13f + 1) * Mathf.Cos(z * .11f) * .7f + Mathf.Sin(x * .05f - z * .07f) * .9f +
                      .35f * Mathf.Sin(x * .45f + z * .3f) * Mathf.Sin(z * .38f);
            h *= .3f + .7f * Ss(new Vector2(x + 3, z + 15).magnitude, 5, 16);
            h += Ss(-x, 14, 60) * 7 + Ss(x, 30, 80) * 9;
            h -= Ss(x, 1.5f, 6) * (1 - Ss(z, -22, -6)) * 0 + Ss(x, 1.5f, 6) * Ss(z, -22, -6) * .75f;
            Vector2 river = River(z);
            float d = Mathf.Abs(x - river.x) / river.y;
            return Mathf.Lerp(-1.7f, h, Ss(d, .8f, 1.35f));
        }

        public float Height(float x, float z) => Hy(x, -z);

        private static bool Free(float x, float z, float k = 1.18f)
        {
            Vector2 river = River(z);
            return Mathf.Abs(x - river.x) > river.y * k && !(x > -8.6f && x < 3.4f && z < -12.2f && z > -20);
        }

        /// <summary>Build everything under a new object and point the camera as the sketch did.</summary>
        public static void Open(Kit kit, Camera camera) => new Showcase().Build(kit, camera);

        private void Build(Kit kit, Camera camera)
        {
            Transform root = new GameObject("Showcase").transform;
            var ground = new Mesh();
            Meshes.Terrain(ground, this, -130, -20, 260, 240, .85f);
            Kit.Show(root, "Ground", ground, kit.Ground);
            Kit.Show(root, "Water", Meshes.Sheet(-130, -20, 130, 220, -.78f), kit.Water);

            Trees(kit, root);
            Undergrowth(kit, root);
            Rocks(kit, root);

            var at = new Vector3(-2.6f, Hy(-2.6f, -16) - .05f, 16);
            Quaternion turn = Quaternion.Euler(0, -.24f * Mathf.Rad2Deg, 0);
            kit.ShowCabin(root, at, turn);
            kit.Light(new[] { (at, turn) }, at);
            Airs(kit, root, at, turn);

            camera.fieldOfView = 56;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 1500;
            camera.transform.position = new Vector3(.7f, Hy(.7f, 5.6f) + 2.15f, -5.6f);
            camera.transform.LookAt(new Vector3(1.7f, 3.0f, 18));
        }

        private void Trees(Kit kit, Transform root)
        {
            var spots = new List<(float x, float z, float h, int k)>
            {
                (-10.2f, -3.2f, 17, 1), (-13.5f, -8, 20, 2), (-7.9f, -10.5f, 15, 3), (11.2f, -1.6f, 18.5f, 3),
                (17.2f, -7, 21, 2), (20, -13, 19, 0), (-17, -14, 22, 0)
            };
            float Fbm(float x, float z) => .5f + .3f * Mathf.Sin(x * .21f + z * .09f) + .3f * Mathf.Sin(z * .17f - x * .08f + 2);
            for (int tries = 0; spots.Count < 520 && tries < 40000; tries++)
            {
                float z = -14 - Mathf.Pow(R(), 1.35f) * 150, x = Rr(-1, 1) * (16 + -z * .95f);
                Vector2 river = River(z);
                if (Mathf.Abs(x - river.x) < river.y * 1.4f) continue;
                if (x > -13 && x < 8 && z > -31) continue;
                if (z > -60 && Fbm(x, z) < .45f) continue;
                if (spots.Exists(q => new Vector2(q.x - x, q.z - z).magnitude < 2.6f)) continue;
                float h = Rr(10, 21) * (R() < .18f ? .5f : 1);
                int look = (int)(R() * Textures.PineLooks);
                spots.Add((x, z, h, look));
            }
            spots.Sort((a, b) => b.z.CompareTo(a.z)); // near ones first, so far ones are culled by depth
            var cards = new CardMesh();
            var tops = new CardMesh();
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                Plant p = Plant.At(PlantKind.Pine, s.k, s.x, Hy(s.x, s.z) - .25f, -s.z, s.h * .417f * Rr(.9f, 1.15f), s.h);
                p.R = Rr(.85f, 1.1f);
                p.G = Rr(.9f, 1.12f);
                p.B = Rr(.9f, 1.08f);
                p.Id = i;
                cards.Tree(p, -10);
                tops.TreeTop(p, -10);
            }
            Show(cards, root, "Pines", kit.Tree);
            Show(tops, root, "Pine tops", kit.TreeTop);
        }

        private static void Show(CardMesh cards, Transform root, string name, Material material)
        {
            var mesh = new Mesh();
            cards.Apply(mesh);
            Kit.Show(root, name, mesh, material);
        }

        private void Undergrowth(Kit kit, Transform root)
        {
            var all = new List<Plant>();
            long id = 0;
            void Add(PlantKind kind, int look, float x, float z, float w, float h, float r = 1, float g = 1, float b = 1, float yaw = 0)
            {
                Plant p = Plant.At(kind, look, x, Hy(x, z) - .06f, -z, w, h);
                p.R = r;
                p.G = g;
                p.B = b;
                p.Yaw = yaw;
                p.Id = id++;
                all.Add(p);
            }

            random = new Lcg(31);
            for (int look = 0; look < Textures.GrassLooks; look++)
                for (int n = 0, t = 0; n < 3600 && t < 32400; t++)
                {
                    float z = 4.4f - Mathf.Pow(R(), 1.8f) * 52, x = Rr(-1, 1) * (5 + (4.4f - z) * 1.0f);
                    if (!Free(x, z)) continue;
                    float patch = .5f + .5f * Mathf.Sin(x * .5f + Mathf.Cos(z * .6f) * 2) * Mathf.Cos(z * .45f + x * .1f);
                    if (R() > .25f + patch) continue;
                    float h = (.22f + .62f * patch) * Rr(.65f, 1.25f) * (Mathf.Abs(x + 1) < 2.4f && z > -12 ? .55f : 1);
                    float width = Rr(.9f, 1.7f);
                    Add(PlantKind.Grass, look, x, z, width, h, yaw: Rr(-.5f, .5f));
                    n++;
                }

            Vector3 red = new Vector3(1, 1, 1);
            void Bush(int look, float x, float z, float w, float h, float r = 1, float g = 1, float b = 1) =>
                Add(PlantKind.Bush, look, x, z, w, h, r, g, b);
            Bush(0, 13.2f, -8.6f, 2.4f, 1.6f, .95f, .95f, red.z);
            Bush(0, -8.2f, -7.6f, 1.9f, 1.4f);
            Bush(0, 3.3f, -10.4f, 1.8f, 1.2f);
            Bush(0, -12, -13, 3, 2.1f);
            Bush(0, 3.9f, -3.9f, 1.2f, .8f);
            Bush(1, -6.3f, -3.3f, 2.6f, 1.7f, .8f, .85f, .95f);
            Bush(1, 4.9f, -9, 2.2f, 1.4f);
            Bush(1, -9.7f, -12.6f, 2.6f, 1.8f);
            Bush(1, 4.4f, -15.2f, 2.1f, 1.5f);
            Bush(1, -7.9f, -12.3f, 1.7f, 1.1f);
            Bush(1, 17, -3.4f, 3, 2.1f, .6f, .7f, .9f);
            Bush(1, 19, -9, 3.4f, 2.4f);
            Bush(2, -10.6f, -10, 2.6f, 1.7f);
            Bush(2, 7.0f, -19, 2.6f, 1.8f);
            Bush(2, -15, -20, 3.6f, 2.4f);

            random = new Lcg(71);
            for (int look = 0; look < Textures.FernLooks; look++)
                for (int n = 0, t = 0; n < 130 && t < 1170; t++)
                {
                    float z = 1.6f - Mathf.Pow(R(), 1.2f) * 30, x = Rr(-1, 1) * (5 + (4 - z) * .9f);
                    if (!Free(x, z, 1.25f) || (Mathf.Abs(x + .6f) < 2.2f && z > -12)) continue;
                    float h = Rr(.5f, 1.05f);
                    float r = Rr(.75f, 1.1f), g = Rr(.8f, 1.1f), b = Rr(.85f, 1.1f);
                    Add(PlantKind.Fern, look, x, z, h * 1.8f, h, r, g, b);
                    n++;
                }

            random = new Lcg(17);
            for (int n = 0, t = 0; n < 70 && t < 630; t++)
            {
                float z = .6f - R() * 16, x = Rr(-7, 6);
                if (!Free(x, z, 1.25f) || Mathf.Sin(x * 1.1f + z * .7f) < .25f) continue;
                float h = Rr(.45f, .8f);
                Add(PlantKind.Flower, 0, x, z, h, h);
                n++;
            }

            all.Sort((a, b) => a.Z.CompareTo(b.Z));
            var cards = new CardMesh();
            foreach (Plant p in all) cards.Plant(p, -10);
            Show(cards, root, "Undergrowth", kit.Plant);
        }

        private void Rocks(Kit kit, Transform root)
        {
            var stones = new SolidMesh();
            var list = new (float x, float z, float a, float b)[]
            {
                (-14.5f, -11, 3.0f, 2.2f), (-11.6f, -8.7f, 1.3f, .9f), (4.4f, -6.4f, .7f, .5f), (5.7f, -7.2f, 1.2f, .75f),
                (5.2f, -11, .9f, .55f), (17.5f, -11.5f, 1.7f, 1.2f), (21, -17, 3.0f, 2.2f), (15.2f, -7.4f, 1.1f, .7f),
                (12.6f, -19, 1.3f, .7f), (8.6f, -10.5f, .55f, .35f), (9.6f, -14, .7f, .4f), (-5.3f, -6.5f, .55f, .35f)
            };
            foreach (var q in list)
                stones.Boulder(new Rock
                {
                    X = q.x, Y = Mathf.Max(Hy(q.x, q.z), -.8f) + q.b * .12f, Z = -q.z, Sx = q.a, Sy = q.b, Sz = q.a * .8f,
                    R = .44f, G = .40f, B = .50f
                });
            Kit.Show(root, "Rocks", stones.Build(), kit.Stone);
        }

        private void Airs(Kit kit, Transform root, Vector3 cabin, Quaternion turn)
        {
            var mist = new List<Wisp>();
            var glow = new List<Wisp>();
            var specks = new List<Wisp>();
            var rays = new List<Wisp>();
            random = new Lcg(77);
            for (int i = 0; i < 64; i++)
            {
                float z = Rr(-75, -17), x = Rr(-1, 1) * (8 - z * .7f);
                bool warm = x < z * .12f;
                float y = Hy(x, z) + Rr(.2f, 2.2f), w = Rr(12, 26), h = Rr(2, 5.5f);
                mist.Add(new Wisp { X = x, Y = y, Z = -z, Width = w, Height = h, R = warm ? .97f : .56f, G = warm ? .80f : .87f, B = warm ? .72f : .90f, A = Rr(.10f, .26f) });
            }
            for (int i = 0; i < 7; i++)
            {
                float x = Rr(8, 14), z = Rr(-30, -11);
                float w = Rr(7, 13), h = Rr(.8f, 1.6f);
                mist.Add(new Wisp { X = x, Y = -.3f, Z = -z, Width = w, Height = h, R = .72f, G = .94f, B = .94f, A = .22f });
            }
            CabinModel.Airs(cabin, turn, mist, glow);
            random = new Lcg(12);
            for (int i = 0; i < 13; i++)
            {
                float w = Rr(.7f, 2.8f), a = Rr(.07f, .17f), x = -15 + i * 1.55f + Rr(-.5f, .5f), z = Rr(-22, -9);
                rays.Add(new Wisp { X = x, Y = 6.2f, Z = -z, Width = w, Height = 24, R = 1, G = .78f, B = .58f, A = a });
            }
            for (int i = 0; i < 70; i++)
            {
                float a = Rr(.03f, .075f), x = Rr(-9, 9), y = Rr(.4f, 5.5f), z = Rr(-14, 1);
                bool warm = i % 3 != 0;
                specks.Add(new Wisp { X = x, Y = y, Z = -z, Width = a, Height = a, R = warm ? 1 : .79f, G = warm ? .93f : .98f, B = warm ? .80f : 1, A = .85f });
            }
            Kit.Show(root, "Mist", Meshes.Wisps(mist), kit.Mist);
            Kit.Show(root, "Glow", Meshes.Wisps(glow), kit.Glow);
            Kit.Show(root, "Rays", Meshes.Wisps(rays, .62f), kit.Ray);
            Kit.Show(root, "Specks", Meshes.Wisps(specks), kit.Speck);
        }
    }
}
