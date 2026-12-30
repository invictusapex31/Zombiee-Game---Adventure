using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>One thing on stage: what a <see cref="ThingLook"/> builds into and keeps.</summary>
    public sealed class Shown
    {
        public GameObject Root;
        /// <summary>Its place in <see cref="WorldData.Things"/>.</summary>
        public int At;
        public ThingLook Look;
        /// <summary>Whatever the look wants back in <see cref="ThingLook.Live"/>.</summary>
        public object Parts;
    }

    /// <summary>What a look needs to put its thing on stage.</summary>
    public sealed class Stage
    {
        public Kit Kit;
        public WorldData World;
        /// <summary>Meshes made for one build; destroyed before the next.</summary>
        public readonly List<Mesh> Own = new List<Mesh>();

        public GameObject Glow(Transform parent, Vector3 at, float size, float strength)
        {
            var wisps = new List<Wisp>
            {
                new Wisp { X = at.x, Y = at.y, Z = at.z, Width = size, Height = size, R = 1f, G = .72f, B = .42f, A = strength },
                new Wisp { X = at.x, Y = at.y, Z = at.z, Width = size * .35f, Height = size * .35f, R = 1f, G = .92f, B = .70f, A = Mathf.Min(1f, strength * 1.8f) }
            };
            Mesh mesh = Meshes.Wisps(wisps);
            Own.Add(mesh);
            return Kit.Show(parent, "Glow", mesh, Kit.Glow);
        }
    }

    /// <summary>What one frame knows.</summary>
    public struct Moment
    {
        /// <summary>The boat being rowed, its number plus one; 0 on foot.</summary>
        public int Rowing;
        public float Stroke, Pull, Beacon, Now;
        public Coast Coast;
    }

    /// <summary>
    /// How one kind of thing looks, one class per <see cref="ThingKind"/>. A look holds no state of its own:
    /// keep what belongs to one thing in <see cref="Shown.Parts"/>.
    /// </summary>
    public abstract class ThingLook
    {
        public abstract ThingKind Kind { get; }
        /// <summary>Build it under <c>shown.Root</c>.</summary>
        public virtual void Show(Stage stage, Shown shown, in Thing thing) { }
        /// <summary>Once a frame.</summary>
        public virtual void Live(Shown shown, in Thing thing, in Moment moment) { }
        /// <summary>False for what is drawn with the woods and bushes and needs nothing of its own on stage.</summary>
        public virtual bool Staged => true;

        private static readonly ThingLook[] all = Make();

        private static ThingLook[] Make()
        {
            var found = new ThingLook[Things.Kinds];
            foreach (ThingLook look in new ThingLook[]
            {
                new PierLook(), new BoatLook(), new LighthouseView(), new RockLook(), new BoulderLook(), new SeaStackLook(),
                new TreeLook(), new BushLook(), new PlantLook(), new ShellLook(), new DriftwoodLook()
            })
                found[(int)look.Kind] = look;
            return found;
        }

        public static ThingLook Of(ThingKind kind) => all[(int)kind];
    }

    internal sealed class PierLook : ThingLook
    {
        public override ThingKind Kind => ThingKind.Pier;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            Transform at = shown.Root.transform;
            at.SetPositionAndRotation(new Vector3(thing.X, Things.DeckHeight, thing.Z), Quaternion.Euler(0, thing.Yaw, 0));
            Things.Way(thing.Yaw, out float wx, out float wz);
            Thing pier = thing;
            WorldData world = stage.World;
            Mesh deck = ThingModels.Pier(thing.Length, z => world.Height(pier.X + wx * z, pier.Z + wz * z) - Things.DeckHeight, 510 + shown.At);
            stage.Own.Add(deck);
            Kit.Show(at, "Deck", deck, stage.Kit.Timber);
            stage.Glow(at, ThingModels.PierLamp(thing.Length), 1.3f, .55f);
        }
    }

    internal sealed class BoatLook : ThingLook
    {
        private sealed class Oars
        {
            public Transform Left, Right;
        }

        public override ThingKind Kind => ThingKind.Boat;

        public override void Show(Stage stage, Shown shown, in Thing thing)
        {
            Transform at = shown.Root.transform;
            Kit kit = stage.Kit;
            Kit.Show(at, "Hull", kit.Boat, kit.Timber);
            Transform right = Kit.Show(at, "Oar", kit.Oar, kit.Timber).transform;
            Transform left = Kit.Show(at, "Oar", kit.Oar, kit.Timber).transform;
            shown.Parts = new Oars { Left = left, Right = right };
        }

        public override void Live(Shown shown, in Thing thing, in Moment moment)
        {
            var oars = (Oars)shown.Parts;
            float seed = shown.At * 2.1f, now = moment.Now;
            shown.Root.transform.SetPositionAndRotation(
                new Vector3(thing.X, WorldData.WaterLevel + .07f + Mathf.Sin(now * 1.3f + seed) * .03f
                    + SeaSurface.Height(moment.Coast, thing.X, thing.Z, now), thing.Z),
                Quaternion.Euler(Mathf.Sin(now * .9f + seed) * .9f, thing.Yaw, Mathf.Sin(now * 1.1f + seed * 3f) * 1.6f));
            bool held = moment.Rowing == shown.At + 1;
            float turn = moment.Stroke * Mathf.PI * 2f;
            // At rest the oars lie back along the sides.
            float swing = held ? Mathf.Lerp(62f, -Mathf.Cos(turn) * 34f, moment.Pull) : 74f;
            float dip = held ? Mathf.Lerp(-2f, 8f + Mathf.Sin(turn) * 12f, moment.Pull) : -3f;
            Vector3 lock_ = ThingModels.Oarlock;
            oars.Right.localPosition = lock_;
            oars.Right.localRotation = Quaternion.Euler(0, swing, -dip);
            oars.Left.localPosition = new Vector3(-lock_.x, lock_.y, lock_.z);
            oars.Left.localRotation = Quaternion.Euler(0, 180f - swing, -dip);
        }
    }
}
