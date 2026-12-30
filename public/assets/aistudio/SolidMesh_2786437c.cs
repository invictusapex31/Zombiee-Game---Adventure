using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;

namespace Wildbrush.Scenery
{
    /// <summary>Logs, planks and boulders, gathered into one mesh.</summary>
    public sealed class SolidMesh
    {
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> indices = new List<int>();

        public int Vertices => points.Count;

        public void Add(Vector3 point, Vector3 normal, Color color, Vector2 uv)
        {
            points.Add(point);
            normals.Add(normal);
            colors.Add(color);
            uvs.Add(uv);
        }

        public void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        public Mesh Build()
        {
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A lumpy, box-like boulder (the sketch's stone()).</summary>
        public void Boulder(in Rock rock, int detail = 3)
        {
            (Vector3[] sphere, int[] faces) = Sphere(detail);
            float k = rock.X * 3.1f + rock.Z * 1.7f + rock.Y;
            var shaped = new Vector3[sphere.Length];
            for (int i = 0; i < sphere.Length; i++)
            {
                Vector3 p = sphere[i];
                float v = 1 + .16f * Mathf.Sin(p.x * 2.6f + k) + .13f * Mathf.Sin(p.y * 3.3f + k * 2) +
                          .10f * Mathf.Sin(p.z * 4.1f + p.x * 2 + k);
                float f = Mathf.Min(1, .86f / Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y) * 1.05f, Mathf.Abs(p.z), .5f));
                shaped[i] = p * (v * f);
            }
            var bent = new Vector3[sphere.Length];
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 n = Vector3.Cross(shaped[faces[i + 1]] - shaped[faces[i]], shaped[faces[i + 2]] - shaped[faces[i]]);
                for (int c = 0; c < 3; c++) bent[faces[i + c]] += n;
            }
            Quaternion turn = Quaternion.Euler(0, (rock.Turn + k) * Mathf.Rad2Deg, 0);
            var size = new Vector3(rock.Sx, rock.Sy, rock.Sz);
            var centre = new Vector3(rock.X, rock.Y, rock.Z);
            int start = points.Count;
            Color color = new Color(rock.R, rock.G, rock.B);
            for (int i = 0; i < shaped.Length; i++)
            {
                Vector3 smooth = bent[i].normalized;
                if (Vector3.Dot(smooth, sphere[i]) < 0) smooth = -smooth;
                Vector3 n = Vector3.Lerp(shaped[i].normalized, smooth, .45f);
                n = new Vector3(n.x / size.x, n.y / size.y, n.z / size.z).normalized;
                Add(centre + turn * Vector3.Scale(shaped[i], size), turn * n, color, Vector2.zero);
            }
            for (int i = 0; i < faces.Length; i += 3) Triangle(start + faces[i], start + faces[i + 1], start + faces[i + 2]);
        }

        private static readonly Dictionary<int, (Vector3[], int[])> Spheres = new Dictionary<int, (Vector3[], int[])>();

        private static (Vector3[], int[]) Sphere(int detail)
        {
            if (Spheres.TryGetValue(detail, out var made)) return made;
            const float t = 1.618034f;
            var p = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
            var f = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int level = 0; level < detail; level++)
            {
                var mids = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mids.TryGetValue(key, out int m)) return m;
                    p.Add(((p[a] + p[b]) * .5f).normalized);
                    return mids[key] = p.Count - 1;
                }
                var next = new List<int>();
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = next;
            }
            return Spheres[detail] = (p.ToArray(), f.ToArray());
        }
    }
}
