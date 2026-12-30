// Where the sea's animals are: which water the gulls belong to, where they sit, and where a school waits by a pier.
// No scene access and no Unity types, so that it is tested with a world alone.

using System;
using System.Collections.Generic;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Wildlife
{
    public sealed class SeaScene
    {
        /// <summary>Seconds between looks at what has changed.</summary>
        private const float Again = 3f;
        /// <summary>The walker this far from where the sea was last looked for makes it looked for again.</summary>
        private const float Gone = 40f;
        private const float Farthest = 200f;

        private readonly WorldData world;
        private readonly Sea sea;
        private float wait, fromX, fromZ, coastX, coastZ;
        private int things = -1, groups = -1;
        private bool coast, walked;

        public FishSchools Schools { get; private set; }
        /// <summary>Null until there has been a sea near.</summary>
        public Gulls Gulls { get; private set; }

        /// <summary>Where a gull called in the last tick, or null.</summary>
        public Point3? Called { get; private set; }

        public SeaScene(WorldData world)
        {
            this.world = world;
            sea = new Sea(world.Height, WorldData.WaterLevel);
        }

        /// <summary>Moves on by dt seconds. <paramref name="walking"/> is false while the world is seen from above.</summary>
        public void Tick(Point3 walker, bool walking, float hour, float dt, int schools)
        {
            wait -= dt;
            float dx = walker.X - fromX, dz = walker.Z - fromZ;
            if (Schools == null || schools != groups || wait <= 0f || walking != walked) Look(walker, walking, schools, dx * dx + dz * dz > Gone * Gone);
            Called = null;
            Schools.Undisturbed = !walking;
            if (Gulls == null) return;
            Gulls.Undisturbed = !walking;
            Gulls.Hour = hour;
            Gulls.Tick(dt, walker);
        }

        private void Look(Point3 walker, bool walking, int schools, bool gone)
        {
            wait = Again;
            int now = Signature();
            bool changed = now != things;
            // Painting may have moved the sea itself.
            if (changed || gone || !coast || sea.Depth(coastX, coastZ) < .5f)
            {
                fromX = walker.X;
                fromZ = walker.Z;
                coast = Coast(world, walker.X, walker.Z, out float x, out float z);
                if (coast)
                {
                    float mx = x - coastX, mz = z - coastZ;
                    bool moved = mx * mx + mz * mz > 25f * 25f;
                    if (Gulls == null || moved)
                    {
                        coastX = x;
                        coastZ = z;
                        if (Gulls != null) Gulls.MoveCoast(x, z);
                    }
                }
                if (Gulls != null) Gulls.Homeless = !coast;
            }
            Tower tower = changed ? TowerNear(walker.X, walker.Z) : default;
            if (coast && Gulls == null)
            {
                Gulls = new Gulls(world.Seed, Perches(world), TowerNear(walker.X, walker.Z), coastX, coastZ, WorldData.WaterLevel);
                Gulls.Call += (at, _) => Called = at;
            }
            else if (changed && Gulls != null) Gulls.Places(Perches(world), tower);
            // A school's loop is planned once; new things, or having painted, ask for new ones.
            if (Schools == null || changed || schools != groups || gone || walking && !walked)
                Schools = new FishSchools(sea, world.Seed, schools, PierEnds(world, Off));
            things = now;
            groups = schools;
            walked = walking;
        }

        private int Signature()
        {
            int sum = world.Things.Count * 31 + world.Cabins.Count;
            foreach (Thing t in world.Things)
                if (t.Kind == ThingKind.Pier || t.Kind == ThingKind.Lighthouse)
                    sum = unchecked(sum * 31 + (int)(t.X * 8f) * 7919 + (int)(t.Z * 8f));
            return sum;
        }

        /// <summary>The nearest open water round x, z, looked for in wider and wider rings, and a little way out into it.</summary>
        public static bool Coast(WorldData world, float x, float z, out float atX, out float atZ)
        {
            for (float far = 0f; far <= Farthest; far += 8f)
                for (int i = 0; i < 24; i++)
                {
                    double a = i * Math.PI / 12;
                    float ux = (float)Math.Sin(a), uz = (float)Math.Cos(a);
                    atX = x + ux * far;
                    atZ = z + uz * far;
                    if (world.Height(atX, atZ) >= WorldData.WaterLevel - 1f) continue;
                    if (world.Height(atX + ux * 6f, atZ + uz * 6f) < WorldData.WaterLevel - 1f)
                    {
                        atX += ux * 6f;
                        atZ += uz * 6f;
                    }
                    return true;
                }
            atX = atZ = 0f;
            return false;
        }

        private Tower TowerNear(float x, float z)
        {
            var tower = new Tower(0, 0, 0, 0);
            float nearest = float.MaxValue;
            foreach (Thing t in world.Things)
            {
                float d = (t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z);
                if (t.Kind != ThingKind.Lighthouse || d >= nearest) continue;
                nearest = d;
                tower = new Tower(t.X, t.Z, LighthousePlan.BalconyOut, LighthousePlan.Base(world, t) + LighthousePlan.CapTop);
            }
            return tower;
        }

        /// <summary>A pier's school swims this far beyond its end, where one looks down at the water from it.</summary>
        private const float Off = 3.5f;

        public static List<Point3> PierEnds(WorldData world, float beyond = 0f)
        {
            var ends = new List<Point3>();
            foreach (Thing t in world.Things)
            {
                if (t.Kind != ThingKind.Pier) continue;
                Things.Way(t.Yaw, out float wx, out float wz);
                ends.Add(new Point3(t.X + wx * (t.Length + beyond), WorldData.WaterLevel, t.Z + wz * (t.Length + beyond)));
            }
            return ends;
        }

        /// <summary>Where gulls sit: pier posts first, the far ones before the near, then balcony rails and roof ridges.</summary>
        public static List<Perch> Perches(WorldData world)
        {
            var perches = new List<Perch>();
            for (int index = 0; index < world.Things.Count; index++)
            {
                Thing t = world.Things[index];
                if (t.Kind != ThingKind.Pier) continue;
                Things.Way(t.Yaw, out float wx, out float wz);
                // The posts as ThingModels.Pier stands them, with its own run of numbers for their heights.
                int bays = Math.Max(2, (int)Math.Round(t.Length / 2.6f));
                float bay = (t.Length - .4f) / bays;
                var r = new Lcg(510 + index);
                for (float plank = .15f; plank < t.Length; plank += .44f)
                    for (int k = 0; k < 7; k++) r.Next();
                var tops = new float[2 * (bays + 1)];
                for (int i = 0; i < tops.Length; i++)
                {
                    tops[i] = r.Range(.72f, 1.05f);
                    r.Next();
                }
                for (int i = bays; i > 0; i -= 2)
                    for (int side = 0; side < 2; side++)
                    {
                        float out_ = side == 0 ? -1.02f : 1.02f, along = .2f + i * bay;
                        var at = new Point3(t.X + wx * along + wz * out_, Things.DeckHeight + tops[side * (bays + 1) + i], t.Z + wz * along - wx * out_);
                        perches.Add(new Perch(at, PerchKind.Post));
                    }
            }
            foreach (Thing t in world.Things)
            {
                if (t.Kind != ThingKind.Lighthouse) continue;
                float y = LighthousePlan.Base(world, t) + LighthousePlan.RailTop;
                foreach (float angle in new[] { -60f, 70f })
                {
                    Things.Way(t.Yaw + 180f + angle, out float ux, out float uz);
                    perches.Add(new Perch(new Point3(t.X + ux * LighthousePlan.BalconyOut, y, t.Z + uz * LighthousePlan.BalconyOut), PerchKind.Rail));
                }
            }
            foreach (Cabin c in world.Cabins)
            {
                Things.Way(c.Yaw, out float wx, out float wz);
                float y = CabinPlan.Base(world, c) + CabinPlan.RoofY(0f);
                perches.Add(new Perch(new Point3(c.X + wx * 1.8f, y, c.Z + wz * 1.8f), PerchKind.Rail));
            }
            return perches;
        }
    }
}
