using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Wildlife
{
    /// <summary>
    /// The sea's animals on stage: the fish schools (one dynamic mesh for every fish body, one for their shadows on the
    /// sand) and the gulls (one small body per gull, wings and legs as parts). Fish and gulls come and go by swimming or
    /// flying, never by popping. Fed from <see cref="FishSchools"/> and <see cref="Gulls"/>; no scene access in those.
    /// </summary>
    public sealed class SeaLifeView
    {
        /// <summary>Schools near the walker by quality step: 0 gives two, 3 gives five.</summary>
        public static int GroupsFor(int quality) => 2 + Mathf.Clamp(quality, 0, 3);

        /// <summary>From this quality step the fish cast their shadows on the sand.</summary>
        public const int ShadowsFrom = 2;

        private const int Verts = 2 * (SeaCreatures.FishSegments + 1);
        private const float WingRate = 9f, Size = 1.8f;

        private readonly Kit kit;
        private readonly Transform root;
        private readonly Material fish, fishShadow;
        private readonly Mesh fishMesh, shadowMesh;
        private readonly List<Vector3> stripVerts = new List<Vector3>();
        private readonly List<Vector3> shadowVerts = new List<Vector3>();
        private readonly List<Vector4> d0 = new List<Vector4>(), d1 = new List<Vector4>(), d2 = new List<Vector4>(), d3 = new List<Vector4>();
        private readonly List<Point3> threats = new List<Point3>(2);
        private readonly Dictionary<int, int[]> indices = new Dictionary<int, int[]>();
        private int laid = -1;
        private readonly Dictionary<Gull, Transform> views = new Dictionary<Gull, Transform>();
        private readonly List<Gull> dead = new List<Gull>();
        private readonly MeshRenderer fishRenderer, shadowRenderer;
        private FishFrame frame;

        private WorldData world;
        private int quality = -1;
        private SeaScene scene;
        private Sea sea;
        private float clock;

        public SeaLifeView(Kit kit)
        {
            this.kit = kit;
            root = new GameObject("Sea life").transform;
            fish = new Material(Shader.Find("Wildbrush/Fish"));
            fishShadow = new Material(fish) { name = "Fish shadow" };
            fishShadow.SetFloat("_Shadow", 1);
            frame = new FishFrame((FishSchools.DefaultGroups + FishSchools.Leaving) * FishSchools.Most);

            // The strips of all fish, laid out once; the data is set on each vertex every frame.
            var strip = SeaCreatures.FishStripVertices();
            int capacity = frame.Body.Length / FishFrame.BodyFloats;
            for (int i = 0; i < capacity; i++) stripVerts.AddRange(strip);
            fishMesh = new Mesh { name = "Fish", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            fishMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            shadowMesh = new Mesh { name = "Fish shadows", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            shadowMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);

            fishRenderer = Kit.Show(root, "Fish", fishMesh, fish).GetComponent<MeshRenderer>();
            shadowRenderer = Kit.Show(root, "Fish shadows", shadowMesh, fishShadow).GetComponent<MeshRenderer>();
            Show(false);
        }

        public void Show(bool on)
        {
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        }

        /// <summary>
        /// Moves the sea's animals on by dt seconds and draws them. Returns where a gull called this tick, or null.
        /// <paramref name="boat"/> may be null. <paramref name="quality"/> is the quality step 0 to 3;
        /// <paramref name="walking"/> is false while the world is seen from above.
        /// </summary>
        public Vector3? Tick(WorldData world, Vector3 walker, Vector3? boat, float hour, float dt, int quality, bool walking = true)
        {
            if (world != this.world)
            {
                this.world = world;
                scene = new SeaScene(world);
                sea = new Sea(world.Height, WorldData.WaterLevel);
            }
            this.quality = quality;
            var at = new Point3(walker.x, walker.y, walker.z);
            scene.Tick(at, walking, hour, dt, GroupsFor(quality));
            clock += dt;

            threats.Clear();
            threats.Add(at);
            if (boat.HasValue) threats.Add(new Point3(boat.Value.x, boat.Value.y, boat.Value.z));
            scene.Schools.Frame(clock, threats, frame);
            UploadFish(walker);
            UpdateGulls(dt);
            Point3? call = walking ? scene.Called : null;
            return call.HasValue ? new Vector3(call.Value.X, call.Value.Y, call.Value.Z) : (Vector3?)null;
        }

        /// <summary>Puts the fish data on each strip vertex, and the shadows on the sand, from this frame.</summary>
        private void UploadFish(Vector3 walker)
        {
            int count = frame.Count;
            fishRenderer.enabled = count > 0;
            bool shadows = quality >= ShadowsFrom && count > 0;
            shadowRenderer.enabled = shadows;
            // No school near: nothing to send to the card.
            if (count == 0) return;
            d0.Clear();
            d1.Clear();
            d2.Clear();
            d3.Clear();
            shadowVerts.Clear();
            d3.Clear();
            for (int f = 0; f < count; f++)
            {
                int o = f * FishFrame.BodyFloats;
                float x = frame.Body[o], y = frame.Body[o + 1], z = frame.Body[o + 2], heading = frame.Body[o + 3], length = frame.Body[o + 4];
                float tail = frame.Body[o + 5], swing = frame.Body[o + 6], curve = frame.Body[o + 7], seed = frame.Body[o + 8], shown = frame.Body[o + 9];
                float depth = sea.Depth(x, z);
                for (int k = 0; k < Verts; k++)
                {
                    d0.Add(new Vector4(x, y, z, heading));
                    d1.Add(new Vector4(length, tail, swing, curve));
                    d2.Add(new Vector4(seed, shown, depth, 0));
                }
            }
            // Only the fish in use are in the mesh; it is laid out again when their number changes.
            bool again = count != laid;
            if (again)
            {
                laid = count;
                fishMesh.Clear();
                fishMesh.SetVertices(stripVerts, 0, count * Verts);
            }
            fishMesh.SetUVs(0, d0);
            fishMesh.SetUVs(1, d1);
            fishMesh.SetUVs(2, d2);
            if (again) fishMesh.SetIndices(Indices(count), MeshTopology.Triangles, 0);
            fishMesh.bounds = new Bounds(walker, Vector3.one * 200f);

            if (shadows)
            {
                for (int f = 0; f < count; f++)
                {
                    int o = f * FishFrame.BodyFloats, s = f * FishFrame.ShadeFloats;
                    float length = frame.Body[o + 4], heading = frame.Body[o + 3], shown = frame.Body[o + 9], strength = frame.Shade[s + 2];
                    float cx = frame.Shade[s], cz = frame.Shade[s + 1];
                    float cy = world.Height(cx, cz) + .02f;
                    var fwd = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));
                    var side = new Vector2(-fwd.y, fwd.x);
                    for (int i = 0; i <= SeaCreatures.FishSegments; i++)
                        for (int j = 0; j < 2; j++)
                        {
                            float along = (i / (float)SeaCreatures.FishSegments) * 1.2f - .1f, across = (j - .5f) * .4f;
                            // Along the body: nose at +0.5 (in lengths) along fwd, tail behind.
                            Vector2 p = fwd * ((.5f - along) * length) + side * (across * length);
                            shadowVerts.Add(new Vector3(cx + p.x, cy, cz + p.y));
                            d3.Add(new Vector4(along, across, strength, shown));
                        }
                }
                bool relaid = shadowMesh.vertexCount != shadowVerts.Count;
                if (relaid) shadowMesh.Clear();
                shadowMesh.SetVertices(shadowVerts);
                shadowMesh.SetUVs(0, d3);
                if (relaid) shadowMesh.SetIndices(Indices(count), MeshTopology.Triangles, 0);
                shadowMesh.bounds = new Bounds(walker, Vector3.one * 200f);
            }
        }

        private int[] Indices(int count)
        {
            if (!indices.TryGetValue(count, out int[] found)) indices[count] = found = SeaCreatures.FishIndices(count);
            return found;
        }

        private void UpdateGulls(float dt)
        {
            Gulls gulls = scene.Gulls;
            if (gulls == null) return;
            dead.Clear();
            foreach (var pair in views)
                if (!gulls.Flock.Contains(pair.Key)) dead.Add(pair.Key);
            foreach (Gull g in dead)
            {
                Object.Destroy(views[g].gameObject);
                views.Remove(g);
            }

            foreach (Gull g in gulls.Flock)
            {
                if (!views.TryGetValue(g, out Transform t)) views[g] = t = MakeGull();
                t.position = new Vector3(g.At.X, g.At.Y, g.At.Z);
                // Forward is +z: the yaw turns the bird's nose to its heading; the bank leans it into the turn.
                float yaw = Mathf.Atan2(Mathf.Cos(g.Heading), Mathf.Sin(g.Heading)) * Mathf.Rad2Deg;
                float bank = g.Mood == GullMood.Circling ? -g.Direction * 16f : 0f;
                t.rotation = Quaternion.Euler(0, yaw, bank);
                // A gull comes in by flying: it grows from nothing over three seconds, out at a distance.
                float grow = Mathf.SmoothStep(0f, 1f, g.Age / 3f);
                // Larger than life by a little, to be seen against the sky from the shore.
                t.localScale = Vector3.one * (Mathf.Max(grow, .02f) * Size);

                Transform leftPivot = t.Find("Wing L"), rightPivot = t.Find("Wing R"), legs = t.Find("Legs");
                bool sitting = g.Mood == GullMood.Perched || g.Mood == GullMood.Landing;
                float beat = g.Flapping || g.Mood == GullMood.Lifting ? Mathf.Sin(g.Age * WingRate) * 34f : 6f;
                if (g.Mood == GullMood.Perched) beat = 0f;
                leftPivot.localRotation = Quaternion.Euler(0, 0, beat);
                rightPivot.localRotation = Quaternion.Euler(0, 0, -beat);
                legs.gameObject.SetActive(sitting);
            }
        }

        private static Mesh gullBody, gullInner, gullOuter, gullLegs;

        private Transform MakeGull()
        {
            if (gullBody == null)
            {
                gullBody = SeaCreatures.GullBody();
                gullInner = SeaCreatures.GullWing(false);
                gullOuter = SeaCreatures.GullWing(true);
                gullLegs = SeaCreatures.GullLegs();
            }
            var t = new GameObject("Gull").transform;
            t.SetParent(root, false);
            Kit.Show(t, "Body", gullBody, kit.Creature);
            foreach (int side in new[] { -1, 1 })
            {
                var pivot = new GameObject(side < 0 ? "Wing L" : "Wing R").transform;
                pivot.SetParent(t, false);
                pivot.localPosition = new Vector3(side * .03f, .09f, .02f);
                pivot.localScale = new Vector3(side, 1, 1);
                Kit.Show(pivot, "Inner", gullInner, kit.Creature);
                var outer = Kit.Show(pivot, "Outer", gullOuter, kit.Creature);
                outer.transform.localPosition = new Vector3(.19f, 0, 0);
            }
            Kit.Show(t, "Legs", gullLegs, kit.Creature).name = "Legs";
            t.Find("Legs").gameObject.SetActive(false);
            return t;
        }
    }
}
