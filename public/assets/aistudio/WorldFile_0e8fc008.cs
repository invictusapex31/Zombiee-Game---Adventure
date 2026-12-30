using System;
using System.IO;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// A world as a file of its own: the browser's "Save as file" and "Open file" (the page saves what
    /// <see cref="ShareBridge"/> hands over). A chosen file is checked at once; a broken one, or one from a
    /// newer game, is refused with a reason. Only a checked file may replace the player's world, and the
    /// world it replaces is kept aside as "My old world" is.
    /// </summary>
    public static class WorldFile
    {
        /// <summary>The reasons the page shows, by number.</summary>
        public const int Broken = 0, Newer = 1, CouldNotKeep = 2;

        public enum Verdict { Ok, Broken, Newer }

        private static string Chosen => Path.Combine(Application.temporaryCachePath, "chosen.wild");
        private static bool waiting;

        /// <summary>Is a checked file waiting to replace the player's world?</summary>
        public static bool Waiting => waiting;

        /// <summary>Reads a file the way a saved world is read, and says whether it may be opened.</summary>
        public static Verdict Check(string path)
        {
            try
            {
                if (WorldStore.IsNewer(path)) return Verdict.Newer;
                return WorldStore.Load(path) != null ? Verdict.Ok : Verdict.Broken;
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                return Verdict.Broken;
            }
        }

        /// <summary>From the page: a chosen file as base64. Checked at once; the page then asks before anything is replaced.</summary>
        public static void Offer(string base64)
        {
            waiting = false;
            Verdict verdict = Verdict.Broken;
            try
            {
                File.WriteAllBytes(Chosen, Convert.FromBase64String(base64));
                verdict = Check(Chosen);
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("Could not read the chosen world: " + e.Message);
            }
            if (verdict == Verdict.Ok)
            {
                waiting = true;
                Offered();
            }
            else Refuse(verdict == Verdict.Newer ? Newer : Broken);
        }

        /// <summary>
        /// The checked file becomes the player's own; the world it replaces is kept aside. False if that failed,
        /// and the player's world is then as it was.
        /// </summary>
        public static bool Keep(string own)
        {
            try
            {
                Keeping.Adopt(WorldStore.Load(Chosen), own);
                waiting = false;
                return true;
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Debug.LogWarning("Could not keep the chosen world: " + e.Message);
                return false;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WildOffered();
        [DllImport("__Internal")] private static extern void WildRefused(int reason);

        private static void Offered() => WildOffered();
        /// <summary>Tell the page why a chosen file was not opened (<see cref="Broken"/>, <see cref="Newer"/>, <see cref="CouldNotKeep"/>).</summary>
        public static void Refuse(int reason) => WildRefused(reason);
#else
        private static void Offered() { }
        public static void Refuse(int reason) { }
#endif
    }
}
