using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Scenery.Room
{
    /// <summary>
    /// Soft-edged shapes for the inside of a cabin: rounded blocks, turned things, rods and draped
    /// cloth. Each vertex carries a colour, a painted picture to use and what lights it up.
    /// </summary>
    internal sealed class RoomMesh
    {
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector3> uvs = new List<Vector3>();
        private readonly List<int> indices = new List<int>();

        /// <summary>0 nothing, .25 table lamp, .5 loft lamp, .75 fire or embers: glows by itself.</summary>
        public float Glow;

        private void Add(Vector3 p, Vector3 n, Color c, Vector2 uv, int slice)
        {
            points.Add(p);
            normals.Add(n);
            c.a = Glow;
            colors.Add(c);
            uvs.Add(new Vector3(uv.x, uv.y, slice));
        }

        private void Grid(int start, int nu, int nv)
        {
            for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int a = start + j * (nu + 1) + i, b = a + nu + 1;
                indices.Add(a);
                indices.Add(b);
                indices.Add(a + 1);
                indices.Add(a + 1);
                indices.Add(b);
                indices.Add(b + 1);
            }
        }

        private static float[] Cuts(float half, float round)
        {
            var at = new List<float> { -half, -half + round * .3f, -half + round };
            float inner = 2f * (half - round);
            int more = Mathf.Clamp(Mathf.CeilToInt(inner / .5f), 1, 8);
            for (int i = 1; i < more; i++) at.Add(-half + round + inner * i / more);
            at.Add(half - round);
            at.Add(half - round * .3f);
            at.Add(half);
            return at.ToArray();
        }

        /// <summary>A block with round edges.</summary>
        public void Box(Vector3 centre, Vector3 size, Color color, int slice = 0, float round = .02f, Quaternion? turn = null)
        {
            Quaternion q = turn ?? Quaternion.identity;
            Vector3 half = size * .5f;
            round = Mathf.Min(round, Mathf.Min(half.x, half.y, half.z) * .95f);
            Vector3 inner = half - Vector3.one * round;
            float grain = (centre.x * 3.7f + centre.y * 5.3f + centre.z * 2.9f) % 1f;
            for (int axis = 0; axis < 3; axis++)
            for (int side = -1; side <= 1; side += 2)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                // The grain runs along the longer of the two.
                bool swap = size[v] > size[u];
                float[] us = Cuts(half[u], round), vs = Cuts(half[v], round);
                int start = points.Count;
                for (int j = 0; j < vs.Length; j++)
                for (int i = 0; i < us.Length; i++)
                {
                    var p = Vector3.zero;
                    p[axis] = side * half[axis];
                    p[u] = us[i];
                    p[v] = vs[j];
                    var core = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y),
                        Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 n = (p - core).normalized;
                    var uv = swap ? new Vector2(vs[j], us[i]) : new Vector2(us[i], vs[j]);
                    Add(centre + q * (core + n * round), q * n, color, uv * .8f + new Vector2(grain, grain * 3f), slice);
                }
                Grid(start, us.Length - 1, vs.Length - 1);
            }
        }

        /// <summary>Something turned round an upright axis: pots, jars, lamps, table legs.</summary>
        public void Turned(Vector3 foot, Color color, int slice, Quaternion turn, int around, params (float r, float y)[] profile)
        {
            int start = points.Count;
            for (int j = 0; j < profile.Length; j++)
            {
                (float r, float y) a = profile[Mathf.Max(0, j - 1)], b = profile[Mathf.Min(profile.Length - 1, j + 1)];
                var slope = new Vector2(b.y - a.y, a.r - b.r).normalized;
                for (int i = 0; i <= around; i++)
                {
                    float t = i * Mathf.PI * 2 / around, s = Mathf.Sin(t), c = Mathf.Cos(t);
                    var p = new Vector3(s * profile[j].r, profile[j].y, c * profile[j].r);
                    var n = new Vector3(s * slope.x, slope.y, c * slope.x);
                    Add(foot + turn * p, turn * n, color, new Vector2(i / (float)around * 1.5f, profile[j].y * 1.3f), slice);
                }
            }
            Grid(start, around, profile.Length - 1);
        }

        public void Turned(Vector3 foot, Color color, int slice, params (float r, float y)[] profile) =>
            Turned(foot, color, slice, Quaternion.identity, 16, profile);

        /// <summary>A round bar with soft ends.</summary>
        public void Rod(Vector3 from, Vector3 to, float radius, Color color, int slice = 0, int around = 10)
        {
            Vector3 along = to - from;
            float length = along.magnitude;
            Turned(from, color, slice, Quaternion.FromToRotation(Vector3.up, along / length), around,
                (0f, 0f), (radius * .8f, 0f), (radius, radius * .25f), (radius, length - radius * .25f), (radius * .8f, length), (0f, length));
        }

        /// <summary>A lumpy ball: cushions of leaves, apples, bread.</summary>
        public void Ball(Vector3 centre, Vector3 size, Color color, int slice = 3, Quaternion? turn = null)
        {
            const int up = 7;
            var profile = new (float, float)[up + 1];
            for (int i = 0; i <= up; i++)
            {
                float a = Mathf.PI * (i / (float)up - .5f);
                profile[i] = (Mathf.Max(0f, Mathf.Cos(a)), Mathf.Sin(a));
            }
            int start = points.Count;
            Turned(Vector3.zero, color, slice, Quaternion.identity, 10, profile);
            Quaternion q = turn ?? Quaternion.identity;
            Vector3 half = size * .5f;
            for (int i = start; i < points.Count; i++)
            {
                points[i] = centre + q * Vector3.Scale(points[i], half);
                Vector3 n = normals[i];
                normals[i] = q * new Vector3(n.x / half.x, n.y / half.y, n.z / half.z).normalized;
            }
        }

        /// <summary>Any surface given point by point, u and v from 0 to 1: rugs, quilts, blankets.</summary>
        public void Sheet(int nu, int nv, Func<float, float, Vector3> shape, Func<float, float, Color> color, int slice, float uvScale = 2f)
        {
            int start = points.Count;
            var at = new Vector3[(nu + 1) * (nv + 1)];
            for (int j = 0; j <= nv; j++)
            for (int i = 0; i <= nu; i++)
                at[j * (nu + 1) + i] = shape(i / (float)nu, j / (float)nv);
            for (int j = 0; j <= nv; j++)
            for (int i = 0; i <= nu; i++)
            {
                Vector3 du = at[j * (nu + 1) + Mathf.Min(nu, i + 1)] - at[j * (nu + 1) + Mathf.Max(0, i - 1)];
                Vector3 dv = at[Mathf.Min(nv, j + 1) * (nu + 1) + i] - at[Mathf.Max(0, j - 1) * (nu + 1) + i];
                Vector3 n = Vector3.Cross(dv, du).normalized;
                Add(at[j * (nu + 1) + i], n, color(i / (float)nu, j / (float)nv), new Vector2(i / (float)nu, j / (float)nv) * uvScale, slice);
            }
            Grid(start, nu, nv);
        }

        /// <summary>A flat picture facing <paramref name="normal"/>.</summary>
        public void Picture(Vector3 centre, Vector3 right, Vector3 up, int slice)
        {
            Vector3 n = Vector3.Cross(up, right).normalized;
            int start = points.Count;
            for (int j = 0; j <= 1; j++)
            for (int i = 0; i <= 1; i++)
                Add(centre + right * (i - .5f) + up * (j - .5f), n, Color.white, new Vector2(i, j), slice);
            Grid(start, 1, 1);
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
    }
}
