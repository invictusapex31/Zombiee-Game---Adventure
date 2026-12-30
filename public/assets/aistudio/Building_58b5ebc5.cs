using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>
    /// The inside of a building one can walk into, as the walker needs it: what holds, what is in the way,
    /// and what E does. All points are world points. Cabins have their own fuller code in ExplorerCabins.
    /// </summary>
    public abstract class Building
    {
        /// <summary>The way it is turned, degrees: walls slide along this.</summary>
        public abstract float Yaw { get; }
        /// <summary>Under its roof and between its walls.</summary>
        public abstract bool Indoors(Vector3 feet);
        /// <summary>The floor or stair under this spot for feet at this height.</summary>
        public virtual float Support(float x, float z, float height) => float.NegativeInfinity;
        /// <summary>Is a body this wide, standing here, in a wall? <paramref name="leaving"/>: doors count as open.</summary>
        public virtual bool Blocked(Vector3 feet, float girth, bool leaving) => false;
        /// <summary>As high as the eye may go here.</summary>
        public virtual float CeilingAt(Vector3 feet) => float.PositiveInfinity;
        /// <summary>On the ground it takes up: no one is put down there from above.</summary>
        public virtual bool Covers(Vector3 at) => Indoors(at);
        /// <summary>
        /// What E would do for a walker here, facing <paramref name="ahead"/>: the line to show and what to
        /// run. To sit or lie, call <see cref="Explorer.SitAt"/>.
        /// </summary>
        public virtual bool Deed(Explorer walker, Vector3 ahead, out string hint, out Action press)
        {
            hint = null;
            press = null;
            return false;
        }

        /// <summary>The building that is this thing, or null for a thing one cannot enter.</summary>
        internal static Building Of(WorldData world, in Thing thing) =>
            thing.Kind == ThingKind.Lighthouse ? ExplorerLighthouse.Of(world, thing) : null;
    }

    public sealed partial class Explorer
    {
        private readonly List<Building> buildings = new List<Building>();
        private readonly HashSet<int> entered = new HashSet<int>();
        private int buildingsFrom = -1;

        /// <summary>The buildings among the world's things. Things do not change while one walks.</summary>
        private List<Building> Buildings
        {
            get
            {
                if (buildingsFrom == world.Things.Count) return buildings;
                buildingsFrom = world.Things.Count;
                buildings.Clear();
                entered.Clear();
                for (int i = 0; i < world.Things.Count; i++)
                {
                    Building b = Building.Of(world, world.Things[i]);
                    if (b == null) continue;
                    buildings.Add(b);
                    entered.Add(i);
                }
                return buildings;
            }
        }

        private bool BuildingDeed(out string hint, out Action press)
        {
            hint = null;
            press = null;
            if (Seated || Flying || Rowing > 0) return false;
            Vector3 ahead = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
            foreach (Building b in Buildings)
                if (b.Deed(this, ahead, out hint, out press))
                    return true;
            return false;
        }

        /// <summary>What E would do in a building here, or null.</summary>
        public string BuildingHint => BuildingDeed(out string hint, out _) ? hint : null;

        /// <summary>Settle into a seat at this eye point, facing this way; <paramref name="bed"/>: E then sleeps.</summary>
        public void SitAt(Vector3 eye, float yaw, float pitch, bool bed)
        {
            abed = bed;
            seatEye = eye;
            seatYaw = yaw;
            seatPitch = pitch;
            sat = 0f;
            Seated = true;
        }
    }
}
