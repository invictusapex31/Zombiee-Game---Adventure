using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    // Rocks on stage, placed ones and the cliffs' own. The cliffs and rocks' own file.

    /// <summary>Turns rocks into meshes painted by Crag.shader.</summary>
    public static class CragView
    {
        private static readonly RockGather gather = new RockGather();
        private static readonly List<Crag> crags = new List<Crag>();
        private static Material material;

        private static Material Paint => material != null ? material : material = new Material(Resources.Load<Shader>("Crag"));

        /// <summary>A slow machine gets the plainer shapes, and at the plainest no pebbles or grass.</summary>
        private static bool Coarse => Quality.Step < 2;

        /// <summary>An empty mesh on stage, for the cliffs of one patch of the world.</summary>
        public static Mesh Stage(Transform parent)
        {
            var mesh = new Mesh();
            Kit.Show(parent, "Crags", mesh, Paint);
            return mesh;
        }

        /// <summary>The rock that dresses the steep ground of this square. False, cheaply, where nothing is steep.</summary>
        public static bool Build(Mesh mesh, WorldData world, float x0, float z0, float size, bool far)
        {
            if (!Cliffs.Rugged(world, x0, z0, size))
            {
                mesh.Clear();
                return false;
            }
            crags.Clear();
            Cliffs.Dress(world, x0, z0, size, crags);
            gather.Clear();
            CragMeshes.Add(gather, crags, far, Quality.Step);
            Fill(mesh);
            return true;
        }

        internal static void Single(Stage stage, Shown shown, in Thing thing)
        {
            gather.Clear();
            CragMeshes.Add(gather, Cliffs.Single(stage.World, thing), Coarse);
            var mesh = new Mesh();
            Fill(mesh);
            stage.Own.Add(mesh);
            Kit.Show(shown.Root.transform, "Rock", mesh, Paint);
        }

        private static void Fill(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(gather.Points);
            mesh.SetNormals(gather.Normals);
            mesh.SetUVs(0, gather.Uvs);
            mesh.SetUVs(1, gather.Paint);
            mesh.SetUVs(2, gather.Facets);
            mesh.SetUVs(3, gather.Own);
            mesh.SetTriangles(gather.Triangles, 0);
            mesh.RecalculateBounds();
        }
    }

    internal sealed class RockLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Rock;
        public override void Show(Stage stage, Shown shown, in Thing thing) => CragView.Single(stage, shown, thing);
    }

    internal sealed class BoulderLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Boulder;
        public override void Show(Stage stage, Shown shown, in Thing thing) => CragView.Single(stage, shown, thing);
    }

    internal sealed class SeaStackLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.SeaStack;
        public override void Show(Stage stage, Shown shown, in Thing thing) => CragView.Single(stage, shown, thing);
    }
}
