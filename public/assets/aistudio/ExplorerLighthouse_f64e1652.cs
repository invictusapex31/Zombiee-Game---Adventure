using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>The lighthouse's own file: its inside, as a <see cref="Building"/>.</summary>
    internal static class ExplorerLighthouse
    {
        public static Building Of(WorldData world, in Thing house) => new LighthouseBuilding(world, house);
    }

    /// <summary>One lighthouse as the walker needs it: <see cref="LighthousePlan"/> in world points.</summary>
    internal sealed class LighthouseBuilding : Building
    {
        private readonly Thing tower;
        private readonly float low;
        public readonly LighthouseState State;
        private Vector3 last;

        public LighthouseBuilding(WorldData world, in Thing house)
        {
            tower = house;
            low = LighthousePlan.Base(world, house);
            State = LighthouseLife.Of(world, house);
        }

        /// <summary>Walls here are round: slide along the circle one stands on.</summary>
        public override float Yaw
        {
            get
            {
                (float x, float z) = LighthousePlan.ToLocal(tower, last.x, last.z);
                return tower.Yaw - LighthousePlan.AngleOf(x, z);
            }
        }

        private Vector3 Local(Vector3 at)
        {
            (float x, float z) = LighthousePlan.ToLocal(tower, at.x, at.z);
            return new Vector3(x, at.y - low, z);
        }

        private Vector3 Point(float x, float y, float z)
        {
            (float wx, float wz) = LighthousePlan.ToWorld(tower, x, z);
            return new Vector3(wx, low + y, wz);
        }

        private bool Near(Vector3 at) =>
            (at.x - tower.X) * (at.x - tower.X) + (at.z - tower.Z) * (at.z - tower.Z) < LighthousePlan.Reach * LighthousePlan.Reach;

        public override bool Indoors(Vector3 feet)
        {
            if (!Near(feet)) return false;
            Vector3 p = Local(feet);
            return LighthousePlan.Indoors(p.x, p.y, p.z);
        }

        /// <summary>Out on the balcony, where the wind is.</summary>
        public bool OnBalcony(Vector3 feet)
        {
            if (!Near(feet)) return false;
            Vector3 p = Local(feet);
            float out_ = p.x * p.x + p.z * p.z;
            return Mathf.Abs(p.y - LighthousePlan.Top) < .6f && out_ > LighthousePlan.Glass * LighthousePlan.Glass
                                                             && out_ < LighthousePlan.BalconyOut * LighthousePlan.BalconyOut;
        }

        public override float Support(float x, float z, float height)
        {
            if ((x - tower.X) * (x - tower.X) + (z - tower.Z) * (z - tower.Z) >= LighthousePlan.Reach * LighthousePlan.Reach)
                return float.NegativeInfinity;
            (float lx, float lz) = LighthousePlan.ToLocal(tower, x, z);
            return low + LighthousePlan.Support(lx, lz, height - low);
        }

        public override bool Blocked(Vector3 feet, float girth, bool leaving)
        {
            if (!Near(feet)) return false;
            Vector3 p = Local(feet);
            return LighthousePlan.Blocked(p.x, p.y, p.z, girth, leaving || State.Door.Passable, leaving || State.TopDoor.Passable);
        }

        public override float CeilingAt(Vector3 feet)
        {
            if (!Near(feet)) return float.PositiveInfinity;
            Vector3 p = Local(feet);
            return low + LighthousePlan.CeilingAt(p.x, p.y, p.z);
        }

        public override bool Covers(Vector3 at)
        {
            last = at;
            if (!Near(at)) return false;
            Vector3 p = Local(at);
            return LighthousePlan.Covers(p.x, p.z);
        }

        public override bool Deed(Explorer walker, Vector3 ahead, out string hint, out Action press)
        {
            hint = null;
            press = null;
            Vector3 feet = walker.Position;
            if (!Near(feet)) return false;
            LightSpot? best = null;
            float nearest = float.MaxValue;
            foreach (LightSpot spot in LighthousePlan.Spots)
            {
                Vector3 to = Point(spot.X, spot.Y, spot.Z) - feet;
                if (Mathf.Abs(1f - to.y) > 1.3f) continue;
                to.y = 0;
                float far = to.magnitude;
                if (far > spot.Reach) continue;
                if (far > .5f && Vector3.Dot(ahead, to / far) < .5f) continue;
                // Among several, the one looked at most squarely.
                float score = far + (far > .1f ? (1f - Vector3.Dot(ahead, to / far)) * 2f : 0f);
                if (score >= nearest) continue;
                nearest = score;
                best = spot;
            }
            if (!best.HasValue) return false;
            switch (best.Value.Deed)
            {
                case Wildbrush.World.Deed.Door:
                    hint = State.Door.Wanted ? "E  close the door" : "E  open the door";
                    press = State.Door.Press;
                    break;
                case Wildbrush.World.Deed.BalconyDoor:
                    hint = State.TopDoor.Wanted ? "E  close the door" : "E  open the door";
                    press = State.TopDoor.Press;
                    break;
                case Wildbrush.World.Deed.Desk:
                    hint = "E  sit at the desk";
                    press = () => Sit(walker, 84f, 1.45f, LighthousePlan.Room + 1.22f, 180f - 84f, 24f, false);
                    break;
                case Wildbrush.World.Deed.Bed:
                    hint = "E  lie down";
                    press = () => Sit(walker, 148f, 1.8f, LighthousePlan.Room + .82f, 270f - 148f, -4f, true);
                    break;
                case Wildbrush.World.Deed.Stove:
                    hint = "E  stoke the stove";
                    press = () => State.Fire = 1f;
                    break;
                case Wildbrush.World.Deed.Lamp:
                    hint = State.LampOn ? "E  lamp off" : "E  lamp on";
                    press = () => State.LampOn = !State.LampOn;
                    break;
                case Wildbrush.World.Deed.Light:
                    hint = State.Lit ? "E  put the great light out" : "E  light the great lamp";
                    press = State.Switch;
                    break;
                case Wildbrush.World.Deed.Telescope:
                    hint = "hold E  look through the telescope";
                    press = () => State.Peering = true;
                    break;
            }
            return true;
        }

        private void Sit(Explorer walker, float angle, float out_, float height, float yaw, float pitch, bool bed)
        {
            (float x, float z) = LighthousePlan.At(angle, out_);
            walker.SitAt(Point(x, height, z), yaw + tower.Yaw, pitch, bed);
        }
    }

    public sealed partial class Explorer
    {
        private float peer = 1f;

        /// <summary>Inside a lighthouse, on its stairs or in its rooms: no jumping or flying here.</summary>
        public bool Enclosed
        {
            get
            {
                foreach (Building b in Buildings)
                    if (b is LighthouseBuilding && b.Indoors(feet))
                        return true;
                return false;
            }
        }

        /// <summary>Out on a lighthouse's balcony.</summary>
        public bool OnBalcony
        {
            get
            {
                foreach (Building b in Buildings)
                    if (b is LighthouseBuilding tower && tower.OnBalcony(feet))
                        return true;
                return false;
            }
        }

        /// <summary>
        /// What to multiply the field of view by: smaller while E is held at a telescope. Ask once a frame.
        /// </summary>
        public float Zoom
        {
            get
            {
                bool held = Keyboard.current != null && Keyboard.current.eKey.isPressed;
                bool peering = false;
                foreach (Building b in Buildings)
                    if (b is LighthouseBuilding tower && tower.State.Peering)
                    {
                        tower.State.Peering = held;
                        peering |= held;
                    }
                return peer = Mathf.Lerp(peer, peering ? .28f : 1f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
        }
    }
}
