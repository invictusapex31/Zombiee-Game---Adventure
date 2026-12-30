using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery.Room;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>The painted pictures, the materials made from them, and how to put meshes on stage.</summary>
    public sealed class Kit
    {
        public Textures Textures;
        public Material Ground, Water, Tree, TreeTop, Plant, Wood, DoorWood, Chimney, Stone, Window, Mist, Smoke, Glow, Ray, Speck, Shade, Indoor, Flame, Creature;
        public CabinModel Cabin;
        /// <summary>For the pier, boat and lighthouse.</summary>
        public Material Timber, Paintwork, LampGlass, Beam;
        /// <summary>The beach's finds: paint and wood that sink into the near shade as the sand does.</summary>
        public Material Finds, Driftwood;
        public Mesh Boat, Oar, Tower, Lamp, Beams, LighthouseRock;

        private readonly Vector4[] lamps = new Vector4[16];

        private static Material Make(string shader) => new Material(Resources.Load<Shader>(shader));

        public static Kit Make() => Make(Scenery.Textures.Paint(), RoomPaint.Paint());

        /// <summary>The materials for pictures already painted.</summary>
        public static Kit Make(Textures pictures, Texture2DArray painted)
        {
            var kit = new Kit { Textures = pictures, Cabin = CabinModel.Make() };
            Textures t = kit.Textures;
            kit.Ground = Make("Ground");
            kit.Shade = Make("Shade");
            kit.Water = Make("Water");
            kit.Tree = Make("Tree");
            kit.Tree.SetTexture("_Pictures", t.Pines);
            kit.TreeTop = Make("Tree");
            kit.TreeTop.SetTexture("_Pictures", t.Tops);
            kit.TreeTop.SetFloat("_Top", 1);
            kit.Plant = Make("Plant");
            kit.Plant.SetTexture("_Pictures", t.Plants);
            kit.Wood = Make("Solid");
            kit.Wood.SetTexture("_Wood", t.Wood);
            kit.DoorWood = new Material(kit.Wood);
            kit.DoorWood.SetFloat("_Door", 1);
            kit.Stone = Make("Solid");
            kit.Stone.SetFloat("_Stone", 1);
            kit.Chimney = new Material(kit.Stone);
            kit.Chimney.SetFloat("_House", 1);
            kit.Wood.SetFloat("_House", 1);
            kit.Window = Make("Window");
            kit.Window.SetTexture("_Picture", t.Window);
            kit.Mist = Wisps(t.Soft, BlendMode.OneMinusSrcAlpha, 1.6f, false);
            kit.Mist.SetFloat("_Air", 1);
            kit.Smoke = Wisps(t.Soft, BlendMode.OneMinusSrcAlpha, 1.6f, false);
            kit.Smoke.SetFloat("_Lit", 1);
            kit.Glow = Wisps(t.Soft, BlendMode.One, 0, false);
            kit.Speck = Wisps(t.Soft, BlendMode.One, .45f, false);
            kit.Ray = Wisps(t.Ray, BlendMode.One, .25f, true);
            kit.Ray.SetFloat("_Daytime", 1);
            kit.Speck.SetFloat("_Daytime", 1);
            kit.Indoor = Make("Indoor");
            kit.Indoor.SetTexture("_Pictures", painted);
            kit.Creature = Make("Creature");
            kit.Creature.SetTexture("_Pictures", painted);
            kit.Flame = Make("Flame");
            Feet();
            kit.Timber = new Material(kit.Wood);
            kit.Timber.SetFloat("_House", 0);
            kit.Paintwork = new Material(kit.Timber);
            kit.Paintwork.SetTexture("_Wood", Texture2D.whiteTexture);
            kit.Finds = new Material(kit.Paintwork);
            kit.Finds.SetFloat("_Near", 1);
            kit.Driftwood = new Material(kit.Timber);
            kit.Driftwood.SetFloat("_Near", 1);
            kit.LampGlass = Make("Beacon");
            kit.Beam = Make("Beacon");
            kit.Beam.SetFloat("_Beam", 1);
            kit.Beam.SetFloat("_Src", (float)BlendMode.SrcAlpha);
            kit.Beam.SetFloat("_Dst", (float)BlendMode.One);
            kit.Beam.SetFloat("_Write", 0);
            kit.Beam.renderQueue = 3200;
            kit.Boat = ThingModels.Boat();
            kit.Oar = ThingModels.Oar();
            kit.Tower = ThingModels.Tower();
            kit.Lamp = ThingModels.Lamp();
            kit.Beams = ThingModels.Beams();
            kit.LighthouseRock = ThingModels.LighthouseRock(620);
            for (int i = 0; i < 3; i++) Shader.SetGlobalTexture("_Ridge" + i, t.Ridges[i]);
            Shader.SetGlobalTexture("_ShadeMap", Texture2D.blackTexture);
            return kit;
        }

        /// <summary>The inside of a cabin; the seed picks its colours and what stands about.</summary>
        public Mesh Room(int seed) => RoomModel.Make(seed);

        /// <summary>Tell the floors where the furniture stands, for its soft shadows.</summary>
        private static void Feet()
        {
            Box[] boxes =
            {
                CabinPlan.Fireplace, CabinPlan.Firewood, CabinPlan.Armchair, CabinPlan.Bookshelf, CabinPlan.Table, CabinPlan.ChairSide,
                CabinPlan.ChairBack, CabinPlan.Stove, CabinPlan.Counter, CabinPlan.Shelves, CabinPlan.Bench, CabinPlan.Bed,
                CabinPlan.Crate, CabinPlan.Chest
            };
            var area = new Vector4[16];
            var floor = new Vector4[16];
            for (int i = 0; i < boxes.Length; i++)
            {
                area[i] = new Vector4(boxes[i].X0, boxes[i].X1, boxes[i].Z0, boxes[i].Z1);
                floor[i] = new Vector4(boxes[i].Y0, 0);
            }
            Shader.SetGlobalVectorArray("_Foot", area);
            Shader.SetGlobalVectorArray("_FootUp", floor);
            Shader.SetGlobalFloat("_FootCount", boxes.Length);
        }

        private static Material Wisps(Texture picture, BlendMode to, float drift, bool upright)
        {
            Material m = Make("Wisp");
            m.SetTexture("_Picture", picture);
            m.SetFloat("_Dst", (float)to);
            m.SetFloat("_Drift", drift);
            m.SetFloat("_Upright", upright ? 1 : 0);
            m.renderQueue = to == BlendMode.One ? 3100 : 3000;
            return m;
        }

        /// <summary>One renderer for one mesh. Nothing here casts or takes real shadows.</summary>
        public static GameObject Show(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        public GameObject ShowCabin(Transform parent, Vector3 at, Quaternion turn)
        {
            var root = new GameObject("Cabin");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(at, turn);
            Show(root.transform, "Wood", Cabin.Wood, Wood);
            Show(root.transform, "Chimney", Cabin.Stones, Chimney);
            Show(root.transform, "Windows", Cabin.Windows, Window);
            Show(root.transform, "Door", Cabin.Door, DoorWood).transform.localPosition = CabinModel.Hinge;
            return root;
        }

        /// <summary>Tell the wood and stone where the lamps are: the nearest cabins only.</summary>
        public void Light(IReadOnlyList<(Vector3 at, Quaternion turn)> cabins, Vector3 near)
        {
            var sorted = new List<(Vector3 at, Quaternion turn)>(cabins);
            sorted.Sort((a, b) => (a.at - near).sqrMagnitude.CompareTo((b.at - near).sqrMagnitude));
            int n = 0;
            foreach (var cabin in sorted)
            foreach (Vector3 lamp in CabinModel.Lamps)
                if (n < lamps.Length)
                    lamps[n++] = cabin.at + cabin.turn * lamp;
            Shader.SetGlobalVectorArray("_Lamps", lamps);
            Shader.SetGlobalFloat("_LampCount", n);
        }
    }
}
