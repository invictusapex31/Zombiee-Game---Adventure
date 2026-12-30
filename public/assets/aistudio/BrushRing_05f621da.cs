using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>A white circle lying on the land where the brush is.</summary>
    internal sealed class BrushRing
    {
        private const int Points = 96;
        private readonly Mesh mesh = new Mesh();
        private readonly Vector3[] points = new Vector3[Points * 2];
        private readonly GameObject shown;

        public BrushRing()
        {
            var triangles = new int[Points * 6];
            for (int i = 0; i < Points; i++)
            {
                int a = i * 2, b = (i + 1) % Points * 2;
                new[] { a, a + 1, b, b, a + 1, b + 1 }.CopyTo(triangles, i * 6);
            }
            mesh.vertices = points;
            mesh.triangles = triangles;
            mesh.MarkDynamic();
            shown = Kit.Show(null, "Brush ring", mesh, new Material(Resources.Load<Shader>("Ring")));
        }

        public void Hide() => shown.SetActive(false);

        public void Show(WorldData world, Vector3 at, float radius, float thickness)
        {
            shown.SetActive(true);
            for (int i = 0; i < Points; i++)
            {
                float a = i * Mathf.PI * 2 / Points, x = Mathf.Sin(a), z = Mathf.Cos(a);
                for (int side = 0; side < 2; side++)
                {
                    float r = radius + (side == 0 ? -thickness : thickness);
                    float px = at.x + x * r, pz = at.z + z * r;
                    points[i * 2 + side] = new Vector3(px, Mathf.Max(world.Height(px, pz), WorldData.WaterLevel) + .25f, pz);
                }
            }
            mesh.vertices = points;
            mesh.RecalculateBounds();
        }
    }
}
