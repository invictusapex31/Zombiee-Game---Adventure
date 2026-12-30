using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>The walker among cabins: walls and floors, the doorway, and the things to do with E.</summary>
    public sealed partial class Explorer
    {
        private const float Girth = .23f, Sub = .07f;

        private readonly List<(Cabin cabin, float height)> close = new List<(Cabin, float)>();
        private Vector3 closeAt = new Vector3(float.MaxValue, 0, 0);
        private int closeCount = -1;
        private Vector3 seatEye;
        private float seatYaw, seatPitch, sat;

        /// <summary>Doors, lamps and fires of this session.</summary>
        public CabinLife Life { get; private set; }
        public bool Seated { get; private set; }
        /// <summary>Lying in the loft bed: E sleeps until morning.</summary>
        public bool Abed => Seated && abed;
        private bool abed;
        /// <summary>Under a roof and between walls.</summary>
        public bool Indoors
        {
            get
            {
                foreach ((Cabin cabin, float height) in Close(feet))
                {
                    var at = CabinPlan.ToLocal(cabin, feet.x, feet.z);
                    if (CabinPlan.Indoors(at.x, feet.y - height, at.z)) return true;
                }
                foreach (Building b in Buildings)
                    if (b.Indoors(feet))
                        return true;
                return false;
            }
        }

        private List<(Cabin cabin, float height)> Close(Vector3 at)
        {
            var flat = new Vector3(at.x, 0, at.z);
            if (closeCount == world.Cabins.Count && (flat - closeAt).sqrMagnitude < 4f) return close;
            closeAt = flat;
            closeCount = world.Cabins.Count;
            close.Clear();
            foreach (Cabin c in world.Cabins)
                if ((c.X - at.x) * (c.X - at.x) + (c.Z - at.z) * (c.Z - at.z) < (CabinPlan.Reach + 3f) * (CabinPlan.Reach + 3f))
                    close.Add((c, CabinPlan.Base(world, c)));
            return close;
        }

        /// <summary>What holds up someone at this spot whose feet are at this height: land, floor, stair or roof.</summary>
        /// <summary>A grown walker wades no deeper than this into the sea.</summary>
        private const float Deepest = 1.1f;

        /// <summary>The land, a pier's deck or the rocks under a lighthouse.</summary>
        private float Support(float x, float z, float height)
        {
            float best = world.Height(x, z);
            foreach (Thing t in world.Things)
            {
                if (t.Kind == ThingKind.Pier)
                {
                    if (height >= Things.DeckHeight - .6f && Things.OnDeck(t, x, z)) best = Mathf.Max(best, Things.DeckHeight);
                }
                else if (t.Kind == ThingKind.Lighthouse && (x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z) < 4.6f * 4.6f)
                    best = Mathf.Max(best, WorldData.WaterLevel + .3f);
            }
            return best;
        }

        private bool InTower(float x, float z, float margin)
        {
            float r = Things.TowerRadius + margin;
            _ = Buildings; // a tower that can be entered has walls of its own
            for (int i = 0; i < world.Things.Count; i++)
            {
                Thing t = world.Things[i];
                if (t.Kind == ThingKind.Lighthouse && !entered.Contains(i) && (x - t.X) * (x - t.X) + (z - t.Z) * (z - t.Z) < r * r)
                    return true;
            }
            return false;
        }

        private float Ground(float x, float z, float height)
        {
            float best = Support(x, z, height);
            foreach ((Cabin cabin, float low) in Close(new Vector3(x, 0, z)))
            {
                var at = CabinPlan.ToLocal(cabin, x, z);
                best = Mathf.Max(best, low + CabinPlan.Support(at.x, at.z, height - low));
            }
            foreach (Building b in Buildings) best = Mathf.Max(best, b.Support(x, z, height));
            return best;
        }

        private bool InCabin(Vector3 p, bool doorsOpen)
        {
            foreach ((Cabin cabin, float low) in Close(p))
            {
                var at = CabinPlan.ToLocal(cabin, p.x, p.z);
                if (CabinPlan.Blocked(at.x, p.y - low, at.z, Girth, doorsOpen || Life.Of(cabin).Door.Passable)) return true;
            }
            foreach (Building b in Buildings)
                if (b.Blocked(p, Girth, doorsOpen))
                    return true;
            return false;
        }

        /// <summary>
        /// Slide from <paramref name="from"/> by this much, a little at a time, stopping at what is in
        /// the way one direction at a time, so that one slides along a wall.
        /// </summary>
        private Vector3 Slide(Vector3 from, Vector3 by)
        {
            Vector3 p = from;
            var flat = new Vector3(by.x, 0, by.z);
            int steps = Mathf.CeilToInt(flat.magnitude / Sub);
            if (steps == 0) return p;
            Vector3 part = flat / steps;
            var turn = Quaternion.identity;
            var near = Close(from);
            if (near.Count > 0) turn = Quaternion.Euler(0, near[0].cabin.Yaw, 0);
            else
                foreach (Building b in Buildings)
                    if (b.Covers(from))
                        turn = Quaternion.Euler(0, b.Yaw, 0);
            Vector3 along = turn * Vector3.right, across = turn * Vector3.forward;
            for (int i = 0; i < steps; i++)
            {
                bool stuck = InCabin(p, false); // whatever one is inside of already can always be left
                Try(ref p, along * Vector3.Dot(part, along), stuck);
                if (!Try(ref p, across * Vector3.Dot(part, across), stuck)) Funnel(ref p, part.magnitude);
            }
            return p;
        }

        private bool Try(ref Vector3 p, Vector3 by, bool stuck)
        {
            if (by.sqrMagnitude < 1e-10f) return true;
            Vector3 next = p + by;
            next.y = Mathf.Max(p.y, Ground(next.x, next.z, p.y));
            if (!stuck && InCabin(next, false)) return false;
            if (InTower(next.x, next.z, Girth) && !InTower(p.x, p.z, Girth)) return false;
            if (!pilot.Flying)
            {
                // No walking up a cliff's face, nor out of one's depth.
                if (next.y - p.y > .6f && world.CliffAt(next.x, next.z) > .25f) return false;
                float to = Ground(next.x, next.z, p.y);
                if (to < WorldData.WaterLevel - Deepest && to < Ground(p.x, p.z, p.y) - .005f && p.y < WorldData.WaterLevel + 1.5f) return false;
            }
            p = next;
            return true;
        }

        /// <summary>Walking at a doorway a little off its middle leads through it, not into the frame.</summary>
        private void Funnel(ref Vector3 p, float by)
        {
            foreach ((Cabin cabin, float low) in Close(p))
            {
                var at = CabinPlan.ToLocal(cabin, p.x, p.z);
                if (Mathf.Abs(at.x) > .85f || Mathf.Abs(at.z - CabinPlan.DoorZ) > .7f || !Life.Of(cabin).Door.Passable) continue;
                var to = CabinPlan.ToWorld(cabin, Mathf.MoveTowards(at.x, 0f, by), at.z);
                Try(ref p, new Vector3(to.x - p.x, 0, to.z - p.z), false);
            }
        }

        /// <summary>The eye stays under the loft and the roof: one ducks.</summary>
        private Vector3 Ducked(Vector3 eye)
        {
            foreach ((Cabin cabin, float low) in Close(feet))
            {
                var at = CabinPlan.ToLocal(cabin, feet.x, feet.z);
                float over = low + CabinPlan.CeilingAt(at.x, feet.y - low, at.z);
                eye.y = Mathf.Min(eye.y, over - .1f);
            }
            foreach (Building b in Buildings) eye.y = Mathf.Min(eye.y, b.CeilingAt(feet) - .1f);
            return eye;
        }

        /// <summary>Outside every cabin's walls, for being put down.</summary>
        private bool OnOpenLand(Vector3 p)
        {
            foreach ((Cabin cabin, float _) in Close(p))
            {
                var at = CabinPlan.ToLocal(cabin, p.x, p.z);
                if (Mathf.Abs(at.x) < 3.6f && at.z > -4.4f && at.z < 2.6f) return false;
            }
            foreach (Building b in Buildings)
                if (b.Covers(p))
                    return false;
            return true;
        }

        /// <summary>What E would do here: the nearest thing within reach that one is facing.</summary>
        public Spot? Looking(out Cabin of)
        {
            of = default;
            if (Seated || Flying || Rowing > 0) return null;
            Spot? best = null;
            float nearest = float.MaxValue;
            Vector3 ahead = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            foreach ((Cabin cabin, float low) in Close(feet))
            foreach (Spot spot in CabinPlan.Spots)
            {
                var at = CabinPlan.ToWorld(cabin, spot.X, spot.Z);
                var to = new Vector3(at.x - feet.x, 0, at.z - feet.z);
                float far = to.magnitude;
                if (far > spot.Reach || Mathf.Abs(feet.y + 1f - (low + spot.Y)) > 1.4f) continue;
                if (far > .5f && Vector3.Dot(ahead, to / far) < .5f) continue;
                // Among several, the one looked at most squarely.
                float score = far + (far > .1f ? (1f - Vector3.Dot(ahead, to / far)) * 2f : 0f);
                if (score >= nearest) continue;
                nearest = score;
                best = spot;
                of = cabin;
            }
            return best;
        }

        /// <summary>E. True when one wants to sleep.</summary>
        public bool Act()
        {
            if (Abed) return true;
            Spot? looked = Looking(out Cabin cabin);
            if (!looked.HasValue)
            {
                if (BuildingDeed(out _, out Action press)) press?.Invoke();
                return false;
            }
            Spot spot = looked.Value;
            CabinState state = Life.Of(cabin);
            switch (spot.Use)
            {
                case Use.Door:
                    state.Door.Press();
                    break;
                case Use.Lamp:
                    state.LampOn[spot.Which] = !state.LampOn[spot.Which];
                    break;
                case Use.Fire:
                    state.Fire = 1f;
                    break;
                case Use.Armchair:
                    abed = false;
                    Sit(cabin, new Vector3(-1.1f, CabinPlan.Floor + 1.02f, 1.3f), 268f, 10f);
                    break;
                case Use.Bed:
                    abed = true;
                    Sit(cabin, new Vector3(-1.3f, CabinPlan.Loft + .92f, -.95f), 62f, 16f);
                    break;
            }
            return false;
        }

        private void Sit(in Cabin cabin, Vector3 eye, float yaw, float pitch)
        {
            var at = CabinPlan.ToWorld(cabin, eye.x, eye.z);
            seatEye = new Vector3(at.x, CabinPlan.Base(world, cabin) + eye.y, at.z);
            seatYaw = yaw + cabin.Yaw;
            seatPitch = pitch;
            sat = 0f;
            Seated = true;
        }

        /// <summary>Settling into a seat: true while one stays in it.</summary>
        private bool Sitting(in Controls controls, float dt)
        {
            if (!Seated) return false;
            if (controls.Stick.sqrMagnitude > 0f || controls.SpacePressed || controls.Fly)
            {
                Seated = false;
                pilot.SpaceReady = false;
                return false;
            }
            // The head turns to the view over the first second, then it is one's own again.
            if (sat < 1.2f)
            {
                sat += dt;
                float ease = 1f - Mathf.Exp(-4f * dt);
                Yaw = Mathf.LerpAngle(Yaw, seatYaw, ease);
                Pitch = Mathf.Lerp(Pitch, seatPitch, ease);
            }
            Eye = Vector3.Lerp(Eye, seatEye, 1f - Mathf.Exp(-4f * dt));
            return true;
        }
    }
}
