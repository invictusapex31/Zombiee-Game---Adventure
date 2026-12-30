// after Shadeland (MIT), src/props/beach.js: the finds that lie by themselves, kept in patches near the walker.
// The contact shadows follow the blobs of Scenery/ShadeMesh.cs (same corners and texture coordinates).
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The automatic finds of a world, in patches of 24 by 24 metres. Patches within about 40 metres of the walker are
    /// kept, the far ones are dropped, one stale patch is rebuilt a frame, and a changed area makes only its patches stale.
    /// </summary>
    public sealed class BeachFindsView
    {
        public const float PatchSize = 24f, Keep = 40f, Drop = 52f;
        private const int Side = (int)(WorldData.Size / PatchSize) + 1;
        private const float Spill = 2f, GrowTime = 1.2f;

        private sealed class Patch
        {
            public GameObject Root;
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public bool Stale = true, Built;
            /// <summary>Still growing in: how far it is, 0 to 1, and the height it grows from.</summary>
            public float Grown = 1f, From;
        }

        private readonly Kit kit;
        private readonly Transform parent;
        private readonly Patch[] patches = new Patch[Side * Side];
        private WorldData world;

        public BeachFindsView(Kit kit, Transform parent)
        {
            this.kit = kit;
            this.parent = parent;
            for (int i = 0; i < patches.Length; i++) patches[i] = new Patch();
            Quality.Changed += OnQualityChanged;
        }

        /// <summary>How many patches are built now.</summary>
        public int Built
        {
            get
            {
                int n = 0;
                foreach (Patch patch in patches) if (patch.Built) n++;
                return n;
            }
        }

        /// <summary>Show a world: all patches are dropped and rebuilt as the walker comes near.</summary>
        public void Load(WorldData next)
        {
            world = next;
            for (int i = 0; i < patches.Length; i++) Release(i);
        }

        /// <summary>Something in this area was painted: its patches, and the next ring of them, are rebuilt.</summary>
        public void Touch(Area area)
        {
            if (world == null || area.Empty) return;
            int x0 = Index(area.MinX - Spill), x1 = Index(area.MaxX + Spill), z0 = Index(area.MinZ - Spill), z1 = Index(area.MaxZ + Spill);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
                patches[z * Side + x].Stale = true;
        }

        /// <summary>Once a frame: build at most one stale patch near <paramref name="focus"/>, and drop those far away.</summary>
        public void Tick(Vector3 focus)
        {
            if (world == null) return;
            int best = -1;
            float near = float.MaxValue;
            for (int i = 0; i < patches.Length; i++)
            {
                float d = Distance(i, focus);
                if (d > Drop)
                {
                    if (patches[i].Built) Release(i);
                    continue;
                }
                if (d <= Keep && (patches[i].Stale || !patches[i].Built) && d < near)
                {
                    near = d;
                    best = i;
                }
            }
            if (best >= 0)
            {
                // A patch coming into reach grows in; one only painted again is there at once.
                bool fresh = !patches[best].Built;
                Build(best);
                if (fresh) patches[best].Grown = 0f;
            }
            foreach (Patch patch in patches)
            {
                if (patch.Root == null || patch.Grown >= 1f && patch.Root.transform.localScale.y >= 1f) continue;
                patch.Grown = Mathf.Min(1f, patch.Grown + Time.deltaTime / GrowTime);
                float s = Mathf.Max(.01f, Mathf.SmoothStep(0f, 1f, patch.Grown));
                // Up out of the sand: scaled in height about the patch's own ground.
                patch.Root.transform.localScale = new Vector3(1f, s, 1f);
                patch.Root.transform.localPosition = new Vector3(0f, patch.From * (1f - s), 0f);
            }
        }

        /// <summary>Whether a find is kept at this quality step: see <see cref="BeachFinds.Keeps"/>.</summary>
        public static bool Keeps(Find find, int step) => BeachFinds.Keeps(find.Kind, find.Size, step);

        public void Dispose()
        {
            Quality.Changed -= OnQualityChanged;
            for (int i = 0; i < patches.Length; i++) Release(i);
        }

        private void OnQualityChanged()
        {
            foreach (Patch patch in patches) patch.Stale = true;
        }

        private static int Index(float v) => Mathf.Clamp(Mathf.FloorToInt((v + WorldData.Half) / PatchSize), 0, Side - 1);

        private static Vector2 Centre(int i) => new Vector2((i % Side + .5f) * PatchSize - WorldData.Half, (i / Side + .5f) * PatchSize - WorldData.Half);

        private static float Distance(int i, Vector3 focus)
        {
            Vector2 c = Centre(i);
            return new Vector2(c.x - focus.x, c.y - focus.z).magnitude;
        }

        private void Build(int index)
        {
            Patch patch = patches[index];
            Release(index);
            Vector2 c = Centre(index);
            float x0 = c.x - PatchSize * .5f, z0 = c.y - PatchSize * .5f;
            var paint = new SolidMesh();
            var wood = new SolidMesh();
            var shade = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float ground = 0f;
            int count = 0;
            // A patch's finds are those in its own square; the circle reaches its corners and a little more.
            foreach (Find find in BeachFinds.Around(world, c.x, c.y, PatchSize * .71f + 1f))
            {
                if (find.X < x0 || find.X >= x0 + PatchSize || find.Z < z0 || find.Z >= z0 + PatchSize) continue;
                if (!Keeps(find, Quality.Step)) continue;
                Vector3 at = new Vector3(find.X, world.Height(find.X, find.Z) + BeachFinds.Lift, find.Z);
                ground += at.y;
                count++;
                BeachModels.Add(find.Kind == FindKind.Driftwood ? wood : paint, find.Kind, find.Variant, at, find.Turn, find.Size, find.Tint);
                Blob(shade, uvs, tris, find);
            }
            patch.Root = new GameObject("Finds");
            patch.Root.transform.SetParent(parent, false);
            if (paint.Vertices > 0) Show(patch, "Paint", paint.Build(), kit.Finds);
            if (wood.Vertices > 0) Show(patch, "Wood", wood.Build(), kit.Driftwood);
            if (tris.Count > 0)
            {
                var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(shade);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                Show(patch, "Contact shade", mesh, kit.Shade);
            }
            patch.Stale = false;
            patch.Built = true;
            patch.From = count > 0 ? ground / count : 0f;
            patch.Grown = 1f;
        }

        private void Show(Patch patch, string name, Mesh mesh, Material material)
        {
            patch.Meshes.Add(mesh);
            Kit.Show(patch.Root.transform, name, mesh, material);
        }

        /// <summary>A soft patch of shade under the find, lying flat on the ground, its long side along the find.</summary>
        private void Blob(List<Vector3> points, List<Vector2> uvs, List<int> tris, Find find)
        {
            bool driftwood = find.Kind == FindKind.Driftwood;
            float wide = driftwood ? find.Size : find.Size * BeachFinds.Shown;
            float along = Mathf.Max(.04f, wide * (driftwood ? .5f : .55f)), across = driftwood ? .08f : Mathf.Max(.04f, wide * .45f);
            float turn = find.Turn * Mathf.Deg2Rad;
            var fwd = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
            var side = new Vector3(fwd.z, 0f, -fwd.x);
            var centre = new Vector3(find.X, 0f, find.Z);
            int n = points.Count;
            for (int i = 0; i < 4; i++)
            {
                float u = i == 2 || i == 3 ? 1f : -1f, v = i == 1 || i == 2 ? 1f : -1f;
                Vector3 p = centre + fwd * (along * u) + side * (across * v);
                p.y = world.Height(p.x, p.z) + .02f;
                points.Add(p);
                uvs.Add(new Vector2(u * .5f + .5f, v * .5f + .5f));
            }
            tris.Add(n); tris.Add(n + 1); tris.Add(n + 2);
            tris.Add(n); tris.Add(n + 2); tris.Add(n + 3);
        }

        private void Release(int index)
        {
            Patch patch = patches[index];
            if (patch.Root != null) Object.Destroy(patch.Root);
            foreach (Mesh mesh in patch.Meshes) Object.Destroy(mesh);
            patch.Meshes.Clear();
            patch.Root = null;
            patch.Built = false;
            patch.Stale = true;
        }
    }
}
