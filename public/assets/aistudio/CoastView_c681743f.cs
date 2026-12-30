using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// Tells the shaders where the sea and the cliffs are: a picture of the distance to the shore, a
    /// strip of how far the sea goes on in each direction, and the rings where the water is touched.
    /// Also makes what the water is drawn with: its grid, the net picture and the ripples.
    /// </summary>
    public sealed class CoastView
    {
        private const int N = WorldData.Size, MostRings = 16;

        private readonly Texture2D map, rim;
        private readonly Color32[] pixels = new Color32[N * N];
        private readonly Color32[] rimPixels = new Color32[Coast.Around];
        /// <summary>The shore as last shown, in quarter metres, to find what moved.</summary>
        private readonly sbyte[] shown = new sbyte[N * N];
        private readonly Vector4[] rings = new Vector4[MostRings];
        private int version = -1, ringAt;
        private bool cliffs;
        private WorldData world;
        private readonly RippleField ripples;
        private readonly Spray spray;
        /// <summary>Painted ground as three weights; made when the first paint appears.</summary>
        private Texture2D ground;
        private Color32[] groundPixels;

        public CoastView()
        {
            map = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            rim = new Texture2D(Coast.Around, 1, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            Shader.SetGlobalTexture("_SeaMap", map);
            Shader.SetGlobalTexture("_SeaRim", rim);
            Shader.SetGlobalFloat("_RippleCount", 0f);
            Shader.SetGlobalFloat("_Quality", Scenery.Quality.Step);
            Shader.SetGlobalTexture("_SeaNet", Net());
            ripples = RippleField.Make();
            spray = Spray.Make();
        }

        public void Load(WorldData next)
        {
            world = next;
            ripples.Show(next);
            spray.Show(next);
            version = -1;
            cliffs = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = default;
                shown[i] = -96;
            }
            Cliffs(0, 0, N - 1, N - 1);
            Shore(out Area sea, out _);
            Open(sea);
            Ground(0, 0, N - 1, N - 1);
            map.SetPixels32(pixels);
            map.Apply(false);
        }

        /// <summary>
        /// After painting: brings the pictures up to date. <paramref name="moved"/> is where the shore
        /// moved; true when the sea on the horizon changed, so the land beyond must be built again.
        /// </summary>
        public bool Touch(Area area, out Area moved)
        {
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt(v + WorldData.Half), 0, N - 1);
            bool dry = Cliffs(Index(area.MinX - 6), Index(area.MinZ - 6), Index(area.MaxX + 6), Index(area.MaxZ + 6));
            bool horizon = Shore(out moved, out bool shore);
            // Something put into the sea or taken out of it stirs the water.
            float wide = Mathf.Max(area.MaxX - area.MinX, area.MaxZ - area.MinZ);
            if (wide < 8f) ripples.Splash((area.MinX + area.MaxX) * .5f, (area.MinZ + area.MaxZ) * .5f, .7f, .03f);
            if (shore) Open(moved);
            spray.Changed();
            Ground(Index(area.MinX - 1), Index(area.MinZ - 1), Index(area.MaxX + 1), Index(area.MaxZ + 1));
            if (dry || shore)
            {
                map.SetPixels32(pixels);
                map.Apply(false);
            }
            return horizon;
        }

        private bool Cliffs(int x0, int z0, int x1, int z1)
        {
            byte[] painted = world.Maps[(int)Layer.Cliff];
            if (!cliffs)
            {
                foreach (byte v in painted)
                    if (v > 0)
                    {
                        cliffs = true;
                        break;
                    }
                Shader.SetGlobalFloat("_HasCliff", cliffs ? 1f : 0f);
                if (!cliffs) return false;
            }
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                pixels[z * N + x].g = (byte)(world.CliffAt(x + .5f - WorldData.Half, z + .5f - WorldData.Half) * 255f + .5f);
            return true;
        }

        private bool Shore(out Area moved, out bool changed)
        {
            moved = new Area();
            changed = false;
            Coast coast = world.Coast;
            bool any = coast.Any;
            Shader.SetGlobalFloat("_HasSea", any ? 1f : 0f);
            if (coast.Version == version) return false;
            version = coast.Version;
            int x0 = N, z0 = N, x1 = -1, z1 = -1;
            for (int z = 0, i = 0; z < N; z++)
            for (int x = 0; x < N; x++, i++)
            {
                float d = any ? coast.Cell(x, z) : -Coast.Far;
                var quarters = (sbyte)Mathf.Clamp(Mathf.RoundToInt(d * 4f), -96, 96);
                if (quarters == shown[i]) continue;
                shown[i] = quarters;
                pixels[i].r = (byte)Mathf.Clamp(Mathf.RoundToInt((d / 32f + .5f) * 255f), 0, 255);
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (z < z0) z0 = z;
                if (z > z1) z1 = z;
            }
            if (x1 >= 0)
            {
                changed = true;
                moved = new Area { MinX = x0 - WorldData.Half, MinZ = z0 - WorldData.Half, MaxX = x1 + 1 - WorldData.Half, MaxZ = z1 + 1 - WorldData.Half };
            }
            bool horizon = false;
            for (int a = 0; a < Coast.Around; a++)
            {
                var v = (byte)(coast.Horizon[a] * 255f);
                if (rimPixels[a].r != v) horizon = true;
                rimPixels[a] = new Color32(v, v, v, 255);
            }
            if (horizon)
            {
                rim.SetPixels32(rimPixels);
                rim.Apply(false);
            }
            return horizon;
        }

        /// <summary>Openness to waves, near the shore, round where the shore moved.</summary>
        private void Open(Area moved)
        {
            if (moved.Empty) return;
            const float reach = 24f;
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt(v + WorldData.Half), 0, N - 1);
            Coast coast = world.Coast;
            for (int z = Index(moved.MinZ - reach); z <= Index(moved.MaxZ + reach); z++)
            for (int x = Index(moved.MinX - reach); x <= Index(moved.MaxX + reach); x++)
            {
                float wx = x + .5f - WorldData.Half, wz = z + .5f - WorldData.Half;
                pixels[z * N + x].b = Mathf.Abs(coast.At(wx, wz)) < 16f ? (byte)(coast.Openness(wx, wz) * 255f + .5f) : (byte)0;
            }
        }

        private void Ground(int x0, int z0, int x1, int z1)
        {
            byte[] painted = world.Maps[(int)Layer.Ground];
            if (ground == null)
            {
                bool any = false;
                foreach (byte v in painted)
                    if (v != 0)
                    {
                        any = true;
                        break;
                    }
                Shader.SetGlobalFloat("_HasPaint", any ? 1f : 0f);
                if (!any) return;
                ground = new Texture2D(N, N, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                groundPixels = new Color32[N * N];
                Shader.SetGlobalTexture("_GroundMap", ground);
                x0 = z0 = 0;
                x1 = z1 = N - 1;
            }
            Shader.SetGlobalFloat("_HasPaint", 1f);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                byte cell = painted[z * N + x];
                var strength = (byte)(GroundPaint.Strength(cell) * 255 / GroundPaint.Strongest);
                GroundKind kind = GroundPaint.Kind(cell);
                groundPixels[z * N + x] = new Color32(kind == GroundKind.Sand ? strength : (byte)0,
                    kind == GroundKind.Grass ? strength : (byte)0, kind == GroundKind.Rock ? strength : (byte)0, 255);
            }
            ground.SetPixels32(groundPixels);
            ground.Apply(false);
        }

        /// <summary>A ring spreading from where the water was touched.</summary>
        public void Ripple(float x, float z, float strength)
        {
            rings[ringAt] = new Vector4(x, z, Time.time, strength);
            ringAt = (ringAt + 1) % MostRings;
            Shader.SetGlobalVectorArray("_Ripples", rings);
            Shader.SetGlobalFloat("_RippleCount", MostRings);
            ripples.Splash(x, z, .25f + .25f * strength, .025f * strength);
        }

        // The sea's grid, in cells: a square of one size round the eye, then rings that grow to the
        // horizon. Water.shader places it (the same numbers as SEA_CORE there).
        private const int Inner = 56, Half = Inner + 36;

        /// <summary>
        /// The sea's surface: fine near the eye, coarse far out. The corners carry cell numbers, which
        /// Water.shader turns into places round the camera; uv marks it as this grid.
        /// </summary>
        public static Mesh SeaMesh(float level)
        {
            const int side = 2 * Half + 1;
            var vertices = new Vector3[side * side];
            var marks = new Vector2[side * side];
            var triangles = new int[4 * Half * Half * 6];
            for (int z = 0, i = 0; z < side; z++)
            for (int x = 0; x < side; x++, i++)
            {
                vertices[i] = new Vector3(x - Half, level, z - Half);
                marks[i] = new Vector2(1f, 0f);
            }
            for (int z = 0, o = 0; z < side - 1; z++)
            for (int x = 0; x < side - 1; x++)
            {
                int a = z * side + x, b = a + 1, c = a + side, d = c + 1;
                triangles[o++] = a; triangles[o++] = c; triangles[o++] = b;
                triangles[o++] = b; triangles[o++] = c; triangles[o++] = d;
            }
            var mesh = new Mesh { name = "Sea", vertices = vertices, uv = marks, triangles = triangles };
            // It goes wherever the eye goes, so it is never out of sight.
            mesh.bounds = new Bounds(new Vector3(0f, level, 0f), new Vector3(2000f, 20f, 2000f));
            return mesh;
        }

        private const int NetSize = 256, Cells = 8;
        private static Texture2D net;

        /// <summary>
        /// A tileable picture for the light net and the foam's lace: r, g = the way to the nearest edge
        /// of two webs of cells, b, a = two smooth noises.
        /// </summary>
        private static Texture2D Net()
        {
            if (net != null) return net;
            net = new Texture2D(NetSize, NetSize, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var colors = new Color32[NetSize * NetSize];
            Vector2[] one = Sites(5), two = Sites(23);
            for (int y = 0, i = 0; y < NetSize; y++)
            for (int x = 0; x < NetSize; x++, i++)
            {
                float u = (x + .5f) / NetSize, v = (y + .5f) / NetSize;
                // Bowed, so no edge of the web is straight.
                float bend = Smooth(u, v, 6, 31) - .5f, bow = Smooth(u, v, 6, 47) - .5f;
                float qx = (u * Cells) + bend * .9f, qy = (v * Cells) + bow * .9f;
                colors[i] = new Color32(Byte(Edge(one, qx, qy) * 2f), Byte(Edge(two, qx, qy) * 2f),
                    Byte(Smooth(u, v, 8, 3) * .7f + Smooth(u, v, 24, 11) * .3f), Byte(Smooth(u, v, 12, 59) * .7f + Smooth(u, v, 40, 71) * .3f));
            }
            net.SetPixels32(colors);
            net.Apply(true, true);
            return net;
        }

        private static byte Byte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        private static Vector2[] Sites(int salt)
        {
            var sites = new Vector2[Cells * Cells];
            for (int i = 0; i < sites.Length; i++)
                sites[i] = new Vector2(.12f + .76f * Dice(i, salt), .12f + .76f * Dice(i, salt + 1));
            return sites;
        }

        private static float Dice(int x, int y) => Core.Noise.Value(x, y);

        /// <summary>Smooth noise that repeats after <paramref name="cells"/> cells each way.</summary>
        private static float Smooth(float u, float v, int cells, int salt)
        {
            float x = u * cells, y = v * cells;
            int ix = (int)x, iy = (int)y;
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float Cell(int a, int b) => Dice(a % cells + salt * 101, b % cells + salt);
            return Mathf.Lerp(Mathf.Lerp(Cell(ix, iy), Cell(ix + 1, iy), fx), Mathf.Lerp(Cell(ix, iy + 1), Cell(ix + 1, iy + 1), fx), fy);
        }

        /// <summary>The way, in cells, from a point to the nearest edge between two cells of a web.</summary>
        private static float Edge(Vector2[] sites, float x, float y)
        {
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y), homeX = 0, homeY = 0;
            float best = 9f, nearX = 0f, nearY = 0f;
            Vector2 Site(int a, int b) => sites[((b % Cells + Cells) % Cells) * Cells + (a % Cells + Cells) % Cells];
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                Vector2 s = Site(cx + i, cy + j);
                float rx = cx + i + s.x - x, ry = cy + j + s.y - y, d = rx * rx + ry * ry;
                if (d >= best) continue;
                best = d;
                nearX = rx;
                nearY = ry;
                homeX = cx + i;
                homeY = cy + j;
            }
            float edge = 9f;
            for (int j = -2; j <= 2; j++)
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0 && j == 0) continue;
                Vector2 s = Site(homeX + i, homeY + j);
                float rx = homeX + i + s.x - x, ry = homeY + j + s.y - y;
                float dx = rx - nearX, dy = ry - nearY, length = Mathf.Sqrt(dx * dx + dy * dy);
                if (length < 1e-4f) continue;
                edge = Mathf.Min(edge, ((nearX + rx) * dx + (nearY + ry) * dy) * .5f / length);
            }
            return edge;
        }
    }
}
