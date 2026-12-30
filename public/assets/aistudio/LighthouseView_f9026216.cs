using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Scenery.Lighthouse;
using Wildbrush.World;
using Plan = Wildbrush.World.LighthousePlan;

namespace Wildbrush.Land
{
    /// <summary>The lighthouse on stage. The lighthouse's own file.</summary>
    internal sealed class LighthouseView : ThingLook
    {
        /// <summary>The inside is made when the eye comes this near, and put away a little farther off.</summary>
        private const float Near = 18f, Far = 24f, Eye = 1.65f;

        private sealed class Parts
        {
            public Stage Stage;
            public Transform Door, TopDoor, Beam;
            public Renderer Lamp, BeamLight, Room;
            public GameObject Glow, Inside, LampGlow, LensGlow;
            public LighthouseState State;
        }

        private static Mesh jetty, panes, door, topDoor;
        private static Material indoor;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public override ThingKind Kind => ThingKind.Lighthouse;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            Transform at = shown.Root.transform;
            Kit kit = stage.Kit;
            at.SetPositionAndRotation(new Vector3(thing.X, Plan.Base(stage.World, thing), thing.Z), Quaternion.Euler(0, thing.Yaw, 0));
            if (jetty == null)
            {
                jetty = ThingModels.Jetty();
                panes = ThingModels.LighthousePanes();
                door = ThingModels.LighthouseDoor(Plan.DoorHalf * 2f, Plan.DoorTop - Plan.Ground, false);
                topDoor = ThingModels.LighthouseDoor(Plan.DoorHalf * 2f, Plan.TopDoorTop - Plan.Top, true);
            }
            Kit.Show(at, "Rock", kit.LighthouseRock, kit.Stone);
            Kit.Show(at, "Tower", kit.Tower, kit.Paintwork);
            Kit.Show(at, "Jetty", jetty, kit.Timber);
            Kit.Show(at, "Windows", panes, kit.Window);
            var parts = new Parts { Stage = stage, State = LighthouseLife.Of(stage.World, thing) };

            parts.Door = Kit.Show(at, "Door", door, kit.Timber).transform;
            parts.Door.localPosition = new Vector3(-Plan.DoorHalf, Plan.Ground, -(Plan.Out(Plan.Ground) - .1f));
            parts.TopDoor = Kit.Show(at, "Balcony door", topDoor, kit.Timber).transform;
            var middle = Plan.At(Plan.TopDoorAngle, (Plan.In + Plan.Glass) / 2f);
            float turn = Plan.TopDoorAngle * Mathf.Deg2Rad;
            parts.TopDoor.localPosition = new Vector3(middle.x - Mathf.Cos(turn) * Plan.DoorHalf, Plan.Top, middle.z - Mathf.Sin(turn) * Plan.DoorHalf);

            parts.Lamp = Kit.Show(at, "Lamp", kit.Lamp, kit.LampGlass).GetComponent<Renderer>();
            parts.Beam = Kit.Show(at, "Beam", kit.Beams, kit.Beam).transform;
            parts.BeamLight = parts.Beam.GetComponent<Renderer>();
            parts.Glow = stage.Glow(at, Vector3.up * Plan.LampY, 7.5f, .45f);
            shown.Parts = parts;
        }

        public override void Live(Shown shown, in Thing thing, in Moment moment)
        {
            var parts = (Parts)shown.Parts;
            LighthouseState state = parts.State;
            Transform at = shown.Root.transform;
            state.Evening(moment.Beacon);

            float far = float.MaxValue, apart = float.MaxValue;
            Camera camera = Camera.main;
            if (camera != null)
            {
                Vector3 eye = at.InverseTransformPoint(camera.transform.position);
                state.Tick(eye.x, eye.y - Eye, eye.z, Time.deltaTime);
                far = new Vector2(eye.x, eye.z).magnitude + Mathf.Max(0f, eye.y - Plan.CapTop);
                apart = Vector3.Distance(eye, Vector3.up * Plan.LampY);
            }

            parts.Door.localRotation = Quaternion.Euler(0, state.Door.Open * 105f, 0);
            parts.TopDoor.localRotation = Quaternion.Euler(0, -Plan.TopDoorAngle + state.TopDoor.Open * 100f, 0);

            float lit = state.Lit ? Mathf.Max(moment.Beacon, .8f) : 0f;
            block.SetFloat("_Beacon", lit);
            parts.Lamp.SetPropertyBlock(block);
            parts.BeamLight.SetPropertyBlock(block);
            parts.Beam.gameObject.SetActive(lit > .01f);
            parts.Beam.localRotation = Quaternion.Euler(0, moment.Now * 14f % 360f, 0);
            // Close to, the great halo would drown the room and the view from the balcony.
            parts.Glow.SetActive(lit > .5f && apart > 9f);

            bool near = far < (parts.Inside != null && parts.Inside.activeSelf ? Far : Near);
            if (near && parts.Inside == null) Furnish(parts, at, shown.At);
            if (parts.Inside == null) return;
            parts.Inside.SetActive(near);
            if (!near) return;
            block.Clear();
            block.SetFloat("_Lamp0", state.LampOn ? 1f : 0f);
            block.SetFloat("_Lamp1", 1f);
            block.SetFloat("_Flare", state.Fire);
            block.SetFloat("_Big", state.Lit ? 1f : 0f);
            parts.Room.SetPropertyBlock(block);
            parts.LampGlow.SetActive(state.LampOn);
            parts.LensGlow.SetActive(state.Lit);
        }

