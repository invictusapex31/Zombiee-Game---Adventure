using System;

namespace Wildbrush.World
{
    public enum ThingKind
    {
        Pier,
        Boat,
        Lighthouse,
        // Saved as these numbers: add new kinds at the end only.
        Rock,
        Boulder,
        SeaStack,
        Tree,
        Bush,
        Plant,
        Shell,
        Driftwood
    }

    /// <summary>Something placed with one click. Yaw in degrees; a pier runs that way from its land end.</summary>
    public struct Thing
    {
        public ThingKind Kind;
        public float X, Z, Yaw, Length;
        /// <summary>1 is the natural size.</summary>
        public float Size { get => 1f + bigger; set => bigger = value - 1f; }
        private float bigger; // so that a Thing made without a size is the natural one
        /// <summary>Which one of its kind it looks like.</summary>
        public int Seed;
    }

    /// <summary>Where each thing may stand and how it turns itself. No scene access.</summary>
    public static class Things
    {
        public const int Kinds = (int)ThingKind.Driftwood + 1;
        /// <summary>As many things as a world holds.</summary>
        public const int Most = 4096;
        public const float SmallestSize = .2f, LargestSize = 6f;
        public const float DeckHeight = WorldData.WaterLevel + .5f, DeckHalf = 1f;
        public const float LongestPier = 20f, ShortestPier = 6f;
        /// <summary>How deep water must be for a boat to float.</summary>
        public const float Draught = .2f;
        public const float BoatHalfLength = 1.6f, BoatHalfWidth = .65f;
        public const float TowerRadius = 2.3f, RockRadius = 6.5f, TowerHeight = 15f;

        public static void Way(float yaw, out float x, out float z)
        {
            double turn = yaw * Math.PI / 180;
            x = (float)Math.Sin(turn);
            z = (float)Math.Cos(turn);
        }

        private static float Depth(WorldData world, float x, float z) => WorldData.WaterLevel - world.Height(x, z);

        /// <summary>A point measured along the thing and to its right.</summary>
        public static void Local(in Thing thing, float x, float z, out float along, out float aside)
        {
            Way(thing.Yaw, out float wx, out float wz);
            float dx = x - thing.X, dz = z - thing.Z;
            along = dx * wx + dz * wz;
            aside = dx * wz - dz * wx;
        }

        public static bool OnDeck(in Thing thing, float x, float z)
        {
            if (thing.Kind != ThingKind.Pier) return false;
            Local(thing, x, z, out float along, out float aside);
            return along >= -.2f && along <= thing.Length + .2f && Math.Abs(aside) <= DeckHalf;
        }

        /// <summary>
        /// A pier near this spot: it finds the shore, turns towards the most water, starts on land and
        /// is as long as it takes to reach water deep enough for a boat.
        /// </summary>
        public static bool Pier(WorldData world, float x, float z, float turn, out Thing pier)
        {
            pier = default;
            float best = 0f, yaw = 0f;
            for (int i = 0; i < 24; i++)
            {
                Way(i * 15f, out float wx, out float wz);
                float wet = 0f, dry = 0f;
                for (float s = 1f; s <= 12f; s += 1f)
                    wet += Math.Max(0f, Math.Min(2f, Depth(world, x + wx * s, z + wz * s)));
                for (float s = 1f; s <= 8f; s += 1f)
                    if (Depth(world, x - wx * s, z - wz * s) < 0f)
                        dry += .5f;
                float score = wet > 0f ? wet + dry : 0f;
                if (score <= best) continue;
                best = score;
                yaw = i * 15f;
            }
            if (best <= 0f) return false;
            yaw = (yaw + turn + 360f) % 360f;
            Way(yaw, out float ax, out float az);
            // The shore along this way, nearest to the click.
            float shore = float.NaN;
            for (float far = 0f; far <= 12f && float.IsNaN(shore); far += .25f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float s = far * side;
                    if (Depth(world, x + ax * s, z + az * s) < .05f && Depth(world, x + ax * (s + .25f), z + az * (s + .25f)) >= .05f)
                    {
                        shore = s;
                        break;
                    }
                }
            if (float.IsNaN(shore)) return false;
            float start = shore - 2.5f;
            float length = ShortestPier;
            while (length < LongestPier && Depth(world, x + ax * (start + length - 2f), z + az * (start + length - 2f)) < 1.1f) length += 1f;
            pier = new Thing { Kind = ThingKind.Pier, X = x + ax * start, Z = z + az * start, Yaw = yaw, Length = length };
            float ex = pier.X + ax * length, ez = pier.Z + az * length;
            return Depth(world, ex, ez) > .1f && Inside(ex, ez) && Inside(pier.X, pier.Z);
        }

