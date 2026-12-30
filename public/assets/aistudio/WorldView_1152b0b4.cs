using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The painted world on stage, in square chunks, so that a dab of the brush rebuilds only what it
    /// touched. Plants that were not there before grow in softly.
    /// </summary>
    public sealed class WorldView
    {
        private const int Chunk = 32, Chunks = WorldData.Size / Chunk;
        private const int GrassChunk = 16, GrassChunks = WorldData.Size / GrassChunk;
        private const float Outer = 330f, AlreadyThere = -10f;
        /// <summary>How far grass is shown; a slow machine draws it in closer.</summary>
        public float GrassFar { get; set; } = 62f;
        private const int Sectors = 8;
        private const float RoomNear = 26f, RoomFar = 34f;

        private sealed class Patch
        {
            public GameObject Root;
            public Mesh Ground, Trees, Tops, Plants, Rocks, Shade, Crags;
            public Dictionary<long, float> Births = new Dictionary<long, float>();
            public bool Built, FarRock;
        }

        private sealed class Lawn
        {
            public GameObject Root;
            public Mesh Mesh;
            public Dictionary<long, float> Births = new Dictionary<long, float>();
            public bool Stale = true, Built;
        }

        private readonly Kit kit;
        private readonly Transform root;
        private readonly Patch[] patches = new Patch[Chunks * Chunks];
        private readonly Lawn[] lawns = new Lawn[GrassChunks * GrassChunks];
        private readonly HashSet<int> dirty = new HashSet<int>();
        // Cliff rock has its own list: it looks further than the ground and is rebuilt after it, a patch a frame.
        private readonly HashSet<int> craggy = new HashSet<int>();
        private const float RockReach = 16f, RockNear = 56f, RockFar = 72f;
        private const int FlatChecks = 8;
        private float touched = -10f;
        private int rockQuality = Quality.Step;
        private readonly List<GameObject> frame = new List<GameObject>();
        private readonly List<GameObject> cabins = new List<GameObject>();
        private readonly List<Transform> cabinDoors = new List<Transform>();
        private readonly Dictionary<int, RoomView> rooms = new Dictionary<int, RoomView>();
        private readonly List<(Vector3 at, Quaternion turn)> cabinSpots = new List<(Vector3, Quaternion)>();
        private readonly List<Plant> plants = new List<Plant>();
        private readonly List<Rock> rocks = new List<Rock>();
        private readonly CardMesh cards = new CardMesh();
        private readonly ShadeMesh blobs = new ShadeMesh();
        private readonly Texture2D shade;
        private readonly Color32[] shadePixels = new Color32[WorldData.Size * WorldData.Size];
        // What the brushes make of the ground, gathered from their tiles before the shade is worked out.
        private readonly byte[] woods = new byte[WorldData.Size * WorldData.Size], golden = new byte[WorldData.Size * WorldData.Size],
            stony = new byte[WorldData.Size * WorldData.Size];
        private readonly GameObject specks, rays;
        private WorldData world;
        private bool cabinsStale;
        private readonly CoastView coast = new CoastView();
        private readonly ThingsView things;
        private readonly BeachFindsView finds;
        private float horizonAt = -1f;

        public int TreeCount { get; private set; }
        /// <summary>Patches still to be rebuilt.</summary>
        public int Waiting => dirty.Count;

        public WorldView(Kit kit, WorldData world)
        {
            this.kit = kit;
            root = new GameObject("World").transform;
            shade = new Texture2D(WorldData.Size, WorldData.Size, TextureFormat.RGBA32, false, true)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            Shader.SetGlobalTexture("_ShadeMap", shade);
            Shader.SetGlobalVector("_ShadeRect", new Vector4(-WorldData.Half, -WorldData.Half, 1f / WorldData.Size, 0));
            Shader.SetGlobalFloat("_SunPatch", 0f);
            things = new ThingsView(kit, root);
            finds = new BeachFindsView(kit, root);
            Kit.Show(root, "Water", CoastView.SeaMesh(WorldData.WaterLevel), kit.Water);
            specks = Kit.Show(root, "Specks", Specks(), kit.Speck);
            rays = Kit.Show(root, "Rays", Rays(), kit.Ray);
            Load(world);
        }

        /// <summary>Show a whole world, as it is, with nothing growing in.</summary>
        public void Load(WorldData next)
        {
            world = next;
            foreach (GameObject go in frame) Discard(go);
            frame.Clear();
            coast.Load(world);
            finds.Load(world);
            horizonAt = -1f;
            for (int i = 0; i < patches.Length; i++)
            {
                patches[i] ??= new Patch();
                patches[i].Built = false;
                if (patches[i].Crags != null) patches[i].Crags.Clear();
                dirty.Add(i);
                craggy.Add(i);
            }
            for (int i = 0; i < lawns.Length; i++)
            {
                lawns[i] ??= new Lawn();
                lawns[i].Stale = true;
                lawns[i].Built = false;
                if (lawns[i].Root != null) lawns[i].Root.SetActive(false);
            }
            Frame();
            Shade(new Area { MinX = -WorldData.Half, MinZ = -WorldData.Half, MaxX = WorldData.Half, MaxZ = WorldData.Half });
            cabinsStale = true;
        }

        /// <summary>Something in this area was painted.</summary>
        public void Touch(Area area)
        {
            if (area.Empty) return;
            const float spill = 2f; // plants look a little beyond their own cell
            if (coast.Touch(area, out Area moved)) horizonAt = Time.time + .4f;
            area.Add(moved);
            finds.Touch(area);
            Mark(area, spill, Chunk, Chunks, i => dirty.Add(i));
            Mark(area, RockReach, Chunk, Chunks, i => craggy.Add(i));
            touched = Time.time;
            Mark(area, spill, GrassChunk, GrassChunks, i => lawns[i].Stale = true);
            Shade(area);
            cabinsStale = true;
        }

        private static void Mark(Area area, float spill, int size, int count, System.Action<int> mark)
        {
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt((v + WorldData.Half) / size), 0, count - 1);
            for (int z = Index(area.MinZ - spill); z <= Index(area.MaxZ + spill); z++)
            for (int x = Index(area.MinX - spill); x <= Index(area.MaxX + spill); x++)
                mark(z * count + x);
        }

        /// <summary>
        /// Once a frame: rebuild a few stale patches, nearest first, and keep the grass around
        /// <paramref name="focus"/>.
        /// </summary>
        public void Tick(Vector3 focus, Camera camera, bool onGround, int budget = 6, bool indoors = false)
        {
            for (int n = 0; n < budget && dirty.Count > 0; n++)
            {
                int best = -1;
                float near = float.MaxValue;
                foreach (int i in dirty)
                {
                    float d = (Middle(i, Chunk, Chunks) - new Vector2(focus.x, focus.z)).sqrMagnitude;
                    if (d < near)
                    {
                        near = d;
                        best = i;
                    }
                }
                dirty.Remove(best);
                Build(best);
            }
            if (cabinsStale)
            {
                Cabins(focus);
                things.Build(world);
            }
            // The woods and land beyond follow the sea once the stroke has moved on.
            if (horizonAt >= 0f && (Time.time >= horizonAt || budget == int.MaxValue))
            {
                horizonAt = -1f;
                foreach (GameObject go in frame) Discard(go);
                frame.Clear();
                Frame();
            }
            int lawned = Grass(focus, budget);
            // While a stroke runs the rock waits until nothing else does.
            Rocks(focus, budget == int.MaxValue, Time.time - touched > .4f || (dirty.Count == 0 && lawned == 0));
            finds.Tick(focus);
            specks.transform.position = new Vector3(camera.transform.position.x, 0, camera.transform.position.z);
            rays.transform.position = specks.transform.position;
            specks.SetActive(onGround && !indoors);
            rays.SetActive(onGround && !indoors);
        }

        private void Rocks(Vector3 focus, bool all, bool free)
        {
            var at = new Vector2(focus.x, focus.z);
            bool other = rockQuality != Quality.Step;
            rockQuality = Quality.Step;
            for (int i = 0; i < patches.Length; i++)
            {
                if (!patches[i].Built) continue;
                float d = (Middle(i, Chunk, Chunks) - at).magnitude;
                if (other || (patches[i].FarRock ? d < RockNear : d > RockFar)) craggy.Add(i);
            }
            int flat = 0;
            while (free && craggy.Count > 0)
            {
                int best = -1;
                float near = float.MaxValue;
                foreach (int i in craggy)
                {
                    float d = (Middle(i, Chunk, Chunks) - at).sqrMagnitude;
                    if (d < near && patches[i].Built && !dirty.Contains(i))
                    {
                        near = d;
                        best = i;
                    }
                }
                if (best < 0) return;
                craggy.Remove(best);
                Patch patch = patches[best];
                patch.FarRock = near > RockNear * RockNear;
                float x0 = best % Chunks * Chunk - WorldData.Half, z0 = best / Chunks * Chunk - WorldData.Half;
                if (CragView.Build(patch.Crags, world, x0, z0, Chunk, patch.FarRock))
                {
                    if (!all) return;
                }
                else if (++flat >= FlatChecks && !all) return;
            }
        }

        /// <summary>Build everything now (first picture, tests of the look).</summary>
        /// <summary>
        /// Doors, lamps and fires as they now stand, and the full inside of the cabins that are near.
        /// </summary>
        public void Live(CabinLife life, Vector3 focus, bool onGround)
        {
            for (int i = 0; i < cabinSpots.Count && i < world.Cabins.Count; i++)
            {
                (Vector3 at, Quaternion turn) = cabinSpots[i];
                Cabin cabin = world.Cabins[i];
                CabinState state = life.Of(cabin);
                float open = Mathf.SmoothStep(0f, 1f, state.Door.Open);
                cabinDoors[i].localRotation = Quaternion.Euler(0, -102f * open, 0);
                float far = Vector3.Distance(focus, at);
                bool has = rooms.TryGetValue(i, out RoomView room);
                if (!has && onGround && far < RoomNear)
                {
                    int seed = (int)(Hash.Seeded(world.Seed).Add("room").Add(cabin.X).Add(cabin.Z).Unit * 1000000);
                    rooms[i] = room = new RoomView(kit, root, at, turn, seed);
                    has = true;
                }
                else if (has && (far > RoomFar || !onGround))
                {
                    room.Discard();
                    rooms.Remove(i);
                    has = false;
                }
                if (has) room.Show(state);
            }
        }

        /// <summary>Boats, beams and oars as they now are.</summary>
        public void Things(int rowing, float stroke, float pull) =>
            things.Live(world, rowing, stroke, pull, DayClock.Beacon(world.Hour));

        public void Ripple(float x, float z, float strength) => coast.Ripple(x, z, strength);

        public void Finish(Vector3 focus, Camera camera, bool onGround)
        {
            Tick(focus, camera, onGround, int.MaxValue);
        }

        private static Vector2 Middle(int i, int size, int count) =>
            new Vector2((i % count + .5f) * size - WorldData.Half, (i / count + .5f) * size - WorldData.Half);

        private static float Birth(Dictionary<long, float> before, Dictionary<long, float> after, long id, bool built)
        {
            if (!before.TryGetValue(id, out float birth))
                birth = built ? Time.time + (uint)(id * 2654435761L) % 100 / 200f : AlreadyThere;
            after[id] = birth;
            return birth;
        }

        private void Build(int index)
        {
            Patch patch = patches[index];
            if (patch.Root == null) Stage(patch, index);
            float x0 = index % Chunks * Chunk - WorldData.Half, z0 = index / Chunks * Chunk - WorldData.Half;
            Meshes.Terrain(patch.Ground, world, x0, z0, Chunk, Chunk, 1f);

            var births = new Dictionary<long, float>(patch.Births.Count);
            plants.Clear();
            Scatter.Trees(world, x0, z0, Chunk, plants);
            cards.Clear();
            foreach (Plant p in plants) cards.Tree(p, Birth(patch.Births, births, p.Id, patch.Built));
            cards.Apply(patch.Trees);
            cards.Clear();
            foreach (Plant p in plants) cards.TreeTop(p, births[p.Id]);
            cards.Apply(patch.Tops);
            blobs.Clear();
            foreach (Plant p in plants) blobs.Add(world, p.X, p.Z, p.Width * .42f);
            blobs.Apply(patch.Shade);

            plants.Clear();
            Scatter.Plants(world, x0, z0, Chunk, plants);
            cards.Clear();
            foreach (Plant p in plants) cards.Plant(p, Birth(patch.Births, births, p.Id, patch.Built));
            cards.Apply(patch.Plants);
            patch.Births = births;
            patch.Built = true;

            rocks.Clear();
            Scatter.Rocks(world, x0, z0, Chunk, rocks);
            var stones = new SolidMesh();
            foreach (Rock rock in rocks) stones.Boulder(rock, 2);
            SwapMesh(patch.Rocks, stones);
        }

        private static void SwapMesh(Mesh into, SolidMesh from)
        {
            Mesh made = from.Build();
            into.Clear();
            into.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            into.vertices = made.vertices;
            into.normals = made.normals;
            into.colors = made.colors;
            into.uv = made.uv;
            into.triangles = made.triangles;
            into.RecalculateBounds();
            Object.Destroy(made);
        }

        private void Stage(Patch patch, int index)
        {
            patch.Root = new GameObject("Patch " + index);
            patch.Root.transform.SetParent(root, false);
            Transform at = patch.Root.transform;
            Kit.Show(at, "Ground", patch.Ground = new Mesh(), kit.Ground);
            Kit.Show(at, "Trees", patch.Trees = new Mesh(), kit.Tree);
            Kit.Show(at, "Tops", patch.Tops = new Mesh(), kit.TreeTop);
            Kit.Show(at, "Plants", patch.Plants = new Mesh(), kit.Plant);
            Kit.Show(at, "Rocks", patch.Rocks = new Mesh(), kit.Stone);
            Kit.Show(at, "Shade", patch.Shade = new Mesh(), kit.Shade);
            patch.Crags = CragView.Stage(at);
        }

        private int Grass(Vector3 focus, int budget)
        {
            var at = new Vector2(focus.x, focus.z);
            int built = 0;
            for (int i = 0; i < lawns.Length; i++)
            {
                Lawn lawn = lawns[i];
                float d = (Middle(i, GrassChunk, GrassChunks) - at).magnitude;
                bool near = d < GrassFar;
                if (lawn.Root != null && lawn.Root.activeSelf != (near && lawn.Built)) lawn.Root.SetActive(near && lawn.Built);
                if (!near || !lawn.Stale || (built >= budget && budget != int.MaxValue)) continue;
                built++;
                if (lawn.Root == null)
                {
                    lawn.Mesh = new Mesh();
                    lawn.Root = Kit.Show(root, "Lawn " + i, lawn.Mesh, kit.Plant);
                }
                float x0 = i % GrassChunks * GrassChunk - WorldData.Half, z0 = i / GrassChunks * GrassChunk - WorldData.Half;
                plants.Clear();
                Scatter.Grass(world, x0, z0, GrassChunk, plants);
                var births = new Dictionary<long, float>(plants.Count);
                cards.Clear();
                foreach (Plant p in plants) cards.Plant(p, Birth(lawn.Births, births, p.Id, lawn.Built));
                cards.Apply(lawn.Mesh);
                lawn.Births = births;
                lawn.Built = true;
                lawn.Stale = false;
                lawn.Root.SetActive(true);
            }
            return built;
        }

        /// <summary>The land beyond the brush, its woods and the mist: built once for a world.</summary>
        private void Frame()
        {
            float h = WorldData.Half;
            var strips = new (float x, float z, float w, float d)[]
            {
                (-Outer, -Outer, 2 * Outer, Outer - h), (-Outer, h, 2 * Outer, Outer - h),
                (-Outer, -h, Outer - h, 2 * h), (h, -h, Outer - h, 2 * h)
            };
            foreach (var s in strips)
            {
                var mesh = new Mesh();
                Meshes.Terrain(mesh, world, s.x, s.z, s.w, s.d, 6f);
                frame.Add(Kit.Show(root, "Beyond", mesh, kit.Ground));
            }

            var all = new List<Plant>();
            const int tile = 96;
            for (int x = -288; x < 288; x += tile)
            for (int z = -288; z < 288; z += tile)
            {
                all.Clear();
                Scatter.FarTrees(world, x, z, tile, all);
                if (all.Count == 0) continue;
                var trees = new Mesh();
                var tops = new Mesh();
                cards.Clear();
                foreach (Plant p in all) cards.Tree(p, AlreadyThere);
                cards.Apply(trees);
                cards.Clear();
                foreach (Plant p in all) cards.TreeTop(p, AlreadyThere);
                cards.Apply(tops);
                frame.Add(Kit.Show(root, "Woods", trees, kit.Tree));
                frame.Add(Kit.Show(root, "Wood tops", tops, kit.TreeTop));
            }

            var mist = new List<Wisp>();
            var r = new Lcg(world.Seed + 77);
            for (int i = 0; i < 260; i++)
            {
                float angle = r.Next() * Mathf.PI * 2, far = Mathf.Sqrt(r.Next()) * 250;
                float x = Mathf.Sin(angle) * far, z = Mathf.Cos(angle) * far;
                float w = r.Range(12, 26), tall = r.Range(2, 5.5f);
                mist.Add(new Wisp
                {
                    X = x, Y = Mathf.Max(world.Base(x, z), 0) + r.Range(.2f, 2.2f), Z = z, Width = w, Height = tall,
                    R = 1f, G = 1f, B = 1f, A = r.Range(.09f, .22f)
                });
            }
            frame.Add(Kit.Show(root, "Mist", Meshes.Wisps(mist), kit.Mist));
        }

        private void Cabins(Vector3 near)
        {
            cabinsStale = false;
            foreach (GameObject go in cabins) Discard(go); // smoke, glow and shade meshes go with them
            cabins.Clear();
            cabinDoors.Clear();
            cabinSpots.Clear();
            foreach (RoomView room in rooms.Values) room.Discard();
            rooms.Clear();
            var smoke = new List<Wisp>();
            var glow = new List<Wisp>();
            foreach (Cabin c in world.Cabins)
            {
                var turn = Quaternion.Euler(0, c.Yaw, 0);
                var at = new Vector3(c.X, CabinPlan.Base(world, c), c.Z);
                cabinSpots.Add((at, turn));
                GameObject shown = kit.ShowCabin(root, at, turn);
                cabins.Add(shown);
                cabinDoors.Add(shown.transform.Find("Door"));
                CabinModel.Airs(at, turn, smoke, glow);
            }
            if (world.Cabins.Count > 0)
            {
                blobs.Clear();
                foreach (Cabin c in world.Cabins) blobs.Add(world, c.X, c.Z, 4.8f);
                var shaded = new Mesh();
                blobs.Apply(shaded);
                cabins.Add(Kit.Show(root, "Cabin shade", shaded, kit.Shade));
                cabins.Add(Kit.Show(root, "Smoke", Meshes.Wisps(smoke), kit.Smoke));
                cabins.Add(Kit.Show(root, "Lamp glow", Meshes.Wisps(glow), kit.Glow));
            }
            Light(near);
        }

        public void Light(Vector3 near) => kit.Light(cabinSpots, near);

        /// <summary>Darker ground under the woods, golden meadow, stony ground.</summary>
        private void Shade(Area area)
        {
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt(v + WorldData.Half), 0, WorldData.Size - 1);
            int x0 = Index(area.MinX - 5), x1 = Index(area.MaxX + 5), z0 = Index(area.MinZ - 5), z1 = Index(area.MaxZ + 5);
            // The woods are blurred, so they are gathered a little beyond the area.
            Ground(woods, GroundLook.Woods, x0 - 4, z0 - 4, x1 + 4, z1 + 4);
            Ground(golden, GroundLook.Meadow, x0, z0, x1, z1);
            Ground(stony, GroundLook.Stones, x0, z0, x1, z1);
            byte[] water = world.Maps[(int)Layer.Water];
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int sum = 0;
                for (int j = -4; j <= 4; j += 2)
                for (int i = -4; i <= 4; i += 2)
                    sum += woods[WorldData.Cell(Mathf.Clamp(x + i, 0, WorldData.Size - 1), Mathf.Clamp(z + j, 0, WorldData.Size - 1))];
                int c = WorldData.Cell(x, z);
                int wet = 0;
                for (int j = -3; j <= 3; j += 3)
                for (int i = -3; i <= 3; i += 3)
                    wet += water[WorldData.Cell(Mathf.Clamp(x + i, 0, WorldData.Size - 1), Mathf.Clamp(z + j, 0, WorldData.Size - 1))];
                shadePixels[c] = new Color32((byte)(sum / 25), golden[c], stony[c], (byte)(wet / 9));
            }
            shade.SetPixels32(shadePixels);
            shade.Apply(false);
        }

        /// <summary>The strongest of the brushes with this ground, for each cell of the rectangle.</summary>
        private void Ground(byte[] into, GroundLook look, int x0, int z0, int x1, int z1)
        {
            x0 = Mathf.Max(x0, 0);
            z0 = Mathf.Max(z0, 0);
            x1 = Mathf.Min(x1, WorldData.Size - 1);
            z1 = Mathf.Min(z1, WorldData.Size - 1);
            for (int z = z0; z <= z1; z++) System.Array.Clear(into, WorldData.Cell(x0, z), x1 - x0 + 1);
            foreach (PaintLayer layer in world.Painted)
            {
                BrushRecipe recipe = layer.Recipe;
                if (recipe == null || recipe.Ground != look) continue;
                for (int tz = z0 / PaintLayer.Tile; tz <= z1 / PaintLayer.Tile; tz++)
                for (int tx = x0 / PaintLayer.Tile; tx <= x1 / PaintLayer.Tile; tx++)
                {
                    byte[] tile = layer.Tiles[tz * PaintLayer.Across + tx];
                    if (tile == null) continue;
                    int left = tx * PaintLayer.Tile, top = tz * PaintLayer.Tile;
                    for (int z = Mathf.Max(z0, top); z <= Mathf.Min(z1, top + PaintLayer.Tile - 1); z++)
                    for (int x = Mathf.Max(x0, left); x <= Mathf.Min(x1, left + PaintLayer.Tile - 1); x++)
                    {
                        int value = (int)(tile[(z - top) * PaintLayer.Tile + x - left] * recipe.Cover + .5f);
                        int cell = WorldData.Cell(x, z);
                        if (value > into[cell]) into[cell] = (byte)value;
                    }
                }
            }
        }

        private static Mesh Specks()
        {
            var specks = new List<Wisp>();
            var r = new Lcg(12);
            for (int i = 0; i < 220; i++)
            {
                float a = r.Range(.025f, .055f), x = r.Range(-22, 22), y = r.Range(.4f, 7f), z = r.Range(-22, 22);
                bool warm = i % 3 != 0;
                specks.Add(new Wisp { X = x, Y = y, Z = z, Width = a, Height = a, R = warm ? 1 : .79f, G = warm ? .93f : .98f, B = warm ? .80f : 1, A = .85f });
            }
            return Meshes.Wisps(specks);
        }

        /// <summary>Shafts of light towards the sun, which stands ahead and a little to the left.</summary>
        private static Mesh Rays()
        {
            var rays = new List<Wisp>();
            var r = new Lcg(5);
            for (int i = 0; i < 13; i++)
                rays.Add(new Wisp
                {
                    X = -17 + i * 1.6f + r.Range(-.5f, .5f), Y = 8f, Z = r.Range(16, 30), Width = r.Range(.7f, 2.8f), Height = 26,
                    R = 1, G = .78f, B = .58f, A = r.Range(.06f, .14f)
                });
            return Meshes.Wisps(rays, .62f);
        }

        private static void Discard(GameObject go)
        {
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) Object.Destroy(filter.sharedMesh);
            Object.Destroy(go);
        }
    }
}