        private static Wisp Glow(float angle, float out_, float y, float size, float strength)
        {
            var at = Plan.At(angle, out_);
            return new Wisp { X = at.x, Y = y, Z = at.z, Width = size, Height = size, R = 1f, G = .58f, B = .25f, A = strength };
        }

        private static void Furnish(Parts parts, Transform parent, int seed)
        {
            Stage stage = parts.Stage;
            Kit kit = stage.Kit;
            if (indoor == null) indoor = new Material(Resources.Load<Shader>("LighthouseIndoor"));
            indoor.SetTexture("_Pictures", kit.Indoor.GetTexture("_Pictures"));
            var windows = new Vector4[8];
            for (int i = 0; i < windows.Length; i++)
            {
                LighthouseOpening o = LighthouseOpening.All[i % LighthouseOpening.All.Length];
                var w = Plan.At(o.Angle, Plan.In - .2f);
                windows[i] = new Vector4(w.x, (o.Y0 + o.Y1) / 2f, w.z, o.Door ? 0f : 1f);
            }
            indoor.SetVectorArray("_Windows", windows);
            indoor.SetVectorArray("_Feet", LighthouseModel.Feet);
            indoor.SetFloat("_Raise", Plan.Ground - 1.2f);

            var root = new GameObject("Inside");
            root.transform.SetParent(parent, false);
            parts.Inside = root;
            GameObject Part(string name, Mesh mesh, Material material)
            {
                stage.Own.Add(mesh);
                return Kit.Show(root.transform, name, mesh, material);
            }

            parts.Room = Part("Room", LighthouseModel.Make(seed), indoor).GetComponent<Renderer>();
            Part("Lantern glow", Meshes.Wisps(new[] { Glow(195f, 1.93f, Plan.Ground + 2.05f, .8f, .26f) }), kit.Glow);
            Part("Stair lantern glow", Meshes.Wisps(new[] { Glow(LighthouseModel.StairLantern, 1.93f, LighthouseModel.StairLanternY, .8f, .26f) }), kit.Glow);
            Part("Night light glow", Meshes.Wisps(new[] { Glow(177f, 2.02f, Plan.Room + 2.02f, .35f, .2f) }), kit.Glow);
            parts.LensGlow = Part("Lens glow", Meshes.Wisps(new[] { Glow(0f, 0f, Plan.LampY, 2.2f, .09f), Glow(0f, 0f, Plan.LampY, 1.1f, .05f) }), kit.Glow);
            parts.LampGlow = Part("Lamp glow", Meshes.Wisps(new[] { Glow(72f, 1.9f, Plan.Room + .96f, .65f, .24f) }), kit.Glow);
            Part("Stove glow", Meshes.Wisps(new[] { Glow(188f, 1.66f, Plan.Room + .45f, .55f, .2f) }), kit.Glow);

            // Dust in the light of the windows: not on slow machines.
            if (Quality.Step < 2) return;
            var motes = new List<Wisp>();
            var r = new Lcg(seed + 9);
            foreach (LighthouseOpening o in LighthouseOpening.All)
                for (int i = 0; i < 12 && !o.Door; i++)
                {
                    var p = Plan.At(o.Angle + r.Range(-14f, 14f), r.Range(1.1f, 2.05f));
                    float size = r.Range(.008f, .018f);
                    motes.Add(new Wisp { X = p.x, Y = o.Y0 + r.Range(-.5f, .6f), Z = p.z, Width = size, Height = size, R = 1f, G = .86f, B = .66f, A = r.Range(.2f, .55f) });
                }
            Part("Dust", Meshes.Wisps(motes), kit.Speck);
        }
    }
}
