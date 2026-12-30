#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    public static partial class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int WildVisiting();
        [DllImport("__Internal")] private static extern void WildAwaitWorld();
        [DllImport("__Internal")] private static extern void WildVisitFailed(int newer);
        [DllImport("__Internal")] private static extern void WildWorld(byte[] file, int length);
        [DllImport("__Internal")] private static extern void WildPhoto(byte[] png, int length);
        [DllImport("__Internal")] private static extern void WildOwn(int painted, int kept);
        [DllImport("__Internal")] private static extern void WildKept();
        [DllImport("__Internal")] private static extern void WildKeep();

        /// <summary>Does the page's address name a world to visit?</summary>
        public static bool Visiting => WildVisiting() != 0;
        /// <summary>Is it the ready-made Lighthouse Bay, which the game makes itself?</summary>
        public static bool VisitingBay => WildVisiting() == 2;
        /// <summary>K in a visit: the same as the page's "Make it mine".</summary>
        public static void Keep() => WildKeep();
        public static void AwaitWorld() => WildAwaitWorld();
        public static void VisitFailed(bool newer) => WildVisitFailed(newer ? 1 : 0);
        public static void World(byte[] file) => WildWorld(file, file.Length);
        public static void Photo(byte[] png) => WildPhoto(png, png.Length);
        public static void Own(bool painted, bool kept) => WildOwn(painted ? 1 : 0, kept ? 1 : 0);
        /// <summary>Tell the page once the files are really in the browser's storage.</summary>
        public static void Kept() => WildKept();
#else
        public static bool Visiting => false;
        public static bool VisitingBay => false;
        public static void Keep() { }
        public static void AwaitWorld() { }
        public static void VisitFailed(bool newer) { }
        public static void World(byte[] file) { }
        public static void Photo(byte[] png) { }
        public static void Own(bool painted, bool kept) { }
        public static void Kept() { }
#endif
    }
}
