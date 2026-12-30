using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;

namespace Wildbrush.Scenery
{
    public static class Meshes
    {
        /// <summary>The ground over a rectangle, one vertex every <paramref name="step"/> metres.</summary>
        public static void Terrain(Mesh mesh, ILand land, float x0, float z0, float width, float depth, float step)
        {
            int nx = Mathf.CeilToInt(width / step), nz = Mathf.CeilToInt(depth / step);
            var points = new Vector3[(nx + 1) * (nz + 1)];
            var normals = new Vector3[points.Length];
            var shape = new Vector2[points.Length];
            // Heights with a margin, so slopes and crests run on across patch seams.
            const int m = 3;
            float sx = width / nx, sz = depth / nz;
            int wide = nx + 1 + 2 * m;
            var high = new float[wide * (nz + 1 + 2 * m)];
            for (int z = -m; z <= nz + m; z++)
            for (int x = -m; x <= nx + m; x++)
                high[(z + m) * wide + x + m] = land.Height(x0 + sx * x, z0 + sz * z);
            for (int z = 0, i = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++, i++)
            {
                int at = (z + m) * wide + x + m;
                float y = high[at];
                points[i] = new Vector3(x0 + sx * x, y, z0 + sz * z);
                normals[i] = new Vector3((high[at - 1] - high[at + 1]) / (2 * sx), 1f, (high[at - wide] - high[at + wide]) / (2 * sz)).normalized;
                // How far this spot stands above the ground around it: positive on a crest.
                shape[i] = new Vector2(y - .25f * (high[at - m] + high[at + m] + high[at - m * wide] + high[at + m * wide]), 0);
            }
            var indices = new int[nx * nz * 6];
            for (int z = 0, i = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + nx + 1;
                indices[i++] = a;
                indices[i++] = b;
                indices[i++] = a + 1;
                indices[i++] = a + 1;
                indices[i++] = b;
                indices[i++] = b + 1;
            }
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.uv = shape;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
        }

        /// <summary>A flat sheet at height y.</summary>
        public static Mesh Sheet(float x0, float z0, float x1, float z1, float y)
        {
            var mesh = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0)
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Soft see-through cards facing the eye.</summary>
        public static Mesh Wisps(IReadOnlyList<Wisp> wisps, float lean = 0f)
        {
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var offsets = new List<Vector2>();
            var indices = new List<int>();
            var bounds = new Bounds();
            for (int i = 0; i < wisps.Count; i++)
            {
                Wisp w = wisps[i];
                var centre = new Vector3(w.X, w.Y, w.Z);
                float turn = lean == 0 ? 0 : lean + (i % 13) * .018f, c = Mathf.Cos(turn), s = Mathf.Sin(turn);
                int n = points.Count;
                for (int k = 0; k < 4; k++)
                {
                    float u = k == 2 || k == 3 ? 1 : 0, v = k == 1 || k == 2 ? 1 : 0;
                    float ox = (u - .5f) * w.Width, oy = (v - .5f) * w.Height;
                    points.Add(centre);
                    colors.Add(new Color(w.R, w.G, w.B, w.A));
                    uvs.Add(new Vector2(u, v));
                    offsets.Add(new Vector2(ox * c - oy * s, ox * s + oy * c));
                }
                indices.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                var box = new Bounds(centre, Vector3.one * Mathf.Max(w.Width, w.Height));
                if (i == 0) bounds = box;
                else bounds.Encapsulate(box);
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, offsets);
            mesh.SetTriangles(indices, 0, false);
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
