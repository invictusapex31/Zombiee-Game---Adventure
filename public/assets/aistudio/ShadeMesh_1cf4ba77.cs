using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;

namespace Wildbrush.Scenery
{
    /// <summary>Soft blobs of shade lying on the land, many in one mesh, cast away from the sun.</summary>
    public sealed class ShadeMesh
    {
        // Away from the sun, along the ground (the sun stands towards -x, a little ahead).
        private static readonly Vector3 Away = new Vector3(.95f, 0f, -.31f);

        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> indices = new List<int>();

        public void Clear()
        {
            points.Clear();
            uvs.Clear();
            indices.Clear();
        }

        /// <summary>A blob <paramref name="radius"/> wide beside a thing standing at (x, z).</summary>
        public void Add(ILand land, float x, float z, float radius)
        {
            Vector3 along = Away * (radius * 1.5f), across = new Vector3(-Away.z, 0f, Away.x) * radius;
            var centre = new Vector3(x, 0f, z) + Away * (radius * .8f);
            int n = points.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i == 2 || i == 3 ? 1f : -1f, v = i == 1 || i == 2 ? 1f : -1f;
                Vector3 p = centre + along * u + across * v;
                p.y = land.Height(p.x, p.z) + .12f;
                points.Add(p);
                uvs.Add(new Vector2(u * .5f + .5f, v * .5f + .5f));
            }
            indices.Add(n);
            indices.Add(n + 1);
            indices.Add(n + 2);
            indices.Add(n);
            indices.Add(n + 2);
            indices.Add(n + 3);
        }

        public void Apply(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
        }
    }
}
