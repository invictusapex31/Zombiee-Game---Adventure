using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>The inside of one near cabin on stage: room, fire, lamp glows and dust in the light.</summary>
    internal sealed class RoomView
    {
        private readonly GameObject root;
        private readonly Renderer room, flames;
        private readonly GameObject fireGlow, lamp0, lamp1;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly List<Mesh> made = new List<Mesh>();

        public RoomView(Kit kit, Transform parent, Vector3 at, Quaternion turn, int seed)
        {
            root = new GameObject("Room");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(at, turn);
            room = Part("Inside", kit.Room(seed), kit.Indoor).GetComponent<Renderer>();
            flames = Part("Fire", Flames(), kit.Flame).GetComponent<Renderer>();
            fireGlow = Part("Fire glow", Meshes.Wisps(new[] { Glow(-2.3f, .55f, .75f, 1.5f, .22f), Glow(-2.3f, .4f, .75f, .7f, .28f) }), kit.Glow);
            var (x0, y0, z0) = CabinPlan.Lamps[0];
            var (x1, y1, z1) = CabinPlan.Lamps[1];
            lamp0 = Part("Lamp glow", Meshes.Wisps(new[] { Glow(x0, y0, z0, .75f, .26f) }), kit.Glow);
            lamp1 = Part("Lamp glow", Meshes.Wisps(new[] { Glow(x1, y1, z1, .75f, .26f) }), kit.Glow);

            var motes = new List<Wisp>();
            var r = new Lcg(seed + 3);
            for (int i = 0; i < 90; i++)
            {
                // Most of them where the windows and the fire light them.
                bool fire = i % 3 == 0;
                float x = fire ? r.Range(-2.2f, -.6f) : r.Range(-1f, 1f) * .7f + (i % 2 == 0 ? -1.8f : 1.8f);
                float z = fire ? r.Range(0f, 1.6f) : r.Range(-1.7f, -.2f);
                float size = r.Range(.008f, .02f);
                motes.Add(new Wisp { X = x, Y = r.Range(.4f, 2.3f), Z = z, Width = size, Height = size, R = 1f, G = .86f, B = .66f, A = r.Range(.25f, .6f) });
            }
            Part("Dust", Meshes.Wisps(motes), kit.Speck);
        }

        private static Wisp Glow(float x, float y, float z, float size, float strength) =>
            new Wisp { X = x, Y = y, Z = z, Width = size, Height = size, R = 1f, G = .55f, B = .22f, A = strength };

        private GameObject Part(string name, Mesh mesh, Material material)
        {
            made.Add(mesh);
            return Kit.Show(root.transform, name, mesh, material);
        }

        /// <summary>A few crossed cards over the logs in the hearth.</summary>
        private static Mesh Flames()
        {
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cards = new List<Vector2>();
            var indices = new List<int>();
            var at = new (float x, float z, float yaw, float w, float h)[]
            {
                (-2.5f, .75f, 90, .72f, .62f), (-2.56f, .6f, 55, .4f, .48f), (-2.54f, .9f, 125, .42f, .5f), (-2.46f, .76f, 90, .34f, .34f),
                (-2.52f, .75f, 0, .34f, .46f)
            };
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 side = Quaternion.Euler(0, at[i].yaw, 0) * Vector3.right * at[i].w * .5f;
                var foot = new Vector3(at[i].x, CabinPlan.Floor + .15f, at[i].z);
                int n = points.Count;
                points.Add(foot - side);
                points.Add(foot - side + Vector3.up * at[i].h);
                points.Add(foot + side + Vector3.up * at[i].h);
                points.Add(foot + side);
                uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
                for (int k = 0; k < 4; k++) cards.Add(new Vector2(i * 7.3f, 0));
                indices.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, cards);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Show(CabinState state)
        {
            block.SetFloat("_Lamp0", state.LampOn[0] ? 1f : 0f);
            block.SetFloat("_Lamp1", state.LampOn[1] ? 1f : 0f);
            block.SetFloat("_Flare", state.Fire);
            room.SetPropertyBlock(block);
            flames.SetPropertyBlock(block);
            lamp0.SetActive(state.LampOn[0]);
            lamp1.SetActive(state.LampOn[1]);
            fireGlow.transform.localScale = Vector3.one;
        }

        public void Discard()
        {
            foreach (Mesh mesh in made) Object.Destroy(mesh);
            Object.Destroy(root);
        }
    }
}