        private static bool Inside(float x, float z) => x * x + z * z < WorldData.WalkRadius * WorldData.WalkRadius;

        /// <summary>Would a boat lying here be all afloat, inside the world and clear of pier and tower?</summary>
        public static bool Floats(WorldData world, float x, float z, float yaw)
        {
            if (!Inside(x, z)) return false;
            Way(yaw, out float wx, out float wz);
            for (int i = -1; i <= 1; i++)
            {
                float along = i * BoatHalfLength, half = i == 0 ? BoatHalfWidth : .1f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = x + wx * along + wz * half * side, pz = z + wz * along - wx * half * side;
                    if (Depth(world, px, pz) < Draught) return false;
                    foreach (Thing thing in world.Things)
                    {
                        if (OnDeck(thing, px, pz)) return false;
                        float room = Cliffs.IsRock(thing.Kind) ? Cliffs.Radius(thing) : 0f;
                        if ((px - thing.X) * (px - thing.X) + (pz - thing.Z) * (pz - thing.Z) < room * room) return false;
                        if (thing.Kind == ThingKind.Lighthouse && (px - thing.X) * (px - thing.X) + (pz - thing.Z) * (pz - thing.Z) < 5f * 5f) return false;
                        if (thing.Kind == ThingKind.Lighthouse)
                        {
                            var j = LighthousePlan.ToLocal(thing, px, pz);
                            if (Math.Abs(j.x) < LighthousePlan.JettyHalf + .1f && j.z < 0f && j.z > LighthousePlan.JettyEnd) return false;
                        }
                    }
                }
            }
            return true;
        }

        /// <summary>The nearest place to float a boat, within this far.</summary>
        public static bool Afloat(WorldData world, float x, float z, float yaw, float within, out float atX, out float atZ)
        {
            for (float far = 0f; far <= within; far += .5f)
            {
                int around = far == 0f ? 1 : (int)Math.Ceiling(far * 6f);
                for (int i = 0; i < around; i++)
                {
                    double a = i * Math.PI * 2 / around;
                    atX = x + (float)Math.Sin(a) * far;
                    atZ = z + (float)Math.Cos(a) * far;
                    if (Floats(world, atX, atZ, yaw)) return true;
                }
            }
            atX = x;
            atZ = z;
            return false;
        }

        public static bool Boat(WorldData world, float x, float z, float yaw, out Thing boat)
        {
            boat = default;
            if (!Afloat(world, x, z, yaw, 4f, out float ax, out float az)) return false;
            foreach (Thing other in world.Things)
                if (other.Kind == ThingKind.Boat && (other.X - ax) * (other.X - ax) + (other.Z - az) * (other.Z - az) < 3f * 3f)
                    return false;
            boat = new Thing { Kind = ThingKind.Boat, X = ax, Z = az, Yaw = yaw };
            return true;
        }

        public static bool Lighthouse(WorldData world, float x, float z, float yaw, out Thing house)
        {
            house = new Thing { Kind = ThingKind.Lighthouse, X = x, Z = z, Yaw = yaw };
            if (!Inside(x, z)) return false;
            foreach (Cabin c in world.Cabins)
                if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < 10f * 10f)
                    return false;
            foreach (Thing other in world.Things)
            {
                float apart = (other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z);
                if (other.Kind == ThingKind.Lighthouse && apart < 14f * 14f) return false;
                if (other.Kind != ThingKind.Lighthouse && apart < 7f * 7f) return false;
            }
            return true;
        }
    }
}
