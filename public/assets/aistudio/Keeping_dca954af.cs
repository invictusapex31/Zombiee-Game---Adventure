using System;
using System.IO;

namespace Wildbrush.World
{
    /// <summary>
    /// A player's own world around sharing: whether there is anything to lose, taking a visited world
    /// as one's own, keeping the old one once, and where a picture from above puts a visitor.
    /// </summary>
    public static class Keeping
    {
        /// <summary>Where the world that was replaced is kept, beside the player's own.</summary>
        public static string Aside(string own) => Path.ChangeExtension(own, ".before.wild");

        /// <summary>Is anything painted or built?</summary>
        public static bool HasPainting(WorldData world)
        {
            if (world.Cabins.Count > 0 || world.Things.Count > 0) return true;
            foreach (short v in world.Land)
                if (v != 0)
                    return true;
            foreach (byte[] map in world.Maps)
            foreach (byte b in map)
                if (b != 0)
                    return true;
            foreach (PaintLayer layer in world.Painted)
                if (!layer.Empty)
                    return true;
            return false;
        }

        /// <summary>Is there a saved world that taking another would lose? One that cannot be read counts.</summary>
        public static bool HasOwn(string own)
        {
            try
            {
                WorldData world = WorldStore.Load(own);
                return world != null && HasPainting(world);
            }
            catch (InvalidDataException)
            {
                return true;
            }
        }

        /// <summary>
        /// The visited world becomes the player's own. A painted world it replaces is put aside; an empty
        /// one is not, so that it does not push out an older one that is kept.
        /// </summary>
        public static void Adopt(WorldData visited, string own)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(own)));
            if (HasOwn(own)) File.Copy(own, Aside(own), true);
            WorldStore.Save(visited, own);
        }

        /// <summary>The kept world and the present one change places. False if nothing is kept.</summary>
        public static bool BringBack(string own)
        {
            string aside = Aside(own), between = own + ".between";
            if (!File.Exists(aside)) return false;
            if (File.Exists(own))
            {
                File.Delete(between);
                File.Move(own, between);
                File.Move(aside, own);
                File.Move(between, aside);
            }
            else File.Move(aside, own);
            return true;
        }

        /// <summary>
        /// Where a visitor stands to see what was seen from above: flying at the camera, or as near to it
        /// as one can fly, looking at what the camera circled.
        /// </summary>
        public static Departure FromAbove(float eyeX, float eyeY, float eyeZ, float yaw, float pitch,
            float targetX, float targetY, float targetZ, float eyeHeight, float ceiling)
        {
            float x = eyeX, y = eyeY, z = eyeZ;
            float far = (float)Math.Sqrt(x * x + z * z), most = WorldData.WalkRadius - 2f;
            if (far > most)
            {
                x *= most / far;
                z *= most / far;
            }
            y = Math.Min(y, ceiling + eyeHeight);
            if (x != eyeX || y != eyeY || z != eyeZ)
            {
                float dx = targetX - x, dy = targetY - y, dz = targetZ - z;
                yaw = (float)(Math.Atan2(dx, dz) * 180 / Math.PI);
                pitch = (float)(Math.Atan2(-dy, Math.Sqrt(dx * dx + dz * dz)) * 180 / Math.PI);
            }
            if (pitch > 180f) pitch -= 360f;
            return new Departure
            {
                X = x, Y = y - eyeHeight, Z = z, Yaw = yaw, Pitch = Math.Max(-80f, Math.Min(80f, pitch)), Flying = true
            };
        }
    }
}
